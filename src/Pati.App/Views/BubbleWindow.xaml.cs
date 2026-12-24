using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Pati.App.Platform;
using Pati.Core;

namespace Pati.App.Views;

/// <summary>Hayvanın konuşma balonu; sohbet açıkken yazı kutusunu da gösterir.</summary>
public partial class BubbleWindow : Window
{
    private const double PointerWidth = 22;

    private bool _closing;
    private double _secondsLeft;

    public BubbleWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => Native.SetNoActivate(Handle, true);
        Deactivated += (_, _) => { if (IsChatOpen && !IsWaiting) ChatDismissed?.Invoke(); };
    }

    public bool IsChatOpen { get; private set; }

    public bool IsWaiting { get; private set; }

    internal event Action<string>? MessageSent;
    internal event Action? ChatDismissed;

    private nint Handle => new WindowInteropHelper(this).Handle;

    public void Say(string text, string? mine = null)
    {
        Words.Text = text;
        Mine.Text = mine is null ? "" : "Sen: " + mine;
        Mine.Visibility = mine is null ? Visibility.Collapsed : Visibility.Visible;
        // Okuma süresi: kısa söz çabuk, uzun söz geç kaybolur.
        _secondsLeft = Math.Clamp(2.5 + text.Length * 0.07, 3.5, 16);
        Appear();
    }

    /// <summary>Beklenen cevap geldi. Kullanıcı bu arada başka pencereye geçtiyse sohbet kapanır, cevap okunup kaybolur.</summary>
    public void ShowReply(string text, string mine)
    {
        SetWaiting(false);
        Say(text, mine);
        if (!IsActive) EndChat();
    }

    public void ShowThinking(string mine)
    {
        Say("Hmm, düşünüyorum...", mine);
        SetWaiting(true);
    }

    public void OpenChat()
    {
        IsChatOpen = true;
        InputRow.Visibility = Visibility.Visible;
        Appear();
        Native.SetNoActivate(Handle, false);
        Activate();
        Input.Focus();
    }

    public void CloseChat()
    {
        EndChat();
        Hide();
    }

    private void EndChat()
    {
        IsChatOpen = false;
        SetWaiting(false);
        InputRow.Visibility = Visibility.Collapsed;
        Input.Clear();
        Native.SetNoActivate(Handle, true);
    }

    public void Tick(double dt, bool speaking)
    {
        if (!IsVisible || IsChatOpen || speaking) return;
        _secondsLeft -= dt;
        if (_secondsLeft <= 0) Hide();
    }

    /// <summary>Balonu hayvanın başının üstüne koyar, ekrandan taşırmaz.</summary>
    /// <param name="head">Başın tepesinin fiziksel piksel konumu.</param>
    /// <param name="feetY">Üstte yer yoksa balonun kayabileceği en alt çizgi.</param>
    internal void Place(Vec head, double feetY, Box screen)
    {
        if (!IsVisible || ActualWidth <= 0) return;
        var dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
        var width = ActualWidth * dpi;
        var height = ActualHeight * dpi;
        var left = Math.Clamp(head.X - width / 2, screen.Left, Math.Max(screen.Left, screen.Right - width));
        var top = Math.Clamp(head.Y - height, screen.Top, Math.Max(screen.Top, feetY - height));

        var pointer = (head.X - left) / dpi - PointerWidth / 2 - Root.Margin.Left;
        Pointer.Margin = new Thickness(Math.Clamp(pointer, 24, Math.Max(24, ActualWidth - 60)), -3, 0, 0);
        Native.SetWindowPos(Handle, 0, (int)Math.Round(left), (int)Math.Round(top), 0, 0,
            Native.SwpNoSize | Native.SwpNoZOrder | Native.SwpNoActivate);
    }

    /// <summary>Uygulama kapanırken gerçekten kapatır; aksi halde Alt+F4 yalnızca gizler.</summary>
    public void CloseForGood()
    {
        _closing = true;
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_closing)
        {
            e.Cancel = true;
            ChatDismissed?.Invoke();
        }
        base.OnClosing(e);
    }

    private void Appear()
    {
        if (!IsVisible) Show();
    }

    private void SetWaiting(bool waiting)
    {
        IsWaiting = waiting;
        SendButton.IsEnabled = !waiting;
    }

    private void OnSend(object sender, RoutedEventArgs e) => Send();

    private void OnInputKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            ChatDismissed?.Invoke();
            e.Handled = true;
        }
        // IME yazımını onaylayan Enter, Key.ImeProcessed olarak gelir ve göndermez.
        else if (e.Key == Key.Enter)
        {
            if (!e.IsRepeat) Send();
            e.Handled = true;
        }
    }

    private void OnInputChanged(object sender, TextChangedEventArgs e) =>
        Placeholder.Visibility = Input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

    private void Send()
    {
        var text = Input.Text.Trim();
        if (text.Length == 0 || IsWaiting) return;
        Input.Clear();
        MessageSent?.Invoke(text);
        Input.Focus();
    }
}
