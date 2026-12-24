using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using Pati.Core;
using Windows.Media.Control;

namespace Pati.App.Services;

/// <summary>
/// Bilgisayardan çıkan sesi dinleyip ritmi bulur ve çalan şarkının adını okur.
/// Ses örnekleri bellekte anlık işlenir; hiçbir yere yazılmaz veya gönderilmez.
/// </summary>
internal sealed class MusicService : IDisposable
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    private static readonly TimeSpan OutputPoll = TimeSpan.FromSeconds(0.5);
    private static readonly TimeSpan IdleBeforeStop = TimeSpan.FromSeconds(20);
    private const float AudiblePeak = 0.0002f;

    private readonly MusicGate _gate = new();
    private readonly MMDeviceEnumerator _devices = new();
    private WasapiRecorder? _recorder;
    private volatile BeatDetector? _detector;
    private volatile bool _recorderStopped;
    private long _lastSampleTicks;
    private string? _recordedDevice;
    private DateTime _nextStart;
    private DateTime _nextOutputPoll;
    private DateTime _lastAudible;
    private string? _lastAnnounced;
    private DateTime _nextMediaPoll;
    private bool _polling;
    private bool _mediaPlaying;
    private GlobalSystemMediaTransportControlsSessionManager? _media;

    public bool IsPlaying { get; private set; }
    public string? Song { get; private set; }
    public double Bpm => _detector?.Bpm is > 0 and var bpm ? bpm : 112;
    public double Beat => _detector is { } d ? Math.Exp(-d.SinceBeat * 7) : 0;

    /// <summary>Yeni bir şarkı başladığında, arayüz iş parçacığında.</summary>
    public event Action<string>? SongChanged;

    public void Update(double dt, bool enabled, bool petSpeaking)
    {
        if (!enabled)
        {
            StopRecorder();
            IsPlaying = false;
            Song = null;
            _mediaPlaying = false;
            return;
        }

        if (_recorderStopped) StopRecorder();
        if (DateTime.UtcNow >= _nextOutputPoll) FollowOutput();
        if (DateTime.UtcNow >= _nextMediaPoll && !_polling)
        {
            _nextMediaPoll = DateTime.UtcNow.AddSeconds(1.5);
            _ = PollMediaAsync();
        }

        // Sessizlikte Windows hiç veri göndermez; eski ölçüm çalıyor sanılmasın.
        var silent = Environment.TickCount64 - Interlocked.Read(ref _lastSampleTicks) > 700;
        var detector = _detector;
        IsPlaying = _gate.Update(dt, silent ? 0 : detector?.Level ?? 0, silent ? 0 : detector?.Confidence ?? 0, _mediaPlaying, petSpeaking);
    }

    /// <summary>
    /// Yalnızca hoparlörden ses çıkarken dinler: sürekli açık ses akışı bilgisayarın uykuya geçmesini engelleyebilir.
    /// Varsayılan aygıt değişince (kulaklık takılınca) yeni aygıta geçer.
    /// </summary>
    private void FollowOutput()
    {
        var now = DateTime.UtcNow;
        _nextOutputPoll = now + OutputPoll;
        try
        {
            if (!_devices.TryGetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia, out var output))
            {
                StopRecorder();
                return;
            }
            using (output)
            {
                if (output.AudioMeterInformation.MasterPeakValue > AudiblePeak) _lastAudible = now;
                if (_recorder is not null && (output.ID != _recordedDevice || now - _lastAudible > IdleBeforeStop)) StopRecorder();
                if (_recorder is null && _lastAudible == now && now >= _nextStart)
                {
                    _recordedDevice = output.ID;
                    StartRecorder();
                }
            }
        }
        catch (Exception e) when (e is COMException or InvalidOperationException)
        {
            // Aygıt tam bu anda çıkarıldı: sonraki yoklamada yenisi bulunur.
            StopRecorder();
        }
    }

    private void StartRecorder()
    {
        _nextStart = DateTime.UtcNow + RetryDelay;
        try
        {
            var recorder = new WasapiRecorderBuilder().WithLoopbackCapture().Build();
            var format = recorder.WaveFormat;
            var detector = new BeatDetector(format.SampleRate);
            var channels = format.Channels;
            var bits = format.BitsPerSample;
            recorder.DataAvailable += (data, _, _, _) =>
            {
                Interlocked.Exchange(ref _lastSampleTicks, Environment.TickCount64);
                if (bits == 32) detector.AddInterleaved(MemoryMarshal.Cast<byte, float>(data), channels);
            };
            recorder.RecordingStopped += (_, _) => _recorderStopped = true;
            _recorder = recorder;
            _detector = detector;
            _recorderStopped = false;
            recorder.StartRecording();
        }
        catch (Exception e) when (e is COMException or InvalidOperationException or ArgumentException or NotSupportedException)
        {
            // Ses aygıtı yok ya da meşgul: birazdan yeniden denenir.
            StopRecorder();
        }
    }

    private void StopRecorder()
    {
        _recorderStopped = false;
        _detector = null;
        var recorder = _recorder;
        _recorder = null;
        try
        {
            recorder?.Dispose();
        }
        catch (COMException)
        {
            // Aygıt zaten çıkarılmış.
        }
    }

    private async Task PollMediaAsync()
    {
        _polling = true;
        try
        {
            _media ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            var session = _media.GetCurrentSession();
            _mediaPlaying = session?.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            if (session is null || !_mediaPlaying)
            {
                Song = null;
                return;
            }
            var info = await session.TryGetMediaPropertiesAsync();
            var title = Clean(info?.Title);
            var artist = Clean(info?.Artist);
            var song = title.Length == 0 ? null : artist.Length == 0 ? title : $"{title} - {artist}";
            if (song == Song) return;
            Song = song;
            // Duraklatıp sürdürmek yeni şarkı sayılmaz.
            if (song is null || song == _lastAnnounced) return;
            _lastAnnounced = song;
            SongChanged?.Invoke(title);
        }
        catch (Exception e) when (e is COMException or UnauthorizedAccessException or InvalidOperationException)
        {
            // Oynatıcı tam bu anda kapandı: sonraki sorguda düzelir.
            _media = null;
        }
        finally
        {
            _polling = false;
        }
    }

    private static string Clean(string? text)
    {
        var value = string.Concat((text ?? "").Where(c => !char.IsControl(c))).Trim();
        return value.Length > 80 ? value[..80].TrimEnd() + "…" : value;
    }

    public void Dispose()
    {
        StopRecorder();
        _devices.Dispose();
    }
}
