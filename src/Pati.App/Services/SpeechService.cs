using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using NAudio.Wave;
using Windows.Media.SpeechSynthesis;

namespace Pati.App.Services;

/// <summary>Windows'un Türkçe sesiyle konuşur ve ağız animasyonu için ses düzeyini verir.</summary>
internal sealed class SpeechService : IDisposable
{
    private const int EnvelopeRate = 40;

    private readonly SpeechSynthesizer? _synthesizer;
    private WasapiPlayer? _player;
    private WaveFileReader? _reader;
    private float[] _envelope = [];
    private readonly Stopwatch _clock = new();
    private int _turn;

    public SpeechService()
    {
        try
        {
            var voice = SpeechSynthesizer.AllVoices.FirstOrDefault(v => v.Language.StartsWith("tr", StringComparison.OrdinalIgnoreCase));
            if (voice is null) return;
            _synthesizer = new SpeechSynthesizer { Voice = voice };
        }
        catch (Exception e) when (e is COMException or FileNotFoundException or UnauthorizedAccessException)
        {
            _synthesizer = null;
        }
    }

    /// <summary>Türkçe ses paketi kurulu mu. Değilse hayvan yalnızca yazıyla konuşur.</summary>
    public bool IsAvailable => _synthesizer is not null;

    public bool IsSpeaking => _player is not null && _clock.Elapsed.TotalSeconds < _envelope.Length / (double)EnvelopeRate + 0.15;

    public double Mouth
    {
        get
        {
            var index = (int)(_clock.Elapsed.TotalSeconds * EnvelopeRate);
            return _player is not null && index >= 0 && index < _envelope.Length ? _envelope[index] : 0;
        }
    }

    public async Task SpeakAsync(string text, double pitch, double volume)
    {
        Stop();
        if (_synthesizer is null || volume <= 0) return;
        var turn = ++_turn;
        try
        {
            _synthesizer.Options.AudioPitch = Math.Clamp(pitch, 0, 2);
            _synthesizer.Options.SpeakingRate = 1.12;
            using var stream = await _synthesizer.SynthesizeTextToStreamAsync(text);
            using var source = stream.AsStreamForRead();
            var buffer = new MemoryStream();
            await source.CopyToAsync(buffer);
            // Beklerken yeni bir söz başladıysa bu söz artık eskidir.
            if (turn != _turn) return;

            buffer.Position = 0;
            var reader = new WaveFileReader(buffer);
            _envelope = ApplyVolumeAndMeasure(reader, buffer, volume);
            var player = new WasapiPlayerBuilder().Build();
            _reader = reader;
            _player = player;
            player.Init(reader);
            player.Play();
            _clock.Restart();
        }
        catch (Exception e) when (e is COMException or InvalidOperationException or IOException or FormatException or ArgumentException)
        {
            // Hoparlör yok ya da ses motoru meşgul: söz balonda zaten yazıyor.
            Stop();
        }
    }

    public void Stop()
    {
        _turn++;
        _clock.Reset();
        _envelope = [];
        var player = _player;
        var reader = _reader;
        _player = null;
        _reader = null;
        try
        {
            player?.Dispose();
        }
        catch (COMException)
        {
            // Aygıt çıkarılmış.
        }
        reader?.Dispose();
    }

    /// <summary>16 bit örnekleri yerinde kısar; böylece Windows ses karıştırıcısındaki ayara dokunulmaz.</summary>
    private static float[] ApplyVolumeAndMeasure(WaveFileReader reader, MemoryStream buffer, double volume)
    {
        var format = reader.WaveFormat;
        if (format.BitsPerSample != 16) return [];
        var start = (int)(buffer.Position);
        var samples = MemoryMarshal.Cast<byte, short>(buffer.GetBuffer().AsSpan(start, (int)reader.Length));
        var window = Math.Max(1, format.SampleRate * format.Channels / EnvelopeRate);
        var result = new float[samples.Length / window + 1];
        for (var i = 0; i < samples.Length; i++)
        {
            result[i / window] = Math.Max(result[i / window], Math.Abs(samples[i] / 32768f));
            samples[i] = (short)(samples[i] * volume);
        }
        var peak = Math.Max(0.05f, result.Max());
        for (var i = 0; i < result.Length; i++) result[i] = Math.Min(1, result[i] / peak * 1.1f);
        return result;
    }

    public void Dispose()
    {
        Stop();
        _synthesizer?.Dispose();
    }
}
