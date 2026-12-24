namespace Pati.Core;

public enum PetAction { Idle, Walk, Run, Sit, Sleep, Hop, Fall, Drag, Petted, Dance, Talk }

public enum FollowMode { Off, Sometimes, Always }

/// <param name="Speed">Yürüme hızı, piksel/saniye.</param>
/// <param name="HalfWidth">Hayvanın yarı genişliği, piksel.</param>
public sealed record PetTuning(double Speed, FollowMode Follow, bool Roam, double HalfWidth);

public sealed record PetContext(World World, Vec Cursor, bool MusicPlaying, bool Talking, PetTuning Tuning);

/// <summary>
/// Hayvanın davranışı ve fiziği. Windows'a dokunmaz; aynı Random tohumu aynı davranışı üretir.
/// Position, ayakların orta noktasıdır.
/// </summary>
public sealed class PetBrain(Random rng, Vec start)
{
    private const double Gravity = 2600;
    private const double MaxThrowSpeed = 3200;
    private const double MaxStep = 0.05;

    private double _actionLength = 1;
    private double _targetX = start.X;
    private Vec _hopFrom, _hopTo;
    private double _hopHeight;
    private double _petHeat;
    private double _petCooldown;
    private double _chaseCooldown;
    private double _awake;

    public Vec Position { get; private set; } = start;
    public Vec Velocity { get; private set; }
    public int Facing { get; private set; } = 1;
    public PetAction Action { get; private set; } = PetAction.Fall;
    public double ActionTime { get; private set; }

    public bool IsAirborne => Action is PetAction.Hop or PetAction.Fall or PetAction.Drag;

    public void Tick(double dt, PetContext ctx)
    {
        if (ctx.World.IsEmpty || !double.IsFinite(dt) || dt <= 0) return;
        dt = Math.Min(dt, MaxStep);

        ActionTime += dt;
        _awake += dt;
        _petCooldown = Math.Max(0, _petCooldown - dt);
        _chaseCooldown = Math.Max(0, _chaseCooldown - dt);
        _petHeat = Math.Max(0, _petHeat - dt * 0.8);

        switch (Action)
        {
            case PetAction.Drag:
                return;
            case PetAction.Fall:
                TickFall(dt, ctx);
                return;
            case PetAction.Hop:
                TickHop(ctx);
                return;
        }

        var monitor = ctx.World.At(Position);
        if (monitor is null)
        {
            // Ekran çıkarıldı ya da kapatıldı: en yakın ekrana atla.
            StartHop(ctx.World.Nearest(Position)!, ctx.Tuning, Position.X);
            return;
        }

        if (!StickToFloor(monitor, dt)) return;
        Decide(ctx, monitor);
        if (Action is PetAction.Walk or PetAction.Run) TickMove(dt, ctx, monitor);
    }

    public void BeginDrag()
    {
        Velocity = default;
        Enter(PetAction.Drag, double.PositiveInfinity);
    }

    public void DragTo(Vec position, double dt)
    {
        if (Action != PetAction.Drag) return;
        if (dt > 0)
        {
            var blend = Math.Min(1, dt * 18);
            var vx = (position.X - Position.X) / dt;
            var vy = (position.Y - Position.Y) / dt;
            Velocity = new Vec(
                Math.Clamp(Velocity.X + (vx - Velocity.X) * blend, -MaxThrowSpeed, MaxThrowSpeed),
                Math.Clamp(Velocity.Y + (vy - Velocity.Y) * blend, -MaxThrowSpeed, MaxThrowSpeed));
        }
        if (Math.Abs(position.X - Position.X) > 1.5) Facing = position.X > Position.X ? 1 : -1;
        Position = position;
    }

    public void EndDrag()
    {
        if (Action == PetAction.Drag) Enter(PetAction.Fall, double.PositiveInfinity);
    }

    /// <summary>Fare hayvanın üstünde gezindikçe çağrılır; yeterince okşanınca true döner.</summary>
    public bool Stroke(double distance)
    {
        if (IsAirborne || _petCooldown > 0) return false;
        _petHeat += distance / 260;
        if (_petHeat < 1) return false;
        _petHeat = 0;
        _petCooldown = 5;
        _awake = 0;
        Enter(PetAction.Petted, 2.4);
        return true;
    }

    public void WakeUp()
    {
        _awake = 0;
        if (Action == PetAction.Sleep) Enter(PetAction.Idle, 1.2);
    }

    /// <summary>Bir ekrandaki noktaya ışınlar (ilk açılış ve "yanıma gel").</summary>
    public void DropAt(Vec position)
    {
        Position = position;
        Velocity = default;
        Enter(PetAction.Fall, double.PositiveInfinity);
    }

    private void Decide(PetContext ctx, MonitorArea monitor)
    {
        if (ctx.Talking)
        {
            if (Action != PetAction.Talk) Enter(PetAction.Talk, double.PositiveInfinity);
            if (Math.Abs(ctx.Cursor.X - Position.X) > ctx.Tuning.HalfWidth) FaceTowards(ctx.Cursor.X);
            return;
        }
        if (Action == PetAction.Talk) Enter(PetAction.Idle, 1);

        if (Action == PetAction.Petted && ActionTime < _actionLength) return;

        if (ctx.MusicPlaying)
        {
            _awake = 0;
            if (Action != PetAction.Dance) Enter(PetAction.Dance, double.PositiveInfinity);
            return;
        }
        if (Action == PetAction.Dance) Enter(PetAction.Idle, 1.5);

        if (TryChase(ctx, monitor)) return;
        if (ActionTime >= _actionLength) ChooseNext(ctx, monitor);
    }

    private bool TryChase(PetContext ctx, MonitorArea monitor)
    {
        if (ctx.Tuning.Follow == FollowMode.Off) return false;
        var always = ctx.Tuning.Follow == FollowMode.Always;
        if (!always && (_chaseCooldown > 0 || Action == PetAction.Sleep)) return false;

        var cursorMonitor = ctx.World.At(ctx.Cursor);
        if (cursorMonitor is null) return false;

        if (cursorMonitor.Id != monitor.Id)
        {
            if (!always) return false;
            StartHop(cursorMonitor, ctx.Tuning, ctx.Cursor.X);
            return true;
        }

        // "Ara sıra" modunda yalnızca fare hayvanın yakınına, aşağıya inince ilgilenir.
        var nearFloor = monitor.Floor - ctx.Cursor.Y < monitor.Bounds.Height * 0.3;
        if (!always && !nearFloor) return false;

        var gap = Math.Abs(ctx.Cursor.X - Position.X);
        var reach = ctx.Tuning.HalfWidth * 1.4;
        if (gap <= reach)
        {
            if (Action is PetAction.Walk or PetAction.Run)
            {
                _chaseCooldown = always ? 0 : 6 + rng.NextDouble() * 10;
                Enter(PetAction.Sit, 3 + rng.NextDouble() * 3);
                return true;
            }
            return false;
        }

        // Küçük fare oynamalarında titrememesi için dururken daha geniş eşik.
        if (Action is not (PetAction.Walk or PetAction.Run) && gap < reach * 1.8) return false;

        _awake = 0;
        _targetX = ClampX(ctx.Cursor.X, monitor, ctx.Tuning);
        if (Math.Abs(_targetX - Position.X) < 3) return false;
        var action = gap > ctx.Tuning.HalfWidth * 6 ? PetAction.Run : PetAction.Walk;
        if (Action != action && !(Action == PetAction.Run && gap > ctx.Tuning.HalfWidth * 4))
            Enter(action, 8);
        return true;
    }

    private void ChooseNext(PetContext ctx, MonitorArea monitor)
    {
        if (!ctx.Tuning.Roam)
        {
            if (_awake > 90 && rng.NextDouble() < 0.5) Enter(PetAction.Sleep, 25 + rng.NextDouble() * 40);
            else Enter(rng.NextDouble() < 0.5 ? PetAction.Sit : PetAction.Idle, 4 + rng.NextDouble() * 6);
            return;
        }

        var roll = rng.NextDouble();
        if (Action == PetAction.Sleep) _awake = 0;
        if (_awake > 75 && roll < 0.35)
        {
            Enter(PetAction.Sleep, 20 + rng.NextDouble() * 40);
            return;
        }

        switch (roll)
        {
            case < 0.40:
                WalkTo(RandomX(monitor, ctx.Tuning), PetAction.Walk);
                break;
            case < 0.52:
                WalkTo(RandomX(monitor, ctx.Tuning), PetAction.Run);
                break;
            case < 0.66 when ctx.World.NeighborsOf(monitor) is { Count: > 0 } neighbors:
                var next = neighbors[rng.Next(neighbors.Count)];
                StartHop(next, ctx.Tuning, Position.X);
                break;
            case < 0.82:
                Enter(PetAction.Sit, 4 + rng.NextDouble() * 6);
                break;
            default:
                Enter(PetAction.Idle, 2 + rng.NextDouble() * 4);
                break;
        }
    }

    private void WalkTo(double x, PetAction action)
    {
        _targetX = x;
        FaceTowards(x);
        Enter(action, 30);
    }

    private void TickMove(double dt, PetContext ctx, MonitorArea monitor)
    {
        _targetX = ClampX(_targetX, monitor, ctx.Tuning);
        var step = ctx.Tuning.Speed * (Action == PetAction.Run ? 2.6 : 1) * dt;
        var gap = _targetX - Position.X;
        if (Math.Abs(gap) <= step)
        {
            Position = Position with { X = _targetX };
            Enter(PetAction.Idle, 1 + rng.NextDouble() * 3);
            return;
        }
        FaceTowards(_targetX);
        Position = Position with { X = Position.X + Math.Sign(gap) * step };
    }

    private void TickFall(double dt, PetContext ctx)
    {
        var world = ctx.World;
        Velocity = Velocity with { Y = Velocity.Y + Gravity * dt };
        var next = new Vec(Position.X + Velocity.X * dt, Position.Y + Velocity.Y * dt);

        var monitor = world.At(next);
        // Altta başka ekran olsa bile bulunduğu ekranın zeminini delip geçmez.
        if (world.At(Position) is { } current && Position.Y <= current.Floor && next.Y >= current.Floor
            && next.X >= current.Bounds.Left && next.X < current.Bounds.Right)
            monitor = current;
        if (monitor is null)
        {
            // Bütün ekranların dışına çıktı: yandan çarptıysa sektir, yukarı çıktıysa serbest bırak.
            monitor = world.At(Position) ?? world.Nearest(next)!;
            var half = Math.Min(ctx.Tuning.HalfWidth, monitor.Bounds.Width / 2);
            var clamped = Math.Clamp(next.X, monitor.Bounds.Left + half, monitor.Bounds.Right - half);
            if (next.X < monitor.Bounds.Left || next.X >= monitor.Bounds.Right)
            {
                next = next with { X = clamped };
                Velocity = Velocity with { X = -Velocity.X * 0.45 };
            }
        }

        if (next.Y >= monitor.Floor)
        {
            next = next with { Y = monitor.Floor };
            if (Velocity.Y > 900)
            {
                Velocity = new Vec(Velocity.X * 0.55, -Velocity.Y * 0.28);
            }
            else
            {
                Velocity = default;
                Position = next;
                Enter(PetAction.Idle, 1 + rng.NextDouble());
                return;
            }
        }
        if (Math.Abs(Velocity.X) > 40) Facing = Velocity.X > 0 ? 1 : -1;
        Position = next;
    }

    private void StartHop(MonitorArea target, PetTuning tuning, double aimX)
    {
        var landing = new Vec(ClampX(aimX, target, tuning), target.Floor);
        _hopFrom = Position;
        _hopTo = landing;
        var distance = Position.DistanceTo(landing);
        _hopHeight = Math.Clamp(distance * 0.22, 70, 260);
        FaceTowards(landing.X);
        Enter(PetAction.Hop, Math.Clamp(distance / 900, 0.55, 1.5));
    }

    private void TickHop(PetContext ctx)
    {
        var t = Math.Min(1, ActionTime / _actionLength);
        Position = new Vec(
            _hopFrom.X + (_hopTo.X - _hopFrom.X) * t,
            _hopFrom.Y + (_hopTo.Y - _hopFrom.Y) * t - 4 * _hopHeight * t * (1 - t));
        if (t < 1) return;

        // Zıplarken hedef ekran kaybolduysa en yakın ekrana düş.
        if (ctx.World.At(Position) is null) StartHop(ctx.World.Nearest(Position)!, ctx.Tuning, Position.X);
        else Enter(PetAction.Idle, 0.8 + rng.NextDouble() * 2);
    }

    /// <summary>Zemin çok aşağıdaysa düşüşü başlatır ve false döner.</summary>
    private bool StickToFloor(MonitorArea monitor, double dt)
    {
        // Otomatik gizlenen görev çubuğu açılıp kapanırken hayvan onunla birlikte iner çıkar.
        var gap = monitor.Floor - Position.Y;
        if (gap > 160)
        {
            Enter(PetAction.Fall, double.PositiveInfinity);
            return false;
        }
        var limit = 1400 * dt;
        Position = Position with { Y = Position.Y + Math.Clamp(gap, -limit, limit) };
        return true;
    }

    private double RandomX(MonitorArea m, PetTuning tuning) =>
        ClampX(m.Bounds.Left + rng.NextDouble() * m.Bounds.Width, m, tuning);

    private static double ClampX(double x, MonitorArea m, PetTuning tuning)
    {
        var half = Math.Min(tuning.HalfWidth, m.Bounds.Width / 2 - 1);
        return Math.Clamp(x, m.Bounds.Left + half, m.Bounds.Right - half);
    }

    private void FaceTowards(double x)
    {
        if (Math.Abs(x - Position.X) > 1) Facing = x > Position.X ? 1 : -1;
    }

    private void Enter(PetAction action, double length)
    {
        Action = action;
        ActionTime = 0;
        _actionLength = length;
    }
}
