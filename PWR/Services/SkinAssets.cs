using System.IO;
using System.Windows.Media.Imaging;

namespace PWR.Services;

/// <summary>Loads shared skin graphics from the installed game folders.</summary>
public static class SkinAssets
{
    public static BitmapSource? OptionsScreen { get; } = Load("Backgrounds", "Options.png");
    public static BitmapSource? TitleScreen { get; } = Load("Backgrounds", "Title_Screen.png");
    // Universal action-button graphics supplied by the skin owner.
    // These are read from the installed skin, never generated or overwritten.
    public static BitmapSource? ButtonNormal { get; } = Load("Buttons", "Button_Normal_Blank_300x44.png");
    public static BitmapSource? ButtonHover { get; } = Load("Buttons", "Button_Hover_Blank_300x44.png");
    public static BitmapSource? ButtonPressed { get; } = Load("Buttons", "Button_Pressed_Blank_300x44.png");
    public static BitmapSource? ButtonDisabled { get; } = Load("Buttons", "Button_Disabled_Blank_300x44.png");
    public static BitmapSource? MediumNormal { get; } = Load("Buttons", "PWR_Button_Medium_Unselected.png");
    public static BitmapSource? MediumHover { get; } = Load("Buttons", "PWR_Button_Medium_Hover.png");
    public static BitmapSource? MediumSelected { get; } = Load("Buttons", "PWR_Button_Medium_Selected.png");
    public static BitmapSource? MediumDisabled { get; } = Load("Buttons", "PWR_Button_Medium_Disabled.png");
    // Existing universal PWR field-pack controls. Keep the glyphs at their
    // original size and render field borders natively for variable widths.
    public static BitmapSource? DropdownGlyph { get; } = Load("Buttons", "PWR_DropdownGlyph.png");
    public static BitmapSource? IncrementGlyph { get; } = Load("Buttons", "PWR_IncrementGlyph.png");
    public static BitmapSource? DecrementGlyph { get; } = Load("Buttons", "PWR_DecrementGlyph.png");

    // Complete universal PWR FieldPack, preserved in its original Skins/Buttons directory.
    // Surfaces are nine-slice rendered by PwrFieldSurface to preserve pixel borders and corners.
    public static BitmapSource? TextFieldNormal { get; } = Load("Buttons", "PWR_TextField_Normal.png");
    public static BitmapSource? TextFieldFocused { get; } = Load("Buttons", "PWR_TextField_Focused.png");
    public static BitmapSource? TextFieldDisabled { get; } = Load("Buttons", "PWR_TextField_Disabled.png");
    public static BitmapSource? TextFieldReadonly { get; } = Load("Buttons", "PWR_TextField_Readonly.png");
    public static BitmapSource? MultilineNormal { get; } = Load("Buttons", "PWR_Multiline_Normal.png");
    public static BitmapSource? MultilineFocused { get; } = Load("Buttons", "PWR_Multiline_Focused.png");
    public static BitmapSource? DropdownNormal { get; } = Load("Buttons", "PWR_Dropdown_Normal.png");
    public static BitmapSource? DropdownFocused { get; } = Load("Buttons", "PWR_Dropdown_Focused.png");
    public static BitmapSource? DropdownDisabled { get; } = Load("Buttons", "PWR_Dropdown_Disabled.png");
    public static BitmapSource? NumberFieldNormal { get; } = Load("Buttons", "PWR_NumberField_Normal.png");
    public static BitmapSource? NumberFieldFocused { get; } = Load("Buttons", "PWR_NumberField_Focused.png");
    public static BitmapSource? NumberFieldDisabled { get; } = Load("Buttons", "PWR_NumberField_Disabled.png");
    public static BitmapSource? CheckboxUnchecked { get; } = Load("Buttons", "PWR_Checkbox_Unchecked.png");
    public static BitmapSource? CheckboxChecked { get; } = Load("Buttons", "PWR_Checkbox_Checked.png");
    public static BitmapSource? CheckboxDisabled { get; } = Load("Buttons", "PWR_Checkbox_Disabled.png");
    public static BitmapSource? CheckboxDisabledChecked { get; } = Load("Buttons", "PWR_Checkbox_DisabledChecked.png");
    public static BitmapSource? RadioUnselected { get; } = Load("Buttons", "PWR_Radio_Unselected.png");
    public static BitmapSource? RadioSelected { get; } = Load("Buttons", "PWR_Radio_Selected.png");

    public static BitmapSource? NavigationSidebar { get; } = Load("SideBars", "TitleScreen.png");
    public static BitmapSource? NavigationSidebarBack { get; } = Load("SideBars", "TitleScreen_Alt.png");
    public static BitmapSource? NavigationTopBar { get; } = Load("TopBars", "TitleScreen.png");
    public static BitmapSource? NavigationLowerBar { get; } = Load("LowerBars", "TitleScreen.png");
    public static BitmapSource? DatabaseEditor { get; } = Load("Backgrounds", "Database_Editor.png");
    public static BitmapSource? WorkerEditor { get; } = Load("Backgrounds", "Worker_Editor.png");
    // Optional user-supplied full-resolution PNG designs. Both editors also
    // provide a vector panel fallback when these files are not installed.
    public static BitmapSource? WorkerSkillsBackground { get; } =
        Load("Backgrounds", "Skill_Editor.png");
    public static BitmapSource? WorkerPopularityBackground { get; } =
        Load("Backgrounds", "Popularity_Editor.png");

    public static BitmapSource? WorkerBusinessSkillsBackground { get; } = Load("Backgrounds", "BusinessSkills_Editor.png");
    public static BitmapSource? WorkerHistoryBackground { get; } = Load("Backgrounds", "History_Editor.png");
    public static BitmapSource? WorkerAlterEgosBackground { get; } = Load("Backgrounds", "AlterEgo_Editor.png");
    public static BitmapSource? WorkerAttributesBackground { get; } = Load("Backgrounds", "Attributes_Editor.png");

    public static BitmapSource? Placeholder { get; } = Load("Graphics", "Placeholder.png");

    private static BitmapSource? Load(string folder, string name)
    {
        // FieldPack is part of the application, not an optional loose skin.
        // Loading its embedded original PNGs prevents an absent output-folder
        // copy from silently replacing the supplied art with a fallback border.
        if (folder == "Buttons" &&
            (name.StartsWith("PWR_TextField_", StringComparison.Ordinal) ||
             name.StartsWith("PWR_Dropdown_", StringComparison.Ordinal) ||
             name.StartsWith("PWR_NumberField_", StringComparison.Ordinal) ||
             name.StartsWith("PWR_Multiline_", StringComparison.Ordinal) ||
             name.StartsWith("PWR_Checkbox_", StringComparison.Ordinal) ||
             name.StartsWith("PWR_Radio_", StringComparison.Ordinal)))
        {
            try
            {
                var uri = new Uri("/PWR;component/Skins/Buttons/" + name,
                    UriKind.Relative);
                var embedded = new BitmapImage();
                embedded.BeginInit();
                embedded.UriSource = uri;
                embedded.CacheOption = BitmapCacheOption.OnLoad;
                embedded.EndInit();
                embedded.Freeze();
                return embedded;
            }
            catch (Exception ex)
            {
                new DiagnosticLog().Write("Unable to load embedded FieldPack graphic: " + name, ex);
            }
        }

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
