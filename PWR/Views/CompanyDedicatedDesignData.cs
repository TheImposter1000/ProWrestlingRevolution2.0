using System;
using System.Collections.Generic;
using System.Linq;
using PWR.Editor;
using System.Windows.Input;

namespace PWR.Views;

/// <summary>
/// Self-contained sample data for Visual Studio WPF Design View on all Company Editor screens.
/// Never accesses PWRDefault.mdb and is only instantiated at design time via d:DataContext.
/// </summary>
public abstract class CompanyDedicatedDesignData
{
    protected static readonly ICommand NoOp = new DesignNoOpCommand();

    public string NavigationButtonLabel => "COMPANY SECTIONS";
    public string Status => "Design View preview";
    public ICommand SaveCommand => NoOp;
    public ICommand BackCommand => NoOp;
    public ICommand AddCommand => NoOp;
    public ICommand DeleteCommand => NoOp;
    public ICommand DeleteSelectedCommand => NoOp;
    public ICommand BackToSelectionCommand => NoOp;
    public ICommand BrowseLogoCommand => NoOp;
    public ICommand BrowseBackdropCommand => NoOp;
    public ICommand BrowsePictureCommand => NoOp;
    public bool CanDelete => true;
    public bool HasSelection => true;

    public IReadOnlyList<DesignNavItem> Navigation { get; } =
    [
        new("General", NoOp),
        new("Power", NoOp),
        new("Product", NoOp),
        new("Brands", NoOp),
        new("Divisions", NoOp),
        new("Hiring Rules", NoOp),
        new("Production", NoOp),
        new("Schedule", NoOp),
        new("Title Belts", NoOp),
        new("Events", NoOp),
        new("TV Shows", NoOp),
        new("Tag Teams", NoOp),
        new("Stables", NoOp)
    ];

    protected static DesignTextField TextField(string text) => new(text);

    protected static DesignComboField ComboField(string selectedLabel, params string[] extraLabels)
    {
        var options = new List<DesignOption> { new(1, selectedLabel) };
        for (int i = 0; i < extraLabels.Length; i++)
        {
            options.Add(new DesignOption(i + 2, extraLabels[i]));
        }
        return new DesignComboField(options, 1);
    }

    protected static DesignCheckField CheckField(bool isChecked = true) => new(isChecked);

    protected static DesignDateField DateField(DateTime? date = null) => new(date ?? new DateTime(2026, 1, 1));

    public sealed class DesignNoOpCommand : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter) => true;
        public void Execute(object? parameter) { }
    }

    public sealed record DesignNavItem(string Label, ICommand Command);
    public sealed record DesignOption(int Code, string Label);
    public sealed record DesignListRow(string DisplayName, string Subtitle);

    public sealed class DesignTextField(string text)
    {
        public string Text { get; set; } = text;
    }

    public sealed class DesignComboField(IReadOnlyList<DesignOption> options, int selectedCode)
    {
        public IReadOnlyList<DesignOption> Options { get; } = options;
        public int SelectedCode { get; set; } = selectedCode;
    }

    public sealed class DesignCheckField(bool isChecked)
    {
        public bool Checked { get; set; } = isChecked;
    }

    public sealed class DesignDateField(DateTime? date)
    {
        public DateTime? Date { get; set; } = date;
    }

    public sealed class DesignSliderItem(double percentage)
    {
        public double Percentage { get; set; } = percentage;
        public string PercentageText => $"{(int)Math.Round(Percentage)}%";
    }

    public sealed class DesignMatchTypesGroup
    {
        public DesignSliderItem OneVsOne { get; } = new(55);
        public DesignSliderItem TwoVsTwo { get; } = new(20);
        public DesignSliderItem ThreeVsThree { get; } = new(10);
        public DesignSliderItem Triangle { get; } = new(5);
        public DesignSliderItem FourWay { get; } = new(5);
        public DesignSliderItem FiveWay { get; } = new(2);
        public DesignSliderItem SixWay { get; } = new(2);
        public DesignSliderItem BattleRoyal { get; } = new(1);
    }

    public sealed class DesignProductStyleRow(string styleLabel, string current, string minimum, string maximum)
    {
        public string StyleLabel { get; } = styleLabel;
        public DesignComboField Current { get; } = ComboField(current, "None", "Low", "Medium", "Heavy", "Key Feature");
        public DesignComboField Minimum { get; } = ComboField(minimum, "None", "Low", "Medium", "Heavy");
        public DesignComboField Maximum { get; } = ComboField(maximum, "Low", "Medium", "Heavy", "Key Feature");
    }
}

public sealed class CompanyBrandsDesignData : CompanyDedicatedDesignData
{
    public IReadOnlyList<DesignListRow> Brands { get; }
    public DesignListRow SelectedBrand { get; set; }
    public object? LogoImage => null;
    public object? BackdropImage => null;

    public DesignTextField Logo { get; } = TextField("brand_war.png");
    public DesignTextField Backdrop { get; } = TextField("backdrop_war.png");
    public DesignTextField BrandName { get; } = TextField("Monday Night War");
    public DesignComboField BrandLevel { get; } = ComboField("Major Brand", "Minor Brand");
    public DesignComboField BrandFocus { get; } = ComboField("Normal", "In-Ring", "Entertainment");
    public DesignComboField ProductPreset { get; } = ComboField("Use Company Product", "Sports Entertainment", "Classic Southern");
    public DesignComboField CrowdExpressiveness { get; } = ComboField("Vocal", "Quiet", "Raucous");
    public DesignComboField CrowdTemperament { get; } = ComboField("Standard", "Smarky", "Family Friendly");
    public DesignComboField Announcer1 { get; } = ComboField("Jim Ross");
    public DesignComboField Announcer2 { get; } = ComboField("Jerry Lawler");
    public DesignComboField Announcer3 { get; } = ComboField("None");

    public CompanyBrandsDesignData()
    {
        Brands =
        [
            new DesignListRow("Monday Night War", "Major Brand • Normal"),
            new DesignListRow("Friday Night Thunder", "Major Brand • In-Ring"),
            new DesignListRow("Saturday Velocity", "Minor Brand • Development")
        ];
        SelectedBrand = Brands[0];
    }
}

public sealed class CompanyDivisionsDesignData : CompanyDedicatedDesignData
{
    public DesignTextField Division1 { get; } = TextField("World Heavyweight");
    public DesignTextField Division2 { get; } = TextField("Tag Team");
    public DesignTextField Division3 { get; } = TextField("Women's Division");
    public DesignTextField Division4 { get; } = TextField("Cruiserweight");
    public DesignTextField Division5 { get; } = TextField("Hardcore");
    public DesignTextField Division6 { get; } = TextField("Trios");
    public DesignTextField Division7 { get; } = TextField("Junior Heavyweight");
    public DesignTextField Division8 { get; } = TextField("Legends");
    public DesignTextField Division9 { get; } = TextField("Development");
    public DesignTextField Division10 { get; } = TextField("");
}

public sealed class CompanyHiringRulesDesignData : CompanyDedicatedDesignData
{
    public IReadOnlyList<DesignListRow> Rules { get; }
    public DesignListRow SelectedRule { get; set; }

    public DesignTextField RuleName { get; } = TextField("Minimum Experience");
    public DesignComboField RuleType { get; } = ComboField("Minimum Age", "Maximum Age", "Style Restriction", "Minimum Skill");
    public DesignTextField RuleValue { get; } = TextField("18");
    public DesignComboField GenderApplicability { get; } = ComboField("All Workers", "Male Only", "Female Only");

    public CompanyHiringRulesDesignData()
    {
        Rules =
        [
            new DesignListRow("Minimum Experience", "Minimum Age • 18 (All Workers)"),
            new DesignListRow("No Deathmatch Style", "Style Restriction • Hardcore")
        ];
        SelectedRule = Rules[0];
    }
}

public sealed class CompanyProductionDesignData : CompanyDedicatedDesignData
{
    private static DesignComboField Field(string column, int selectedCode) =>
        new(DatabaseClassificationCatalog.CompanyRecords.ProductionOptionsFor(column).Select(o => new DesignOption(o.Code ?? throw new InvalidOperationException("Production classification must have a code."), o.Label)).ToArray(), selectedCode);

    public DesignComboField Merchandising { get; } = Field("Merchandising", 5);
    public DesignComboField ProductionValues { get; } = Field("ProductionValues", 5);
    public DesignComboField LiveEventExperience { get; } = Field("LiveEventExperience", 4);
    public DesignComboField BroadcastQuality { get; } = Field("BroadcastQuality", 4);
    public DesignComboField Music { get; } = Field("Music", 5);
}

public sealed class CompanyScheduleDesignData : CompanyDedicatedDesignData
{
    public DesignTextField Schedule { get; } = TextField("Full Time (Weekly TV + Monthly PPV)");
}

public sealed class CompanyTitleBeltsSelectionDesignData : CompanyDedicatedDesignData
{
    public string SelectionTitle => "TITLE BELTS";
    public string SearchText { get; set; } = string.Empty;
    public IReadOnlyList<DesignListRow> FilteredRows { get; }
    public DesignListRow SelectedRow { get; set; }

    public CompanyTitleBeltsSelectionDesignData()
    {
        FilteredRows =
        [
            new DesignListRow("PWR World Heavyweight Championship", "Singles • Main Event • Prestige 92%"),
            new DesignListRow("PWR World Tag Team Championship", "Tag Team • Midcard • Prestige 78%"),
            new DesignListRow("PWR Cruiserweight Championship", "Singles • Midcard • Prestige 65%")
        ];
        SelectedRow = FilteredRows[0];
    }
}

public sealed class CompanyTitleBeltsEditorDesignData : CompanyDedicatedDesignData
{
    public object? BeltPicture => null;
    public DesignTextField Picture { get; } = TextField("pwr_world_title.png");
    public DesignTextField TitleName { get; } = TextField("PWR World Heavyweight Championship");
    public DesignComboField OriginalOwner { get; } = ComboField("PWR");
    public DesignComboField StatusField { get; } = ComboField("Active", "Retired", "Inactive");
    public DesignComboField TitleType { get; } = ComboField("Singles", "Tag Team", "Trios");
    public DesignComboField TitleLevel { get; } = ComboField("Main Event", "Floating", "Midcard", "Low Level");
    public DesignComboField TitleFunction { get; } = ComboField("Standard", "Tournament", "Seasonal");
    public DesignComboField Brand { get; } = ComboField("None", "Monday Night War");
    public double PrestigeValue { get; set; } = 85;
    public string PrestigeText => $"{(int)Math.Round(PrestigeValue)}%";

    public IReadOnlyList<DesignOption> MatchLimitOptions { get; } =
    [
        new(1, "None"),
        new(2, "Singles Only"),
        new(3, "Hardcore Only")
    ];

    public DesignComboField MatchLimit { get; } = ComboField("None", "Singles Only", "Hardcore Only");
    public DesignComboField GenderLimit { get; } = ComboField("Men's Only", "None", "Women's Only");
    public DesignComboField DivisionLimit { get; } = ComboField("None", "Cruiserweight", "Heavyweight");
    public DesignTextField MinimumWeight { get; } = TextField("0");
    public DesignTextField MaximumWeight { get; } = TextField("0");
    public DesignComboField FixAreaRegion { get; } = ComboField("None", "USA", "Japan");
    public DesignComboField EventFrequency { get; } = ComboField("Frequently", "Occasionally", "Rarely");
    public DesignComboField TourFrequency { get; } = ComboField("Rarely", "Never", "Occasionally");
    public DesignComboField TVFrequency { get; } = ComboField("Occasionally", "Rarely", "Frequently");

    public DesignComboField Holder1 { get; } = ComboField("Paxton Grey");
    public DesignComboField Holder2 { get; } = ComboField("None");
    public DesignComboField Holder3 { get; } = ComboField("None");
    public bool CanEditHolder2 => false;
    public bool CanEditHolder3 => false;
    public DesignDateField ReignBegan { get; } = DateField(new DateTime(2026, 5, 18));
    public DesignTextField Defences { get; } = TextField("4");

    public DesignCheckField IsAchievement { get; } = CheckField(false);
    public DesignCheckField AnnualCompetition { get; } = CheckField(false);
    public DesignCheckField RetainedAfterVictory { get; } = CheckField(true);
    public DesignComboField HeldAt { get; } = ComboField("None", "WrestleFest");
    public DesignComboField CompetitionFormat { get; } = ComboField("None", "8-Man Tournament");

    public DesignTextField Profile { get; } = TextField("The premier championship of Pro Wrestling Revolution, defended on major PPV events and marquee broadcasts.");
}

public sealed class CompanyProductDesignData : CompanyDedicatedDesignData
{
    public DesignTextField StyleName { get; } = TextField("Modern Sports Entertainment");
    public DesignComboField CrowdExpressiveness { get; } = ComboField("Vocal", "Quiet", "Raucous");
    public DesignComboField GenderSetting { get; } = ComboField("Integrated", "Men Only", "Women Only");
    public DesignComboField CrowdTemperament { get; } = ComboField("Standard", "Smarky", "Family Friendly");
    public DesignCheckField FaceHeelDivide { get; } = CheckField(true);
    public DesignCheckField Stables { get; } = CheckField(true);
    public DesignComboField ProductPreset { get; } = ComboField("Sports Entertainment", "Classic Southern", "Puroresu");
    public DesignCheckField Managers { get; } = CheckField(true);

    public IReadOnlyList<DesignProductStyleRow> ProductStyles { get; } =
    [
        new("Traditional", "Medium", "Low", "Heavy"),
        new("Mainstream", "Key Feature", "Heavy", "Key Feature"),
        new("Comedy", "Low", "None", "Medium"),
        new("Cult", "Low", "None", "Medium"),
        new("Risque", "Low", "None", "Medium"),
        new("Modern", "Medium", "Low", "Heavy"),
        new("Realism", "Low", "None", "Medium"),
        new("Hyper Realism", "None", "None", "Low"),
        new("Hardcore", "Low", "None", "Medium"),
        new("Lucha Libre", "Low", "None", "Medium"),
        new("Pure", "None", "None", "Low"),
        new("Daredevil", "Low", "None", "Medium")
    ];

    public bool IsEventsTab => true;
    public bool IsTVShowsTab => false;
    public bool IsInRingTab => false;
    public ICommand SelectEventsTabCommand => NoOp;
    public ICommand SelectTVShowsTabCommand => NoOp;
    public ICommand SelectInRingTabCommand => NoOp;

    public DesignMatchTypesGroup EventMatchTypes { get; } = new();
    public DesignMatchTypesGroup TVMatchTypes { get; } = new();
    public DesignComboField EventMatchRatio { get; } = ComboField("80%", "70%", "90%");
    public DesignComboField EventAngleRatio { get; } = ComboField("20%", "30%", "10%");
    public DesignComboField TVMatchRatio { get; } = ComboField("70%", "60%", "80%");
    public DesignComboField TVAngleRatio { get; } = ComboField("30%", "40%", "20%");

    public double MatchIntensityValue { get; set; } = 40;
    public string MatchIntensityText => $"{(int)Math.Round(MatchIntensityValue)}%";
    public double MatchDangerValue { get; set; } = 30;
    public string MatchDangerText => $"{(int)Math.Round(MatchDangerValue)}%";

    public DesignCheckField SpinalImpactMovesNotAllowed { get; } = CheckField(false);
    public DesignCheckField HighRiskMovesNotAllowed { get; } = CheckField(false);
    public DesignCheckField MatchesCalledInRing { get; } = CheckField(true);
    public DesignCheckField MatchesScripted { get; } = CheckField(false);
    public DesignCheckField AngleDialogueScripted { get; } = CheckField(true);
    public DesignCheckField MensWeightSplit { get; } = CheckField(false);

    public DesignComboField ContentRating { get; } = ComboField("PG-13", "PG", "TV-14");
    public DesignComboField TALevels { get; } = ComboField("Low", "None", "Medium");
    public DesignComboField FaceHeelRoles { get; } = ComboField("Strict", "Loose");
    public DesignComboField FaceHeelRules { get; } = ComboField("Standard", "Flexible");
    public DesignComboField JuniorDivisionName { get; } = ComboField("Cruiserweight", "Junior Heavyweight");
    public DesignTextField JuniorWeightLimit { get; } = TextField("225");

    public IReadOnlyList<string> Consequences { get; } =
    [
        "• Fans expect strong storylines, promos, and high-production angles alongside matches.",
        "• Wrestlers are rated more heavily on popularity and charisma than pure in-ring technique.",
        "• Matches over 15 minutes require strong psychology to keep the crowd engaged."
    ];
}