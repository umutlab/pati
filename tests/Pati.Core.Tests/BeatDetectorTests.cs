using Pati.Core;

namespace Pati.Core.Tests;

public class BeatDetectorTests
{
    private const int Rate = 48000;

    private static float[] Drums(double bpm, double seconds)
    {
        var rng = new Random(5);
        var data = new float[(int)(Rate * seconds) * 2];
        var period = 60 / bpm;
        for (var i = 0; i < data.Length / 2; i++)
        {
            var t = i / (double)Rate;
            var sinceKick = t % period;
            var kick = Math.Sin(2 * Math.PI * 60 * sinceKick) * Math.Exp(-sinceKick * 18) * 0.6;
            var pad = Math.Sin(2 * Math.PI * 330 * t) * 0.05 + (rng.NextDouble() - 0.5) * 0.02;
            data[i * 2] = data[i * 2 + 1] = (float)(kick + pad);
        }
        return data;
    }

    [Theory]
    [InlineData(90), InlineData(120), InlineData(140)]
    public void FindsTheTempo(double bpm)
    {
        var detector = new BeatDetector(Rate);
        detector.AddInterleaved(Drums(bpm, 10), 2);
        Assert.InRange(detector.Bpm, bpm - 4, bpm + 4);
        Assert.True(detector.Confidence > 0.5, $"güven {detector.Confidence}");
    }

    [Fact]
    public void NoiseIsNotMusic()
    {
        var rng = new Random(9);
        var noise = new float[Rate * 10];
        for (var i = 0; i < noise.Length; i++) noise[i] = (float)(rng.NextDouble() - 0.5) * 0.4f;
        var detector = new BeatDetector(Rate);
        detector.AddInterleaved(noise, 1);
        Assert.True(detector.Confidence < 0.42, $"güven {detector.Confidence}");
    }

    [Fact]
    public void SilenceAndBadSamplesAreHarmless()
    {
        var detector = new BeatDetector(Rate);
        detector.AddInterleaved(new float[Rate * 4], 2);
        detector.AddInterleaved([float.NaN, float.PositiveInfinity, 0, 0], 2);
        detector.AddInterleaved([1f], 0);
        Assert.True(double.IsFinite(detector.Level));
        Assert.Equal(0, detector.Confidence, 0.05);
    }

    [Fact]
    public void GateNeedsSustainedMusicAndIgnoresOwnVoice()
    {
        var gate = new MusicGate();
        for (var i = 0; i < 10; i++) Assert.False(gate.Update(0.1, 0.2, 0.9, false, false));
        for (var i = 0; i < 300; i++) Assert.False(gate.Update(0.1, 0.2, 0.9, false, muted: true));
        for (var i = 0; i < 20; i++) gate.Update(0.1, 0.2, 0.9, false, false);
        Assert.True(gate.IsPlaying);
        for (var i = 0; i < 50; i++) gate.Update(0.1, 0, 0, false, false);
        Assert.False(gate.IsPlaying);
    }
}
