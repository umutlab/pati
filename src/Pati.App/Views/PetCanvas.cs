using System.Windows;
using System.Windows.Media;
using Pati.App.Art;
using Pati.Core;

namespace Pati.App.Views;

/// <summary>Hayvanı ve etrafındaki nota, kalp, uyku parçacıklarını çizer.</summary>
internal sealed class PetCanvas : FrameworkElement
{
    // Çizim birimleri; pencere boyutu bunların ölçekle çarpımıdır.
    public const double UnitWidth = 240, UnitHeight = 256, FeetY = 244;

    private const int MaxParticles = 14;

    private static readonly Brush[] NoteColors = [Palette.Solid("#E8505B"), Palette.Solid("#2B7FC4"), Palette.Solid("#7A54C7"), Palette.Solid("#D97A12")];
    private static readonly Brush HeartColor = Palette.Solid("#F0476B");
    private static readonly Brush SleepColor = Palette.Solid("#5B7FB8");
    private static readonly Pen Halo = MakeHalo();
    private static readonly Geometry Note = Frozen("M 0,0 C 0,-3 4,-5 7,-4 L 7,-19 L 18,-22 L 18,-5 C 18,-1 10,2 10,-3 C 10,-6 13,-8 16,-7 L 16,-15 L 9,-13 L 9,0 C 9,4 0,5 0,0 Z");
    private static readonly Geometry Heart = Frozen("M 0,6 C -12,-3 -9,-13 -3,-12 C -1,-12 0,-10 0,-9 C 0,-10 1,-12 3,-12 C 9,-13 12,-3 0,6 Z");
    private static readonly Geometry Zed = Frozen("M -5,-6 L 5,-6 L 5,-3 L -1,4 L 5,4 L 5,7 L -6,7 L -6,4 L 0,-3 L -5,-3 Z");

    private readonly PetPainter _painter = new();
    private readonly List<Particle> _particles = [];
    private readonly Random _rng = new();
    private double _spawnIn;
    private PetPose _pose;

    private sealed record Particle(Geometry Shape, Brush Fill, double X, double Y, double Drift, double Size, double Life)
    {
        public double Age { get; set; }
    }

    public PetPose Pose => _pose;

    public void Show(PetPose pose, double dt, bool effects)
    {
        _pose = pose;
        foreach (var p in _particles) p.Age += dt;
        _particles.RemoveAll(p => p.Age >= p.Life);
        _spawnIn -= dt;
        if (effects && _spawnIn <= 0 && _particles.Count < MaxParticles) Spawn(pose);
        InvalidateVisual();
    }

    private void Spawn(PetPose pose)
    {
        var side = _rng.Next(2) == 0 ? -1 : 1;
        switch (pose.Action)
        {
            case PetAction.Dance:
                _spawnIn = 0.45;
                Add(Note, NoteColors[_rng.Next(NoteColors.Length)], side * (50 + _rng.NextDouble() * 25), -70 - _rng.NextDouble() * 50, side * 10, 0.95, 1.7);
                break;
            case PetAction.Petted:
                _spawnIn = 0.28;
                Add(Heart, HeartColor, side * (15 + _rng.NextDouble() * 45), -110 - _rng.NextDouble() * 25, side * 8, 1.1, 1.4);
                break;
            case PetAction.Sleep:
                _spawnIn = 1.3;
                Add(Zed, SleepColor, pose.Facing * 48, -66, pose.Facing * 14, 1.1, 2.6);
                break;
        }
    }

    private void Add(Geometry shape, Brush fill, double x, double y, double drift, double size, double life) =>
        _particles.Add(new Particle(shape, fill, x, y, drift, size, life));

    protected override void OnRender(DrawingContext dc)
    {
        var scale = ActualWidth / UnitWidth;
        if (scale <= 0 || _pose.Facing == 0) return;
        dc.PushTransform(new ScaleTransform(scale, scale));
        dc.PushTransform(new TranslateTransform(UnitWidth / 2, FeetY));
        _painter.Draw(dc, _pose);
        foreach (var p in _particles)
        {
            var t = p.Age / p.Life;
            var grow = p.Size * Math.Min(1, t * 6);
            dc.PushOpacity(Math.Min(1, (1 - t) * 2.5));
            dc.PushTransform(new TranslateTransform(p.X + p.Drift * t + Math.Sin(p.Age * 5) * 3, p.Y - 45 * t));
            dc.PushTransform(new ScaleTransform(grow, grow));
            dc.DrawGeometry(null, Halo, p.Shape);
            dc.DrawGeometry(p.Fill, null, p.Shape);
            dc.Pop();
            dc.Pop();
            dc.Pop();
        }
        dc.Pop();
        dc.Pop();
    }

    private static Geometry Frozen(string data)
    {
        var geometry = Geometry.Parse(data);
        geometry.Freeze();
        return geometry;
    }

    // Beyaz kenar, notaların koyu ve açık duvar kâğıdında seçilmesini sağlar.
    private static Pen MakeHalo()
    {
        var pen = new Pen(Palette.Solid("#FFFFFF"), 3.5) { LineJoin = PenLineJoin.Round };
        pen.Freeze();
        return pen;
    }
}
