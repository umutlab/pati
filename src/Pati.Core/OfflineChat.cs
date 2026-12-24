using System.Globalization;
using System.Text.RegularExpressions;

namespace Pati.Core;

public sealed record ChatContext(PetSpecies Species, string PetName, string UserName, string? Song);

public sealed record ChatReply(string Text, string? LearnedUserName = null);

/// <summary>İnternetsiz sohbet: niyet eşleştirir, son söylediklerini tekrar etmez.</summary>
public sealed partial class OfflineChat(Random rng, Func<DateTime> now)
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private readonly Queue<string> _recent = new();

    private sealed record Intent(string[] Phrases, string[] Replies);

    private static readonly Intent Crisis =
        new(["intihar", "olmek istiyorum", "kendime zarar", "yasamak istemiyorum", "canima kiy"],
            ["Bunu bana yazdığına sevindim ama ben küçük bir masaüstü hayvanıyım, sana gerçek bir insan lazım. Tehlikedeysen hemen 112'yi ara ya da güvendiğin birine şimdi haber ver, olur mu?"]);

    // Sıra önemlidir: özel niyetler genel olanlardan önce gelir. Kalıplar normalize edilmiş yazılır.
    private static readonly Intent[] Intents =
    [
        new(["nasilsin", "naber", "ne haber", "iyi misin", "keyfin nasil"],
            ["Harikayım! Bugün görev çubuğunu baştan sona turladım. Sen nasılsın?",
             "Karnım tok, keyfim yerinde. Senden ne haber?",
             "Sen yazınca daha iyi oldum. Günün nasıl geçiyor?"]),
        new(["seni seviyorum", "cok tatlisin", "tatlisin", "seni cok sev", "cok sirinsin", "aferin"],
            ["Ben de seni seviyorum! Şu an kuyruğum kendi kendine sallanıyor.",
             "Hey, utandırma beni! Ama devam et, hoşuma gidiyor.",
             "Sen de benim en sevdiğim insansın."]),
        new(["uzgunum", "kotuyum", "moralim bozuk", "mutsuz", "agliyorum", "canim sikkin", "cok yoruldum", "yorgunum"],
            ["Buradayım, gitmiyorum. Anlatmak ister misin?",
             "Zor bir gün olmuş. Bir bardak su iç, omuzlarını gevşet, ben yanında oturuyorum.",
             "Üzülmene üzüldüm. Biraz ara verelim mi, sadece beş dakika?"]),
        new(["sikildim", "canim sikiliyor", "ne yapsam"],
            ["Beni tutup fırlatmayı dene, ikimiz de eğleniriz!",
             "Bir şarkı aç, sana dans edeyim.",
             "Kısa bir yürüyüşe ne dersin? Ben burayı beklerim."]),
        new(["mutluyum", "iyiyim", "harikayim", "super hissediyorum", "keyfim yerinde"],
            ["İşte bunu duymak istiyordum!", "Süper! Bu enerjiyle bir tur koşarım.", "Sen iyiysen ben de iyiyim."]),
        new(["saka yap", "fikra", "beni guldur", "espri yap", "bir saka"],
            ["Bilgisayar neden doktora gitmiş? Çünkü virüs kapmış!",
             "Klavye neden hiç uyumaz? Çünkü iki tane Shift'i var!",
             "Fare neden peynir istemedi? Çünkü zaten çok tıklandı, midesi doldu.",
             "Programcı neden gözlük takar? Çünkü C'yi göremiyor!"]),
        new(["dans et", "dans eder", "oyna bakalim"],
            ["Müziği aç, gerisini bana bırak!", "Bir şarkı çal, ritmi yakalayayım."]),
        new(["aciktin mi", "ac misin", "mama", "yemek ister", "ne yersin"],
            ["Her zaman biraz açım. {food} varsa hayır demem!", "{food} mi dedin? Kulaklarım dikildi!"]),
        new(["uyu", "uykun var mi", "iyi geceler", "yatiyorum"],
            ["İyi geceler! Rüyanda beni gör.", "Tatlı rüyalar. Ben nöbetteyim, yani birazdan ben de uyurum."]),
        new(["gorusuruz", "hosca kal", "hoscakal", "bay bay", "kendine iyi bak"],
            ["Görüşürüz! Ben hep buradayım.", "Kendine iyi bak, çabuk dön!"]),
        new(["tesekkur", "sag ol", "sagol", "eyvallah"],
            ["Ne demek, her zaman!", "Rica ederim! Karşılığında biraz sevilsem fena olmaz."]),
        new(["ne yapabilirsin", "neler yapabilirsin", "yardim", "ne ise yararsin"],
            ["Ekranlarında gezerim, fareni kovalarım, müzikte dans ederim, seninle sohbet ederim. Üstümde fareyi gezdirirsen de mırıl mırıl olurum."]),
        new(["kimsin", "nesin", "hangi hayvan"],
            ["Ben {pet}! Bu masaüstünün {species}!", "{pet} derler bana. Ben görev çubuğunun en havalı {species}."]),
        new(["kac yasindasin", "yasin kac"],
            ["Bilgisayar yılıyla mı, hayvan yılıyla mı? İkisinde de çok gencim."]),
        new(["ders calis", "odev", "sinav", "is yapiyorum", "calisiyorum"],
            ["Hadi bakalım, 25 dakika odaklan, sonra birlikte mola verelim.", "Sen çalış, ben sessizce yanında otururum. Başarırsın!"]),
        new(["salak", "aptal", "gerizekali", "kotusun", "senden nefret"],
            ["Ayıp ama! Yine de küsmem, gel barışalım.", "Kalbim kırıldı. Küçük ama hassas bir kalbim var."]),
        new(["merhaba", "selam", "hey", "gunaydin", "iyi aksamlar", "iyi gunler", "meraba", "slm"],
            ["Selam {user}! Seni gördüğüme sevindim.", "Merhaba {user}! Bugün ne yapıyoruz?", "Hey {user}! Tam da seni bekliyordum."]),
    ];

    private static readonly string[] Unknown =
    [
        "Hmm, bunu tam anlayamadım ama seni dinliyorum.",
        "Bu biraz benim boyumu aştı. Başka türlü anlatır mısın?",
        "Kafamı yana eğdim, düşünüyorum... Biraz daha anlatsana!",
        "İlginç! Peki sen bu konuda ne hissediyorsun?",
        "Ben küçük bir hayvanım, her şeyi bilmem. Ama sohbeti severim!",
    ];

    public ChatReply Reply(string message, ChatContext context)
    {
        if (TryLocal(message, context) is { } local) return local;
        var text = TurkishText.Normalize(message);

        foreach (var intent in Intents)
            if (intent.Phrases.Any(p => HasPhrase(text, p)))
                return new(Fill(Pick(intent.Replies), context));

        return new(Fill(Pick(Unknown), context));
    }

    /// <summary>
    /// Cevabı kesin olan sorular (saat, tarih, şarkı, isimler) ve kriz mesajları.
    /// Yapay zekâ açıkken de önce buraya bakılır, böylece çalan şarkı dışarı gönderilmez.
    /// </summary>
    public ChatReply? TryLocal(string message, ChatContext context)
    {
        var text = TurkishText.Normalize(message);
        if (text.Length == 0) return new(Fill("Bir şey mi dedin? Kulağım sende.", context));

        if (NamePattern().Match(message) is { Success: true } match
            && PetSettings.CleanName(match.Groups["ad"].Value) is { Length: > 1 } name
            && !NotNames.Contains(TurkishText.Normalize(name)))
        {
            name = char.ToUpper(name[0], Turkish) + name[1..];
            return new($"Memnun oldum {name}! Adını hiç unutmayacağım.", name);
        }

        if (HasPhrase(text, "benim adim ne") || text.StartsWith("adim ne", StringComparison.Ordinal) || HasPhrase(text, "ben kimim"))
            return new(context.UserName.Length > 0
                ? $"Sen {context.UserName}! Unutur muyum hiç?"
                : "Daha söylemedin ki! \"Benim adım ...\" diye yaz, aklımda tutayım.");

        if (HasPhrase(text, "adin ne") || HasPhrase(text, "ismin ne"))
            return new(Fill("Benim adım {pet}! Senin adın ne?", context));

        if (HasPhrase(text, "saat kac"))
            return new($"Saat {now().ToString("HH:mm", Turkish)}.");

        if (HasPhrase(text, "bugun gunlerden") || HasPhrase(text, "ayin kaci") || HasPhrase(text, "tarih ne") || HasPhrase(text, "hangi gun"))
            return new($"Bugün {now().ToString("d MMMM yyyy, dddd", Turkish)}.");

        if (HasPhrase(text, "ne caliyor") || HasPhrase(text, "hangi sarki") || HasPhrase(text, "bu sarki"))
            return new(context.Song is { Length: > 0 } song
                ? $"Şu an \"{song}\" çalıyor. Zevkine bayıldım!"
                : "Şu an çalan bir şarkı göremiyorum. Bir tane açsana!");

        return Crisis.Phrases.Any(p => HasPhrase(text, p)) ? new(Crisis.Replies[0]) : null;
    }

    /// <summary>Hayvanın kendiliğinden söylediği söz.</summary>
    public string Chatter(ChatContext context)
    {
        var hour = now().Hour;
        string[] timed = hour switch
        {
            < 5 => ["Bu saatte hâlâ ayakta mısın? Gözlerim kapanıyor...", "Gece kuşu musun sen? Biraz uyusan?"],
            < 11 => ["Günaydın {user}! Kahvaltını yaptın mı?", "Yeni gün, yeni macera!"],
            < 14 => ["Öğle arası verdin mi? {food} hayal ediyorum da...", "Su içmeyi unutma!"],
            < 18 => ["Biraz esneyelim mi? Bak, böyle!", "Omuzlarını gevşet, dik otur. Ben de deniyorum."],
            < 22 => ["Akşam oldu, bugün nasıl geçti?", "Bugün güzel iş çıkardın."],
            _ => ["Yavaş yavaş uyku vakti geliyor...", "Gözlerini dinlendir, ekrandan biraz uzağa bak."],
        };
        string[] any =
        [
            "Şu pencerenin arkasında ne var acaba?", "Az önce bir piksel gördüm, yemin ederim kıpırdadı.",
            "Fareyi yakalarsam bana {food} verir misin?", "Beni biraz sever misin?",
            "Sana bakıyorum, bilgin olsun.", "Bugün de çok tatlıyım, değil mi?",
            "Bir şarkı açsan da dans etsek!", .. SpeciesLines(context.Species),
        ];
        return Fill(Pick(rng.NextDouble() < 0.35 ? timed : any), context);
    }

    public string Greeting(ChatContext context)
    {
        var hello = now().Hour switch
        {
            < 5 => "Gece gece geldim",
            < 11 => "Günaydın",
            < 18 => "Merhaba",
            _ => "İyi akşamlar",
        };
        return Fill($"{hello} {{user}}! Ben geldim!", context);
    }

    public string Petted(ChatContext context) => Fill(Pick(context.Species switch
    {
        PetSpecies.Cat => ["Mırrr...", "Mırıl mırıl... Tam orası!"],
        PetSpecies.Dog => ["Hav! Daha, daha!", "Kuyruğum durmuyor!"],
        PetSpecies.Rabbit => ["Hihi, kulaklarım gıdıklandı!", "Burnum kıpır kıpır oldu."],
        PetSpecies.Penguin => ["Vak! Çok sıcaksın!", "Buzlarım eridi."],
        _ => ["Dikkat, mutluluktan kıvılcım çıkarabilirim!", "Pulların arası... evet, tam orası!"],
    }), context);

    private static string[] SpeciesLines(PetSpecies species) => species switch
    {
        PetSpecies.Cat => ["Miyav! Masandaki bardağı devirsem mi?", "Klavyenin üstünde uyumak istiyorum.", "O imleç benim avım."],
        PetSpecies.Dog => ["Hav! Top var mı, top?", "Kapı mı çaldı? Hayır mı? Emin misin?", "Sen dünyanın en iyi insanısın!"],
        PetSpecies.Rabbit => ["Hop hop! Bugün rekor kıracağım.", "Bir havuç hayal ediyorum...", "Burnum bir şey kokluyor."],
        PetSpecies.Penguin => ["Burası biraz sıcak, fanı açsana.", "Karnımın üstünde kaymak için ideal bir çubuk bu.", "Smokinim nasıl duruyor?"],
        _ => ["Bugün hiçbir şeyi yakmadım, gurur duy!", "Hazinem nerede? Ha, sensin.", "Kanatlarım küçük ama hayallerim büyük."],
    };

    private string Fill(string template, ChatContext context)
    {
        var (species, food) = context.Species switch
        {
            PetSpecies.Cat => ("kedisiyim", "Balık"),
            PetSpecies.Dog => ("köpeğiyim", "Kemik"),
            PetSpecies.Rabbit => ("tavşanıyım", "Havuç"),
            PetSpecies.Penguin => ("pengueniyim", "Balık"),
            _ => ("ejderhasıyım", "Acı biber"),
        };
        return template
            .Replace("{pet}", context.PetName, StringComparison.Ordinal)
            .Replace("{species}", species, StringComparison.Ordinal)
            .Replace("{food}", template.StartsWith("{food}", StringComparison.Ordinal) ? food : food.ToLower(Turkish), StringComparison.Ordinal)
            .Replace(" {user}", context.UserName.Length > 0 ? " " + context.UserName : "", StringComparison.Ordinal);
    }

    private string Pick(string[] options)
    {
        var fresh = options.Where(o => !_recent.Contains(o)).ToArray();
        var pool = fresh.Length > 0 ? fresh : options;
        var choice = pool[rng.Next(pool.Length)];
        _recent.Enqueue(choice);
        if (_recent.Count > 6) _recent.Dequeue();
        return choice;
    }

    /// <summary>Kelime başından eşleşir: "mama" kalıbı "tamam aferin" içinde bulunmaz, "uyu" ise "uyuyalım"ı yakalar.</summary>
    private static bool HasPhrase(string text, string phrase) =>
        (" " + text).Contains(" " + phrase, StringComparison.Ordinal);

    private static readonly HashSet<string> NotNames = ["ne", "neydi", "nedir", "sence", "ney", "adim"];

    // "adım" aynı zamanda "basamak" demek: tek başına ancak bütün mesaj bir tanışmaysa isim sayılır.
    [GeneratedRegex(@"\b(?:benim\s+ad[ıi]m|[iİ]smim)\s+(?<ad>\p{L}{2,24})|^\s*(?:(?:selam|merhaba|hey)\W+)?ad[ıi]m\s+(?<ad>\p{L}{2,24})\W*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 200)]
    private static partial Regex NamePattern();
}
