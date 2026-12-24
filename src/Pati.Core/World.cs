namespace Pati.Core;

/// <summary>Fiziksel piksel cinsinden nokta.</summary>
public readonly record struct Vec(double X, double Y)
{
    public double DistanceTo(Vec other) => Math.Sqrt(Math.Pow(X - other.X, 2) + Math.Pow(Y - other.Y, 2));
}

public readonly record struct Box(double Left, double Top, double Right, double Bottom)
{
    public double Width => Right - Left;
    public double Height => Bottom - Top;

    public bool Contains(Vec p) => p.X >= Left && p.X < Right && p.Y >= Top && p.Y <= Bottom;

    public double DistanceTo(Vec p)
    {
        var dx = Math.Max(Math.Max(Left - p.X, 0), p.X - Right);
        var dy = Math.Max(Math.Max(Top - p.Y, 0), p.Y - Bottom);
        return Math.Sqrt(dx * dx + dy * dy);
    }
}

/// <summary>Bir ekran. Floor, hayvanın bastığı çizgidir: görev çubuğunun üstü ya da ekranın altı.</summary>
public sealed record MonitorArea(string Id, Box Bounds, double Floor);

/// <summary>Hayvanın gezebildiği ekranların tamamı.</summary>
public sealed class World(IReadOnlyList<MonitorArea> monitors)
{
    private const double TouchTolerance = 4;

    public IReadOnlyList<MonitorArea> Monitors { get; } = monitors;

    public bool IsEmpty => Monitors.Count == 0;

    /// <summary>Üst üste ekranların ortak kenarı üstteki ekranın zeminidir, bu yüzden önce bir piksel yukarıya bakılır.</summary>
    public MonitorArea? At(Vec p)
    {
        var above = p with { Y = p.Y - 1 };
        return Monitors.FirstOrDefault(m => m.Bounds.Contains(above)) ?? Monitors.FirstOrDefault(m => m.Bounds.Contains(p));
    }

    public MonitorArea? Nearest(Vec p) => At(p) ?? Monitors.MinBy(m => m.Bounds.DistanceTo(p));

    /// <summary>Kenarı veya köşesi verilen ekrana değen ekranlar.</summary>
    public IReadOnlyList<MonitorArea> NeighborsOf(MonitorArea monitor)
    {
        var a = monitor.Bounds;
        return [.. Monitors.Where(m =>
        {
            var b = m.Bounds;
            return m.Id != monitor.Id
                && b.Left <= a.Right + TouchTolerance && b.Right >= a.Left - TouchTolerance
                && b.Top <= a.Bottom + TouchTolerance && b.Bottom >= a.Top - TouchTolerance;
        })];
    }
}
