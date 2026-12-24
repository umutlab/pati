using System.Windows;

namespace Pati.App;

public partial class App : Application
{
    private const string MutexName = "Pati.MasaustuEvcilHayvan";
    private const string ShowEventName = MutexName + ".Goster";
    private const string QuitEventName = MutexName + ".Kapat";
    // Yeni kurulan exe'nin ilk açılışı virüs taraması yüzünden yavaştır; o sırada gelen kapatma isteği de beklemeli.
    private static readonly TimeSpan QuitTimeout = TimeSpan.FromSeconds(30);

    private Mutex? _mutex;
    private EventWaitHandle? _showEvent;
    private EventWaitHandle? _quitEvent;
    private RegisteredWaitHandle? _showWait;
    private RegisteredWaitHandle? _quitWait;
    private PetHost? _host;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _mutex = new Mutex(false, MutexName);
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        _quitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, QuitEventName);

        // Kurulum ve kaldırma programı böyle çağırır; çıkış kodu 0, Pati'nin kapandığı anlamına gelir.
        if (e.Args.Contains("--quit"))
        {
            var idle = TryOwnMutex(TimeSpan.Zero);
            if (!idle)
            {
                _quitEvent.Set();
                idle = TryOwnMutex(QuitTimeout);
            }
            Shutdown(idle ? 0 : 1);
            return;
        }

        if (!TryOwnMutex(TimeSpan.Zero))
        {
            // Zaten çalışıyor: ikinci hayvan açmak yerine olanı yanına çağır.
            _showEvent.Set();
            Shutdown();
            return;
        }

        _host = new PetHost(autostarted: e.Args.Contains("--autostart"));
        _host.Start();
        _showWait = Listen(_showEvent, () => _host?.ComeHere());
        _quitWait = Listen(_quitEvent, Shutdown);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _showWait?.Unregister(null);
        _quitWait?.Unregister(null);
        _host?.Dispose();
        _showEvent?.Dispose();
        _quitEvent?.Dispose();
        _mutex?.Dispose();
        base.OnExit(e);
    }

    private RegisteredWaitHandle Listen(WaitHandle handle, Action action) =>
        ThreadPool.RegisterWaitForSingleObject(handle, (_, _) => Dispatcher.BeginInvoke(action), null, Timeout.Infinite, executeOnlyOnce: false);

    private bool TryOwnMutex(TimeSpan timeout)
    {
        try
        {
            return _mutex!.WaitOne(timeout);
        }
        catch (AbandonedMutexException)
        {
            // Önceki kopya kapandı ya da çöktü; sahiplik artık bizde.
            return true;
        }
    }
}
