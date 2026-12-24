using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Pati.App.Art;
using Pati.Core;

var output = args.Length > 0 ? args[0] : ".";
Directory.CreateDirectory(output);
var painter = new PetPainter();

PetPose Pose(PetSpecies species, PetAction action, double clock = 2.2, int facing = 1) =>
    new(species, action, clock, 0.4, facing, 0.3, 0.1, 0.5, 5.5, action == PetAction.Talk ? 0.8 : 0, 14);

BitmapSource Render(int width, int height, Action<DrawingContext> draw)
{
    var visual = new DrawingVisual();
    using (var dc = visual.RenderOpen()) draw(dc);
    var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
    bitmap.Render(visual);
    return bitmap;
}

byte[] Png(BitmapSource bitmap)
{
    var encoder = new PngBitmapEncoder();
    encoder.Frames.Add(BitmapFrame.Create(bitmap));
    using var stream = new MemoryStream();
    encoder.Save(stream);
    return stream.ToArray();
}

void At(DrawingContext dc, double x, double y, double scale, PetPose pose)
{
    dc.PushTransform(new TranslateTransform(x, y));
    dc.PushTransform(new ScaleTransform(scale, scale));
    painter.Draw(dc, pose);
    dc.Pop();
    dc.Pop();
}

var species = Enum.GetValues<PetSpecies>();
PetAction[] actions = [PetAction.Idle, PetAction.Walk, PetAction.Run, PetAction.Hop, PetAction.Drag, PetAction.Dance, PetAction.Talk, PetAction.Petted, PetAction.Sleep];

File.WriteAllBytes(Path.Combine(output, "sheet.png"), Png(Render(actions.Length * 170, species.Length * 180, dc =>
{
    dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0xBF, 0xD9, 0xE8)), null, new Rect(0, 0, 2000, 2000));
    for (var row = 0; row < species.Length; row++)
        for (var col = 0; col < actions.Length; col++)
            At(dc, col * 170 + 85, row * 180 + 168, 1, Pose(species[row], actions[col], 2.2 + col * 0.07));
})));

File.WriteAllBytes(Path.Combine(output, "banner.png"), Png(Render(1200, 320, dc =>
{
    dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(0xCF, 0xE6, 0xDF)), null, new Rect(0, 0, 1200, 320), 24, 24);
    dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x24, 0x33, 0x3B)), null, new Rect(0, 276, 1200, 44));
    PetAction[] show = [PetAction.Dance, PetAction.Run, PetAction.Petted, PetAction.Talk, PetAction.Dance];
    for (var i = 0; i < species.Length; i++) At(dc, 140 + i * 230, 274, 1.5, Pose(species[i], show[i]));
})));

// ICO: her boyut PNG olarak gömülür.
int[] sizes = [16, 24, 32, 48, 64, 128, 256];
var images = sizes.Select(size => Png(Render(size, size, dc =>
{
    var s = size / 128.0;
    dc.PushTransform(new ScaleTransform(s, s));
    dc.PushClip(new RectangleGeometry(new Rect(0, 0, 128, 128)));
    At(dc, 64, 189, 1.28, Pose(PetSpecies.Cat, PetAction.Idle) with { LookX = 0, LookY = 0 });
    dc.Pop();
    dc.Pop();
}))).ToArray();
using var ico = new BinaryWriter(File.Create(Path.Combine(output, "pati.ico")));
ico.Write((short)0);
ico.Write((short)1);
ico.Write((short)sizes.Length);
var offset = 6 + 16 * sizes.Length;
for (var i = 0; i < sizes.Length; i++)
{
    ico.Write((byte)(sizes[i] % 256));
    ico.Write((byte)(sizes[i] % 256));
    ico.Write((short)0);
    ico.Write((short)1);
    ico.Write((short)32);
    ico.Write(images[i].Length);
    ico.Write(offset);
    offset += images[i].Length;
}
foreach (var image in images) ico.Write(image);
File.WriteAllBytes(Path.Combine(output, "icon-256.png"), images[^1]);
