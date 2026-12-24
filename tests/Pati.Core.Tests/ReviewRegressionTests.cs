using Pati.Core;

namespace Pati.Core.Tests;

/// <summary>Kod incelemesinde bulunan hataların geri gelmemesi için.</summary>
public class ReviewRegressionTests
{
    private const double Dt = 1 / 60.0;
    private static readonly PetTuning Calm = new(90, FollowMode.Off, false, 60);
    private static readonly MonitorArea Lower = new("alt", new Box(0, 0, 1920, 1080), 1080);
    private static readonly MonitorArea Upper = new("üst", new Box(0, -1080, 1920, 0), 0);
    private static readonly World Stacked = new([Lower, Upper]);

    private static PetContext Context(World world, bool music = false, bool talking = false) => new(world, default, music, talking, Calm);

    [Fact]
    public void LandsOnTheUpperMonitorInsteadOfFallingThrough()
    {
        var brain = new PetBrain(new Random(1), new Vec(500, -700));
        for (var i = 0; i < 180; i++) brain.Tick(Dt, Context(Stacked));
        Assert.Equal(0, brain.Position.Y, 1.0);
        Assert.Equal("üst", Stacked.At(brain.Position)!.Id);
        Assert.False(brain.IsAirborne);
    }

    [Theory]
    [InlineData(true, false), InlineData(false, true)]
    public void FallsToADistantFloorEvenWhileBusy(bool music, bool talking)
    {
        var brain = new PetBrain(new Random(1), new Vec(500, 600));
        var small = new World([new("a", new Box(0, 0, 1280, 720), 720)]);
        for (var i = 0; i < 120; i++) brain.Tick(Dt, Context(small, music, talking));
        var large = new World([new("a", new Box(0, 0, 1920, 1080), 1080)]);
        for (var i = 0; i < 180; i++) brain.Tick(Dt, Context(large, music, talking));
        Assert.Equal(1080, brain.Position.Y, 1.0);
    }

    private static ChatReply? Local(string message) =>
        new OfflineChat(new Random(1), () => new DateTime(2026, 12, 24)).TryLocal(message, new ChatContext(PetSpecies.Cat, "Pati", "Ece", null));

    [Theory]
    [InlineData("Bunu adım adım anlatır mısın?"), InlineData("bir adım daha atalım"), InlineData("bir sonraki adım ne olmalı")]
    public void StepIsNotMistakenForAName(string message) => Assert.Null(Local(message));

    [Theory]
    [InlineData("Selam, adım Ali", "Ali"), InlineData("adım Ali!", "Ali"), InlineData("İsmim Can", "Can"), InlineData("merhaba benim adım Ali nasılsın", "Ali")]
    public void RealIntroductionsStillWork(string message, string name) => Assert.Equal(name, Local(message)?.LearnedUserName);

    private static bool DancesTo(Func<int, double> sample)
    {
        const int rate = 48000;
        var detector = new BeatDetector(rate);
        var gate = new MusicGate();
        var chunk = new float[rate / 20];
        for (var c = 0; c < 20 * 10; c++)
        {
            for (var i = 0; i < chunk.Length; i++) chunk[i] = (float)sample(c * chunk.Length + i);
            detector.AddInterleaved(chunk, 1);
            gate.Update(0.05, detector.Level, detector.Confidence, false, false);
        }
        return gate.IsPlaying;
    }

    [Theory]
    [InlineData(0.3), InlineData(0.01), InlineData(0.003)]
    public void DancesEvenWhenTheVolumeIsLow(double volume) => Assert.True(DancesTo(i =>
    {
        var beat = i / 48000.0 % 0.5;
        return volume * (Math.Sin(2 * Math.PI * 70 * beat) * Math.Exp(-beat * 16) + 0.1 * Math.Sin(2 * Math.PI * 330 * i / 48000));
    }));

    [Theory]
    [InlineData(0.1), InlineData(0.003)]
    public void DoesNotDanceToSteadyNoise(double volume)
    {
        var rng = new Random(5);
        Assert.False(DancesTo(_ => volume * (rng.NextDouble() * 2 - 1)));
    }
}
