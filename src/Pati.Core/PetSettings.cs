using System.Text.Json;
using System.Text.Json.Serialization;

namespace Pati.Core;

public enum PetSpecies { Cat, Dog, Rabbit, Penguin, Dragon }

public enum ChatterLevel { Off, Rare, Normal, Often }

/// <summary>Kullanıcı ayarları. API anahtarı burada tutulmaz.</summary>
public sealed record PetSettings
{
    public const int MaxNameLength = 24;

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public PetSpecies Species { get; init; } = PetSpecies.Cat;
    public string PetName { get; init; } = "Pati";
    public string UserName { get; init; } = "";
    public double Scale { get; init; } = 1;
    public double Speed { get; init; } = 1;
    public FollowMode Follow { get; init; } = FollowMode.Sometimes;
    public bool Roam { get; init; } = true;
    public IReadOnlyList<string> DisabledMonitors { get; init; } = [];
    public bool HideOnFullscreen { get; init; } = true;
    public bool DanceToMusic { get; init; } = true;
    public bool AnnounceSongs { get; init; } = true;
    public bool VoiceEnabled { get; init; } = true;
    public double Volume { get; init; } = 0.7;
    public double Pitch { get; init; } = 1.4;
    public ChatterLevel Chatter { get; init; } = ChatterLevel.Normal;
    public bool UseAi { get; init; }
    public string AiModel { get; init; } = "claude-opus-5-6";
    public bool WelcomeShown { get; init; }

    /// <summary>Elle bozulmuş ya da eski dosyadan gelen değerleri güvenli aralığa çeker.</summary>
    public PetSettings Sanitized() => this with
    {
        Species = Enum.IsDefined(Species) ? Species : PetSpecies.Cat,
        Follow = Enum.IsDefined(Follow) ? Follow : FollowMode.Sometimes,
        Chatter = Enum.IsDefined(Chatter) ? Chatter : ChatterLevel.Normal,
        PetName = CleanName(PetName) is { Length: > 0 } name ? name : "Pati",
        UserName = CleanName(UserName),
        Scale = Clamp(Scale, 0.6, 2, 1),
        Speed = Clamp(Speed, 0.4, 2.5, 1),
        Volume = Clamp(Volume, 0, 1, 0.7),
        Pitch = Clamp(Pitch, 0.6, 2, 1.4),
        DisabledMonitors = DisabledMonitors ?? [],
        AiModel = string.IsNullOrWhiteSpace(AiModel) ? "claude-opus-5-6" : AiModel.Trim(),
    };

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    /// <summary>Bozuk içerikte null döner; çağıran varsayılana geçer.</summary>
    public static PetSettings? FromJson(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<PetSettings>(json, Json)?.Sanitized();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static string CleanName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var cleaned = string.Concat(value.Where(c => !char.IsControl(c))).Trim();
        return cleaned.Length > MaxNameLength ? cleaned[..MaxNameLength].Trim() : cleaned;
    }

    private static double Clamp(double value, double min, double max, double fallback) =>
        double.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
}
