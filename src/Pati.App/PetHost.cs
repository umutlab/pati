using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Pati.App.Art;
using Pati.App.Platform;
using Pati.App.Services;
using Pati.App.Views;
using Pati.Core;
using Forms = System.Windows.Forms;

namespace Pati.App;

/// <summary>Parçaları birleştirir: her karede dünyayı okur, beyni ilerletir, pencereleri yerleştirir.</summary>
internal sealed class PetHost : IDisposable
{
    private const double HeadHeight = 142;
    private const double GrabHeight = 112;

    private readonly bool _autostarted;
    private readonly SettingsStore _store = new();
    private readonly DesktopProbe _desktop = new();
    private readonly MusicService _music = new();
    private readonly SpeechService _speech = new();
    private readonly OfflineChat _offline = new(new Random(), () => DateTime.Now);
    private readonly ChatService _chat;
    private readonly PetBrain _brain = new(new Random(), default);
    private readonly PetWindow _window = new();
    private readonly BubbleWindow _bubble = new();
    private readonly Forms.NotifyIcon _tray = new();
    private readonly DispatcherTimer _timer;
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private readonly Random _rng = new();
    private readonly CancellationTokenSource _closing = new();

    private CancellationTokenSource? _pendingReply;
    private SettingsWindow? _settingsWindow;
    private World _world = new([]);
    private double _lastTick;
    private double _nextWorldRead;
    private double _dancePhase;
    private double _nextChatter = 90;
    private double _lookX, _lookY;
    private bool _hiddenByUser;
    private bool _placed;

    public PetHost(bool autostarted)
    {
        _autostarted = autostarted;
        _chat = new ChatService(_store, _offline);
        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(15) };
        _timer.Tick += (_, _) => Tick();
    }

    private PetSettings Settings => _store.Current;

    private ChatContext Context => new(Settings.Species, Settings.PetName, Settings.UserName, _music.Song);

    public void Start()
    {
        _window.Clicked += ToggleChat;
        _window.DragStarted += () => { CloseChat(); _brain.BeginDrag(); };
        _window.DragEnded += _brain.EndDrag;
        _window.Stroked += distance => { if (_brain.Stroke(distance / PixelScale())) Say(_offline.Petted(Context)); };
        _bubble.MessageSent += message => _ = AnswerAsync(message);
        _bubble.ChatDismissed += CloseChat;
        _music.SongChanged += title =>
        {
            if (Settings.AnnounceSongs && CanSpeakUp()) Say($"Bu şarkıya bayılırım: {title}!");
        };

        BuildMenus();
        // Balonun penceresi görünmeden oluşturulur ki ilk söz gecikmesin.
        _ = new System.Windows.Interop.WindowInteropHelper(_bubble).EnsureHandle();
        _window.Show();
        _timer.Start();
        _window.Dispatcher.BeginInvoke(Greet, DispatcherPriority.ApplicationIdle);
    }

    public void ComeHere()
    {
        _hiddenByUser = false;
        var world = _desktop.BuildWorld(Settings);
        var cursor = DesktopProbe.Cursor();
        if (world.Nearest(cursor) is not { } monitor) return;
        _world = world;
        _placed = true;
        _brain.DropAt(new Vec(
            Math.Clamp(cursor.X, monitor.Bounds.Left + 60, monitor.Bounds.Right - 60),
            Math.Max(monitor.Bounds.Top + 40, monitor.Floor - 420)));
        Say("Buradayım!");
    }

    public void OpenSettings()
    {
        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow(_store, _desktop, _speech, text => Say(text));
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow.Show();
        }
        if (_settingsWindow.WindowState == WindowState.Minimized) _settingsWindow.WindowState = WindowState.Normal;
        _settingsWindow.Activate();
    }

    private void Tick()
    {
        var now = _clock.Elapsed.TotalSeconds;
        var dt = Math.Clamp(now - _lastTick, 0, 0.1);
        _lastTick = now;

        // Pencere taraması pahalıdır; saniyede 20 kez, görev çubuğunun kayma animasyonuna yetişir.
        if (now >= _nextWorldRead)
        {
            _nextWorldRead = now + 0.05;
            _world = _desktop.BuildWorld(Settings);
        }
        if (!_placed) _placed = PlaceFirstTime();

        // Tam ekran bir uygulama bütün ekranları kapladıysa ya da kullanıcı gizlediyse çekil.
        var visible = _placed && !_hiddenByUser && !_world.IsEmpty;
        SetVisible(visible);
        _music.Update(dt, Settings.DanceToMusic && visible, _speech.IsSpeaking);
        if (!visible)
        {
            _timer.Interval = TimeSpan.FromMilliseconds(250);
            return;
        }

        var cursor = DesktopProbe.Cursor();
        var scale = PixelScale();
        if (_window.IsDragging) _brain.DragTo(new Vec(cursor.X, cursor.Y + GrabHeight * scale), dt);

        var talking = _bubble.IsChatOpen || _speech.IsSpeaking;
        var tuning = new PetTuning(82 * scale * Settings.Speed, Settings.Follow, Settings.Roam, 52 * scale);
        _brain.Tick(dt, new PetContext(_world, cursor, _music.IsPlaying, talking, tuning));

        var position = _brain.Position;
        _dancePhase += dt * _music.Bpm / 60;
        Look(cursor, position, scale, dt);
        _window.Canvas.Show(new PetPose(
            Settings.Species, _brain.Action, now, _brain.ActionTime, _brain.Facing, _lookX, _lookY,
            _music.Beat, _dancePhase, _speech.Mouth, -_brain.Velocity.X / 40), dt, SystemParameters.ClientAreaAnimation);
        _window.Place(position, scale);

        _bubble.Tick(dt, _speech.IsSpeaking);
        if (_world.Nearest(position) is { } monitor)
            _bubble.Place(new Vec(position.X, position.Y - HeadOffset() * scale), monitor.Floor, monitor.Bounds);

        MaybeChatter(dt);
        _timer.Interval = TimeSpan.FromMilliseconds(_brain.Action switch
        {
            PetAction.Sleep => 60,
            PetAction.Idle or PetAction.Sit => 30,
            _ => 15,
        });
    }

    private bool PlaceFirstTime()
    {
        if (_world.IsEmpty) return false;
        var primary = _world.Monitors.FirstOrDefault(m => m.Bounds.Left == 0 && m.Bounds.Top == 0) ?? _world.Monitors[0];
        _brain.DropAt(new Vec(
            primary.Bounds.Left + primary.Bounds.Width * (0.3 + _rng.NextDouble() * 0.4),
            Math.Max(primary.Bounds.Top + 40, primary.Floor - 500)));
        return true;
    }

    private double PixelScale() => Settings.Scale * _desktop.DpiAt(_brain.Position) * 0.8;

    private double HeadOffset() => Settings.Species switch
    {
        PetSpecies.Rabbit when _brain.Action != PetAction.Sleep => HeadHeight + 40,
        _ => _brain.Action == PetAction.Sleep ? 92 : HeadHeight,
    };

    private void Look(Vec cursor, Vec position, double scale, double dt)
    {
        var dx = cursor.X - position.X;
        var dy = cursor.Y - (position.Y - 90 * scale);
        var length = Math.Max(1, Math.Sqrt(dx * dx + dy * dy));
        var strength = Math.Min(1, length / (120 * scale));
        var blend = 1 - Math.Exp(-dt * 10);
        _lookX += (dx / length * strength - _lookX) * blend;
        _lookY += (dy / length * strength - _lookY) * blend;
    }

    private void SetVisible(bool visible)
    {
        if (visible == _window.IsVisible) return;
        if (visible)
        {
            _window.Show();
            return;
        }
        CloseChat();
        _window.Hide();
    }

    // ---- Konuşma ----

    private void Greet()
    {
        if (!Settings.WelcomeShown)
        {
            _store.Update(s => s with { WelcomeShown = true });
            Say($"Merhaba, ben {Settings.PetName}! Bana tıklarsan sohbet ederiz, sağ tıklarsan menüm açılır.");
            return;
        }
        Say(_autostarted ? _offline.Greeting(Context) : "Ben geldim!");
    }

    /// <summary>Gizliyken ya da tam ekran uygulama varken balon açılmaz: oyunun üstünde asılı kalırdı.</summary>
    private bool CanShow => !_hiddenByUser && !(_placed && _world.IsEmpty);

    private void Say(string text)
    {
        // Cevap beklenirken araya giren söz, sorunun yerini almasın.
        if (!CanShow || _pendingReply is not null) return;
        _brain.WakeUp();
        _bubble.Say(text);
        Speak(text);
    }

    private void Speak(string text)
    {
        if (Settings.VoiceEnabled) _ = _speech.SpeakAsync(text, Settings.Pitch, Settings.Volume);
    }

    private bool CanSpeakUp() =>
        _window.IsVisible && !_bubble.IsVisible && !_speech.IsSpeaking && !_window.IsDragging;

    private void MaybeChatter(double dt)
    {
        if (Settings.Chatter == ChatterLevel.Off) return;
        _nextChatter -= dt;
        if (_nextChatter > 0) return;
        var minutes = Settings.Chatter switch { ChatterLevel.Rare => 25, ChatterLevel.Often => 3, _ => 9 };
        _nextChatter = 60 * minutes * (0.7 + _rng.NextDouble() * 0.6);
        // Uyurken ve müzik dinlerken kendi kendine lafa girmez.
        if (CanSpeakUp() && _brain.Action is not (PetAction.Sleep or PetAction.Dance)) Say(_offline.Chatter(Context));
    }

    private void ToggleChat()
    {
        if (_bubble.IsChatOpen)
        {
            CloseChat();
            return;
        }
        if (!CanShow) return;
        _brain.WakeUp();
        if (!_bubble.IsVisible) _bubble.Say(Settings.UserName.Length > 0 ? $"Dinliyorum {Settings.UserName}!" : "Dinliyorum!");
        _bubble.OpenChat();
    }

    private void CloseChat()
    {
        _pendingReply?.Cancel();
        _pendingReply = null;
        _speech.Stop();
        _bubble.CloseChat();
    }

    private async Task AnswerAsync(string message)
    {
        using var pending = CancellationTokenSource.CreateLinkedTokenSource(_closing.Token);
        _pendingReply = pending;
        _bubble.ShowThinking(message);
        try
        {
            var reply = await _chat.ReplyAsync(message, Context, pending.Token);
            // Sohbet kapatıldıysa ya da yeni soru sorulduysa bu cevap artık beklenmiyor.
            if (_pendingReply != pending) return;
            _pendingReply = null;
            if (reply.LearnedUserName is { } name) _store.Update(s => s with { UserName = name });
            _brain.WakeUp();
            _bubble.ShowReply(reply.Text, message);
            Speak(reply.Text);
        }
        catch (OperationCanceledException)
        {
            // Sohbet ya da uygulama kapatıldı.
        }
        finally
        {
            if (_pendingReply == pending) _pendingReply = null;
        }
    }

    // ---- Menüler ----

    private void BuildMenus()
    {
        var items = new (string Text, Action Run)[]
        {
            ("Sohbet et", () => { _hiddenByUser = false; if (!_bubble.IsChatOpen) ToggleChat(); }),
            ("Yanıma gel", ComeHere),
            ("Sesi aç / kapat", () =>
            {
                _store.Update(s => s with { VoiceEnabled = !s.VoiceEnabled });
                if (!Settings.VoiceEnabled) _speech.Stop();
                Say(Settings.VoiceEnabled ? "Sesim açıldı!" : "Tamam, artık yalnızca yazarım.");
            }),
            ("Gizle / göster", () => _hiddenByUser = !_hiddenByUser),
            ("Ayarlar", OpenSettings),
            ("Çıkış", () => Application.Current.Shutdown()),
        };

        var menu = new ContextMenu();
        var trayMenu = new Forms.ContextMenuStrip();
        foreach (var (text, run) in items)
        {
            if (text == "Çıkış")
            {
                menu.Items.Add(new Separator());
                trayMenu.Items.Add(new Forms.ToolStripSeparator());
            }
            var item = new MenuItem { Header = text, FontSize = 14, Padding = new Thickness(6, 5, 12, 5) };
            item.Click += (_, _) => run();
            menu.Items.Add(item);
            trayMenu.Items.Add(text, null, (_, _) => run());
        }
        _window.ContextMenu = menu;

        using var icon = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/pati.ico")).Stream;
        _tray.Icon = new System.Drawing.Icon(icon, Forms.SystemInformation.SmallIconSize);
        _tray.Text = "Pati";
        _tray.ContextMenuStrip = trayMenu;
        _tray.DoubleClick += (_, _) => OpenSettings();
        _tray.Visible = true;
    }

    public void Dispose()
    {
        _closing.Cancel();
        _timer.Stop();
        _tray.Visible = false;
        _tray.ContextMenuStrip?.Dispose();
        _tray.Icon?.Dispose();
        _tray.Dispose();
        _settingsWindow?.Close();
        _bubble.CloseForGood();
        _window.Close();
        _music.Dispose();
        _speech.Dispose();
        _closing.Dispose();
    }
}
