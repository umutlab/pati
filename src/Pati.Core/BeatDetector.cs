namespace Pati.Core;

/// <summary>
/// Ses akışından ritim çıkarır. Yalnızca enerji zarfını tutar; ses örnekleri saklanmaz.
/// Ses iş parçacığından beslenip arayüz iş parçacığından okunabilir.
/// </summary>
public sealed class BeatDetector
{
    /// <summary>Yakalanan ses, Windows ses düzeyiyle kısılmış gelir; kısık sesteki müzik de duyulmalı.</summary>
    internal const double QuietestLevel = 0.0001;

    private const int HopsPerSecond = 100;
    private const int HistoryLength = HopsPerSecond * 6;
    private const double MinBpm = 70, MaxBpm = 180;

    private readonly Lock _gate = new();
    private readonly double[] _onsets = new double[HistoryLength];
    private readonly int _hopSize;
    private readonly double _lowPass;

    private int _writeIndex, _filled, _hopFill;
    private long _hopCount, _lastBeatHop = -1000, _nextAnalysis;
    private double _low, _lowEnergy, _fullEnergy, _prevLow = -11, _prevFull = -11;
    private double _level, _bpm, _confidence;

    public BeatDetector(int sampleRate)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sampleRate, 8000);
        _hopSize = sampleRate / HopsPerSecond;
        _lowPass = 1 - Math.Exp(-2 * Math.PI * 160 / sampleRate);
    }

    public double Level { get { lock (_gate) return _level; } }
    public double Bpm { get { lock (_gate) return _bpm; } }

    /// <summary>0-1 arası: sesin ne kadar düzenli ritmi olduğu.</summary>
    public double Confidence { get { lock (_gate) return _confidence; } }

    /// <summary>Son vuruştan bu yana geçen süre (saniye).</summary>
    public double SinceBeat { get { lock (_gate) return (_hopCount - _lastBeatHop) / (double)HopsPerSecond; } }

    public void AddInterleaved(ReadOnlySpan<float> samples, int channels)
    {
        if (channels < 1) return;
        lock (_gate)
        {
            for (var i = 0; i + channels <= samples.Length; i += channels)
            {
                double mono = 0;
                for (var c = 0; c < channels; c++) mono += samples[i + c];
                mono /= channels;
                if (!double.IsFinite(mono)) mono = 0;

                _low += (mono - _low) * _lowPass;
                _lowEnergy += _low * _low;
                _fullEnergy += mono * mono;
                if (++_hopFill == _hopSize) CloseHop();
            }
        }
    }

    public void Reset()
    {
        lock (_gate)
        {
            Array.Clear(_onsets);
            _writeIndex = _filled = _hopFill = 0;
            _hopCount = _nextAnalysis = 0;
            _lastBeatHop = -1000;
            _low = _lowEnergy = _fullEnergy = _level = _bpm = _confidence = 0;
            _prevLow = _prevFull = -11;
        }
    }

    private void CloseHop()
    {
        var rms = Math.Sqrt(_fullEnergy / _hopSize);
        var low = Math.Log10(_lowEnergy / _hopSize + 1e-11);
        var full = Math.Log10(_fullEnergy / _hopSize + 1e-11);
        _lowEnergy = _fullEnergy = 0;
        _hopFill = 0;

        _level += (rms - _level) * 0.08;
        var onset = Math.Max(0, low - _prevLow) + 0.5 * Math.Max(0, full - _prevFull);
        _prevLow = low;
        _prevFull = full;

        var (mean, deviation) = Statistics();
        _onsets[_writeIndex] = onset;
        _writeIndex = (_writeIndex + 1) % HistoryLength;
        _filled = Math.Min(_filled + 1, HistoryLength);
        _hopCount++;

        if (_level > QuietestLevel && onset > mean + 1.6 * deviation && _hopCount - _lastBeatHop > HopsPerSecond * 0.28)
            _lastBeatHop = _hopCount;

        if (_hopCount >= _nextAnalysis)
        {
            _nextAnalysis = _hopCount + HopsPerSecond / 2;
            Analyze(mean);
        }
    }

    private (double Mean, double Deviation) Statistics()
    {
        if (_filled == 0) return (0, 0);
        double sum = 0, squares = 0;
        for (var i = 0; i < _filled; i++) { sum += _onsets[i]; squares += _onsets[i] * _onsets[i]; }
        var mean = sum / _filled;
        return (mean, Math.Sqrt(Math.Max(0, squares / _filled - mean * mean)));
    }

    /// <summary>Zarfın kendisiyle kaydırılmış benzerliği; en iyi kayma temponun periyodudur.</summary>
    private void Analyze(double mean)
    {
        if (_filled < HopsPerSecond * 3 || _level < QuietestLevel)
        {
            _confidence *= 0.6;
            return;
        }

        var n = _filled;
        var start = (_writeIndex - _filled + HistoryLength) % HistoryLength;
        Span<double> x = stackalloc double[HistoryLength];
        // Üç noktalı yumuşatma, vuruşların tam hop sınırına denk gelmemesini tolere eder.
        for (var i = 0; i < n; i++)
        {
            var a = _onsets[(start + Math.Max(0, i - 1)) % HistoryLength];
            var b = _onsets[(start + i) % HistoryLength];
            var c = _onsets[(start + Math.Min(n - 1, i + 1)) % HistoryLength];
            x[i] = (a + 2 * b + c) / 4 - mean;
        }

        double zero = 0;
        for (var i = 0; i < n; i++) zero += x[i] * x[i];
        if (zero < 1e-9) { _confidence = 0; return; }

        double best = 0;
        var bestLag = 0;
        for (var lag = (int)(60 * HopsPerSecond / MaxBpm); lag <= (int)(60 * HopsPerSecond / MinBpm); lag++)
        {
            double sum = 0;
            for (var i = lag; i < n; i++) sum += x[i] * x[i - lag];
            var score = sum / zero * n / (n - lag);
            if (score > best) { best = score; bestLag = lag; }
        }

        _confidence += (Math.Clamp(best, 0, 1) - _confidence) * 0.5;
        if (bestLag > 0) _bpm = 60.0 * HopsPerSecond / bestLag;
    }
}

/// <summary>"Şu an müzik çalıyor mu?" kararını titremeden verir.</summary>
public sealed class MusicGate
{
    private double _score;

    public bool IsPlaying { get; private set; }

    /// <param name="mediaPlaying">Windows medya oturumu "çalıyor" diyor mu.</param>
    /// <param name="muted">Hayvan konuşurken true: kendi sesini müzik sanmasın.</param>
    public bool Update(double dt, double level, double confidence, bool mediaPlaying, bool muted)
    {
        if (muted) return IsPlaying;
        var needed = mediaPlaying ? 0.22 : 0.42;
        var hit = level > BeatDetector.QuietestLevel && confidence > needed;
        _score = Math.Clamp(_score + (hit ? dt / 2.0 : -dt / 3.5), 0, 1);
        if (_score >= 1) IsPlaying = true;
        else if (_score <= 0) IsPlaying = false;
        return IsPlaying;
    }
}
