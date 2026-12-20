using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PWR.Resources;

/// <summary>
/// Renders the actual PWR FieldPack PNG surfaces without stretching their
/// rounded corners, one-pixel outline or fixed-width dropdown / number arrows.
/// Only the flat center sections expand or contract with the WPF control.
/// </summary>
public sealed class PwrFieldSurface : Decorator
{
    public static readonly DependencyProperty SkinProperty =
        DependencyProperty.Register(nameof(Skin), typeof(BitmapSource),
            typeof(PwrFieldSurface),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty RightSliceProperty =
        DependencyProperty.Register(nameof(RightSlice), typeof(double),
            typeof(PwrFieldSurface),
            new FrameworkPropertyMetadata(4d, FrameworkPropertyMetadataOptions.AffectsRender));

    public BitmapSource? Skin
    {
        get => (BitmapSource?)GetValue(SkinProperty);
        set => SetValue(SkinProperty, value);
    }

    /// <summary>
    /// Width of the unscaled right edge. Dropdown and numeric artwork includes
    /// its own arrow buttons; these must remain a fixed size when the field resizes.
    /// </summary>
    public double RightSlice
    {
        get => (double)GetValue(RightSliceProperty);
        set => SetValue(RightSliceProperty, value);
    }

    private sealed class SliceSet
    {
        public readonly Dictionary<(int Left, int Right), BitmapSource[]> Variants = new();
    }

    private static readonly Dictionary<BitmapSource, SliceSet> Cached = new();
    private static readonly object CacheLock = new();

    private static BitmapSource[] GetSlices(BitmapSource source, int left, int right)
    {
        lock (CacheLock)
        {
            if (!Cached.TryGetValue(source, out var cache))
                Cached[source] = cache = new SliceSet();
            if (cache.Variants.TryGetValue((left, right), out var slices))
                return slices;

            int top = 4;
            int bottom = 4;
            int centerWidth = source.PixelWidth - left - right;
            int centerHeight = source.PixelHeight - top - bottom;
            if (centerWidth < 1 || centerHeight < 1)
                throw new InvalidOperationException("The FieldPack image is too small to slice.");

            int[] xs = [0, left, source.PixelWidth - right];
            int[] ys = [0, top, source.PixelHeight - bottom];
            int[] widths = [left, centerWidth, right];
            int[] heights = [top, centerHeight, bottom];
            slices = new BitmapSource[9];
            for (int row = 0; row < 3; row++)
            for (int column = 0; column < 3; column++)
            {
                var cropped = new CroppedBitmap(source,
                    new Int32Rect(xs[column], ys[row], widths[column], heights[row]));
                cropped.Freeze();
                slices[row * 3 + column] = cropped;
            }
            cache.Variants[(left, right)] = slices;
            return slices;
        }
    }

    protected override void OnRender(DrawingContext context)
    {
        base.OnRender(context);
        double width = RenderSize.Width;
        double height = RenderSize.Height;
        if (width < 8d || height < 8d) return;

        if (Skin is not BitmapSource source)
        {
            context.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(17, 18, 22)),
                new Pen(new SolidColorBrush(Color.FromRgb(71, 73, 79)), 1d),
                new Rect(0.5d, 0.5d, width - 1d, height - 1d), 3d, 3d);
            return;
        }

        int left = 4;
        int right = Math.Clamp((int)Math.Round(RightSlice), 4, source.PixelWidth - 5);
        double destRight = Math.Min(right, width - left - 1);
        var pieces = GetSlices(source, left, right);

        double[] xs = [0, left, width - destRight];
        double[] ys = [0, 4d, height - 4d];
        double[] ws = [left, width - left - destRight, destRight];
        double[] hs = [4d, height - 8d, 4d];
        for (int row = 0; row < 3; row++)
        for (int column = 0; column < 3; column++)
        {
            if (ws[column] > 0 && hs[row] > 0)
                context.DrawImage(pieces[row * 3 + column],
                    new Rect(xs[column], ys[row], ws[column], hs[row]));
        }
    }
}
