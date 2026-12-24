using System.IO;
using System.Text;
using Pati.App.Services;
using Pati.Core;

namespace Pati.App.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "pati-test-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void KeyIsEncryptedOnDiskAndRoundTrips()
    {
        const string key = "ornek-anahtar-gercek-degil";
        var store = new SettingsStore(_folder);
        Assert.True(store.SetApiKey("  " + key + "\n"));
        Assert.Equal(key, new SettingsStore(_folder).ReadApiKey());
        foreach (var file in Directory.GetFiles(_folder))
            Assert.DoesNotContain(key, Encoding.UTF8.GetString(File.ReadAllBytes(file)));

        Assert.True(store.SetApiKey(null));
        Assert.False(store.HasApiKey);
        Assert.Null(store.ReadApiKey());
    }

    [Fact]
    public void DamagedKeyIsIgnored()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllBytes(Path.Combine(_folder, "apikey.bin"), [1, 2, 3]);
        var store = new SettingsStore(_folder);
        Assert.Null(store.ReadApiKey());
        Assert.True(store.IsKeyUnreadable);
    }

    [Fact]
    public void BrokenSettingsFallBackAndAreKeptAside()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(Path.Combine(_folder, "settings.json"), "{yarım");
        var store = new SettingsStore(_folder);
        Assert.Equal("Pati", store.Current.PetName);
        Assert.True(File.Exists(Path.Combine(_folder, "settings.json.bozuk")));

        store.Update(s => s with { PetName = "Boncuk" });
        Assert.Equal("Boncuk", new SettingsStore(_folder).Current.PetName);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }
}
