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
    // Existing universal PWR field-pack controls. Keep the glyphs at their
    // original size and render field borders natively for variable widths.
    public static BitmapSource? DropdownGlyph { get; } = Load("Buttons", "PWR_DropdownGlyph.png");
    public static BitmapSource? IncrementGlyph { get; } = Load("Buttons", "PWR_IncrementGlyph.png");
    public static BitmapSource? DecrementGlyph { get; } = Load("Buttons", "PWR_DecrementGlyph.png");

    public static BitmapSource? NavigationSidebar { get; } = Load("SideBars", "TitleScreen.png");
    public static BitmapSource? NavigationSidebarBack { get; } = Load("SideBars", "TitleScreen__Alt.png");
    public static BitmapSource? NavigationTopBar { get; } = Load("TopBars", "TitleScreen.png");
    public static BitmapSource? NavigationLowerBar { get; } = Load("LowerBars", "TitleScreen.png");
    public static BitmapSource? DatabaseEditor { get; } = Load("Backgrounds", "Database_Editor.png");
    public static BitmapSource? WorkerEditor { get; } = Load("Backgrounds", "Worker_Editor.png");
    // Optional user-supplied full-resolution PNG designs. Both editors also
    // provide a vector panel fallback when these files are not installed.
    public static BitmapSource? WorkerSkillsBackground { get; } =
        Load("Backgrounds", "Worker_Skills.png");
    public static BitmapSource? WorkerPopularityBackground { get; } =
        Load("Backgrounds", "Worker_Popularity.png");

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
