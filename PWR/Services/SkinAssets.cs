using System;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PWR.Services;

/// <summary>Loads shared skin graphics from the installed game folders.</summary>
public static class SkinAssets
{
    private static string? _activeSkinFolder;
    public static string ActiveSkinFolder
    {
        get => _activeSkinFolder ??= LoadSavedActiveSkinFolder();
        set
        {
            var name = GameSelectionSettings.InstalledName(value);
            if (name is null) throw new ArgumentException("Select an installed skin.");
            var path = Path.Combine(GamePaths.Skins, name);
            if (!Directory.Exists(path)) throw new DirectoryNotFoundException("Selected skin is not installed.");
            GameSelectionSettings.SelectSkin(name);
            _activeSkinFolder = path;
        }
    }

    private static string LoadSavedActiveSkinFolder()
    {
        var name = GameSelectionSettings.ResolveSkin(candidate =>
        {
            var selected = Path.Combine(GamePaths.Skins, candidate);
            return Directory.Exists(selected) && (Directory.Exists(Path.Combine(selected, "Backgrounds")) ||
                File.Exists(Path.Combine(selected, "skin.json")));
        });
        return name is null ? GamePaths.DefaultSkin : Path.Combine(GamePaths.Skins, name);
    }

    public static BitmapSource? OptionsScreen => Load("Backgrounds", "Options.png");
    public static BitmapSource? TitleScreen => Load("Backgrounds", "Title_Screen.png");
    public static BitmapSource? DatabaseSelectorFullScreenBackground => Load("Backgrounds", "DatabaseSelector_FullScreen.png");
    public static BitmapSource? DatabaseSelectorPopupBackground => Load("Backgrounds", "DatabaseSelector_Popup.png");
    public static BitmapSource? SkinSelectorBackground => Load("Backgrounds", "SkinSelector.png");
    public static BitmapSource? AchievementScreenBackground => Load("Backgrounds", "Achievement_Screen.png");
    public static BitmapSource? NewGameNameBackground => Load("Backgrounds", "New_Game_Name.png");
    public static BitmapSource? NewGameBuilderBackground => Load("Backgrounds", "New_Game_Builder.png");
    public static BitmapSource? NewGameAvatarSelectionStatusBackground => Load("Backgrounds", "New_Game_Avatar_Selection_Status.png");
    public static BitmapSource? AvatarSelectionBlankBackground => Load("Backgrounds", "Avatar_Selection_Blank.png");
    public static BitmapSource? FlagUSA => Load("Graphics", "Flag_USA.png") ?? Load("Flags", "Flag_USA.png");
    public static BitmapSource? FlagCanada => Load("Graphics", "Flag_Canada.png") ?? Load("Flags", "Flag_Canada.png");
    public static BitmapSource? FlagMexico => Load("Graphics", "Flag_Mexico.png") ?? Load("Flags", "Flag_Mexico.png");
    public static BitmapSource? FlagBritishIsles => Load("Graphics", "Flag_BritishIsles.png") ?? Load("Flags", "Flag_BritishIsles.png");
    public static BitmapSource? FlagJapan => Load("Graphics", "Flag_Japan.png") ?? Load("Flags", "Flag_Japan.png");
    public static BitmapSource? FlagEurope => Load("Graphics", "Flag_Europe.png") ?? Load("Flags", "Flag_Europe.png");
    public static BitmapSource? FlagOceania => Load("Graphics", "Flag_Oceania.png") ?? Load("Flags", "Flag_Oceania.png");
    public static BitmapSource? FlagIndia => Load("Graphics", "Flag_India.png") ?? Load("Flags", "Flag_India.png");
    public static BitmapSource? FlagSouthAmerica => Load("Graphics", "Flag_SouthAmerica.png") ?? Load("Flags", "Flag_SouthAmerica.png");
    public static BitmapSource? FlagAfrica => Load("Graphics", "Flag_Africa.png") ?? Load("Flags", "Flag_Africa.png");
    public static BitmapSource? FlagContinentalAsia => Load("Graphics", "Flag_ContinentalAsia.png") ?? Load("Flags", "Flag_ContinentalAsia.png");

    public static BitmapSource? GetFlagImage(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return null;

        return Load("Graphics", fileName) ?? Load("Flags", fileName);
    }

    public static BitmapSource? GetBodyHealthPartImage(string part, string color)
    {
        if (string.IsNullOrWhiteSpace(part) || string.IsNullOrWhiteSpace(color))
            return null;

        string fileName = $"PWR_Health_{part}_{color}.png";
        return Load("Graphics", fileName)
            ?? Load("BodyHealth", fileName)
            ?? Load("Health", fileName);
    }

    public static BitmapSource? MediumNormal { get; } = Load("Buttons", "PWR_Button_Medium_Unselected.png");
    public static BitmapSource? MediumHover { get; } = Load("Buttons", "PWR_Button_Medium_Hover.png");
    public static BitmapSource? MediumSelected { get; } = Load("Buttons", "PWR_Button_Medium_Selected.png");
    public static BitmapSource? MediumDisabled { get; } = Load("Buttons", "PWR_Button_Medium_Disabled.png");
    public static BitmapSource? DropdownGlyph { get; } = Load("Buttons", "PWR_DropdownGlyph.png");
    public static BitmapSource? IncrementGlyph { get; } = Load("Buttons", "PWR_IncrementGlyph.png");
    public static BitmapSource? DecrementGlyph { get; } = Load("Buttons", "PWR_DecrementGlyph.png");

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

    public static BitmapSource? Dropdown360Normal => Load("Buttons", "PWR_Dropdown_Normal_360x32.png");
    public static BitmapSource? Dropdown360Focused => Load("Buttons", "PWR_Dropdown_Focused_360x32.png");
    public static BitmapSource? Dropdown360Disabled => Load("Buttons", "PWR_Dropdown_Disabled_360x32.png");
    public static BitmapSource? Dropdown480Normal => Load("Buttons", "PWR_Dropdown_Normal_480x32.png");
    public static BitmapSource? Dropdown480Focused => Load("Buttons", "PWR_Dropdown_Focused_480x32.png");
    public static BitmapSource? Dropdown480Disabled => Load("Buttons", "PWR_Dropdown_Disabled_480x32.png");
    public static BitmapSource? Dropdown600Normal => Load("Buttons", "PWR_Dropdown_Normal_600x32.png");
    public static BitmapSource? Dropdown600Focused => Load("Buttons", "PWR_Dropdown_Focused_600x32.png");
    public static BitmapSource? Dropdown600Disabled => Load("Buttons", "PWR_Dropdown_Disabled_600x32.png");

    public static BitmapSource? Multiline640Normal => Load("Buttons", "PWR_Multiline_Normal_640x180.png");
    public static BitmapSource? Multiline640Focused => Load("Buttons", "PWR_Multiline_Focused_640x180.png");
    public static BitmapSource? Multiline900Normal => Load("Buttons", "PWR_Multiline_Normal_900x200.png");
    public static BitmapSource? Multiline900Focused => Load("Buttons", "PWR_Multiline_Focused_900x200.png");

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

    public static BitmapSource? NavigationSidebar => Load("SideBars", "TitleScreen.png");
    public static BitmapSource? NavigationSidebarBack => Load("SideBars", "TitleScreen_Alt.png");
    public static BitmapSource? NavigationTopBar => Load("TopBars", "TitleScreen.png");
    public static BitmapSource? NavigationLowerBar => Load("LowerBars", "TitleScreen.png");
    public static BitmapSource? DatabaseEditor => Load("Backgrounds", "Database_Editor.png");
    public static ImageSource? PicturePickerBackground => Load("Backgrounds", "Picture_Picker.png");
    public static BitmapSource? DatabaseDetailsBackground => Load("Backgrounds", "DatabaseDetails_Editor.png") ?? Load("Backgrounds", "DatabaseDetails_Editor.jpg");
    public static BitmapSource? WorkerEditor => Load("Backgrounds", "Worker_Editor.png");
    public static BitmapSource? CompanyEditor => Load("Backgrounds", "Company_Editor.png");
    public static BitmapSource? WorkerSkillsBackground => Load("Backgrounds", "Skill_Editor.png");
    public static BitmapSource? WorkerPopularityBackground => Load("Backgrounds", "Popularity_Editor.png");
    public static BitmapSource? WorkerBusinessSkillsBackground => Load("Backgrounds", "BusinessSkills_Editor.png");
    public static BitmapSource? WorkerHistoryBackground => Load("Backgrounds", "History_Editor.png");
    public static BitmapSource? WorkerAlterEgosBackground => Load("Backgrounds", "AlterEgo_Editor.png");
    public static BitmapSource? WorkerAttributesBackground => Load("Backgrounds", "Attributes_Editor.png");
    public static BitmapSource? SelectionScreen => Load("Backgrounds", "Selection Screen.png");
    public static BitmapSource? Placeholder => Load("Graphics", "Placeholder.png");
    public static BitmapSource? NoBackdrop => Load("Graphics", "no_backdrop.png") ?? Load("Graphics", "No_Backdrop.png");
    public static BitmapSource? NoLogo => NoBackdrop ?? Placeholder;
    public static BitmapSource? NoPicture => Load("Graphics", "No_Picture.png") ?? Load("Graphics", "no_picture.png") ?? Placeholder;
    public static BitmapSource? NoPictureBelt => Load("Graphics", "No_Picture_Belt.png") ?? Load("Graphics", "no_picture_belt.png") ?? Placeholder;
    public static BitmapSource? CalendarBackground => Load("Graphics", "Calendar.png");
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
    public static BitmapSource? TributeShowsEditorBackground => Load("Backgrounds", "TributeShows_Editor.png");
    public static BitmapSource? GenericScreen2Background => Load("Backgrounds", "Generic_Screen #2.png");
    public static BitmapSource? GenericScreen3Background => Load("Backgrounds", "Generic_Screen #3.png");
    public static BitmapSource? GenericScreen4Background => Load("Backgrounds", "Generic_Screen #4.png");
    public static BitmapSource? GeneralScreenBackground => Load("Backgrounds", "GeneralScreen.png");
    public static BitmapSource? TitleLineageEditorBackground => Load("Backgrounds", "TitleLineage_Editor.png");
    public static BitmapSource? LoadGameBackground => Load("Backgrounds", "Load_Game.png");
    public static BitmapSource? NewGameCompanyBackground => Load("Backgrounds", "New_Game_Company.png");
    // The native magazine skin can retain either the new name or the original one in an installed skin.
    public static BitmapSource? InsiderWebsiteBackground =>
        LoadFromFolder(ActiveSkinFolder, "Backgrounds", "Website_Magazine.png")
        ?? LoadFromFolder(ActiveSkinFolder, "Backgrounds", "Website_Modern.png")
        ?? Load("Backgrounds", "Website_Magazine.png")
        ?? Load("Backgrounds", "Website_Modern.png");
    public static BitmapSource? InsiderSectionBackground(string name) => Load("Backgrounds", name);
    public static BitmapSource? GameplayOfficeBackground => Load("Backgrounds", "Office_Main.png");
    public static BitmapSource? GameplayCompaniesBackground => Load("Backgrounds", "Companies.png");
    public static BitmapSource? GameplayOfficePmBackground => Load("Backgrounds", "Office_Main_PM.png");
    public static BitmapSource? OfficeBookingTeamBackground =>
        Load("Backgrounds", "Office_Booking_Team.png") ?? Load("Backgrounds", "Office_Booking_Team.jpg");
    public static BitmapSource? OfficeBookingTeamSelectionBackground =>
        Load("Backgrounds", "Office_Booking_Team_Selection.png") ?? Load("Backgrounds", "Office_Booking_Team_Selection.jpg");
    public static BitmapSource? OfficeBrandSplitBackground =>
        Load("Backgrounds", "Office_Brand_Split.png") ?? Load("Backgrounds", "Office_Brand_Split.jpg");
    public static BitmapSource? OfficeChemistryBackground =>
        Load("Backgrounds", "Office_Chemistry.png") ?? Load("Backgrounds", "Office_Chemistry.jpg");
    public static BitmapSource? OfficeCreativeBackground =>
        Load("Backgrounds", "Office_Creative.png") ?? Load("Backgrounds", "Office_Creative.jpg");
    public static BitmapSource? OfficeAwardsBackground =>
        Load("Backgrounds", "Company_Profile_Annual_Awards.png") ?? Load("Backgrounds", "Company_Profile_Annual_Awards.jpg");
    public static BitmapSource? OfficeFigureheadBackground =>
        Load("Backgrounds", "Office_Figurehead.png") ?? Load("Backgrounds", "Office_Figurehead.jpg");
    public static BitmapSource? OfficeInnerCircleBackground =>
        Load("Backgrounds", "Office_Inner_Circle.png") ?? Load("Backgrounds", "Office_Inner_Circle.jpg");
    public static BitmapSource? OfficeInnerCircleSelectionBackground =>
        Load("Backgrounds", "Office_Inner_Circle_Selection.png") ?? Load("Backgrounds", "Office_Inner_Circle_Selection.jpg");
    public static BitmapSource? OfficeRosterBackground =>
        Load("Backgrounds", "Office_Roster_Status.png") ?? Load("Backgrounds", "Office_Roster_Status.jpg");
    public static ImageSource? OfficeStorylinesMainBackground => Load("Backgrounds", "Office_Storylines_Main.png");
    public static ImageSource? OfficeStorylinesNewBackground => Load("Backgrounds", "Office_Storylines_New.png");
    public static BitmapSource? OfficeStablesBackground => Load("Backgrounds", "Company_Profile_Stables.png") ?? Load("Backgrounds", "Company_Profile_Stables.jpg");
    public static ImageSource? OfficeTeamsBackground => Load("Backgrounds", "Office_Teams.png");
    public static ImageSource? OfficeTagAddBackground => Load("Backgrounds", "Office_Tag_Add.png");
    public static ImageSource? OfficeTagGlobalBackground => Load("Backgrounds", "Office_Tag_Global.png");
    public static ImageSource? WorkerProfileMatchHistoryBackground => Load("Backgrounds", "Worker_Profile_Match_History.png");
    public static ImageSource? OfficeTitlesBackground => Load("Backgrounds", "Office_Titles.png");
    public static ImageSource? OfficeTitlesAddEditBackground => Load("Backgrounds", "Office_Titles_Add_Edit.png");
    public static ImageSource? OfficeTournamentsBackground =>
        Load("Backgrounds", "Office_Tournaments.png") ?? Load("Backgrounds", "Office_Tournaments.jpg");
    public static ImageSource? TournamentEliminationBackground =>
        Load("Backgrounds", "Tournament_Elimination.png") ?? Load("Backgrounds", "Tournament_Elimination.jpg");
    public static ImageSource? TournamentRoundRobinBackground =>
        Load("Backgrounds", "Tournament_Round_Robin.png") ?? Load("Backgrounds", "Tournament_Round_Robin.jpg");
    public static ImageSource? TournamentBestOfSevenBackground =>
        Load("Backgrounds", "Tournament_Best_Of_Seven.png") ?? Load("Backgrounds", "Tournament_Best_Of_Seven.jpg");
    public static ImageSource? OfficeTournamentsElimBackground =>
        Load("Backgrounds", "Office_Tournaments_Elim.png") ?? Load("Backgrounds", "Office_Tournaments_Elim.jpg");
    public static ImageSource? OfficeTournamentsRobinBackground =>
        Load("Backgrounds", "Office_Tournaments_Robin.png") ?? Load("Backgrounds", "Office_Tournaments_Robin.jpg");
    public static ImageSource? OfficeTournamentsBestOfSevenBackground =>
        Load("Backgrounds", "Office_Tournaments_BestOfSeven.png") ?? Load("Backgrounds", "Office_Tournaments_BestOfSeven.jpg");
    public static ImageSource? OfficeTournamentsManageBackground =>
        Load("Backgrounds", "Office_Tournaments_Manage.png") ?? Load("Backgrounds", "Office_Tournaments_Manage.jpg");
    public static ImageSource? OfficeTournamentsRemainingBackground =>
        Load("Backgrounds", "Office_Tournaments_Remaining.png") ?? Load("Backgrounds", "Office_Tournaments_Remaining.jpg");
    public static ImageSource? OfficeAnnouncersBackground =>
        Load("Backgrounds", "Office_Announcers.png") ?? Load("Backgrounds", "Office_Announcers.jpg");
    public static ImageSource? OfficeBroadcastingBackground =>
        Load("Backgrounds", "Office_Broadcasting.png") ?? Load("Backgrounds", "Office_Broadcasting.jpg");
    public static ImageSource? OfficeShowHistoryBackground =>
        Load("Backgrounds", "Event_History.png") ?? Load("Backgrounds", "Event_History.jpg");
    public static ImageSource? OfficeCoverageBackground =>
        Load("Backgrounds", "Office_Coverage.png") ?? Load("Backgrounds", "Office_Coverage.jpg");
    public static ImageSource? BroadcastersDirectoryBackground =>
        Load("Backgrounds", "Broadcasters.png") ?? Load("Backgrounds", "Broadcasters.jpg");
    public static ImageSource? TrainingFacilitiesBackground =>
        Load("Backgrounds", "Training_Facilities.png") ?? Load("Backgrounds", "Training_Facilities.jpg");
    public static ImageSource? AlliancesBackground =>
        Load("Backgrounds", "Alliances.png") ?? Load("Backgrounds", "Alliances.jpg");
    public static ImageSource? AllianceEligibilityBackground =>
        Load("Backgrounds", "Alliance_Eligibility.png") ?? Load("Backgrounds", "Alliance_Eligibility.jpg");
    public static ImageSource? GameWorldBackground(string areaKey)
    {
        string underscoreKey = areaKey switch
        {
            "BritishIsles" => "British_Isles",
            "SouthAmerica" => "South_America",
            "ContinentalAsia" => "Continental_Asia",
            _ => areaKey
        };

        return Load("Backgrounds", $"Gameworld_{areaKey}.png")
            ?? Load("Backgrounds", $"Gameworld_{underscoreKey}.png")
            ?? Load("Backgrounds", $"Gameworld_{areaKey}.jpg")
            ?? Load("Backgrounds", $"Gameworld_{underscoreKey}.jpg")
            ?? Load("Backgrounds", "Gameworld_USA.png");
    }
    public static ImageSource? OfficeOtherMediaBackground =>
        Load("Backgrounds", "Office_Other_Media.png") ?? Load("Backgrounds", "Office_Other_Media.jpg");
    public static ImageSource? BroadcasterNegotiateBackground =>
        Load("Backgrounds", "Broadcaster_Negotiate.png") ?? Load("Backgrounds", "Broadcaster_Negotiate.jpg");
    public static ImageSource? BroadcasterNegotiationBackground =>
        Load("Backgrounds", "Broadcaster_Negotiation.png") ?? Load("Backgrounds", "Broadcaster_Negotiation.jpg");
    public static ImageSource? BroadcasterRequirementsBackground =>
        Load("Backgrounds", "Broadcaster_Requirements.png") ?? Load("Backgrounds", "Broadcaster_Requirements.jpg");
    public static ImageSource? BroadcasterTimeSlotBackground =>
        Load("Backgrounds", "Broadcaster_TimeSlot.png") ?? Load("Backgrounds", "Broadcaster_TimeSlot.jpg");
    public static ImageSource? BeltRecordsBackground => Load("Backgrounds", "Belt_Records.png");
    public static ImageSource? TitlePrestigeBackground => Load("Backgrounds", "Title_Prestige.png");
    public static ImageSource? GlobalTitleRankingsBackground => Load("Backgrounds", "Global_Title_Rankings.png");
    public static BitmapSource? WorkersStatusBackground =>
        Load("Backgrounds", "Workers_Status.png") ?? Load("Backgrounds", "Workers_Status.jpg");
    public static BitmapSource? GameplayTopBackground => Load("TopBars", "Main_Game_On.png");
    public static BitmapSource? GameplayAmBackground => Load("SideBars", "AM_Mode.png");
    public static BitmapSource? GameplayPmBackground => Load("SideBars", "PM_Mode.png");
    public static BitmapSource? GameplayInformationBackground => Load("LowerBars", "Information.png");
    public static BitmapSource? GenericPopup1Background = Load("Backgrounds", "Generic_Popup#1.png");
    public static BitmapSource? GenericPopup2Background => Load("Backgrounds", "Generic_Popup#2.png");
    public static BitmapSource? GenericPopup760x520Background => GenericPopup1Background;
    public static BitmapSource? GenericPopup900x680Background => GenericPopup2Background;
    public static BitmapSource? CompanySizeBackground =>
        Load("Popups", "CompanySize.png")
        ?? Load("Backgrounds", "CompanySize.png")
        ?? Load("Graphics", "CompanySize.png");

    public static BitmapSource? LoadFromFolder(string skinRoot, string folder, string name)
    {
        var path = Path.Combine(skinRoot, folder, name);
        try
        {
            if (!File.Exists(path)) return null;
            using var stream = File.OpenRead(path);
            var image = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            image.Freeze();
            return image;
        }
        catch
        {
            return null;
        }
    }

    public static BitmapSource? Load(string folder, string name)
    {
        bool designMode = DesignerProperties.IsInDesignModeProperty.GetMetadata(typeof(DependencyObject)).DefaultValue is true;
        if (!designMode)
        {
            var active = LoadFromFolder(ActiveSkinFolder, folder, name);
            if (active is not null) return active;
            var fallback = LoadFromFolder(GamePaths.DefaultSkin, folder, name);
            if (fallback is not null) return fallback;
        }

        // Embedded resources remain available to the Visual Studio designer and as
        // a final fallback when the installation is missing an included graphic.
        try
        {
            var uri = new Uri("pack://application:,,,/PWR;component/Skins/"
                + Uri.EscapeDataString(folder) + "/" + Uri.EscapeDataString(name), UriKind.Absolute);
            var embedded = new BitmapImage();
            embedded.BeginInit();
            embedded.UriSource = uri;
            embedded.CacheOption = BitmapCacheOption.OnLoad;
            embedded.EndInit();
            embedded.Freeze();
            return embedded;
        }
        catch
        {
            return designMode ? LoadFromFolder(GamePaths.DefaultSkin, folder, name) : null;
        }
    }
}