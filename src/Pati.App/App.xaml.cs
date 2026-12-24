using System.Windows;

namespace Pati.App;

public partial class App : Application
{
    // Kurulum programı da bu adla çalışan kopyayı bulur; değişirse installer/Pati.iss de değişmeli.
    private const string MutexName = "Pati.MasaustuEvcilHayvan";
    private const string ShowEventName = "Pati.MasaustuEvcilHayvan.Goster";

    private Mutex? _mutex;
    private EventWaitHandle? _showEvent;
    private RegisteredWaitHandle? _showWait;
    private PetHost? _host;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _mutex = new Mutex(true, MutexName, out var first);
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        if (!first)
        {
            // Zaten çalışıyor: ikinci hayvan açmak yerine olanı yanına çağır.
            _showEvent.Set();
            Shutdown();
            return;
        }

        _host = new PetHost(autostarted: e.Args.Contains("--autostart"));
        _host.Start();
        _showWait = ThreadPool.RegisterWaitForSingleObject(_showEvent,
            (_, _) => Dispatcher.BeginInvoke(() => _host?.ComeHere()), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _showWait?.Unregister(null);
        _host?.Dispose();
        _showEvent?.Dispose();
        _mutex?.Dispose();
        base.OnExit(e);
    }
}
