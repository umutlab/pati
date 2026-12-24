using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Pati.App.Platform;
using Pati.Core;

namespace Pati.App.Views;

/// <summary>Hayvanın saydam penceresi. Saydam pikseller tıklamayı alttaki pencereye geçirir.</summary>
internal sealed class PetWindow : Window
{
    private const double DragThreshold = 6;

    private Vec _pressedAt;
    private Vec _lastHover;
    private bool _pressed;
    private bool _dragging;
    private (int X, int Y, int W, int H) _placed;
    private int _framesSinceRaise;

    public PetWindow()
    {
        Title = "Pati";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Focusable = false;
        Width = PetCanvas.UnitWidth;
        Height = PetCanvas.UnitHeight;
        // İlk karede yerine konana kadar görünmesin.
        Left = Top = -10000;
        Cursor = Cursors.Hand;
        Content = Canvas;
        AutomationProperties.SetName(this, "Masaüstü evcil hayvanı");
        SourceInitialized += (_, _) => Native.SetNoActivate(Handle, true);
    }

    public PetCanvas Canvas { get; } = new();

    public bool IsDragging => _dragging;

    public event Action? Clicked;
    public event Action? DragStarted;
    public event Action? DragEnded;
    public event Action<double>? Stroked;

    private nint Handle => new WindowInteropHelper(this).Handle;

    /// <param name="feet">Ayakların fiziksel piksel konumu.</param>
    /// <param name="scale">Çizim birimi başına fiziksel piksel.</param>
    public void Place(Vec feet, double scale)
    {
        var next = (
            X: (int)Math.Round(feet.X - PetCanvas.UnitWidth / 2 * scale),
            Y: (int)Math.Round(feet.Y - PetCanvas.FeetY * scale),
            W: (int)Math.Round(PetCanvas.UnitWidth * scale),
            H: (int)Math.Round(PetCanvas.UnitHeight * scale));

        // Görev çubuğu da "hep üstte" olduğu için arada bir öne çıkmak gerekir.
        var raise = ++_framesSinceRaise > 90;
        if (raise) _framesSinceRaise = 0;
        if (next == _placed && !raise) return;
        _placed = next;
        Native.SetWindowPos(Handle, Native.HwndTopmost, next.X, next.Y, next.W, next.H,
            Native.SwpNoActivate | (raise ? 0 : Native.SwpNoZOrder));
    }

    public void OpenMenu()
    {
        if (ContextMenu is null) return;
        // Ön planda olmayan bir uygulamanın menüsü dışarı tıklanınca kapanmaz.
        Native.SetForegroundWindow(Handle);
        ContextMenu.PlacementTarget = this;
        ContextMenu.IsOpen = true;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        _pressed = true;
        _dragging = false;
        _pressedAt = DesktopProbe.Cursor();
        CaptureMouse();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        var cursor = DesktopProbe.Cursor();
        if (_pressed)
        {
            if (!_dragging && cursor.DistanceTo(_pressedAt) > DragThreshold)
            {
                _dragging = true;
                DragStarted?.Invoke();
            }
        }
        else if (_lastHover != default)
        {
            Stroked?.Invoke(Math.Min(60, cursor.DistanceTo(_lastHover)));
        }
        _lastHover = cursor;
    }

    protected override void OnMouseLeave(MouseEventArgs e) => _lastHover = default;

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        var click = _pressed && !_dragging;
        ReleaseMouseCapture();
        if (click) Clicked?.Invoke();
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        _pressed = false;
        if (!_dragging) return;
        _dragging = false;
        DragEnded?.Invoke();
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        OpenMenu();
        e.Handled = true;
    }
}
