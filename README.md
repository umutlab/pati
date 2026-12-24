# Pati

[![CI](https://github.com/umutlab/pati/actions/workflows/ci.yml/badge.svg)](https://github.com/umutlab/pati/actions/workflows/ci.yml)

Windows görev çubuğunda yaşayan, müzikte dans eden ve seninle konuşan masaüstü evcil hayvanı.

![Kedi, köpek, tavşan, penguen ve ejderha görev çubuğunun üstünde](docs/banner.png)

## Neler yapar?

- **Gezer:** Görev çubuğunun üstünde yürür, koşar, oturur, uyur. Görev çubuğun otomatik gizleniyorsa onunla birlikte inip çıkar.
- **Ekran değiştirir:** Birden fazla ekranın varsa aralarında zıplar. İstemediğin ekranı ayarlardan kapatabilirsin.
- **Fareni izler:** Gözleri hep farededir, istersen peşinden de koşar.
- **Dans eder:** Bilgisayarda çalan müziğin ritmini yakalar, etrafında notalar uçuşur.
- **Konuşur:** Üstüne tıkla ve yaz; hem yazıyla hem sesle cevap verir.
- **Oynar:** Tutup fırlatabilir, fareyi üstünde gezdirerek sevebilirsin.

Beş hayvan var: kedi, köpek, tavşan, penguen ve ejderha.

## Kurulum

1. [Releases](https://github.com/umutlab/pati/releases/latest) sayfasından `Pati-Setup-x.y.z.exe` dosyasını indir ve çalıştır. Yönetici izni gerekmez.
2. Windows "bilinmeyen yayıncı" uyarısı gösterebilir, çünkü dosya ücretli bir sertifikayla imzalanmadı. **Ek bilgi > Yine de çalıştır** ile devam edebilirsin. İndirdiğin dosyayı doğrulamak istersen yanındaki `.sha256` dosyasıyla karşılaştır.

Windows 10 (2004) ve üstü, 64 bit gerekir. Sesli konuşma için Windows'un Türkçe sesi kurulu olmalıdır; yoksa Pati yalnızca yazıyla konuşur.

## Yapay zekâ ile sohbet (isteğe bağlı)

Pati ilk kurulduğunda hazır cevaplarla, internetsiz konuşur. Gerçek sohbet için **Ayarlar > Sohbet** bölümüne kendi Anthropic API anahtarını girebilirsin. Kullanım ücreti senin API hesabından kesilir.

Varsayılan model Claude Opus 5.6, Anthropic tarafında 30 günlük veri saklama gerektirir. Hesabın buna izin vermiyorsa istek reddedilir.

## Gizlilik

- Mikrofon kullanılmaz. Ritim için bilgisayardan çıkan ses anlık ölçülür; kaydedilmez ve hiçbir yere gönderilmez.
- Çalan şarkının adı yalnızca bilgisayarında kullanılır.
- Kullanım verisi toplanmaz. Yapay zekâ kapalıyken uygulama internete bağlanmaz.
- Yapay zekâ açıkken yazdığın mesajlar, hayvanın adı ve türü ile senin adın Anthropic'e gönderilir. Sohbet geçmişi diske yazılmaz.
- API anahtarı Windows hesabınla şifrelenip (DPAPI) `%APPDATA%\Pati` klasöründe saklanır.

## Kaynaktan derleme

[.NET 10 SDK](https://dotnet.microsoft.com/download) ve kurulum dosyası için [Inno Setup 6](https://jrsoftware.org/isinfo.php) gerekir.

```powershell
dotnet run --project src/Pati.App
./build.ps1 -Version 1.0.0
```

| Klasör | İçerik |
| --- | --- |
| `src/Pati.Core` | Davranış, fizik, ritim ve çevrimdışı sohbet. Windows'a bağımlı değildir. |
| `src/Pati.App` | WPF arayüzü, çizimler, ses ve Windows entegrasyonu |
| `tests` | Birim ve pencere testleri |
| `tools/Pati.ArtSheet` | Bu sayfadaki görseli ve uygulama ikonunu çizim kodundan üretir |

Yeni hayvan eklemek için `PetSpecies`, `Palette` ve `PetPainter` dosyalarına bak. Hata bildirimi ve katkılar memnuniyetle karşılanır.

## English

Pati is an open-source desktop pet for Windows. It walks on your taskbar, moves between monitors, follows your mouse, dances to the music you play and talks back in Turkish. Chat works offline by default; you can optionally add your own Anthropic API key. The interface is in Turkish.

## Lisans

[MIT](LICENSE)
