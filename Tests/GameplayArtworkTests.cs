using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Services;

namespace PWR.Tests;

[TestClass]
public sealed class GameplayArtworkTests
{
    private static BitmapSource Solid(Color color)
    {
        byte[] pixels = [color.B, color.G, color.R, color.A];
        var image = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, pixels, 4);
        image.Freeze();
        return image;
    }

    private static Color Pixel(ImageSource image, int x, int y)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
            dc.DrawImage(image, new Rect(0, 0, 300, 300));
        var result = new RenderTargetBitmap(300, 300, 96, 96, PixelFormats.Pbgra32);
        result.Render(visual);
        var bytes = new byte[4];
        result.CopyPixels(new Int32Rect(x, y, 1, 1), bytes, 4, 0);
        return Color.FromArgb(bytes[3], bytes[2], bytes[1], bytes[0]);
    }

    [STATestMethod]
    public void MissingPortraitFitsInsideCompanyBackdropInsteadOfCoveringIt()
    {
        var backdrop = Solid(Colors.Red);
        var missing = Solid(Colors.Blue);
        var card = GameplayArtwork.WorkerCard(null, backdrop, missing, Solid(Colors.Green))!;
        Assert.AreEqual(300d, card.Width);
        Assert.AreEqual(300d, card.Height);
        Assert.AreEqual(Colors.Red, Pixel(card, 10, 10));
        Assert.AreEqual(Colors.Blue, Pixel(card, 150, 150));
        Assert.AreEqual(Colors.Red, Pixel(card, 290, 290));
    }

    [STATestMethod]
    public void RosterForegroundPreservesTransparentBorderForItsBackdrop()
    {
        var real = Solid(Colors.Green);
        var missing = Solid(Colors.Blue);
        Assert.AreSame(real, GameplayArtwork.WorkerPortraitLayer(real, missing));
        var layer = GameplayArtwork.WorkerPortraitLayer(null, missing)!;
        Assert.AreEqual(300d, layer.Width);
        Assert.AreEqual(300d, layer.Height);
        Assert.AreEqual((byte)0, Pixel(layer, 10, 10).A);
        Assert.AreEqual(Colors.Blue, Pixel(layer, 150, 150));
    }

    [STATestMethod]
    public void MissingBackdropPreservesRealWorkerAndNeutralFrame()
    {
        var portraitPixels = new byte[300 * 300 * 4];
        int center = (150 * 300 + 150) * 4;
        portraitPixels[center + 1] = 255;
        portraitPixels[center + 3] = 255;
        var real = BitmapSource.Create(300, 300, 96, 96, PixelFormats.Bgra32, null,
            portraitPixels, 300 * 4);
        real.Freeze();
        var card = GameplayArtwork.WorkerCard(real, null, Solid(Colors.Blue), Solid(Colors.Red))!;
        Assert.AreEqual(Colors.Red, Pixel(card, 10, 10));
        Assert.AreEqual(Colors.Lime, Pixel(card, 150, 150));
        var bothMissing = GameplayArtwork.WorkerCard(null, null, Solid(Colors.Blue), Solid(Colors.Red))!;
        Assert.AreEqual(Colors.Red, Pixel(bothMissing, 290, 290));
        Assert.AreEqual(Colors.Blue, Pixel(bothMissing, 150, 150));
    }

    [STATestMethod]
    public void DedicatedSkinFallbacksHaveTheIntendedShapes()
    {
        Assert.IsNotNull(SkinAssets.NoPicture);
        Assert.IsNotNull(SkinAssets.NoBackdrop);
        Assert.IsNotNull(SkinAssets.NoPictureBelt);
        Assert.AreEqual(SkinAssets.NoPicture!.PixelWidth, SkinAssets.NoPicture.PixelHeight);
        Assert.AreEqual(SkinAssets.NoBackdrop!.PixelWidth, SkinAssets.NoBackdrop.PixelHeight);
        Assert.AreEqual(2d, (double)SkinAssets.NoPictureBelt!.PixelWidth / SkinAssets.NoPictureBelt.PixelHeight, 0.001);
        var missingBelt = OfficeCreativeService.LoadBeltPicture(null, null) as BitmapSource;
        Assert.IsNotNull(missingBelt);
        Assert.AreEqual(2d, (double)missingBelt.PixelWidth / missingBelt.PixelHeight, 0.001);
        var nonexistent = OfficeCreativeService.LoadBeltPicture(null, Guid.NewGuid() + ".png") as BitmapSource;
        Assert.IsNotNull(nonexistent);
        Assert.AreEqual(2d, (double)nonexistent.PixelWidth / nonexistent.PixelHeight, 0.001);
        Assert.IsNotNull(SkinAssets.NoLogo);
    }

    [STATestMethod]
    public void AbsentOrUnreadableBackdropUsesNeutralSkinCard()
    {
        string root = Path.Combine(Path.GetTempPath(), "pwr-artwork-" + Guid.NewGuid().ToString("N"));
        try
        {
            var pictures = new PicturePack(root, "ArtworkTest");
            var missing = pictures.LoadBackdrop("DNA");
            Assert.IsNotNull(missing);
            Directory.CreateDirectory(pictures.DirectoryFor("Logo_Backdrops"));
            var path = Path.Combine(pictures.DirectoryFor("Logo_Backdrops"), "DNA_backdrop.png");
            File.WriteAllText(path, "not a readable image");
            var corrupt = pictures.LoadBackdrop("DNA");
            Assert.IsNotNull(corrupt);
            Assert.AreEqual(missing.PixelWidth, corrupt.PixelWidth);
            Assert.AreEqual(missing.PixelHeight, corrupt.PixelHeight);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(Solid(Colors.Red)));
            using (var file = File.Create(path)) encoder.Save(file);
            var valid = pictures.LoadBackdrop("DNA");
            Assert.IsNotNull(valid);
            Assert.AreEqual(1, valid.PixelWidth, "A valid real company backdrop must not be replaced.");
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }
}
