using Pati.Core;

namespace Pati.App.Platform;

internal sealed record Screen(string Id, string Label, Box Bounds, double WorkBottom, double DpiScale);

/// <summary>Ekranları, görev çubuklarını, fareyi ve tam ekran uygulamaları okur.</summary>
internal sealed class DesktopProbe
{
    private static readonly string[] ShellClasses = ["Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "XamlExplorerHostIslandWindow"];

    private IReadOnlyList<Screen> _screens = [];
    private DateTime _screensReadAt;

    public IReadOnlyList<Screen> Screens
    {
        get
        {
            // Ekran takıp çıkarma nadirdir; saniyede bir okumak yeterli.
            if (DateTime.UtcNow - _screensReadAt > TimeSpan.FromSeconds(1))
            {
                _screens = ReadScreens();
                _screensReadAt = DateTime.UtcNow;
            }
            return _screens;
        }
    }

    public static Vec Cursor() => Native.GetCursorPos(out var p) ? new Vec(p.X, p.Y) : default;

    public World BuildWorld(PetSettings settings)
    {
        var screens = Screens;
        var allowed = screens.Where(s => !settings.DisabledMonitors.Contains(s.Id)).ToList();
        // Kullanıcı son kalan ekranı da kapattıysa ya da o ekran çıkarıldıysa hayvan kaybolmasın.
        if (allowed.Count == 0) allowed = [.. screens];

        if (settings.HideOnFullscreen && FullscreenBounds() is { } full)
            allowed.RemoveAll(s => Covers(full, s.Bounds));

        var bars = ReadTaskbars();
        return new World([.. allowed.Select(s => new MonitorArea(s.Id, s.Bounds, FloorOf(s, bars)))]);
    }

    public double DpiAt(Vec position) =>
        Screens.MinBy(s => s.Bounds.DistanceTo(position))?.DpiScale ?? 1;

    private static double FloorOf(Screen screen, List<Box> taskbars)
    {
        var floor = Math.Min(screen.WorkBottom, screen.Bounds.Bottom);
        foreach (var bar in taskbars)
        {
            var horizontal = bar.Width > bar.Height;
            var onThisScreen = bar.Left < screen.Bounds.Right && bar.Right > screen.Bounds.Left;
            var atBottom = bar.Top > screen.Bounds.Top + screen.Bounds.Height / 2 && bar.Top <= screen.Bounds.Bottom;
            if (horizontal && onThisScreen && atBottom) floor = Math.Min(floor, bar.Top);
        }
        return floor;
    }

    private static List<Box> ReadTaskbars()
    {
        var result = new List<Box>();
        foreach (var name in (string[])["Shell_TrayWnd", "Shell_SecondaryTrayWnd"])
        {
            nint window = 0;
            while ((window = Native.FindWindowEx(0, window, name, null)) != 0)
                if (Native.IsWindowVisible(window) && Native.GetWindowRect(window, out var r))
                    result.Add(ToBox(r));
        }
        return result;
    }

    private static Box? FullscreenBounds()
    {
        var window = Native.GetForegroundWindow();
        if (window == 0 || !Native.IsWindowVisible(window)) return null;
        _ = Native.GetWindowThreadProcessId(window, out var process);
        if (process == Environment.ProcessId) return null;

        // Görev çubuğu otomatik gizliyken büyütülmüş pencereler de ekranı kaplar;
        // gerçek tam ekranda başlık çubuğu stili kalkar.
        if ((Native.GetWindowLong(window, Native.GwlStyle) & Native.WsCaption) == Native.WsCaption) return null;
        if (ShellClasses.Contains(Native.ClassNameOf(window))) return null;
        return Native.GetWindowRect(window, out var rect) ? ToBox(rect) : null;
    }

    private static bool Covers(Box window, Box screen) =>
        window.Left <= screen.Left && window.Top <= screen.Top && window.Right >= screen.Right && window.Bottom >= screen.Bottom;

    private static List<Screen> ReadScreens()
    {
        var result = new List<Screen>();
        Native.EnumDisplayMonitors(0, 0, (monitor, _, _, _) =>
        {
            var info = new Native.MonitorInfo { Size = System.Runtime.InteropServices.Marshal.SizeOf<Native.MonitorInfo>(), Device = "" };
            if (!Native.GetMonitorInfo(monitor, ref info)) return true;
            var dpi = Native.GetDpiForMonitor(monitor, 0, out var x, out _) == 0 ? x / 96.0 : 1;
            var bounds = ToBox(info.Monitor);
            var label = $"Ekran {result.Count + 1} ({bounds.Width:0} × {bounds.Height:0}{((info.Flags & 1) != 0 ? ", ana ekran" : "")})";
            result.Add(new Screen(info.Device, label, bounds, info.Work.Bottom, dpi));
            return true;
        }, 0);
        return result;
    }

    private static Box ToBox(Native.Rect r) => new(r.Left, r.Top, r.Right, r.Bottom);
}
