using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Pati.App.Art;
using Pati.App.Platform;
using Pati.App.Services;
using Pati.Core;

namespace Pati.App.Views;

public partial class SettingsWindow : Window
{
    private static readonly (PetSpecies Species, string Name)[] Pets =
    [
        (PetSpecies.Cat, "Kedi"), (PetSpecies.Dog, "Köpek"), (PetSpecies.Rabbit, "Tavşan"),
        (PetSpecies.Penguin, "Penguen"), (PetSpecies.Dragon, "Ejderha"),
    ];

    private readonly SettingsStore _store;
    private readonly DesktopProbe _desktop;
    private readonly SpeechService _speech;
    private readonly Action<string> _say;
    private readonly List<(PetSpecies Species, RadioButton Card, PetCanvas Canvas)> _cards = [];
    private readonly DispatcherTimer _previews;
    private double _clock = 1;
    private bool _loading = true;

    internal SettingsWindow(SettingsStore store, DesktopProbe desktop, SpeechService speech, Action<string> say)
    {
        _store = store;
        _desktop = desktop;
        _speech = speech;
        _say = say;
        InitializeComponent();
        BuildPetCards();
        BuildScreens();
        LoadValues();
        _loading = false;

        _previews = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        _previews.Tick += (_, _) => AnimatePreviews();
        AnimatePreviews();
        if (SystemParameters.ClientAreaAnimation) _previews.Start();
        _store.Changed += OnStoreChanged;
        Closed += (_, _) =>
        {
            _previews.Stop();
            _store.Changed -= OnStoreChanged;
        };
        // Ad kutusundayken pencere kapatılırsa yazılan kaybolmasın.
        Closing += (_, _) => SaveNames();
    }

    private void BuildPetCards()
    {
        foreach (var (species, name) in Pets)
        {
            // Tuvalin üst ve yan boşlukları parçacıklar içindir; kartta taşırılıp hayvan büyütülür.
            var canvas = new PetCanvas { Width = 150, Height = 160, Margin = new Thickness(-28, -34, -28, -2), IsHitTestVisible = false };
            var card = new RadioButton
            {
                Style = (Style)FindResource("PetCard"),
                GroupName = "Pet",
                Content = new StackPanel
                {
                    Children = { canvas, new TextBlock { Text = name, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0) } },
                },
            };
            AutomationProperties.SetName(card, name);
            card.Checked += (_, _) => Change(s => s with { Species = species });
            _cards.Add((species, card, canvas));
            PetCards.Children.Add(card);
        }
    }

    private void BuildScreens()
    {
        var disabled = _store.Current.DisabledMonitors;
        foreach (var screen in _desktop.Screens)
        {
            var box = new CheckBox { Content = screen.Label, IsChecked = !disabled.Contains(screen.Id), Tag = screen.Id };
            box.Click += OnScreen;
            ScreenList.Children.Add(box);
        }
    }

    private void LoadValues()
    {
        var s = _store.Current;
        foreach (var (species, card, _) in _cards) card.IsChecked = species == s.Species;
        PetNameBox.Text = s.PetName;
        UserNameBox.Text = s.UserName;
        ScaleSlider.Value = s.Scale;
        SpeedSlider.Value = s.Speed;
        VolumeSlider.Value = s.Volume;
        PitchSlider.Value = s.Pitch;
        RoamBox.IsChecked = s.Roam;
        FullscreenBox.IsChecked = s.HideOnFullscreen;
        DanceBox.IsChecked = s.DanceToMusic;
        AnnounceBox.IsChecked = s.AnnounceSongs;
        VoiceBox.IsChecked = s.VoiceEnabled;
        Select(FollowChoices, s.Follow.ToString());
        Select(ChatterChoices, s.Chatter.ToString());
        Select(ModelChoices, s.AiModel);
        AutostartBox.IsChecked = Autostart.IsEnabled;
        NoVoiceHint.Visibility = _speech.IsAvailable ? Visibility.Collapsed : Visibility.Visible;
        TryVoice.IsEnabled = _speech.IsAvailable;
        VersionText.Text = $"Pati {typeof(App).Assembly.GetName().Version?.ToString(3)}";
        ShowSliderValues();
        ShowKeyState();
    }

    private static void Select(Panel choices, string tag)
    {
        foreach (RadioButton choice in choices.Children) choice.IsChecked = (string)choice.Tag == tag;
    }

    /// <summary>Menüden ya da sohbetten değişen ayarlar açık pencereye yansır.</summary>
    private void OnStoreChanged(PetSettings settings)
    {
        VoiceBox.IsChecked = settings.VoiceEnabled;
        if (!UserNameBox.IsKeyboardFocused) UserNameBox.Text = settings.UserName;
    }

    private void Change(Func<PetSettings, PetSettings> change)
    {
        if (!_loading) _store.Update(change);
    }

    private void AnimatePreviews()
    {
        if (PetPage.Visibility != Visibility.Visible) return;
        _clock += 0.033;
        foreach (var (species, card, canvas) in _cards)
        {
            var chosen = card.IsChecked == true;
            canvas.Show(new PetPose(species, chosen ? PetAction.Dance : PetAction.Idle, _clock, _clock, 1, 0, 0,
                chosen ? Math.Exp(-(_clock * 1.8 % 1) * 4) : 0, _clock * 1.8, 0, 0), 0.033, effects: false);
        }
    }

    private void OnNavigate(object sender, RoutedEventArgs e)
    {
        if (!IsInitialized && PetPage is null) return;
        var target = (string)((RadioButton)sender).Tag;
        foreach (var page in new[] { PetPage, BehaviorPage, SoundPage, ChatPage, GeneralPage })
            if (page is not null) page.Visibility = page.Name == target ? Visibility.Visible : Visibility.Collapsed;
        Scroller?.ScrollToTop();
    }

    private void OnNameKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) SaveNames();
    }

    private void OnNamesEdited(object sender, RoutedEventArgs e) => SaveNames();

    private void SaveNames()
    {
        Change(s => s with { PetName = PetNameBox.Text, UserName = UserNameBox.Text });
        // Boş ya da fazla uzun ad düzeltildiyse kutuda da düzeltilmiş hali görünsün.
        PetNameBox.Text = _store.Current.PetName;
        UserNameBox.Text = _store.Current.UserName;
    }

    private void OnSlider(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading) return;
        Change(s => s with { Scale = ScaleSlider.Value, Speed = SpeedSlider.Value, Volume = VolumeSlider.Value, Pitch = PitchSlider.Value });
        ShowSliderValues();
    }

    private void ShowSliderValues()
    {
        ScaleValue.Text = Percent(ScaleSlider.Value);
        SpeedValue.Text = Percent(SpeedSlider.Value);
        VolumeValue.Text = Percent(VolumeSlider.Value);
        PitchValue.Text = PitchSlider.Value switch { < 0.95 => "Kalın", < 1.25 => "Doğal", < 1.6 => "İnce", _ => "Çok ince" };
    }

    private static string Percent(double value) => $"%{value * 100:0}";

    private void OnToggle(object sender, RoutedEventArgs e) => Change(s => s with
    {
        Roam = RoamBox.IsChecked == true,
        HideOnFullscreen = FullscreenBox.IsChecked == true,
        DanceToMusic = DanceBox.IsChecked == true,
        AnnounceSongs = AnnounceBox.IsChecked == true,
        VoiceEnabled = VoiceBox.IsChecked == true,
    });

    private void OnFollow(object sender, RoutedEventArgs e) =>
        Change(s => s with { Follow = Enum.Parse<FollowMode>((string)((RadioButton)sender).Tag) });

    private void OnChatter(object sender, RoutedEventArgs e) =>
        Change(s => s with { Chatter = Enum.Parse<ChatterLevel>((string)((RadioButton)sender).Tag) });

    private void OnModel(object sender, RoutedEventArgs e) =>
        Change(s => s with { AiModel = (string)((RadioButton)sender).Tag });

    private void OnScreen(object sender, RoutedEventArgs e)
    {
        var boxes = ScreenList.Children.OfType<CheckBox>().ToList();
        if (boxes.All(b => b.IsChecked != true)) ((CheckBox)sender).IsChecked = true;
        var shown = boxes.Select(b => (string)b.Tag).ToHashSet();
        Change(s => s with
        {
            // Şu an takılı olmayan ekranların tercihi korunur.
            DisabledMonitors =
            [
                .. s.DisabledMonitors.Where(id => !shown.Contains(id)),
                .. boxes.Where(b => b.IsChecked != true).Select(b => (string)b.Tag),
            ],
        });
    }

    private void OnTryVoice(object sender, RoutedEventArgs e) =>
        _ = _speech.SpeakAsync($"Merhaba, ben {_store.Current.PetName}! Sesim nasıl?", PitchSlider.Value, VolumeSlider.Value);

    private void OnAiToggle(object sender, RoutedEventArgs e)
    {
        Change(s => s with { UseAi = AiBox.IsChecked == true });
        ShowKeyState();
    }

    private void OnSaveKey(object sender, RoutedEventArgs e)
    {
        var key = KeyBox.Password.Trim();
        if (key.Length == 0)
        {
            KeyStatus.Text = "Önce Anthropic Console'dan aldığın anahtarı kutuya yapıştır.";
            return;
        }
        if (!_store.SetApiKey(key))
        {
            KeyStatus.Text = "Anahtar kaydedilemedi. Diskte yer olduğundan emin olup yeniden dene.";
            return;
        }
        KeyBox.Clear();
        Change(s => s with { UseAi = true });
        ShowKeyState();
        _say("Yaşasın, artık daha akıllıyım!");
    }

    private void OnRemoveKey(object sender, RoutedEventArgs e)
    {
        if (!_store.SetApiKey(null))
        {
            KeyStatus.Text = "Anahtar silinemedi. Birazdan yeniden dene.";
            return;
        }
        KeyBox.Clear();
        Change(s => s with { UseAi = false });
        ShowKeyState();
    }

    private void ShowKeyState()
    {
        AiBox.IsChecked = _store.Current.UseAi;
        RemoveKey.IsEnabled = _store.HasApiKey;
        KeyStatus.Text = _store.IsKeyUnreadable
            ? "Kayıtlı anahtar okunamıyor. Yeniden girip kaydet; o zamana kadar hazır cevaplarla konuşur."
            : (_store.HasApiKey, _store.Current.UseAi) switch
        {
            (true, true) => "Anahtar kayıtlı ve kullanılıyor. Windows hesabınla şifrelenerek bu bilgisayarda saklanır.",
            (true, false) => "Anahtar kayıtlı ama yapay zekâ kapalı.",
            (false, true) => "Yapay zekâ açık ama anahtar yok; anahtar ekleyene kadar hazır cevaplarla konuşur.",
            _ => "Anahtarı platform.claude.com adresinden alabilirsin.",
        };
    }

    private void OnAutostart(object sender, RoutedEventArgs e)
    {
        try
        {
            Autostart.Set(AutostartBox.IsChecked == true);
            AutostartError.Visibility = Visibility.Collapsed;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException or IOException)
        {
            AutostartError.Visibility = Visibility.Visible;
        }
        AutostartBox.IsChecked = Autostart.IsEnabled;
    }
}
