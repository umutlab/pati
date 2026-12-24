using System.Windows;
using System.Windows.Media;
using Pati.Core;

namespace Pati.App.Art;

/// <summary>
/// Hayvanları vektör olarak çizer. Başlangıç noktası ayakların ortasıdır, yukarısı negatif y'dir
/// ve hayvan sağa bakar; sola bakış aynalanarak elde edilir.
/// </summary>
internal sealed class PetPainter
{
    private const double Outline = 3.2;

    private static readonly Brush Shadow = Palette.Solid("#000000", 0.16);
    private static readonly Brush EyeInk = Palette.Solid("#2A1C22");
    private static readonly Brush White = Palette.Solid("#FFFFFF");
    private static readonly Brush Blush = Palette.Solid("#FF7F8E", 0.42);
    private static readonly Brush MouthFill = Palette.Solid("#8E2F42");
    private static readonly Brush Tongue = Palette.Solid("#FF8FA0");
    private static readonly Brush Scarf = Palette.Solid("#E8505B");
    private static readonly Brush ScarfDark = Palette.Solid("#C23A48");

    private readonly Dictionary<(Brush, double), Pen> _pens = [];

    private DrawingContext _dc = null!;
    private Palette _p = null!;
    private PetPose _pose;

    public void Draw(DrawingContext dc, in PetPose pose)
    {
        _dc = dc;
        _pose = pose;
        _p = Palette.For(pose.Species);

        if (pose.Action is not (PetAction.Hop or PetAction.Fall or PetAction.Drag))
            dc.DrawEllipse(Shadow, null, new Point(0, 0), 42, 5);

        dc.PushTransform(new ScaleTransform(pose.Facing, 1));
        // Aynalama bakışı da çevirdiği için yatay bakış yerel eksene alınır.
        _pose = pose with { LookX = pose.LookX * pose.Facing };

        var upright = pose.Species is PetSpecies.Penguin or PetSpecies.Dragon;
        switch (pose.Action)
        {
            case PetAction.Sleep:
                Sleeping();
                break;
            case PetAction.Walk or PetAction.Run when !upright:
                Trotting();
                break;
            case PetAction.Hop when !upright:
                Leaping();
                break;
            case PetAction.Drag:
                Dangling();
                break;
            default:
                Standing(upright);
                break;
        }
        dc.Pop();
    }

    // ---- Duruşlar ----

    private void Standing(bool upright)
    {
        var t = _pose.Clock;
        var dancing = _pose.Action == PetAction.Dance;
        var walking = _pose.Action is PetAction.Walk or PetAction.Run;
        var airborne = _pose.Action is PetAction.Hop or PetAction.Fall;
        var stride = walking ? Math.Sin(t * (_pose.Action == PetAction.Run ? 17 : 10)) : 0;
        var groove = dancing ? Math.Sin(_pose.DancePhase * Math.PI) : 0;

        var breathe = Math.Sin(t * 2.2) * 0.012;
        var squash = dancing ? _pose.Beat * 0.09 : breathe;
        var tilt = dancing ? groove * 7 : stride * 6;
        var lift = dancing ? -(1 - _pose.Beat) * 5 : -Math.Abs(stride) * 3;
        var shiftX = dancing ? groove * 5 : 0;

        // Ayaklar yerde kalır, gövde onların üstünde salınır.
        var spread = upright ? 17 : 23;
        Foot(-spread, Math.Max(0, stride) * 9 + (dancing ? Math.Max(0, groove) * 7 : 0), airborne);
        Foot(spread, Math.Max(0, -stride) * 9 + (dancing ? Math.Max(0, -groove) * 7 : 0), airborne);

        Push(new TranslateTransform(shiftX, lift));
        Push(new RotateTransform(tilt));
        Push(new ScaleTransform(1 + squash, 1 - squash));

        Tail(new Point(upright ? -20 : -22, -20), dancing ? groove * 22 : Math.Sin(t * TailSpeed()) * TailSwing(), front: true);
        if (_pose.Species == PetSpecies.Dragon) Wings(airborne ? Math.Sin(t * 26) * 26 : dancing ? groove * 16 : Math.Sin(t * 2.5) * 5);

        TorsoFront();
        Arms(dancing, groove, stride, airborne, upright);
        if (_pose.Species == PetSpecies.Penguin) ScarfAround();

        var nod = dancing ? _pose.Beat * 5 : Math.Sin(t * 2.2) * 0.8;
        Head(new Point(0, upright ? -91 : -88) + new Vector(0, nod), dancing ? groove * -9 : _pose.Action == PetAction.Petted ? Math.Sin(t * 5) * 6 : _pose.LookX * 4);

        Pop(3);
    }

    private void Trotting()
    {
        var run = _pose.Action == PetAction.Run;
        var w = _pose.Clock * (run ? 17 : 9.5);
        var reach = run ? 17 : 10;
        var bob = Math.Abs(Math.Sin(w)) * (run ? 6 : 2.5);
        var pitch = run ? Math.Sin(w * 2) * 4 : 0;

        Push(new TranslateTransform(0, -bob));
        Push(new RotateTransform(pitch, 0, -40));

        Leg(-20, w + Math.PI, reach, bob, _p.Shade);
        Leg(26, w, reach, bob, _p.Shade);
        Tail(new Point(-40, -46), Math.Sin(w) * 12, front: false);
        Ellipse(_p.Main, new Point(-3, -41), 43, 25);
        _dc.DrawEllipse(_p.Light, null, new Point(8, -29), 25, 9);
        if (_pose.Species == PetSpecies.Cat) BackStripes();
        if (_pose.Species == PetSpecies.Dog) _dc.DrawEllipse(_p.Accent, null, new Point(-18, -52), 15, 9);
        Leg(-29, w, reach, bob, _p.Main);
        Leg(17, w + Math.PI, reach, bob, _p.Main);

        Head(new Point(31, -78 + Math.Sin(w * 2) * 1.8), run ? -4 : 0, turn: 7);
        Pop(2);
    }

    private void Leaping()
    {
        // Yükselirken burun yukarı, inerken aşağı.
        var pitch = Math.Clamp(_pose.ActionTime * 45 - 20, -20, 20);
        Push(new RotateTransform(pitch, 0, -45));
        Limb(new Point(-26, -34), new Point(-48, -16), 15, _p.Shade);
        Limb(new Point(22, -34), new Point(47, -26), 15, _p.Shade);
        Tail(new Point(-40, -46), 10, front: false);
        Ellipse(_p.Main, new Point(-3, -41), 45, 23);
        _dc.DrawEllipse(_p.Light, null, new Point(8, -30), 25, 8);
        if (_pose.Species == PetSpecies.Cat) BackStripes();
        Limb(new Point(-30, -34), new Point(-54, -22), 15, _p.Main);
        Limb(new Point(16, -32), new Point(41, -17), 15, _p.Main);
        Head(new Point(32, -79), 0, turn: 7);
        Pop(1);
    }

    private void Dangling()
    {
        // Ensesinden tutulmuş gibi: gövde başın altında sarkaç gibi sallanır.
        Push(new RotateTransform(Math.Clamp(_pose.Sway, -32, 32), 0, -112));
        var kick = Math.Sin(_pose.Clock * 9) * 6;
        Tail(new Point(-14, -20), kick, front: true);
        if (_pose.Species == PetSpecies.Dragon) Wings(Math.Sin(_pose.Clock * 22) * 24);
        Foot(-14 + kick * 0.4, 2, true);
        Foot(14 + kick * 0.4, -2, true);
        TorsoFront();
        Arms(false, 0, 0, true, _pose.Species is PetSpecies.Penguin or PetSpecies.Dragon);
        if (_pose.Species == PetSpecies.Penguin) ScarfAround();
        Head(new Point(0, -89), kick * 0.5);
        Pop(1);
    }

    private void Sleeping()
    {
        var breathe = Math.Sin(_pose.Clock * 1.5) * 0.03;
        Push(new ScaleTransform(1 - breathe * 0.4, 1 + breathe));
        if (_pose.Species is PetSpecies.Rabbit) Tail(new Point(-46, -22), 0, front: false);
        Ellipse(_p.Main, new Point(-9, -25), 46, 25);
        if (_pose.Species == PetSpecies.Cat) { Push(new TranslateTransform(-4, 15)); BackStripes(); Pop(1); }
        if (_pose.Species == PetSpecies.Dog) _dc.DrawEllipse(_p.Accent, null, new Point(-26, -36), 14, 8);
        if (_pose.Species == PetSpecies.Dragon) BackSpikes(new Point(-9, -25), 46, 25);
        if (_pose.Species is not PetSpecies.Rabbit) WrappedTail();
        Limb(new Point(12, -8), new Point(38, -6), 13, _p.Main);
        Pop(1);
        Head(new Point(25, -35 + breathe * 40), 9);
        if (_pose.Species == PetSpecies.Penguin) _dc.DrawGeometry(Scarf, Line(), Path("M -8,-24 C 2,-10 20,-2 38,-5 L 36,4 C 16,6 -4,-4 -14,-18 Z"));
    }

    // ---- Gövde parçaları ----

    private void TorsoFront()
    {
        if (_pose.Species == PetSpecies.Penguin)
        {
            Ellipse(_p.Main, new Point(0, -44), 35, 41);
            _dc.DrawEllipse(_p.Light, null, new Point(1, -38), 24, 32);
            return;
        }
        Ellipse(_p.Main, new Point(0, -37), 32, 33);
        _dc.DrawEllipse(_p.Light, null, new Point(1, -31), 20, 23);
        if (_pose.Species == PetSpecies.Dragon)
            for (var i = 0; i < 3; i++)
                _dc.DrawLine(Stroke(_p.Accent, 2), new Point(-12 + i * 1.5, -42 + i * 10), new Point(14 - i * 1.5, -42 + i * 10));
    }

    private void Arms(bool dancing, double groove, double stride, bool airborne, bool upright)
    {
        var flipper = _pose.Species == PetSpecies.Penguin;
        var width = flipper ? 13 : 14;
        for (var side = -1; side <= 1; side += 2)
        {
            var shoulder = new Point(side * (flipper ? 30 : upright ? 23 : 17), flipper ? -60 : -50);
            Point hand;
            if (dancing) hand = shoulder + new Vector(side * (20 - _pose.Beat * 4), -8 - 20 * groove * side);
            else if (airborne) hand = shoulder + new Vector(side * 23, -12 + Math.Sin(_pose.Clock * 20 + side) * 6);
            else if (_pose.Action == PetAction.Talk) hand = side > 0
                ? shoulder + new Vector(17, 2 + Math.Sin(_pose.Clock * 7) * 8)
                : shoulder + new Vector(upright ? -9 : 5, upright ? 22 : 40);
            else if (upright) hand = shoulder + new Vector(side * (8 + stride * 5 * side), 21);
            else hand = new Point(side * 10, -8);
            Limb(shoulder, hand, width, _p.Main);
        }
    }

    private void Foot(double x, double raise, bool dangling)
    {
        var fill = _pose.Species == PetSpecies.Penguin ? _p.Accent : _p.Main;
        Ellipse(fill, new Point(x + 1, -6 - raise + (dangling ? 1 : 0)), 14, dangling ? 9 : 7.5);
    }

    private void Leg(double x, double phase, double reach, double bob, Brush fill)
    {
        var swing = Math.Sin(phase) * reach;
        var raise = Math.Max(0, Math.Cos(phase)) * 8;
        Limb(new Point(x, -30), new Point(x + swing, -8 - raise + bob), 15, fill);
    }

    private double TailSpeed() => _pose.Species == PetSpecies.Dog
        ? _pose.Action is PetAction.Petted or PetAction.Talk ? 19 : 9
        : 2.4;

    private double TailSwing() => _pose.Species == PetSpecies.Dog ? 20 : 11;

    private void Tail(Point root, double swing, bool front)
    {
        Push(new RotateTransform(swing, root.X, root.Y));
        Push(new TranslateTransform(root.X, root.Y));
        switch (_pose.Species)
        {
            case PetSpecies.Cat:
                Tube(front ? "M 0,6 C -26,12 -42,-6 -34,-26 C -31,-35 -38,-42 -44,-40" : "M 4,4 C -18,0 -20,-22 -14,-36 C -11,-45 -18,-52 -25,-49", 12, _p.Main);
                break;
            case PetSpecies.Dog:
                Tube(front ? "M 0,2 C -14,0 -24,-10 -24,-24" : "M 4,2 C -8,-6 -14,-18 -8,-30", 13, _p.Main);
                break;
            case PetSpecies.Rabbit:
                Ellipse(_p.Light, new Point(front ? -10 : -1, 2), 11, 11);
                break;
            case PetSpecies.Penguin:
                _dc.DrawGeometry(_p.Shade, Line(), Path("M 4,0 L -20,12 L 6,16 Z"));
                break;
            case PetSpecies.Dragon:
                _dc.DrawGeometry(_p.Main, Line(), Path("M 8,-10 C -14,-4 -28,4 -44,-14 C -34,12 -12,24 12,14 Z"));
                _dc.DrawGeometry(_p.Accent, Line(), Path("M -40,-10 L -60,-14 L -48,-32 L -36,-20 Z"));
                break;
        }
        Pop(2);
    }

    private void WrappedTail()
    {
        if (_pose.Species == PetSpecies.Penguin) return;
        if (_pose.Species == PetSpecies.Dragon)
        {
            _dc.DrawGeometry(_p.Main, Line(), Path("M -48,-24 C -66,-2 -38,4 -6,0 C -28,-6 -40,-12 -38,-24 Z"));
            return;
        }
        Tube("M -48,-20 C -58,-4 -38,-3 -8,-5", _pose.Species == PetSpecies.Dog ? 12 : 11, _p.Main);
    }

    private void Wings(double flap)
    {
        for (var side = -1; side <= 1; side += 2)
        {
            Push(new ScaleTransform(side, 1));
            Push(new RotateTransform(-flap, 18, -54));
            _dc.DrawGeometry(_p.Accent, Line(), Path("M 16,-56 C 28,-84 48,-90 62,-84 C 56,-76 57,-68 60,-60 C 51,-62 46,-57 45,-50 C 36,-55 28,-52 20,-44 Z"));
            Pop(2);
        }
    }

    private void BackSpikes(Point center, double rx, double ry)
    {
        for (var i = 0; i < 4; i++)
        {
            var angle = (205 + i * 24) * Math.PI / 180;
            var at = new Point(center.X + Math.Cos(angle) * rx, center.Y + Math.Sin(angle) * ry);
            Push(new TranslateTransform(at.X, at.Y));
            Push(new RotateTransform(205 + i * 24 + 90));
            _dc.DrawGeometry(_p.Accent, Line(), Path("M -7,3 L 0,-11 L 7,3 Z"));
            Pop(2);
        }
    }

    private void BackStripes()
    {
        var pen = Stroke(_p.Shade, 5);
        _dc.DrawLine(pen, new Point(-24, -60), new Point(-22, -50));
        _dc.DrawLine(pen, new Point(-11, -63), new Point(-10, -51));
        _dc.DrawLine(pen, new Point(2, -63), new Point(2, -52));
    }

    private void ScarfAround()
    {
        _dc.DrawGeometry(ScarfDark, Line(), Path("M 14,-66 L 30,-42 L 18,-38 L 8,-60 Z"));
        _dc.DrawGeometry(Scarf, Line(), Path("M -30,-72 C -14,-60 14,-60 30,-72 L 31,-62 C 16,-50 -16,-50 -31,-62 Z"));
    }

    // ---- Baş ve yüz ----

    private void Head(Point at, double tilt, double turn = 0)
    {
        Push(new TranslateTransform(at.X, at.Y));
        Push(new RotateTransform(tilt, 0, 24));

        var twitch = Math.Max(0, Math.Sin(_pose.Clock * 0.9) - 0.93) * 120;
        EarsBehind(twitch);
        Ellipse(_p.Main, default, 39, 33);

        // Yüz, bakış yönüne doğru kayarak başa derinlik verir.
        var fx = turn + _pose.LookX * 5;
        var fy = _pose.LookY * 3.5;
        Markings(fx, fy);
        EarsFront(twitch);
        Face(fx, fy);
        Pop(2);
    }

    private void EarsBehind(double twitch)
    {
        switch (_pose.Species)
        {
            case PetSpecies.Cat:
                for (var side = -1; side <= 1; side += 2)
                {
                    Push(new ScaleTransform(side, 1));
                    Push(new RotateTransform(side > 0 ? twitch : 0, 22, -22));
                    _dc.DrawGeometry(_p.Main, Line(), Path("M 7,-28 C 13,-41 20,-51 28,-54 C 35,-46 38,-28 36,-13 Z"));
                    _dc.DrawGeometry(_p.Accent, null, Path("M 16,-29 C 19,-37 23,-43 27,-45 C 31,-38 32,-28 31,-20 Z"));
                    Pop(2);
                }
                break;
            case PetSpecies.Rabbit:
                for (var side = -1; side <= 1; side += 2)
                {
                    var bend = _pose.Action switch
                    {
                        PetAction.Sleep => side * 11 - 78,
                        PetAction.Run or PetAction.Hop => -34 + side * 6,
                        PetAction.Dance => side * 10 + Math.Sin(_pose.DancePhase * Math.PI) * 14,
                        _ => side * 9 + (side > 0 ? twitch : 0),
                    };
                    Push(new RotateTransform(bend, side * 13, -24));
                    Ellipse(_p.Main, new Point(side * 14, -55), 11, 33);
                    _dc.DrawEllipse(_p.Accent, null, new Point(side * 14, -53), 5, 24);
                    Pop(1);
                }
                break;
            case PetSpecies.Dragon:
                for (var side = -1; side <= 1; side += 2)
                {
                    Push(new ScaleTransform(side, 1));
                    _dc.DrawGeometry(_p.Light, Line(), Path("M 12,-27 C 15,-39 23,-48 34,-51 C 32,-41 31,-31 27,-21 Z"));
                    _dc.DrawGeometry(_p.Accent, Line(), Path("M 34,-10 L 53,-19 L 49,-5 L 55,5 L 36,8 Z"));
                    Pop(1);
                }
                break;
            case PetSpecies.Penguin:
                Tube("M -2,-30 C -4,-40 2,-46 9,-45", 5, _p.Main);
                Tube("M 2,-30 C 4,-37 9,-39 14,-37", 5, _p.Main);
                break;
        }
    }

    private void EarsFront(double twitch)
    {
        if (_pose.Species == PetSpecies.Dog)
        {
            var flap = _pose.Action is PetAction.Run ? Math.Sin(_pose.Clock * 17) * 16 + 12
                : _pose.Action == PetAction.Dance ? _pose.Beat * 16 : twitch;
            for (var side = -1; side <= 1; side += 2)
            {
                Push(new ScaleTransform(side, 1));
                Push(new RotateTransform(-flap, 26, -24));
                _dc.DrawGeometry(_p.Accent, Line(), Path("M 18,-30 C 32,-37 46,-26 49,-8 C 51,8 44,19 36,16 C 28,13 31,-2 26,-12 C 23,-18 17,-22 18,-30 Z"));
                Pop(2);
            }
        }
        if (_pose.Species == PetSpecies.Dragon)
            _dc.DrawGeometry(_p.Accent, Line(), Path("M -7,-31 L 0,-45 L 7,-31 C 3,-28 -3,-28 -7,-31 Z"));
    }

    private void Markings(double fx, double fy)
    {
        switch (_pose.Species)
        {
            case PetSpecies.Cat:
                var pen = Stroke(_p.Shade, 5);
                _dc.DrawLine(pen, new Point(fx * 0.5, -29), new Point(fx * 0.7, -18));
                _dc.DrawLine(pen, new Point(-10 + fx * 0.5, -27), new Point(-8 + fx * 0.7, -19));
                _dc.DrawLine(pen, new Point(10 + fx * 0.5, -27), new Point(8 + fx * 0.7, -19));
                _dc.DrawEllipse(_p.Light, null, new Point(fx, 15 + fy * 0.6), 17, 12);
                break;
            case PetSpecies.Dog:
                _dc.DrawEllipse(_p.Accent, null, new Point(15 + fx, -3 + fy), 13, 14);
                _dc.DrawEllipse(_p.Light, null, new Point(fx, 14 + fy * 0.6), 18, 14);
                break;
            case PetSpecies.Rabbit:
                _dc.DrawEllipse(_p.Light, null, new Point(fx, 15 + fy * 0.6), 16, 11);
                break;
            case PetSpecies.Penguin:
                _dc.DrawEllipse(_p.Light, null, new Point(-13 + fx, 3 + fy * 0.6), 16, 19);
                _dc.DrawEllipse(_p.Light, null, new Point(13 + fx, 3 + fy * 0.6), 16, 19);
                _dc.DrawEllipse(_p.Light, null, new Point(fx, 13 + fy * 0.6), 20, 13);
                break;
            case PetSpecies.Dragon:
                _dc.DrawEllipse(_p.Light, null, new Point(fx, 15 + fy * 0.6), 20, 12);
                break;
        }
    }

    private void Face(double fx, double fy)
    {
        // Yanaklar başın konturunu aşmasın.
        _dc.DrawEllipse(Blush, null, new Point(Math.Max(-27, -26 + fx), 11 + fy), 6.5, 4.5);
        _dc.DrawEllipse(Blush, null, new Point(Math.Min(27, 26 + fx), 11 + fy), 6.5, 4.5);

        var asleep = _pose.Action == PetAction.Sleep;
        var happy = _pose.Action == PetAction.Petted || (_pose.Action == PetAction.Dance && _pose.DancePhase % 8 > 4);
        var blink = _pose.Clock % 4.3 < 0.13 || _pose.Clock % 11.7 is > 0.3 and < 0.42;
        var startled = _pose.Action is PetAction.Drag or PetAction.Fall;

        for (var side = -1; side <= 1; side += 2)
        {
            var eye = new Point(side * 15 + fx, -2 + fy);
            if (happy) Curve(eye, 7, -7);
            else if (asleep || blink) Curve(eye, 7, asleep ? 5 : 2);
            else
            {
                var grow = startled ? 1.18 : 1;
                _dc.DrawEllipse(EyeInk, null, eye, 6.6 * grow, 8.6 * grow);
                _dc.DrawEllipse(White, null, new Point(eye.X + 2 + _pose.LookX * 1.6, eye.Y - 3 + _pose.LookY * 1.6), 2.6, 2.9);
                _dc.DrawEllipse(White, null, new Point(eye.X - 2.2 + _pose.LookX, eye.Y + 3.2 + _pose.LookY), 1.2, 1.3);
            }
        }

        var open = Math.Clamp(_pose.Mouth, 0, 1);
        if (startled) open = Math.Max(open, 0.6);
        if (_pose.Species == PetSpecies.Penguin) Beak(fx, fy, open);
        else NoseAndMouth(fx, fy, open, happy);
    }

    private void Beak(double fx, double fy, double open)
    {
        var y = 9 + fy;
        if (open > 0.05) _dc.DrawGeometry(MouthFill, Line(2.2), Path($"M {N(fx - 7)},{N(y + 2)} L {N(fx)},{N(y + 8 + open * 7)} L {N(fx + 7)},{N(y + 2)} Z"));
        _dc.DrawGeometry(_p.Accent, Line(2.2), Path($"M {N(fx - 9)},{N(y)} C {N(fx - 5)},{N(y - 6)} {N(fx + 5)},{N(y - 6)} {N(fx + 9)},{N(y)} C {N(fx + 5)},{N(y + 5)} {N(fx + 2)},{N(y + 8)} {N(fx)},{N(y + 8)} C {N(fx - 2)},{N(y + 8)} {N(fx - 5)},{N(y + 5)} {N(fx - 9)},{N(y)} Z"));
    }

    private void NoseAndMouth(double fx, double fy, double open, bool happy)
    {
        var y = 8 + fy;
        if (open > 0.05)
        {
            var mouth = new Point(fx, y + 9 + open * 2);
            _dc.DrawEllipse(MouthFill, Line(2.2), mouth, 5.5 + open, 2 + open * 6);
            _dc.DrawEllipse(Tongue, null, new Point(mouth.X, mouth.Y + open * 3), 3.4, open * 2.8);
        }
        else
        {
            Curve(new Point(fx - 4.5, y + 6), 4.5, 4.5);
            Curve(new Point(fx + 4.5, y + 6), 4.5, 4.5);
            if (happy && _pose.Species == PetSpecies.Dog) _dc.DrawEllipse(Tongue, Line(1.8), new Point(fx, y + 12), 4, 5);
        }

        switch (_pose.Species)
        {
            case PetSpecies.Dog:
                _dc.DrawEllipse(_p.Line, null, new Point(fx, y), 6.5, 4.6);
                _dc.DrawEllipse(White, null, new Point(fx - 2, y - 1.6), 1.6, 1);
                break;
            case PetSpecies.Dragon:
                _dc.DrawEllipse(_p.Line, null, new Point(fx - 5, y), 1.8, 1.4);
                _dc.DrawEllipse(_p.Line, null, new Point(fx + 5, y), 1.8, 1.4);
                break;
            default:
                _dc.DrawGeometry(_p.Accent, Line(1.8), Path($"M {N(fx - 4)},{N(y - 2)} L {N(fx + 4)},{N(y - 2)} L {N(fx)},{N(y + 2.5)} Z"));
                break;
        }
        if (_pose.Species == PetSpecies.Rabbit)
            _dc.DrawRoundedRectangle(White, Line(1.4), new Rect(fx - 3.2, y + 8 + (open > 0.05 ? -1 : 0), 6.4, 5), 1.4, 1.4);
        if (_pose.Species == PetSpecies.Cat)
            for (var side = -1; side <= 1; side += 2)
            {
                var pen = Stroke(_p.Line, 1.5);
                _dc.DrawLine(pen, new Point(fx + side * 24, y + 3), new Point(fx + side * 40, y));
                _dc.DrawLine(pen, new Point(fx + side * 24, y + 7), new Point(fx + side * 39, y + 9));
            }
    }

    // ---- Çizim yardımcıları ----

    private void Curve(Point center, double half, double depth)
    {
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(new Point(center.X - half, center.Y), false, false);
            g.QuadraticBezierTo(new Point(center.X, center.Y + depth * 1.6), new Point(center.X + half, center.Y), true, true);
        }
        geometry.Freeze();
        _dc.DrawGeometry(null, Stroke(_p.Line, 2.6), geometry);
    }

    private void Ellipse(Brush fill, Point center, double rx, double ry) =>
        _dc.DrawEllipse(fill, Line(), center, rx, ry);

    private void Limb(Point from, Point to, double width, Brush fill)
    {
        _dc.DrawLine(Stroke(_p.Line, width + Outline), from, to);
        _dc.DrawLine(Stroke(fill, width - Outline), from, to);
    }

    private void Tube(string path, double width, Brush fill)
    {
        var geometry = Path(path);
        _dc.DrawGeometry(null, Stroke(_p.Line, width + Outline), geometry);
        _dc.DrawGeometry(null, Stroke(fill, width - Outline), geometry);
    }

    private readonly Dictionary<string, Geometry> _paths = [];

    private Geometry Path(string data)
    {
        if (_paths.TryGetValue(data, out var cached)) return cached;
        var geometry = Geometry.Parse(data);
        geometry.Freeze();
        // Yüz parçaları bakışla değişen yollar üretir; önbellek sınırsız büyümesin.
        if (_paths.Count < 256) _paths[data] = geometry;
        return geometry;
    }

    private Pen Line(double width = Outline) => Stroke(_p.Line, width);

    private Pen Stroke(Brush brush, double width)
    {
        if (_pens.TryGetValue((brush, width), out var pen)) return pen;
        pen = new Pen(brush, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        pen.Freeze();
        return _pens[(brush, width)] = pen;
    }

    private static string N(double value) => value.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

    private void Push(Transform transform) => _dc.PushTransform(transform);

    private void Pop(int count)
    {
        for (var i = 0; i < count; i++) _dc.Pop();
    }
}
