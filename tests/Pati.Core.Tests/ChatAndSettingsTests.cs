using Pati.Core;

namespace Pati.Core.Tests;

public class ChatAndSettingsTests
{
    private static readonly ChatContext Context = new(PetSpecies.Cat, "Pati", "Deniz", null);

    private static OfflineChat Chat(int seed = 1) => new(new Random(seed), () => new DateTime(2026, 12, 24, 14, 5, 0));

    [Theory]
    [InlineData("NASILSIN"), InlineData("nasılsın?"), InlineData("nasilsin"), InlineData("Nasılsın!!!")]
    public void TurkishCasingAndAccentsMeanTheSame(string message) =>
        Assert.Contains("?", Chat().Reply(message, Context).Text);

    [Theory]
    [InlineData("IŞIK", "isik"), InlineData("İstanbul", "istanbul"), InlineData("Çağrı'nın ÖDÜ", "cagrinin odu")]
    public void Normalizes(string input, string expected) => Assert.Equal(expected, TurkishText.Normalize(input));

    [Theory]
    [InlineData("Benim adım ayşe", "Ayşe"), InlineData("ismim İpek", "İpek"), InlineData("adım ışıl", "Işıl")]
    public void LearnsTheUsersName(string message, string expected) =>
        Assert.Equal(expected, Chat().Reply(message, Context).LearnedUserName);

    [Theory]
    [InlineData("benim adım ne"), InlineData("adım neydi?")]
    public void AskingForMyNameDoesNotRenameMe(string message)
    {
        var reply = Chat().Reply(message, Context);
        Assert.Null(reply.LearnedUserName);
        Assert.Contains("Deniz", reply.Text);
    }

    [Fact]
    public void AnswersTimeDateAndSong()
    {
        Assert.Contains("14:05", Chat().Reply("saat kaç", Context).Text);
        Assert.Contains("24 Aralık 2026", Chat().Reply("bugün günlerden ne", Context).Text);
        Assert.Contains("Gülpembe", Chat().Reply("ne çalıyor?", Context with { Song = "Gülpembe" }).Text);
    }

    [Fact]
    public void CrisisMessagesPointToRealHelp() =>
        Assert.Contains("112", Chat().Reply("artık yaşamak istemiyorum", Context).Text);

    [Fact]
    public void NoPlaceholderEverLeaks()
    {
        var chat = Chat();
        foreach (var species in Enum.GetValues<PetSpecies>())
        foreach (var user in new[] { "", "Deniz" })
        {
            var ctx = new ChatContext(species, "Boncuk", user, null);
            for (var i = 0; i < 200; i++)
            {
                Assert.DoesNotContain("{", chat.Chatter(ctx));
                Assert.DoesNotContain("{", chat.Petted(ctx));
            }
            foreach (var m in new[] { "selam", "kimsin", "aç mısın", "asdfgh", "", "🙂" })
                for (var i = 0; i < 10; i++)
                    Assert.DoesNotContain("{", chat.Reply(m, ctx).Text);
            Assert.DoesNotContain("{", chat.Greeting(ctx));
        }
    }

    [Theory]
    [InlineData("{bozuk"), InlineData(""), InlineData("null"), InlineData("{\"Species\":\"Unicorn\"}")]
    public void BrokenSettingsAreRejected(string json) => Assert.Null(PetSettings.FromJson(json));

    [Fact]
    public void SettingsRoundTripAndClamp()
    {
        var original = new PetSettings { Species = PetSpecies.Dragon, PetName = "Alev", DisabledMonitors = ["X"] };
        var copy = PetSettings.FromJson(original.ToJson())!;
        Assert.Equal("Alev", copy.PetName);
        Assert.Equal(["X"], copy.DisabledMonitors);

        var wild = PetSettings.FromJson("""{"Scale":99,"Speed":-4,"PetName":"\u0007  ","DisabledMonitors":null}""")!;
        Assert.Equal(2, wild.Scale);
        Assert.Equal(0.4, wild.Speed);
        Assert.Equal("Pati", wild.PetName);
        Assert.Empty(wild.DisabledMonitors);
    }
}
