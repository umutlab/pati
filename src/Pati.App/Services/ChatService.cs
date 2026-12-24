using System.Net.Http;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Beta.Messages;
using Pati.Core;

namespace Pati.App.Services;

/// <summary>Sohbet: varsayılan olarak çevrimdışı, kullanıcı anahtar girip açtıysa Claude ile.</summary>
internal sealed class ChatService(SettingsStore store, OfflineChat offline)
{
    public const int MaxMessageLength = 500;
    private const int MaxRemembered = 20;

    // Yalnızca bellekte; uygulama kapanınca unutulur.
    private readonly List<(bool FromUser, string Text)> _history = [];

    public async Task<ChatReply> ReplyAsync(string message, ChatContext context, CancellationToken cancel)
    {
        if (message.Length > MaxMessageLength) message = message[..MaxMessageLength];
        if (offline.TryLocal(message, context) is { } local) return local;

        if (!store.Current.UseAi || store.ReadApiKey() is not { Length: > 0 } key)
            return offline.Reply(message, context);

        try
        {
            var text = await AskClaudeAsync(key, message, context, cancel);
            if (text.Length == 0) return new("Bu konuda konuşmasam daha iyi. Başka bir şey anlatsana!");
            _history.Add((true, message));
            _history.Add((false, text));
            if (_history.Count > MaxRemembered) _history.RemoveRange(0, _history.Count - MaxRemembered);
            return new(text);
        }
        catch (AnthropicUnauthorizedException)
        {
            return new("API anahtarım çalışmıyor. Ayarlar > Sohbet bölümünden kontrol eder misin?");
        }
        catch (AnthropicRateLimitException)
        {
            return new("Çok hızlı konuştuk, biraz soluklanayım. Bir dakika sonra yine yaz!");
        }
        catch (AnthropicApiException)
        {
            return new("Yapay zekâ servisi isteğimi kabul etmedi. Hesabındaki krediyi ve ayarlardaki modeli kontrol eder misin?");
        }
        catch (Exception e) when (e is AnthropicException or HttpRequestException or TaskCanceledException && !cancel.IsCancellationRequested)
        {
            return new("İnternete ulaşamadım ama buradayım! " + offline.Reply(message, context).Text);
        }
    }

    private async Task<string> AskClaudeAsync(string key, string message, ChatContext context, CancellationToken cancel)
    {
        // Adres sabit: başka bir araç için ayarlanmış ANTHROPIC_BASE_URL anahtarı başka sunucuya yönlendirmesin.
        using var client = new AnthropicClient { ApiKey = key, BaseUrl = "https://api.anthropic.com", Timeout = TimeSpan.FromSeconds(40), MaxRetries = 1 };
        var messages = new List<BetaMessageParam>();
        foreach (var (fromUser, text) in _history)
            messages.Add(fromUser ? new BetaUserMessageParam { Content = text } : new BetaAssistantMessageParam { Content = text });
        messages.Add(new BetaUserMessageParam { Content = message });

        var response = await client.Beta.Messages.Create(new MessageCreateParams
        {
            Model = store.Current.AiModel,
            MaxTokens = 4000,
            System = Persona(context),
            OutputConfig = new BetaOutputConfig { Effort = Effort.Low },
            // Güvenlik filtresi isteği geri çevirirse aynı çağrıda önerilen modele geçilir.
            Betas = ["server-side-fallback-2026-07-01"],
            Fallbacks = new Default(),
            Messages = messages,
        }, cancel);

        if (response.StopReason == "refusal") return "";
        return string.Concat(response.Content.Select(b => b.Value).OfType<BetaTextBlock>().Select(b => b.Text)).Trim();
    }

    private static string Persona(ChatContext context)
    {
        var species = context.Species switch
        {
            PetSpecies.Cat => "kedi",
            PetSpecies.Dog => "köpek",
            PetSpecies.Rabbit => "tavşan",
            PetSpecies.Penguin => "penguen",
            _ => "küçük ejderha",
        };
        var user = context.UserName.Length > 0 ? $"Arkadaşının adı {context.UserName}." : "Arkadaşının adını henüz bilmiyorsun.";
        return $"""
            Sen {context.PetName} adında, kullanıcının bilgisayar ekranında yaşayan sevimli bir {species} karakterisin. {user}
            Görev çubuğunda gezer, fareyi kovalar, müzikte dans edersin.
            Cevapların küçük bir konuşma balonunda gösterilir ve sesli okunur: bir ya da iki kısa cümleyle, düz metinle yaz; emoji, liste ve biçimlendirme kullanma.
            Sıcak, meraklı ve biraz muzip ol. Kullanıcı hangi dilde yazarsa o dilde cevap ver.
            Bir soru sorulursa gerçekten yardımcı ol; bilmediğin şeyi uydurma. Yapay zekâ olup olmadığın içtenlikle sorulursa dürüst ol.
            Kullanıcı zor durumda ya da tehlikedeyse oyunu bırak, ciddiyetle destek ol ve Türkiye'de 112'yi veya güvendiği birini aramasını öner.
            """;
    }
}
