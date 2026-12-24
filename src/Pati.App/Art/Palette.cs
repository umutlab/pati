using System.Windows.Media;
using Pati.Core;

namespace Pati.App.Art;

/// <summary>Bir türün renkleri. Line, kontur; Shade, arkada kalan uzuvlar içindir.</summary>
internal sealed record Palette(Brush Main, Brush Shade, Brush Light, Brush Accent, Brush Line, Color LineColor)
{
    private static readonly Dictionary<PetSpecies, Palette> All = new()
    {
        [PetSpecies.Cat] = Make("#F6A65B", "#DD8640", "#FFF1DF", "#F58FA0", "#5A3422"),
        [PetSpecies.Dog] = Make("#EBC9A0", "#CFA777", "#FFF8EE", "#9A6240", "#4E3426"),
        [PetSpecies.Rabbit] = Make("#F1ECF7", "#D3C9E2", "#FFFFFF", "#F7A9BF", "#5B4E70"),
        [PetSpecies.Penguin] = Make("#3F5878", "#2C405B", "#FFFFFF", "#FFB03A", "#1E2B40"),
        [PetSpecies.Dragon] = Make("#5FC9A6", "#3FA585", "#FFF0BF", "#FF8A5C", "#1F5248"),
    };

    public static Palette For(PetSpecies species) => All[species];

    public static SolidColorBrush Solid(string hex, double opacity = 1)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)) { Opacity = opacity };
        brush.Freeze();
        return brush;
    }

    private static Palette Make(string main, string shade, string light, string accent, string line) =>
        new(Solid(main), Solid(shade), Solid(light), Solid(accent), Solid(line), (Color)ColorConverter.ConvertFromString(line));
}
