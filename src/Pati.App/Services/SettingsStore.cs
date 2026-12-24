using System.IO;
using System.Security.Cryptography;
using System.Text;
using Pati.Core;

namespace Pati.App.Services;

/// <summary>Ayarları %APPDATA%\Pati altında, API anahtarını DPAPI ile şifreli saklar.</summary>
internal sealed class SettingsStore
{
    private static readonly byte[] Entropy = "Pati.ApiKey.v1"u8.ToArray();
    private readonly string _folder;

    public SettingsStore(string? folder = null)
    {
        _folder = folder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Pati");
        Current = Load();
        HasApiKey = File.Exists(KeyFile);
    }

    public PetSettings Current { get; private set; }

    public bool HasApiKey { get; private set; }

    /// <summary>Dosya var ama açılamıyor: Windows parolası sıfırlanmış ya da dosya bozulmuş olabilir.</summary>
    public bool IsKeyUnreadable => HasApiKey && ReadApiKey() is null;

    public event Action<PetSettings>? Changed;

    private string SettingsFile => Path.Combine(_folder, "settings.json");
    private string KeyFile => Path.Combine(_folder, "apikey.bin");

    public void Update(Func<PetSettings, PetSettings> change)
    {
        var next = change(Current).Sanitized();
        if (next == Current) return;
        Current = next;
        Save();
        Changed?.Invoke(next);
    }

    /// <summary>Kaydedilemezse false döner; arayüz bunu kullanıcıya söyler.</summary>
    public bool SetApiKey(string? key)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                File.Delete(KeyFile);
                HasApiKey = false;
                return true;
            }
            Directory.CreateDirectory(_folder);
            var secret = ProtectedData.Protect(Encoding.UTF8.GetBytes(key.Trim()), Entropy, DataProtectionScope.CurrentUser);
            WriteAtomically(KeyFile, secret);
            HasApiKey = true;
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or CryptographicException)
        {
            return false;
        }
    }

    public string? ReadApiKey()
    {
        try
        {
            return File.Exists(KeyFile)
                ? Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(KeyFile), Entropy, DataProtectionScope.CurrentUser))
                : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or CryptographicException)
        {
            return null;
        }
    }

    private PetSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsFile)) return new PetSettings();
            if (PetSettings.FromJson(File.ReadAllText(SettingsFile)) is { } settings) return settings;
            // Bozuk dosyayı ezmeden önce kenara koy.
            File.Move(SettingsFile, SettingsFile + ".bozuk", overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
        return new PetSettings();
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(_folder);
            WriteAtomically(SettingsFile, Encoding.UTF8.GetBytes(Current.ToJson()));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Disk dolu ya da kilitli: ayar bu oturumda geçerli kalır, sonraki değişiklikte yeniden denenir.
        }
    }

    private static void WriteAtomically(string file, byte[] content)
    {
        var temporary = file + ".tmp";
        File.WriteAllBytes(temporary, content);
        File.Move(temporary, file, overwrite: true);
    }
}
