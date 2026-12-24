using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Pati.App.Platform;
using Pati.App.Services;
using Pati.App.Views;
using Pati.Core;

namespace Pati.App.Tests;

/// <summary>
/// Pencereleri gerçekten açar. PATI_SHOTS bir klasöre ayarlıysa her sayfanın görüntüsünü oraya yazar.
/// WPF'te tek Application olabildiği için hepsi tek iş parçacığında, tek testte çalışır.
/// </summary>
public class WindowTests
{
    [Fact]
    public void WindowsOpenAndWork()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { Exercise(); }
            catch (Exception e) { failure = e; }
            finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(50)), "Pencereler zamanında kapanmadı.");
        Assert.Null(failure);
    }

    private static void Exercise()
    {
        // Gerçek App başlatılırsa masaüstünde ikinci bir hayvan açardı; yalnızca tema gerekiyor.
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/Pati;component/Views/Theme.xaml", UriKind.Relative) });
        var folder = Path.Combine(Path.GetTempPath(), "pati-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var speech = new SpeechService();
            var store = new SettingsStore(folder);

            var settings = new SettingsWindow(store, new DesktopProbe(), speech, _ => { })
            {
                WindowStartupLocation = WindowStartupLocation.Manual, Left = -20000, Top = -20000, ShowActivated = false, ShowInTaskbar = false,
            };
            settings.Show();
            var tabs = ((Panel)settings.FindName("Tabs")).Children.OfType<RadioButton>().ToList();
            Assert.Equal(5, tabs.Count);
            foreach (var tab in tabs)
            {
                tab.IsChecked = true;
                Pump();
                var page = (FrameworkElement)settings.FindName((string)tab.Tag);
                Assert.True(page.IsVisible && page.ActualHeight > 100, $"{tab.Content} sayfası boş: görünür={page.IsVisible}, durum={page.Visibility}, pencere={settings.IsVisible}, yükseklik={page.ActualHeight}");
                Shoot(settings, (string)tab.Tag);
            }

            // Boş ad kabul edilmez, kutu düzeltilmiş adı gösterir.
            var name = (TextBox)settings.FindName("PetNameBox");
            name.Text = "   ";
            settings.Close();
            Assert.Equal("Pati", store.Current.PetName);

            var bubble = new BubbleWindow { Left = -20000, Top = -20000 };
            string? sent = null;
            bubble.MessageSent += m => sent = m;
            bubble.Say("Merhaba! Bugün nasıl geçiyor?", "selam");
            bubble.OpenChat();
            Pump();
            Shoot(bubble, "Bubble");
            ((TextBox)bubble.FindName("Input")).Text = "  nasılsın  ";
            ((Button)bubble.FindName("SendButton")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal("nasılsın", sent);
            bubble.CloseChat();
            Assert.False(bubble.IsVisible);
            bubble.CloseForGood();
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            app.Shutdown();
        }
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => frame.Continue = false);
        Dispatcher.PushFrame(frame);
    }

    private static void Shoot(Window window, string name)
    {
        if (Environment.GetEnvironmentVariable("PATI_SHOTS") is not { Length: > 0 } output) return;
        Directory.CreateDirectory(output);
        var content = (FrameworkElement)window.Content;
        var size = new Size(content.ActualWidth + content.Margin.Left + content.Margin.Right, content.ActualHeight + content.Margin.Top + content.Margin.Bottom);
        var bitmap = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
        var background = new DrawingVisual();
        using (var dc = background.RenderOpen()) dc.DrawRectangle(window.Background == Brushes.Transparent ? Brushes.LightSteelBlue : window.Background, null, new Rect(size));
        bitmap.Render(background);
        bitmap.Render(content);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(Path.Combine(output, name + ".png"));
        encoder.Save(file);
    }
}
