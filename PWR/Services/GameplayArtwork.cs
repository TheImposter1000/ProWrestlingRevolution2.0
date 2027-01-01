using System.Windows;
using System.Windows.Media;

namespace PWR.Services;

/// <summary>Presentation-only fallbacks for existing artwork slots.
/// The real portrait retains its existing full-card transparency and placement.
/// A missing portrait is opaque, so it must be inset into the backdrop's photo window.</summary>
internal static class GameplayArtwork
{
    private const int CardSize = 300;
    private const int PhotoSize = 200;
    private static readonly Rect CardBounds = new(0, 0, CardSize, CardSize);
    private static readonly Rect PhotoBounds = new((CardSize - PhotoSize) / 2, (CardSize - PhotoSize) / 2, PhotoSize, PhotoSize);

    // Office Roster renders the background and foreground as separate image layers.
    internal static ImageSource? WorkerPortraitLayer(ImageSource? portrait) =>
        portrait ?? WorkerPortraitLayer(null, SkinAssets.NoPicture);

    internal static ImageSource? WorkerPortraitLayer(ImageSource? portrait, ImageSource? missingPortrait)
    {
        if (portrait is not null || missingPortrait is null) return portrait;
        return Render(dc => DrawFitted(dc, missingPortrait, PhotoBounds, cover: false));
    }

    // Other gameplay cards use the exact same layers in a single frozen image.
    internal static ImageSource? WorkerCard(ImageSource? portrait, ImageSource? backdrop) =>
        WorkerCard(portrait, backdrop, portrait is null ? SkinAssets.NoPicture : null,
            backdrop is null ? SkinAssets.NoBackdrop : null);

    internal static ImageSource? WorkerCard(ImageSource? portrait, ImageSource? backdrop,
        ImageSource? missingPortrait, ImageSource? missingBackdrop)
    {
        backdrop ??= missingBackdrop;
        if (backdrop is null) return portrait ?? missingPortrait;
        if (portrait is null && missingPortrait is null) return backdrop;

        return Render(dc =>
        {
            DrawFitted(dc, backdrop, CardBounds, cover: true);
            if (portrait is not null)
                DrawFitted(dc, portrait, CardBounds, cover: false);
            else if (missingPortrait is not null)
                DrawFitted(dc, missingPortrait, PhotoBounds, cover: false);
        });
    }

    private static ImageSource Render(Action<DrawingContext> draw)
    {
        // Keep the 300px transparent canvas even for the inset foreground.
        // Frozen drawings are usable by the UI after a background save read.
        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            dc.DrawRectangle(Brushes.Transparent, null, CardBounds);
            draw(dc);
        }
        group.Freeze();
        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }

    private static void DrawFitted(DrawingContext dc, ImageSource image, Rect bounds, bool cover)
    {
        if (image.Width <= 0 || image.Height <= 0) return;
        var scale = cover ? Math.Max(bounds.Width / image.Width, bounds.Height / image.Height)
                          : Math.Min(bounds.Width / image.Width, bounds.Height / image.Height);
        var width = image.Width * scale;
        var height = image.Height * scale;
        dc.PushClip(new RectangleGeometry(bounds));
        dc.DrawImage(image, new Rect(bounds.X + (bounds.Width - width) / 2,
            bounds.Y + (bounds.Height - height) / 2, width, height));
        dc.Pop();
    }
}
