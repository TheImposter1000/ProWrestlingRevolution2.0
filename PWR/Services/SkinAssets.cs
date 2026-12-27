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
    // Extended TextFields (360, 480, 600)
    public static BitmapSource? TextField360Normal => Load("Buttons", "PWR_TextField_Normal_360x32.png");
    public static BitmapSource? TextField360Focused => Load("Buttons", "PWR_TextField_Focused_360x32.png");
    public static BitmapSource? TextField360Disabled => Load("Buttons", "PWR_TextField_Disabled_360x32.png");
    public static BitmapSource? TextField360Readonly => Load("Buttons", "PWR_TextField_Readonly_360x32.png");
    public static BitmapSource? TextField480Normal => Load("Buttons", "PWR_TextField_Normal_480x32.png");
    public static BitmapSource? TextField480Focused => Load("Buttons", "PWR_TextField_Focused_480x32.png");
    public static BitmapSource? TextField480Disabled => Load("Buttons", "PWR_TextField_Disabled_480x32.png");
    public static BitmapSource? TextField480Readonly => Load("Buttons", "PWR_TextField_Readonly_480x32.png");
    public static BitmapSource? TextField600Normal => Load("Buttons", "PWR_TextField_Normal_600x32.png");
    public static BitmapSource? TextField600Focused => Load("Buttons", "PWR_TextField_Focused_600x32.png");
    public static BitmapSource? TextField600Disabled => Load("Buttons", "PWR_TextField_Disabled_600x32.png");
    public static BitmapSource? TextField600Readonly => Load("Buttons", "PWR_TextField_Readonly_600x32.png");
    // Extended Dropdowns (360, 480, 600)
    public static BitmapSource? Dropdown360Normal => Load("Buttons", "PWR_Dropdown_Normal_360x32.png");
    public static BitmapSource? Dropdown360Focused => Load("Buttons", "PWR_Dropdown_Focused_360x32.png");
    public static BitmapSource? Dropdown360Disabled => Load("Buttons", "PWR_Dropdown_Disabled_360x32.png");
    public static BitmapSource? Dropdown480Normal => Load("Buttons", "PWR_Dropdown_Normal_480x32.png");
    public static BitmapSource? Dropdown480Focused => Load("Buttons", "PWR_Dropdown_Focused_480x32.png");
    public static BitmapSource? Dropdown480Disabled => Load("Buttons", "PWR_Dropdown_Disabled_480x32.png");
    public static BitmapSource? Dropdown600Normal => Load("Buttons", "PWR_Dropdown_Normal_600x32.png");
    public static BitmapSource? Dropdown600Focused => Load("Buttons", "PWR_Dropdown_Focused_600x32.png");
    public static BitmapSource? Dropdown600Disabled => Load("Buttons", "PWR_Dropdown_Disabled_600x32.png");
    // Extended Multiline (640x180, 900x200)
    public static BitmapSource? Multiline640Normal => Load("Buttons", "PWR_Multiline_Normal_640x180.png");
    public static BitmapSource? Multiline640Focused => Load("Buttons", "PWR_Multiline_Focused_640x180.png");
    public static BitmapSource? Multiline900Normal => Load("Buttons", "PWR_Multiline_Normal_900x200.png");
    public static BitmapSource? Multiline900Focused => Load("Buttons", "PWR_Multiline_Focused_900x200.png");
    // Sliders (Skins/Buttons/)
    public static BitmapSource? SliderTrackNormal200 => Load("Buttons", "PWR_Slider_Track_Normal_200x10.png");
    public static BitmapSource? SliderTrackNormal280 => Load("Buttons", "PWR_Slider_Track_Normal_280x10.png");
    public static BitmapSource? SliderTrackNormal360 => Load("Buttons", "PWR_Slider_Track_Normal_360x10.png");
    public static BitmapSource? SliderTrackDisabled200 => Load("Buttons", "PWR_Slider_Track_Disabled_200x10.png");
    public static BitmapSource? SliderTrackDisabled280 => Load("Buttons", "PWR_Slider_Track_Disabled_280x10.png");
    public static BitmapSource? SliderTrackDisabled360 => Load("Buttons", "PWR_Slider_Track_Disabled_360x10.png");
    public static BitmapSource? SliderFillActive200 => Load("Buttons", "PWR_Slider_Fill_Active_200x10.png");
    public static BitmapSource? SliderFillActive280 => Load("Buttons", "PWR_Slider_Fill_Active_280x10.png");
    public static BitmapSource? SliderFillActive360 => Load("Buttons", "PWR_Slider_Fill_Active_360x10.png");
    public static BitmapSource? SliderFillDisabled200 => Load("Buttons", "PWR_Slider_Fill_Disabled_200x10.png");
    public static BitmapSource? SliderFillDisabled280 => Load("Buttons", "PWR_Slider_Fill_Disabled_280x10.png");
    public static BitmapSource? SliderFillDisabled360 => Load("Buttons", "PWR_Slider_Fill_Disabled_360x10.png");
    public static BitmapSource? SliderThumbNormal => Load("Buttons", "PWR_Slider_Thumb_Normal_16x26.png");
    public static BitmapSource? SliderThumbHover => Load("Buttons", "PWR_Slider_Thumb_Hover_16x26.png");
    public static BitmapSource? SliderThumbPressed => Load("Buttons", "PWR_Slider_Thumb_Pressed_16x26.png");
    public static BitmapSource? SliderThumbDisabled => Load("Buttons", "PWR_Slider_Thumb_Disabled_16x26.png");
    public static BitmapSource? NavigationSidebar { get; } = Load("SideBars", "TitleScreen.png");
    public static BitmapSource? NavigationSidebarBack { get; } = Load("SideBars", "TitleScreen_Alt.png");
    public static BitmapSource? NavigationTopBar { get; } = Load("TopBars", "TitleScreen.png");
    public static BitmapSource? NavigationLowerBar { get; } = Load("LowerBars", "TitleScreen.png");
    public static BitmapSource? DatabaseEditor { get; } = Load("Backgrounds", "Database_Editor.png");
    public static BitmapSource? DatabaseDetailsBackground => Load("Backgrounds", "DatabaseDetails_Editor.png") ?? Load("Backgrounds", "DatabaseDetails_Editor.jpg");
    public static BitmapSource? WorkerEditor { get; } = Load("Backgrounds", "Worker_Editor.png");
    public static BitmapSource? CompanyEditor { get; } = Load("Backgrounds", "Company_Editor.png");
    public static BitmapSource? WorkerSkillsBackground { get; } = Load("Backgrounds", "Skill_Editor.png");
    public static BitmapSource? WorkerPopularityBackground { get; } = Load("Backgrounds", "Popularity_Editor.png");
    public static BitmapSource? WorkerBusinessSkillsBackground { get; } = Load("Backgrounds", "BusinessSkills_Editor.png");
    public static BitmapSource? WorkerHistoryBackground { get; } = Load("Backgrounds", "History_Editor.png");
    public static BitmapSource? WorkerAlterEgosBackground { get; } = Load("Backgrounds", "AlterEgo_Editor.png");
    public static BitmapSource? WorkerAttributesBackground { get; } = Load("Backgrounds", "Attributes_Editor.png");
    public static BitmapSource? SelectionScreen { get; } = Load("Backgrounds", "Selection Screen.png");
    public static BitmapSource? Placeholder { get; } = Load("Graphics", "Placeholder.png");
    public static BitmapSource? CalendarBackground { get; } = Load("Graphics", "Calendar.png");
    public static BitmapSource? CompanyProductBackground => Load("Backgrounds", "CompanyProduct_Editor.png");
    public static BitmapSource? CompanyEventBackground => Load("Backgrounds", "Event_Editor.png");
    public static BitmapSource? CompanyTVShowBackground => Load("Backgrounds", "TV_Editor.png");
    public static BitmapSource? CompanyTagTeamBackground => Load("Backgrounds", "TagTeam_Editor.png");
    public static BitmapSource? CompanyStableBackground => Load("Backgrounds", "Stable_Editor.png");
    public static BitmapSource? TitleBeltEditorBackground => Load("Backgrounds", "TitleBelt_Editor.png");
    public static BitmapSource? CompanyBrandsEditorBackground => Load("Backgrounds", "CompanyBrands_Editor.png");
    public static BitmapSource? AllianceEditorBackground => Load("Backgrounds", "Alliance_Editor.png");
    public static BitmapSource? CompanyRelationshipEditorBackground => Load("Backgrounds", "CompanyRelationship_Editor.png");
    public static BitmapSource? HallOfFameEditorBackground => Load("Backgrounds", "HallOfFame_Editor.png");
    public static BitmapSource? HallOfImmortalsEditorBackground => Load("Backgrounds", "HallOfImmortals_Editor.png");
    public static BitmapSource? EndOfYearAwardsEditorBackground => Load("Backgrounds", "EndOfYearAwards_Editor.png");
    public static BitmapSource? BroadcasterEditorBackground => Load("Backgrounds", "Broadcaster_Editor.png");
    public static BitmapSource? RegionalCoverageEditorBackground => Load("Backgrounds", "RegionalCoverage_Editor.png");
    public static BitmapSource? BroadcastingAgreementEditorBackground => Load("Backgrounds", "BroadcastingAgreement_Editor.png");
    public static BitmapSource? PodcastEditorBackground => Load("Backgrounds", "Podcast_Editor.png");
    public static BitmapSource? NarrativeEditorBackground => Load("Backgrounds", "Narrative_Editor.png");
    public static BitmapSource? TrainingFacilityEditorBackground => Load("Backgrounds", "TrainingFacility_Editor.png");
    public static BitmapSource? VenuesAndLocationsEditorBackground => Load("Backgrounds", "VenuesAndLocations_Editor.png");
    public static BitmapSource? MatchTypesEditorBackground => Load("Backgrounds", "MatchTypes_Editor.png");
    public static BitmapSource? FreePicturesEditorBackground => Load("Backgrounds", "FreePictures_Editor.png");
    public static BitmapSource? ShowHistoryEditorBackground => Load("Backgrounds", "ShowHistory_Editor.png");
    public static BitmapSource? TributeShowsEditorBackground => Load("Backgrounds", "TributeShows_Editor.png") ?? Load("Backgrounds", "TributeShows_Editor.jpg");
    public static BitmapSource? GenericScreen2Background => Load("Backgrounds", "Generic_Screen #2.png");
    public static BitmapSource? GenericScreen3Background => Load("Backgrounds", "Generic_Screen #3.png");
    public static BitmapSource? GenericScreen4Background => Load("Backgrounds", "Generic_Screen #4.png");
    public static BitmapSource? GeneralScreenBackground => Load("Backgrounds", "GeneralScreen.png");
    public static BitmapSource? TitleLineageEditorBackground => Load("Backgrounds", "TitleLineage_Editor.png");
    public static BitmapSource? GenericPopup1Background =>
        Load("Backgrounds", "Generic_Popup#1.png")
        ?? Load("Backgrounds", "Generic_Popup #1.png");
    public static BitmapSource? GenericPopup2Background =>
        Load("Backgrounds", "Generic_Popup#2.png")
        ?? Load("Backgrounds", "Generic_Popup #2.png");
    public static BitmapSource? GenericPopup760x520Background => GenericPopup1Background;
    public static BitmapSource? GenericPopup900x680Background => GenericPopup2Background;
    public static BitmapSource? CompanySizeBackground =>
        Load("Popups", "CompanySize.png")
        ?? Load("Backgrounds", "CompanySize.png")
        ?? Load("Graphics", "CompanySize.png");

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