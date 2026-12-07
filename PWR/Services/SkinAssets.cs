using System.IO;
using System.Windows.Media.Imaging;

namespace PWR.Services;

/// <summary>Loads shared skin graphics from the installed game folders.</summary>
public static class SkinAssets
{
    public static BitmapSource? OptionsScreen { get; } = Load("Backgrounds", "Options.png");
    public static BitmapSource? TitleScreen { get; } = Load("Backgrounds", "Title_Screen.png");
    public static BitmapSource? MediumNormal { get; } = Load("Buttons", "PWR_Button_Medium_Unselected.png");
    public static BitmapSource? MediumHover { get; } = Load("Buttons", "PWR_Button_Medium_Hover.png");
    public static BitmapSource? MediumSelected { get; } = Load("Buttons", "PWR_Button_Medium_Selected.png");
    public static BitmapSource? MediumDisabled { get; } = Load("Buttons", "PWR_Button_Medium_Disabled.png");

    private static BitmapSource? Load(string folder, string name)
    {
        var path = Path.Combine(GamePaths.Skins, folder, name);
        try
        {
            if (!File.Exists(path)) return null;
            using var stream = File.OpenRead(path);
            var image = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            image.Freeze();
            return image;
        }
        catch (Exception ex)
        {
            new DiagnosticLog().Write("Unable to load skin graphic: " + name, ex);
            return null;
        }
    }
}
