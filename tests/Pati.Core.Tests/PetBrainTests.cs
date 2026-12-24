using Pati.Core;

namespace Pati.Core.Tests;

public class PetBrainTests
{
    private const double Dt = 1 / 60.0;
    private static readonly PetTuning Calm = new(90, FollowMode.Off, true, 60);

    // Geliştirme bilgisayarındaki düzen: yatay ana ekran, solunda dikey ve daha aşağı inen ikinci ekran.
    private static readonly MonitorArea Main = new("1", new Box(0, 0, 1920, 1080), 1080);
    private static readonly MonitorArea Tall = new("2", new Box(-1080, -1190, 0, 1370), 1370);
    private static readonly World Both = new([Main, Tall]);

    private static PetContext Context(World world, PetTuning? tuning = null, Vec cursor = default, bool music = false, bool talking = false) =>
        new(world, cursor, music, talking, tuning ?? Calm);

    private static void Run(PetBrain brain, PetContext ctx, double seconds)
    {
        for (var t = 0.0; t < seconds; t += Dt) brain.Tick(Dt, ctx);
    }

    [Fact]
    public void FallsAndLandsOnTheTaskbar()
    {
        var brain = new PetBrain(new Random(1), new Vec(500, 100));
        Run(brain, Context(new World([Main with { Floor = 1032 }])), 2);
        Assert.Equal(1032, brain.Position.Y, 1.0);
        Assert.False(brain.IsAirborne);
    }

    [Theory]
    [InlineData(1), InlineData(7), InlineData(42), InlineData(2026)]
    public void NeverLeavesTheScreensWhileWalking(int seed)
    {
        var brain = new PetBrain(new Random(seed), new Vec(900, 500));
        var ctx = Context(Both);
        for (var i = 0; i < 60 * 600; i++)
        {
            brain.Tick(Dt, ctx);
            if (!brain.IsAirborne) Assert.NotNull(Both.At(brain.Position));
        }
    }

    [Fact]
    public void VisitsTheOtherMonitor()
    {
        var brain = new PetBrain(new Random(3), new Vec(900, 1000));
        var seen = new HashSet<string>();
        for (var i = 0; i < 60 * 900; i++)
        {
            brain.Tick(Dt, Context(Both));
            if (!brain.IsAirborne) seen.Add(Both.At(brain.Position)!.Id);
        }
        Assert.Equal(["1", "2"], seen.Order());
    }

    [Fact]
    public void ReturnsWhenItsMonitorIsUnplugged()
    {
        var brain = new PetBrain(new Random(1), new Vec(-500, 1300));
        Run(brain, Context(Both, Calm with { Roam = false }), 2);
        var onlyMain = new World([Main]);
        Run(brain, Context(onlyMain, Calm with { Roam = false }), 4);
        Assert.NotNull(onlyMain.At(brain.Position));
        Assert.Equal(1080, brain.Position.Y, 1.0);
    }

    [Fact]
    public void FollowsTheAutoHidingTaskbar()
    {
        var brain = new PetBrain(new Random(1), new Vec(500, 1000));
        var still = Calm with { Roam = false };
        Run(brain, Context(new World([Main]), still), 1);
        Run(brain, Context(new World([Main with { Floor = 1032 }]), still), 0.5);
        Assert.Equal(1032, brain.Position.Y, 1.0);
        Run(brain, Context(new World([Main]), still), 0.5);
        Assert.Equal(1080, brain.Position.Y, 1.0);
    }

    [Fact]
    public void AlwaysFollowReachesTheCursorOnAnotherMonitor()
    {
        var brain = new PetBrain(new Random(1), new Vec(1500, 1000));
        var cursor = new Vec(-700, 200);
        Run(brain, Context(Both, Calm with { Follow = FollowMode.Always }, cursor), 12);
        Assert.Equal("2", Both.At(brain.Position)!.Id);
        Assert.InRange(Math.Abs(brain.Position.X - cursor.X), 0, 160);
    }

    [Fact]
    public void AlwaysFollowDoesNotJitterUnderAStillCursor()
    {
        var brain = new PetBrain(new Random(1), new Vec(300, 1000));
        var ctx = Context(new World([Main]), Calm with { Follow = FollowMode.Always, Roam = false }, new Vec(900, 900));
        Run(brain, ctx, 10);
        var settled = brain.Position.X;
        Run(brain, ctx, 5);
        Assert.Equal(settled, brain.Position.X, 0.5);
    }

    [Fact]
    public void DancesOnlyWhileMusicPlays()
    {
        var brain = new PetBrain(new Random(1), new Vec(500, 1000));
        Run(brain, Context(Both), 1);
        Run(brain, Context(Both, music: true), 1);
        Assert.Equal(PetAction.Dance, brain.Action);
        brain.Tick(Dt, Context(Both));
        Assert.NotEqual(PetAction.Dance, brain.Action);
    }

    [Fact]
    public void ThrowIsBoundedAndAlwaysLands()
    {
        var brain = new PetBrain(new Random(1), new Vec(500, 500));
        brain.BeginDrag();
        for (var i = 0; i < 10; i++) brain.DragTo(new Vec(500 + i * 400, 500 - i * 300), Dt);
        brain.EndDrag();
        Run(brain, Context(Both, Calm with { Roam = false }), 15);
        Assert.False(brain.IsAirborne);
        Assert.NotNull(Both.At(brain.Position));
    }

    [Fact]
    public void StrokingTriggersPettedOnceThenCoolsDown()
    {
        var brain = new PetBrain(new Random(1), new Vec(500, 1000));
        Run(brain, Context(Both), 1);
        Assert.False(brain.Stroke(50));
        Assert.True(brain.Stroke(400));
        Assert.Equal(PetAction.Petted, brain.Action);
        Assert.False(brain.Stroke(400));
    }

    [Fact]
    public void SurvivesHavingNoMonitorsAndBadTime()
    {
        var brain = new PetBrain(new Random(1), new Vec(0, 0));
        brain.Tick(Dt, Context(new World([])));
        brain.Tick(double.NaN, Context(Both));
        brain.Tick(-1, Context(Both));
        Assert.Equal(new Vec(0, 0), brain.Position);
    }
}
