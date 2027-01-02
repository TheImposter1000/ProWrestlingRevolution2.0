using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using PWR.Editor;
using PWR.Database;
using System.Windows.Media.Imaging;
using PWR.ViewModels;
using PWR.Services;
using PWR.Gameplay.Attributes;

namespace PWR.Views;

/// <summary>Sample data for the Visual Studio WPF designer. Does not access MDB files.</summary>
public abstract class WorkerDedicatedDesignData
{
    public bool Available => true;
    public string NavigationButtonLabel => "WORKER SECTIONS";
    public string Status => "Designer preview. Ratings are loaded from the selected Access database when editing a worker.";
    public IReadOnlyDictionary<string, WorkerGeneralField> FieldMap { get; protected set; }
        = new Dictionary<string, WorkerGeneralField>();
    public IReadOnlyList<WorkerEditorNavigationItem> Navigation { get; } =
        WorkerSectionCatalog.Sections.Select(section =>
            new WorkerEditorNavigationItem(section.Key, section.Label,
                new RelayCommand(() => { }))).ToArray();
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand RefreshCommand { get; } = new RelayCommand(() => { });
}

public sealed class WorkerSkillsDesignData : WorkerDedicatedDesignData
{
    public WorkerSkillsDesignData()
    {
        var options = DatabaseClassificationCatalog.WorkerDevelopment.Skills.Values.ToDictionary(
            x => x.Column, StringComparer.OrdinalIgnoreCase);
        FieldMap = WorkerSpecializedLayouts.SkillColumns.ToDictionary(name => name, name =>
        {
            var field = new WorkerGeneralField(name, Format(name));
            if (options.TryGetValue(name, out var dropdown))
                field.Load((byte)(dropdown.Options.Any(o => o.Code == 3) ? 3 : dropdown.DefaultCode), typeof(byte), codedOptions:
                    dropdown.Options.Select(o => new WorkerOption(o.Code, o.Label)).ToArray());
            else
                field.Load(65, typeof(int));
            return field;
        }, StringComparer.OrdinalIgnoreCase);
    }

    private static string Format(string name)
    {
        return System.Text.RegularExpressions.Regex.Replace(name, "([a-z])([A-Z])", "$1 $2");
    }
}

public sealed class WorkerPopularityDesignData : WorkerDedicatedDesignData
{
    public WorkerPopularityDesignData()
    {
        FieldMap = WorkerSpecializedLayouts.PopularityColumns
            .Select((name, index) => (name, index))
            .ToDictionary(t => t.name, t =>
            {
                var field = new WorkerGeneralField(t.name, t.name);
                field.Load((t.index % 10) * 8, typeof(int));
                return field;
            }, StringComparer.OrdinalIgnoreCase);
    }
}

public sealed class WorkerBusinessSkillsDesignData : WorkerDedicatedDesignData
{
    public IReadOnlyList<WorkerGeneralField> BusinessOwnerFields { get; }
    public IReadOnlyList<WorkerGeneralField> BusinessBookerFields { get; }

    public WorkerBusinessSkillsDesignData()
    {
        // Designer examples come from the approved PWR business code catalog.
        // At runtime the view model displays the actual selected MDB columns.
        var all = DatabaseClassificationCatalog.WorkerDevelopment.Business.Values.Select(definition =>
        {
            var editorField = new WorkerGeneralField(definition.Column,
                System.Text.RegularExpressions.Regex.Replace(definition.Column,
                    "([a-z])([A-Z])", "$1 $2"));
            editorField.Load((byte)definition.DefaultCode, typeof(byte),
                codedOptions: definition.Options.Select(option =>
                    new WorkerOption(option.Code, option.Label)).ToArray());
            return editorField;
        }).ToArray();
        BusinessBookerFields = all.Where(entry =>
            entry.Column.Contains("Booker", StringComparison.OrdinalIgnoreCase)
            || entry.Column.Contains("Booking", StringComparison.OrdinalIgnoreCase)
            || entry.Column is "HiringPreference" or "FiringPreference" or "TitleReigns")
            .ToArray();
        BusinessOwnerFields = all.Except(BusinessBookerFields).ToArray();
    }
}

public class WorkerHistoryDesignData : WorkerDedicatedDesignData
{
    public ICommand AddCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand HistoryOpenCommand { get; } = new RelayCommand(() => { });
    public ICommand HistoryNewCommand { get; } = new RelayCommand(() => { });
    public ICommand HistorySelectionCommand { get; } = new RelayCommand(() => { });
    public ICommand AutoNameHistoryCommand { get; } = new RelayCommand(() => { });
    public string Header { get; }
    public IReadOnlyList<WorkerSectionRow> Records { get; }
    public WorkerSectionRow? SelectedRecord { get; set; }
    public bool CanDelete => SelectedRecord is not null;
    public IReadOnlyList<WorkerGeneralField> Fields { get; }

    public WorkerHistoryDesignData() : this(false) { }

    protected WorkerHistoryDesignData(bool business)
    {
        Header = business ? "BUSINESS HISTORY" : "JOB HISTORY";
        var catalog = business ? DatabaseClassificationCatalog.WorkerDevelopment.BusinessHistory
            : DatabaseClassificationCatalog.WorkerDevelopment.JobHistory;
        var options = catalog.Options.Select(option => new WorkerOption(option.Code, option.Label)).ToArray();
        var employment = PreviewField("EmploymentType", "Employment Type", 1, typeof(byte), options);
        Records =
        [
            new(1, new Dictionary<string, object?>(), $"Dynamic National Alliance | {options[0].Label}"),
            new(2, new Dictionary<string, object?>(), "Crownline Pro Wrestling")
        ];
        SelectedRecord = Records[0];
        Fields =
        [
            PreviewField("RecordName", "Record Name", Records[0].Label, typeof(string)),
            PreviewField("Company", "Company", 1, typeof(int),
                [new WorkerOption(1, "Dynamic National Alliance"), new WorkerOption(2, "Crownline Pro Wrestling")]),
            employment,
            PreviewField("StartDate", "Start Date", new DateTime(2008, 1, 1), typeof(DateTime)),
            PreviewField("EndDate", "End Date", new DateTime(2010, 1, 1), typeof(DateTime))
        ];
        FieldMap = Fields.ToDictionary(field => field.Column, StringComparer.OrdinalIgnoreCase);
    }

    private static WorkerGeneralField PreviewField(string column, string label,
        object value, Type type, IReadOnlyList<WorkerOption>? options = null)
    {
        var entry = new WorkerGeneralField(column, label);
        entry.Load(value, type, codedOptions: options);
        return entry;
    }
}

// The same History XAML is used at runtime for both history sections.
public sealed class WorkerBusinessHistoryDesignData : WorkerHistoryDesignData
{
    public WorkerBusinessHistoryDesignData() : base(true) { }
}

public sealed class WorkerAlterEgosDesignData : WorkerDedicatedDesignData
{
    public IReadOnlyList<WorkerSectionRow> Records { get; } =
    [
        new(1, new Dictionary<string, object?>(), "The Visionary"),
        new(2, new Dictionary<string, object?>(), "The Masked Challenger")
    ];
    public WorkerSectionRow? SelectedRecord { get; set; }
    public BitmapSource? AlterEgoPortrait => SkinAssets.Placeholder;
    public ICommand AddCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand SelectPortraitCommand { get; } = new RelayCommand(() => { });
    public ICommand AlterEgoOpenCommand { get; } = new RelayCommand(() => { });
    public ICommand AlterEgoNewCommand { get; } = new RelayCommand(() => { });
    public ICommand AlterEgoSelectionCommand { get; } = new RelayCommand(() => { });
    public bool CanDelete => true;
    public bool IsSoloAlterEgoMode => true;
    public IReadOnlyList<WorkerOption> AlterEgoWorkerOptions { get; } =
    [
        new(1, "Sample Worker"),
        new(2, "Second Worker")
    ];
    public int SelectedAlterEgoWorkerUid { get; set; } = 1;
    public IReadOnlyList<WorkerGeneralField> AlterEgoIdentityFields { get; }
    public IReadOnlyList<WorkerGeneralField> AlterEgoSettingsFields { get; }
    public WorkerGeneralField AlterEgoCompanyField => FieldMap["Company"];

    public WorkerAlterEgosDesignData()
    {
        SelectedRecord = Records[0];
        // Real fields bind to the selected MDB at runtime. These placeholders
        // only let the WPF designer display every installed FieldPack control.
        AlterEgoIdentityFields =
        [
            PreviewText("RecordName", "Record Name"),
            PreviewText("Name", "Name"),
            PreviewText("ShortName", "Short Name"),
            PreviewText("Picture", "Picture")
        ];
        AlterEgoSettingsFields =
        [
            PreviewCoded("CompanyRestriction", "Company Restriction",
                [new WorkerOption(1, "In"), new WorkerOption(2, "All But In")]),
            PreviewNullableCoded("Company", "Company",
                [new WorkerOption(null, "No Restrictions"), new WorkerOption(1, "Dynamic National Alliance")]),
            PreviewNumber("Usage", "Usage"),
            PreviewNullableCoded("Moveset", "Move Set", [new WorkerOption(1, "Standard Moveset"), new WorkerOption(2, "Technical Moveset")]),
            PreviewText("Gimmick", "Gimmick"),
            PreviewCoded("GimmickBasis", "Gimmick Basis", DatabaseClassificationCatalog.WorkerProfile.GimmickBasis),
            PreviewCoded("Mask", "Mask", DatabaseClassificationCatalog.WorkerProfile.Mask),
            PreviewNumber("MinAgeToUse", "Min Age To Use"),
            PreviewNumber("MaxAgeToUse", "Max Age To Use"),
            PreviewText("Biography", "Biography")
        ];
        FieldMap = AlterEgoIdentityFields.Concat(AlterEgoSettingsFields)
            .ToDictionary(field => field.Column, StringComparer.OrdinalIgnoreCase);
    }

    // Design-time company and moveset controls are real dropdowns, but company
    // records must only be retrieved from the selected MDB at runtime.
    private static WorkerGeneralField PreviewNullableCoded(
        string column, string label, IReadOnlyList<WorkerOption> options)
    {
        var entry = new WorkerGeneralField(column, label);
        entry.Load(options.FirstOrDefault()?.Code, typeof(int), codedOptions: options);
        return entry;
    }

    private static WorkerGeneralField PreviewText(string column, string label)
    {
        var entry = new WorkerGeneralField(column, label);
        entry.Load(column switch
        {
            "RecordName" => "The Visionary",
            "Name" => "The Visionary",
            "ShortName" => "Visionary",
            "Picture" => "preview.png",
            "Gimmick" => "The Visionary",
            "Biography" => "An alternate identity used for special appearances. This is designer-only sample text.",
            _ => ""
        }, typeof(string));
        return entry;
    }

    private static WorkerGeneralField PreviewNumber(string column, string label)
    {
        var entry = new WorkerGeneralField(column, label);
        entry.Load(column switch
        {
            "Usage" => 75, "MinAgeToUse" => 25, "MaxAgeToUse" => 45, _ => 0
        }, typeof(int));
        return entry;
    }

    private static WorkerGeneralField PreviewCoded(string column, string label,
        IReadOnlyList<WorkerOption> options)
    {
        var entry = new WorkerGeneralField(column, label);
        entry.Load(options.FirstOrDefault()?.Code, typeof(int), codedOptions: options);
        return entry;
    }
}

public sealed class StartAwayDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING STARTING ABSENCE";
    public string RecordName { get; set; } = "Sample Worker - Hiatus";
    public IReadOnlyList<WorkerOption> Workers { get; } = [new(1, "Sample Worker")];
    public int SelectedWorkerUid { get; set; } = 1;
    public IReadOnlyList<WorkerOption> Reasons { get; } = [new(1, "On Hiatus")];
    public int Reason { get; set; } = 1;
    public string ReasonName { get; set; } = "Filming a movie";
    public bool Expires { get; set; } = true;
    public DateTime? ExpiryDate { get; set; } = DateTime.Today.AddMonths(3);
    public string Status => "Designer preview — Starting Absences.";
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class StartInjuryDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING STARTING INJURY";
    public string RecordName { get; set; } = "Sample Worker - Torn ACL";
    public IReadOnlyList<WorkerOption> Workers { get; } = [new(1, "Sample Worker")];
    public int SelectedWorkerUid { get; set; } = 1;
    public IReadOnlyList<WorkerOption> Injuries { get; } = [new(1, "Torn ACL")];
    public int SelectedInjuryUid { get; set; } = 1;
    public bool Expires { get; set; } = true;
    public DateTime? ExpiryDate { get; set; } = DateTime.Today.AddMonths(6);
    public string Status => "Designer preview — Starting Injuries.";
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class StartingMoraleDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING MORALE #1";
    public string RecordName { get; set; } = "Sample Worker - Booking";
    public IReadOnlyList<WorkerOption> Workers { get; } = [new(1, "Sample Worker")];
    public int SelectedWorkerUid { get; set; } = 1;
    public IReadOnlyList<WorkerOption> Companies { get; } = [new(1, "Dynamic National Alliance")];
    public int SelectedCompanyUid { get; set; } = 1;
    public IReadOnlyList<WorkerOption> MoraleTypes { get; } = [new(1, "Booking"), new(2, "Storyline")];
    public int MoraleType { get; set; } = 1;
    public IReadOnlyList<WorkerOption> CircumstanceOptions { get; } = [new(3, "Strong Objection (-10)")];
    public int Level3 { get; set; } = 3;
    public IReadOnlyList<WorkerOption> MoraleClasses { get; } = [new(3, "Unhappy (35)"), new(5, "Neutral (55)")];
    public int Level1 { get; set; } = 3;
    public IReadOnlyList<WorkerOption> Significances { get; } = StartingMoraleEditorViewModel.SignificanceOptions;
    public int Level2 { get; set; } = 4;
    public IReadOnlyList<WorkerOption> SeriousActions { get; } = [new(0, "None"), new(2, "Formal Complaint")];
    public int Level4 { get; set; } = 2;
    public DateTime? MoraleDate { get; set; } = DateTime.Today;
    public string ShowName { get; set; } = "Monday Night Show";
    public string GameplaySummary => "Class: Unhappy (35)  •  Significance: Significant (±10 pts / 60d)\nSource: Booking — Strong Objection (-10)";
    public string ConsequenceSummary => "Active Action: Formal Complaint\nUnhappy: 14d threshold, 15% intervention (Formal Complaint)";
    public string Status => "Designer preview — Starting Morale.";
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class StartStorylineDesignData
{
    public bool IsExistingRecord => true;
    public bool IsNewRecord => false;
    public string ScreenSubtitle => "EDITING STORYLINE #1";
    public string StorylineName { get; set; } = "The Measuring Stick of DNA's Tag Division";
    public IReadOnlyList<WorkerOption> Companies { get; } = [new(1, "Dynamic National Alliance")];
    public int SelectedCompanyUid { get; set; } = 1;
    public string Description { get; set; } = "Sample starting storyline description for Visual Studio Design View.";
    public IReadOnlyList<WorkerOption> StorylineTypes { get; } = StartStorylineEditorViewModel.StorylineTypeOptions;
    public int StorylineType { get; set; } = 4;
    public DateTime? StartDate { get; set; } = DateTime.Today;
    public int Heat { get; set; } = 80;
    public string HeatText => "80%";
    public IReadOnlyList<WorkerOption> ProgressionStages { get; } = StartStorylineEditorViewModel.ProgressionStageOptions;
    public int ProgressionStage { get; set; } = 2;
    public IReadOnlyList<WorkerOption> Statuses { get; } = [new(1, "Active")];
    public int StorylineStatus { get; set; } = 1;
    public IReadOnlyList<WorkerOption> Importances { get; } = [new(3, "Major")];
    public int Importance { get; set; } = 3;
    public IReadOnlyList<WorkerOption> Workers { get; } = [new(1, "Bounce Buchanan"), new(2, "Deshawn Kruse")];
    public IReadOnlyList<WorkerOption> Roles { get; } = StartStorylineEditorViewModel.ParticipantRoleOptions;
    public IReadOnlyList<WorkerOption> SuccessLevels { get; } = StartStorylineEditorViewModel.FanSuccessOptions;
    public IReadOnlyList<StartStorylineParticipantItem> Participants { get; } =
    [
        new(1, "Bounce Buchanan", 1, "Central", DateTime.Today, 30, "30 (Poor)"),
        new(2, "Deshawn Kruse", 1, "Central", DateTime.Today, 70, "70 (Good)")
    ];
    public StartStorylineParticipantItem? SelectedParticipant { get; set; }
    public bool HasSelectedParticipant => true;
    public int ParticipantWorkerUid { get; set; } = 1;
    public int ParticipantRole { get; set; } = 1;
    public DateTime? ParticipantJoinDate { get; set; } = DateTime.Today;
    public int ParticipantFanSuccess { get; set; } = 30;
    public string Status => "Designer preview — Starting Storylines.";
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndCloseCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
    public ICommand AddOrUpdateParticipantCommand { get; } = new RelayCommand(() => { });
    public ICommand RemoveParticipantCommand { get; } = new RelayCommand(() => { });

    public StartStorylineDesignData()
    {
        SelectedParticipant = Participants[0];
    }
}

public sealed class TagTeamExperienceDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING TAG TEAM EXPERIENCE";
    public IReadOnlyList<WorkerOption> Workers { get; } =
    [
        new(1, "Bounce Buchanan"),
        new(2, "Flip Buchanan")
    ];
    public int Worker1Uid { get; set; } = 1;
    public int Worker2Uid { get; set; } = 2;
    public int Experience { get; set; } = 68;
    public string ExperienceText => "68%";
    public string ExperienceTier => "Experienced";
    public string PairSummary => "Bounce Buchanan & Flip Buchanan  •  68% (Experienced)";
    public string Status => "Designer preview — Tag Team Experience.";
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class AllianceDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING ALLIANCE #1";
    public string Name { get; set; } = "Confederation of the Territories";
    public string Logo { get; set; } = "";
    public string Backdrop { get; set; } = "";
    public BitmapSource? LogoImage => null;
    public BitmapSource? BackdropImage => null;
    public string Profile { get; set; } = "An international alliance of traditional territories that share alliance titles, coordinate talent trades, and enforce strict regional territorial boundaries across North America & Japan.";
    public bool Active { get; set; } = true;
    public DateTime? Founded { get; set; } = new DateTime(1984, 6, 1);
    public DateTime? Closed { get; set; }
    public string MaxMembers { get; set; } = "12";

    public bool TypePublic { get; set; } = true;
    public bool TypeConsortium { get; set; }
    public bool TypeBordered { get; set; } = true;
    public bool TypeTerritorial { get; set; } = true;
    public bool TypeProtective { get; set; }
    public bool TypeTrading { get; set; } = true;

    public bool EligibleMenOnly { get; set; } = true;
    public bool EligibleWomenOnly { get; set; } = true;
    public bool EligibleIntegratedDivision { get; set; } = true;

    public bool EligibleUnitedStates { get; set; } = true;
    public bool EligibleCanada { get; set; } = true;
    public bool EligibleMexico { get; set; } = true;
    public bool EligibleBritishIsles { get; set; }
    public bool EligibleEurope { get; set; }
    public bool EligibleJapan { get; set; } = true;
    public bool EligibleIndia { get; set; }
    public bool EligibleOceania { get; set; }
    public bool EligibleSouthAmerica { get; set; }
    public bool EligibleAfrica { get; set; }
    public bool EligibleContinentalAsia { get; set; }

    public bool EligibleLocal { get; set; }
    public bool EligibleTerritorial { get; set; } = true;
    public bool EligibleRegional { get; set; } = true;
    public bool EligibleNational { get; set; } = true;
    public bool EligibleContinental { get; set; } = true;
    public bool EligibleInternational { get; set; }
    public bool EligibleGlobal { get; set; }

    public bool EligibleTraditional { get; set; } = true;
    public bool EligibleMainstream { get; set; } = true;
    public bool EligibleComedy { get; set; }
    public bool EligibleCult { get; set; }
    public bool EligibleRisque { get; set; }
    public bool EligibleModern { get; set; } = true;
    public bool EligibleRealism { get; set; } = true;
    public bool EligibleHyperRealism { get; set; } = true;
    public bool EligibleHardcore { get; set; }
    public bool EligibleLuchaLibre { get; set; } = true;
    public bool EligiblePure { get; set; } = true;
    public bool EligibleDaredevil { get; set; }

    public string Status => "Designer preview — Alliance Editor.";
    public ICommand BrowseLogoCommand { get; } = new RelayCommand(() => { });
    public ICommand BrowseBackdropCommand { get; } = new RelayCommand(() => { });
    public ICommand SelectAllCommand { get; } = new RelayCommand(() => { });
    public ICommand ClearAllCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class AllianceMembershipDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING MEMBERSHIP #1";
    public string RecordName { get; set; } = "Confederation of the Territories - Mid-Atlantic Championship Wrestling";
    public IReadOnlyList<WorkerOption> Alliances { get; } =
    [
        new(1, "Confederation of the Territories")
    ];
    public int SelectedAllianceUid { get; set; } = 1;
    public IReadOnlyList<WorkerOption> Companies { get; } =
    [
        new(1, "Mid-Atlantic Championship Wrestling")
    ];
    public int SelectedCompanyUid { get; set; } = 1;
    public bool CurrentMember { get; set; } = true;
    public bool PermanentMember { get; set; } = true;
    public DateTime? Joined { get; set; } = new DateTime(1984, 6, 1);
    public DateTime? Departed { get; set; }
    public string Status => "Designer preview — Alliance Membership.";
    public ICommand AutoNameCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class CommercialBrandDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING BRAND #1";
    public string Name { get; set; } = "Apex Energy Drink";
    public IReadOnlyList<WorkerOption> SignificanceOptions { get; } = CommercialBrandEditorViewModel.DefaultSignificanceOptions;
    public int Significance { get; set; } = 4;
    public string SummaryHeadline => "Apex Energy Drink  •  International";
    public string SignificanceDescription => "International brand — major cross-border reach and premium deal potential.";
    public string Status => "Designer preview — Commercial Brands.";
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class CompanyRelationshipDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING RELATIONSHIP #1";
    public string RecordName { get; set; } = "SWF & RIPW - Developmental Partnership";
    public IReadOnlyList<WorkerOption> Companies { get; } =
    [
        new(1, "Supreme Wrestling Federation (SWF)"),
        new(2, "Rhode Island Pro Wrestling (RIPW)")
    ];
    public IReadOnlyList<WorkerOption> OpinionOptions { get; } = CompanyRelationshipEditorViewModel.DefaultOpinionOptions;
    public int Company1Uid { get; set; } = 1;
    public int Company2Uid { get; set; } = 2;
    public int Company1Opinion { get; set; } = 5;
    public int Company2Opinion { get; set; } = 6;
    public bool Company1OwnsCompany2 { get; set; } = true;
    public bool Company1Friendly { get; set; } = true;
    public bool Company1Hostile { get; set; }
    public bool Company1DeclaredWar { get; set; }
    public bool Company1AcceptExcursions { get; set; } = true;
    public bool Company1AcceptDevelopmentals { get; set; }
    public bool Company2OwnsCompany1 { get; set; }
    public bool Company2Friendly { get; set; } = true;
    public bool Company2Hostile { get; set; }
    public bool Company2DeclaredWar { get; set; }
    public bool Company2AcceptExcursions { get; set; }
    public bool Company2AcceptDevelopmentals { get; set; } = true;
    public bool SisterCompanies { get; set; }
    public bool TalentTrading { get; set; } = true;
    public bool NoStealing { get; set; } = true;
    public string Status => "Mutual agreements apply equally to both companies regardless of individual opinion settings.";
    public ICommand AutoNameCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class HallOfFameDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING HALL OF FAME #1";
    public string RecordName { get; set; } = "SWF Hall of Fame - Sam Strong";
    public IReadOnlyList<WorkerOption> Companies { get; } = [new(1, "Supreme Wrestling Federation (SWF)")];
    public IReadOnlyList<WorkerOption> Workers { get; } = [new(1, "Sam Strong")];
    public IReadOnlyList<WorkerOption> TagTeams { get; } = [new(0, "None")];
    public IReadOnlyList<WorkerOption> InducteeTypes { get; } = HallOfFameEditorViewModel.DefaultInducteeTypes;
    public IReadOnlyList<WorkerOption> StatusOptions { get; } = HallOfFameEditorViewModel.DefaultStatusOptions;
    public int SelectedCompanyUid { get; set; } = 1;
    public int InducteeType { get; set; } = 1;
    public int SelectedWorkerUid { get; set; } = 1;
    public int SelectedTagTeamUid { get; set; }
    public int InducteeStatus { get; set; } = 1;
    public DateTime? InductedDate { get; set; } = new DateTime(2006, 4, 1);

    public string MajorChampion { get; set; } = "6";
    public string MinorChampion { get; set; } = "2";
    public string EpicChampion { get; set; } = "3";
    public string Headliner { get; set; } = "14";
    public string ShowStealer { get; set; } = "8";
    public string SegmentStealer { get; set; } = "11";
    public string Figurehead { get; set; } = "5";
    public string YearOfGlory { get; set; } = "4";

    public string CompanyLongevity { get; set; } = "15";
    public string KeyManager { get; set; } = "0";
    public string KeyBroadcaster { get; set; } = "2";
    public string KeyReferee { get; set; } = "0";
    public string KeyProducer { get; set; } = "3";
    public string KeyOwner { get; set; } = "1";
    public string KeyBooker { get; set; } = "4";

    public string Status => "Designer preview — Hall of Fame.";
    public ICommand AutoNameCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class HallOfImmortalsDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING HALL OF IMMORTALS #1";
    public string RecordName { get; set; } = "Sam Strong";
    public IReadOnlyList<WorkerOption> Workers { get; } = [new(1, "Sam Strong")];
    public IReadOnlyList<WorkerOption> TagTeams { get; } = [new(0, "None")];
    public IReadOnlyList<WorkerOption> InducteeTypes { get; } = HallOfImmortalsEditorViewModel.DefaultInducteeTypes;
    public IReadOnlyList<WorkerOption> StatusOptions { get; } = HallOfImmortalsEditorViewModel.DefaultStatusOptions;
    public int InducteeType { get; set; } = 1;
    public int SelectedWorkerUid { get; set; } = 1;
    public int SelectedTagTeamUid { get; set; }
    public int InducteeStatus { get; set; } = 1;
    public DateTime? InductedDate { get; set; } = new DateTime(2008, 1, 1);

    // Column 1: In-Ring & Icon Milestones
    public string MajorChampion { get; set; } = "8";
    public string EpicChampion { get; set; } = "4";
    public string Headliner { get; set; } = "18";
    public string ShowStealer { get; set; } = "9";
    public string SegmentStealer { get; set; } = "12";
    public string ExceptionalPerformer { get; set; } = "6";
    public string YearOfGlory { get; set; } = "5";
    public string NationalIcon { get; set; } = "4";
    public string GlobalIcon { get; set; } = "2";
    public string CareerLongevity { get; set; } = "22";

    // Column 2: Managers, Broadcast & Officials
    public string ChampionshipManager { get; set; } = "0";
    public string LegendaryManager { get; set; } = "0";
    public string MainEventManager { get; set; } = "0";
    public string MainEventPersonality { get; set; } = "3";
    public string LegendaryBroadcast { get; set; } = "1";
    public string VoiceOfTheMainEvent { get; set; } = "1";
    public string LegendaryOfficial { get; set; } = "0";
    public string MainEventOfficial { get; set; } = "0";
    public string LegendaryProducer { get; set; } = "2";
    public string MainEventProducer { get; set; } = "2";

    // Column 3: Owners, Promoters & Bookers
    public string IndustryLeader { get; set; } = "3";
    public string NationalExpansion { get; set; } = "2";
    public string EmpireBuilder { get; set; } = "1";
    public string LegendaryPromotion { get; set; } = "2";
    public string LegendaryBooker { get; set; } = "4";
    public string PerfectShow { get; set; } = "3";
    public string MatchArchitect { get; set; } = "2";
    public string CreativeDominance { get; set; } = "3";

    public string Status => "Designer preview — Hall of Immortals.";
    public ICommand AutoNameCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class EndOfYearAwardsDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING GLOBAL AWARDS — 2025";
    public string AwardsYear { get; set; } = "2025";
    public IReadOnlyList<WorkerOption> Companies { get; } =
    [
        new(0, "None"),
        new(1, "Supreme Wrestling Federation (SWF)"),
        new(2, "Total Championship Wrestling (TCW)")
    ];
    public IReadOnlyList<WorkerOption> Workers { get; } =
    [
        new(0, "None"),
        new(1, "Tommy Cornell"),
        new(2, "Wolf Hawkins"),
        new(3, "Alicia Strong")
    ];
    public IReadOnlyList<WorkerOption> Events { get; } =
    [
        new(0, "None"),
        new(1, "SWF Supreme Challenge 45"),
        new(2, "TCW Total Mayhem XXIX")
    ];
    public IReadOnlyList<WorkerOption> MatchTypes { get; } =
    [
        new(0, "None"),
        new(1, "1 vs 1 Singles Match")
    ];
    public IReadOnlyList<WorkerOption> TeamSideOptions { get; } = EndOfYearAwardsEditorViewModel.DefaultTeamSideOptions;

    public int CompanyOfTheYear { get; set; } = 1;
    public int MostImprovedCompany { get; set; } = 2;

    public int MaleOverallWrestler { get; set; } = 1;
    public int MaleYoungWrestler { get; set; } = 2;
    public int MaleVeteranWrestler { get; set; } = 1;
    public int MaleTagTeam1 { get; set; } = 1;
    public int MaleTagTeam2 { get; set; } = 2;
    public int MaleIndependentWrestler { get; set; } = 1;
    public int MaleManager { get; set; } = 2;
    public int MalePlayByPlay { get; set; } = 1;
    public int MaleColourCommentator { get; set; } = 2;
    public int MaleReferee { get; set; } = 1;

    public int FemaleOverallWrestler { get; set; } = 3;
    public int FemaleYoungWrestler { get; set; } = 3;
    public int FemaleVeteranWrestler { get; set; } = 3;
    public int FemaleTagTeam1 { get; set; } = 3;
    public int FemaleTagTeam2 { get; set; } = 3;
    public int FemaleIndependentWrestler { get; set; } = 3;
    public int FemaleManager { get; set; } = 3;
    public int FemalePlayByPlay { get; set; } = 3;
    public int FemaleColourCommentator { get; set; } = 3;
    public int FemaleReferee { get; set; } = 3;

    public int CardOfTheYearCompany { get; set; } = 1;
    public int CardOfTheYearEvent { get; set; } = 1;

    public int MatchOfTheYearCompany { get; set; } = 2;
    public int MatchOfTheYearCard { get; set; } = 2;
    public int MatchOfTheYearType { get; set; } = 1;
    public int MatchOfTheYearCompetitor1 { get; set; } = 1;
    public int MatchOfTheYearCompetitor2 { get; set; } = 2;
    public int MatchOfTheYearCompetitor3 { get; set; }
    public int MatchOfTheYearCompetitor4 { get; set; }
    public int MatchOfTheYearCompetitor5 { get; set; }
    public int MatchOfTheYearCompetitor6 { get; set; }
    public int MatchOfTheYearTeam1 { get; set; } = 1;
    public int MatchOfTheYearTeam2 { get; set; } = 2;
    public int MatchOfTheYearTeam3 { get; set; }
    public int MatchOfTheYearTeam4 { get; set; }
    public int MatchOfTheYearTeam5 { get; set; }
    public int MatchOfTheYearTeam6 { get; set; }

    public string Status => "Designer preview — Global End of Year Awards.";
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class EndOfYearCompanyAwardsDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING COMPANY AWARDS — 2025";
    public string RecordName { get; set; } = "Supreme Wrestling Federation (SWF) - 2025 Awards";
    public int SelectedCompanyUid { get; set; } = 1;
    public string AwardsYear { get; set; } = "2025";
    public IReadOnlyList<WorkerOption> Companies { get; } =
    [
        new(1, "Supreme Wrestling Federation (SWF)"),
        new(2, "Total Championship Wrestling (TCW)")
    ];
    public IReadOnlyList<WorkerOption> Workers { get; } =
    [
        new(0, "None"),
        new(1, "Tommy Cornell"),
        new(2, "Wolf Hawkins"),
        new(3, "Alicia Strong")
    ];
    public IReadOnlyList<WorkerOption> Events { get; } =
    [
        new(0, "None"),
        new(1, "SWF Supreme Challenge 45"),
        new(2, "SWF Welcome to the Jungle")
    ];
    public IReadOnlyList<WorkerOption> MatchTypes { get; } =
    [
        new(0, "None"),
        new(1, "1 vs 1 Singles Match")
    ];
    public IReadOnlyList<WorkerOption> TeamSideOptions { get; } = EndOfYearAwardsEditorViewModel.DefaultTeamSideOptions;

    public int MaleOverallWrestler { get; set; } = 1;
    public int MaleYoungWrestler { get; set; } = 2;
    public int MaleVeteranWrestler { get; set; } = 1;
    public int MaleTagTeam1 { get; set; } = 1;
    public int MaleTagTeam2 { get; set; } = 2;
    public int MaleManager { get; set; } = 2;
    public int MalePlayByPlay { get; set; } = 1;
    public int MaleColourCommentator { get; set; } = 2;
    public int MaleReferee { get; set; } = 1;

    public int FemaleOverallWrestler { get; set; } = 3;
    public int FemaleYoungWrestler { get; set; } = 3;
    public int FemaleVeteranWrestler { get; set; } = 3;
    public int FemaleTagTeam1 { get; set; } = 3;
    public int FemaleTagTeam2 { get; set; } = 3;
    public int FemaleManager { get; set; } = 3;
    public int FemalePlayByPlay { get; set; } = 3;
    public int FemaleColourCommentator { get; set; } = 3;
    public int FemaleReferee { get; set; } = 3;

    public int CardOfTheYearEvent { get; set; } = 1;

    public int MatchOfTheYearCard { get; set; } = 1;
    public int MatchOfTheYearType { get; set; } = 1;
    public int MatchOfTheYearCompetitor1 { get; set; } = 1;
    public int MatchOfTheYearCompetitor2 { get; set; } = 2;
    public int MatchOfTheYearCompetitor3 { get; set; }
    public int MatchOfTheYearCompetitor4 { get; set; }
    public int MatchOfTheYearCompetitor5 { get; set; }
    public int MatchOfTheYearCompetitor6 { get; set; }
    public int MatchOfTheYearTeam1 { get; set; } = 1;
    public int MatchOfTheYearTeam2 { get; set; } = 2;
    public int MatchOfTheYearTeam3 { get; set; }
    public int MatchOfTheYearTeam4 { get; set; }
    public int MatchOfTheYearTeam5 { get; set; }
    public int MatchOfTheYearTeam6 { get; set; }

    public string Status => "Designer preview — Company End of Year Awards.";
    public ICommand AutoNameCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class BroadcasterDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING BROADCASTER #1";
    public string Name { get; set; } = "CANe (Continental Action Network)";
    public string Logo { get; set; } = "";
    public System.Windows.Media.Imaging.BitmapSource? LogoPreview => null;
    public string Profile { get; set; } = "CANe is one of North America's premier cable sports and entertainment broadcasters, known for prime-time combat sports and high-production weekly wrestling broadcasts across the United States and Canada.";
    public IReadOnlyList<WorkerOption> MediaGroups { get; } = [new(0, "None (Independent)"), new(1, "Apex Global Media")];
    public IReadOnlyList<WorkerOption> Companies { get; } = [new(0, "None (Independent)"), new(1, "Supreme Wrestling Federation (SWF)")];
    public IReadOnlyList<WorkerOption> SizeOptions { get; } = BroadcasterEditorViewModel.DefaultBroadcasterSizeOptions;
    public IReadOnlyList<WorkerOption> BroadcasterTypeOptions { get; } = BroadcasterEditorViewModel.DefaultBroadcasterTypeOptions;
    public IReadOnlyList<WorkerOption> BroadcastStyleOptions { get; } = BroadcasterEditorViewModel.DefaultBroadcastStyleOptions;
    public IReadOnlyList<WorkerOption> WrestlingStanceOptions { get; } = BroadcasterEditorViewModel.DefaultWrestlingStanceOptions;
    public IReadOnlyList<WorkerOption> RiskLevelOptions { get; } = BroadcasterEditorViewModel.DefaultRiskLevelOptions;
    public IReadOnlyList<WorkerOption> ClosureTypeOptions { get; } = BroadcasterEditorViewModel.DefaultClosureTypeOptions;
    public IReadOnlyList<WorkerOption> MinCompanySizeOptions { get; } = BroadcasterEditorViewModel.DefaultCompanySizeOptions;
    public IReadOnlyList<WorkerOption> GameAreaOptions { get; } = BroadcasterEditorViewModel.DefaultGameAreaOptions;
    public IReadOnlyList<WorkerOption> ProductionTierOptions { get; } = BroadcasterEditorViewModel.DefaultProductionTierOptions;
    public IReadOnlyList<WorkerOption> BroadcastQualityTierOptions => DatabaseClassificationCatalog.BroadcastQuality;
    public IReadOnlyList<WorkerOption> MusicTierOptions { get; } = BroadcasterEditorViewModel.DefaultMusicTierOptions;

    public int MediaGroup { get; set; } = 1;
    public int OwnerCompanyUid { get; set; }
    public int Size { get; set; } = 6;
    public int BroadcasterType { get; set; } = 2;
    public int BroadcastStyle { get; set; } = 1;
    public int WrestlingStance { get; set; } = 3;
    public int RiskLevels { get; set; } = 3;
    public DateTime? SetToOpen { get; set; } = new DateTime(1994, 1, 1);
    public DateTime? SetToClose { get; set; }
    public int ClosureType { get; set; } = 1;

    public int MinCompanySize { get; set; } = 3;
    public int CompanyBase { get; set; } = 1;
    public string MinPopularity { get; set; } = "55";
    public string MinRegions { get; set; } = "4";
    public int OnlyWithin { get; set; } = 1;
    public int MinProductionValues { get; set; } = 2;
    public int MinBroadcastQuality { get; set; } = 3;
    public int MinMusic { get; set; } = 2;
    public string MaxCompanies { get; set; } = "3";
    public string MaxBroadcastSlots { get; set; } = "5";

    public string ActiveRegionsSummary => "Active in 18 of 72 regions";
    public string Status => "Designer preview — Broadcaster.";
    public ICommand PickLogoCommand { get; } = new RelayCommand(() => { });
    public ICommand EditRegionalCoverageCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class RegionalCoverageDesignData
{
    public string BroadcasterName => "CANe (Continental Action Network)";
    public string ActiveRegionsBadge => "18 / 72";
    public string SelectedAreaHeader => "UNITED STATES COVERAGE (11 REGIONS)";
    public string SetAllAreaLabel => "Set All in United States";
    public IReadOnlyList<WorkerOption> CoverageSizeOptions { get; } = BroadcasterEditorViewModel.DefaultCoverageSizeOptions;
    public int GlobalPresetLevel { get; set; } = 4;
    public int AreaPresetLevel { get; set; } = 6;
    public IReadOnlyList<RegionalCoverageAreaSummary> Areas { get; } =
    [
        new("United States", 11, 11),
        new("Canada", 7, 7),
        new("Mexico", 6, 0),
        new("British Isles", 6, 0),
        new("Europe", 8, 0),
        new("Japan", 8, 0),
        new("India", 4, 0),
        new("Oceania", 7, 0),
        new("South America", 5, 0),
        new("Africa", 5, 0),
        new("Continental Asia", 5, 0)
    ];
    public RegionalCoverageAreaSummary? SelectedArea { get; set; }
    public IReadOnlyList<RegionalCoverageItemViewModel> CurrentAreaLeftRegions { get; } =
    [
        new(new CoverageRegionDef("United States", "CoverageGreatLakes", "Great Lakes"), 6, () => { }),
        new(new CoverageRegionDef("United States", "CoverageMidAtlantic", "Mid Atlantic"), 6, () => { }),
        new(new CoverageRegionDef("United States", "CoverageMidSouth", "Mid South"), 5, () => { }),
        new(new CoverageRegionDef("United States", "CoverageMidWest", "Mid West"), 5, () => { }),
        new(new CoverageRegionDef("United States", "CoverageNewEngland", "New England"), 6, () => { }),
        new(new CoverageRegionDef("United States", "CoverageNorthWest", "North West"), 4, () => { })
    ];
    public IReadOnlyList<RegionalCoverageItemViewModel> CurrentAreaRightRegions { get; } =
    [
        new(new CoverageRegionDef("United States", "CoverageSouthEast", "South East"), 6, () => { }),
        new(new CoverageRegionDef("United States", "CoverageSouthWest", "South West"), 5, () => { }),
        new(new CoverageRegionDef("United States", "CoverageTriState", "Tri State"), 6, () => { }),
        new(new CoverageRegionDef("United States", "CoveragePuertoRico", "Puerto Rico"), 3, () => { }),
        new(new CoverageRegionDef("United States", "CoverageHawaii", "Hawaii"), 3, () => { })
    ];

    public ICommand ApplyGlobalPresetCommand { get; } = new RelayCommand(() => { });
    public ICommand ClearAllRegionsCommand { get; } = new RelayCommand(() => { });
    public ICommand ApplyAreaPresetCommand { get; } = new RelayCommand(() => { });
    public ICommand ClearAreaCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand CancelCommand { get; } = new RelayCommand(() => { });

    public RegionalCoverageDesignData()
    {
        SelectedArea = Areas[0];
    }
}

public sealed class BroadcastingAgreementDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING BROADCASTING AGREEMENT #1";
    public string RecordName { get; set; } = "SWF Supreme TV on CANe";
    public IReadOnlyList<WorkerOption> Companies { get; } = [new(1, "Supreme Wrestling Federation (SWF)")];
    public IReadOnlyList<WorkerOption> Broadcasters { get; } = [new(1, "CANe (Continental Action Network)")];
    public IReadOnlyList<WorkerOption> TVShows { get; } = [new(1, "SWF Supreme TV")];
    public IReadOnlyList<WorkerOption> PurposeOptions { get; } = BroadcastingAgreementEditorViewModel.DefaultPurposeOptions;
    public IReadOnlyList<WorkerOption> TimeSlotOptions { get; } = BroadcastingAgreementEditorViewModel.DefaultTimeSlotOptions;

    public int SelectedCompanyUid { get; set; } = 1;
    public int SelectedBroadcasterUid { get; set; } = 1;
    public int SelectedTVShowUid { get; set; } = 1;
    public int Purpose { get; set; } = 1;
    public int TimeSlot { get; set; } = 7;
    public string Expires { get; set; } = "24";
    public string ShowsLeft { get; set; } = "96";
    public string CompanyPays { get; set; } = "0";
    public string BroadcasterPays { get; set; } = "125000";
    public string RevenueSplit { get; set; } = "50";
    public string MinimumQuality { get; set; } = "70";
    public bool TourHighlights { get; set; }

    public bool ExclusiveAllCoverage { get; set; }
    public bool OwnBroadcasterException { get; set; } = true;
    public bool ExclusiveUnitedStates { get; set; } = true;
    public bool ExclusiveCanada { get; set; } = true;
    public bool ExclusiveMexico { get; set; }
    public bool ExclusiveBritishIsles { get; set; }
    public bool ExclusiveEurope { get; set; }
    public bool ExclusiveJapan { get; set; }
    public bool ExclusiveIndia { get; set; }
    public bool ExclusiveOceania { get; set; }
    public bool ExclusiveSouthAmerica { get; set; }
    public bool ExclusiveAfrica { get; set; }
    public bool ExclusiveContinentalAsia { get; set; }

    public string Status => "Designer preview — Broadcasting Agreement.";
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class PodcastDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING PODCAST #1";
    public string Name { get; set; } = "Ringside Breakdown with Tommy & Friends";
    public string Description { get; set; } = "Weekly deep-dive podcast covering breaking wrestling news, backstage stories, PPV reviews, and long-form interviews with active stars and veteran bookers from around the globe.";
    public string Logo { get; set; } = "";
    public System.Windows.Media.Imaging.BitmapSource? LogoPreview => null;
    public int PodcastType { get; set; }
    public int ProductionFormat { get; set; } = 1;
    public bool IsActive { get; set; } = true;

    public IReadOnlyList<WorkerOption> Companies { get; } = [new(0, "None (Independent)"), new(1, "Supreme Wrestling Federation (SWF)")];
    public IReadOnlyList<WorkerOption> Workers { get; } = [new(0, "None"), new(1, "Tommy Cornell"), new(2, "Duane Fry"), new(3, "Emma Chase")];
    public IReadOnlyList<WorkerOption> Events { get; } = [new(0, "None"), new(1, "SWF Supreme Challenge 45")];
    public IReadOnlyList<WorkerOption> TVShows { get; } = [new(0, "None"), new(1, "SWF Supreme TV")];
    public IReadOnlyList<WorkerOption> PodcastTypeOptions { get; } = PodcastEditorViewModel.DefaultPodcastTypeOptions;
    public IReadOnlyList<WorkerOption> ProductionFormatOptions { get; } = PodcastEditorViewModel.DefaultProductionFormatOptions;
    public IReadOnlyList<WorkerOption> ReleaseFrequencyOptions { get; } = PodcastEditorViewModel.DefaultReleaseFrequencyOptions;

    public int OwnerCompanyUid { get; set; }
    public int OwnerWorkerUid { get; set; } = 1;
    public DateTime? EstablishmentDate { get; set; } = new DateTime(2023, 5, 15);
    public DateTime? ClosureDate { get; set; }
    public int ReleaseFrequency { get; set; } = 2;
    public DateTime? NextReleaseDate { get; set; } = new DateTime(2026, 1, 4);

    public int AssociatedEventUid { get; set; }
    public int AssociatedTVShowUid { get; set; } = 1;

    public int Host1Uid { get; set; } = 1;
    public int Host2Uid { get; set; } = 2;
    public int Host3Uid { get; set; } = 3;
    public int Host4Uid { get; set; }

    public string Status => "Designer preview — Podcast.";
    public ICommand PickLogoCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class NarrativeDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING NARRATIVE #1";
    public string NarrativeName { get; set; } = "SWF Network Expansion Deal";
    public DateTime? StartDate { get; set; } = new DateTime(2026, 3, 1);
    public DateTime? EndDate { get; set; } = new DateTime(2026, 6, 30);
    public string OccurrenceChance { get; set; } = "85";
    public int Importance { get; set; } = 2;
    public bool SingleUse { get; set; } = true;
    public string NewsPicture { get; set; } = "";
    public System.Windows.Media.Imaging.BitmapSource? NewsPicturePreview => null;
    public string NewsHeadline { get; set; } = "SWF Signs Landmark Prime-Time Streaming Deal";
    public string NewsArticle { get; set; } = "Supreme Wrestling Federation has officially announced a multi-year streaming partnership that will bring weekly flagship broadcasts to millions of new households across North America and Europe.";

    public IReadOnlyList<WorkerOption> AllTargets { get; } =
    [
        new(0, "None"),
        new(1, "[Company] Supreme Wrestling Federation (SWF)"),
        new(2, "[Worker] Tommy Cornell")
    ];
    public IReadOnlyList<WorkerOption> ImportanceOptions { get; } = NarrativeEditorViewModel.DefaultImportanceOptions;
    public IReadOnlyList<WorkerOption> RequirementTypeOptions { get; } = NarrativeEditorViewModel.DefaultRequirementTypeOptions;
    public IReadOnlyList<WorkerOption> EffectTypeOptions { get; } = NarrativeEditorViewModel.DefaultEffectTypeOptions;
    public IReadOnlyList<WorkerOption> EffectStrengthOptions { get; } = NarrativeEditorViewModel.DefaultEffectStrengthOptions;

    public IReadOnlyList<NarrativeRequirementItem> Requirements { get; } =
    [
        new() { RequirementName = "SWF Must Be Active", SummaryLine = "1. Company Is Active — Supreme Wrestling Federation (SWF)" },
        new() { RequirementName = "Tommy Cornell Active", SummaryLine = "2. Worker Is Active — Tommy Cornell" },
        new() { RequirementName = "USA Economy", SummaryLine = "3. Region Economy >= — USA (Min: 60)" }
    ];
    public NarrativeRequirementItem? SelectedRequirement { get; set; }
    public string ReqName { get; set; } = "SWF Must Be Active";
    public int ReqType { get; set; }
    public int ReqPrimaryUid { get; set; } = 1;
    public int ReqSecondaryUid { get; set; }
    public string ReqText { get; set; } = "";

    public IReadOnlyList<NarrativeEffectItem> Effects { get; } =
    [
        new() { EffectName = "SWF Prestige Boost", SummaryLine = "1. Company Prestige Increase — SWF [Large]" },
        new() { EffectName = "SWF Finances Boost", SummaryLine = "2. Company Finances Boost — SWF [Medium]" },
        new() { EffectName = "USA Wrestling Industry", SummaryLine = "3. Area Wrestling Industry — USA [Small]" }
    ];
    public NarrativeEffectItem? SelectedEffect { get; set; }
    public string EffName { get; set; } = "SWF Prestige Boost";
    public int EffType { get; set; }
    public int EffStrength { get; set; } = 3;
    public int EffPrimaryUid { get; set; } = 1;
    public int EffSecondaryUid { get; set; }
    public string EffText { get; set; } = "";

    public string Status => "Designer preview — Narrative.";
    public ICommand PickPictureCommand { get; } = new RelayCommand(() => { });
    public ICommand AddRequirementCommand { get; } = new RelayCommand(() => { });
    public ICommand UpdateRequirementCommand { get; } = new RelayCommand(() => { });
    public ICommand RemoveRequirementCommand { get; } = new RelayCommand(() => { });
    public ICommand AddEffectCommand { get; } = new RelayCommand(() => { });
    public ICommand UpdateEffectCommand { get; } = new RelayCommand(() => { });
    public ICommand RemoveEffectCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });

    public NarrativeDesignData()
    {
        SelectedRequirement = Requirements[0];
        SelectedEffect = Effects[0];
    }
}

public sealed class ChemistryDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING CHEMISTRY";
    public string RecordName { get; set; } = "Tommy Cornell & Wolf Hawkins (Opponents)";
    public int Worker1Uid { get; set; } = 1;
    public int Worker2Uid { get; set; } = 2;
    public int ChemistryType { get; set; } = 2;
    public int ChemistryLevel { get; set; } = 1;

    public IReadOnlyList<WorkerOption> Workers { get; } =
    [
        new(0, "None"),
        new(1, "Tommy Cornell"),
        new(2, "Wolf Hawkins"),
        new(3, "Alicia Strong")
    ];
    public IReadOnlyList<WorkerOption> ChemistryTypeOptions { get; } = ChemistryEditorViewModel.DefaultChemistryTypeOptions;
    public IReadOnlyList<WorkerOption> ChemistryLevelOptions { get; } = ChemistryEditorViewModel.DefaultChemistryLevelOptions;

    public string PairSummary => "Tommy Cornell & Wolf Hawkins  •  Opponents (In-Ring): Excellent";
    public string Status => "Designer preview — Chemistry.";

    public ICommand AutoNameCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class CommentaryExperienceDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING COMMENTARY EXPERIENCE";
    public string RecordName { get; set; } = "Duane Fry & Jerry Eisen";
    public int Commentator1Uid { get; set; } = 1;
    public int Commentator2Uid { get; set; } = 2;
    public int Experience { get; set; } = 4;
    public IReadOnlyList<WorkerOption> ExperienceOptions => DatabaseClassificationCatalog.CommentaryExperience;
    public string ExperienceTier => DatabaseClassificationCatalog.Label(ExperienceOptions, Experience);

    public IReadOnlyList<WorkerOption> Workers { get; } =
    [
        new(0, "None"),
        new(1, "Duane Fry"),
        new(2, "Jerry Eisen"),
        new(3, "Emma Chase")
    ];

    public string PairSummary => "Duane Fry & Jerry Eisen  •  Excellent";
    public string Status => "Designer preview — Commentary Experience.";

    public ICommand AutoNameCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class ExcursionDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING EXCURSION #1";
    public string RecordName { get; set; } = "Jay Chord (BHOTWG)";
    public int WorkerUid { get; set; } = 1;
    public int SentByUid { get; set; } = 1;
    public int SentToUid { get; set; } = 2;
    public int ReturnsToUid { get; set; } = 1;
    public int Ends { get; set; }
    public DateTime? EndDate { get; set; } = new DateTime(2027, 6, 1);

    public bool ActiveUnitedStates { get; set; }
    public bool ActiveCanada { get; set; }
    public bool ActiveMexico { get; set; }
    public bool ActiveBritishIsles { get; set; }
    public bool ActiveJapan { get; set; } = true;
    public bool ActiveEurope { get; set; }
    public bool ActiveOceania { get; set; }
    public bool ActiveIndia { get; set; }
    public bool ActiveSouthAmerica { get; set; }
    public bool ActiveAfrica { get; set; }
    public bool ActiveContinentalAsia { get; set; } = true;

    public IReadOnlyList<WorkerOption> Workers { get; } = [new(0, "None"), new(1, "Jay Chord"), new(2, "Greg Gauge")];
    public IReadOnlyList<WorkerOption> Companies { get; } = [new(0, "None"), new(1, "Supreme Wrestling Federation (SWF)"), new(2, "Burning Hammer of the Wrestling Gods (BHOTWG)")];
    public IReadOnlyList<WorkerOption> EndsOptions { get; } = ExcursionEditorViewModel.DefaultEndsOptions;

    public string ActiveAreasCountText => "Active in 2 of 11 Game Areas";
    public string SummaryText => "Jay Chord: Supreme Wrestling Federation (SWF) → Burning Hammer of the Wrestling Gods (BHOTWG)";
    public string Status => "Designer preview — Excursion.";

    public ICommand AutoNameCommand { get; } = new RelayCommand(() => { });
    public ICommand SelectAllAreasCommand { get; } = new RelayCommand(() => { });
    public ICommand ClearAllAreasCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class GraduateDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING GRADUATE #1";
    public string RecordName { get; set; } = "Jay Chord (SWF Dojo)";
    public int WorkerUid { get; set; } = 1;
    public int TrainingFacilityUid { get; set; } = 1;
    public DateTime? GraduationDate { get; set; } = new DateTime(2024, 3, 15);

    public IReadOnlyList<WorkerOption> Workers { get; } = [new(0, "None"), new(1, "Jay Chord"), new(2, "KC Glenn")];
    public IReadOnlyList<WorkerOption> TrainingFacilities { get; } = [new(0, "None"), new(1, "SWF Supreme Dojo"), new(2, "DeColt Power House")];

    public string GraduateSummary => "Jay Chord  •  SWF Supreme Dojo  (2024-03-15)";
    public string Status => "Designer preview — Graduate.";

    public ICommand AutoNameCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class ScandalDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING SCANDAL";
    public string RecordName { get; set; } = "Tommy Cornell — Backstage Fight / Altercation";
    public int WorkerUid { get; set; } = 1;
    public int ScandalType { get; set; } = 1;
    public int Severity { get; set; } = 3;
    public DateTime? ScandalDate { get; set; } = new DateTime(2026, 2, 14);
    public DateTime? ExpiryDate { get; set; } = new DateTime(2027, 2, 14);
    public string Description { get; set; } = "Heated locker room confrontation following a main event finish led to a brief suspension and widespread dirt-sheet coverage.";

    public IReadOnlyList<WorkerOption> Workers { get; } = [new(0, "None"), new(1, "Tommy Cornell"), new(2, "Wolf Hawkins")];
    public IReadOnlyList<WorkerOption> ScandalTypeOptions { get; } = ScandalEditorViewModel.DefaultScandalTypeOptions;
    public IReadOnlyList<WorkerOption> SeverityOptions { get; } = ScandalEditorViewModel.DefaultSeverityOptions;

    public string SummaryText => "Tommy Cornell  •  Backstage Fight / Altercation (Major)";
    public string Status => "Designer preview — Scandal.";

    public ICommand AutoNameCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class PodcastAgreementDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING PODCAST AGREEMENT #1";
    public int PodcastUid { get; set; } = 1;
    public int CompanyUid { get; set; } = 1;
    public DateTime? StartDate { get; set; } = new DateTime(2026, 1, 1);
    public DateTime? ExpiryDate { get; set; } = new DateTime(2027, 1, 1);
    public string MonthlyCompensation { get; set; } = "5000";

    public IReadOnlyList<WorkerOption> Podcasts { get; } = [new(0, "None"), new(1, "Ringside Breakdown with Tommy & Friends")];
    public IReadOnlyList<WorkerOption> Companies { get; } = [new(0, "None"), new(1, "Supreme Wrestling Federation (SWF)")];

    public string AgreementSummary => "Ringside Breakdown with Tommy & Friends  ×  Supreme Wrestling Federation (SWF)  •  $5,000/mo";
    public string Status => "Designer preview — Podcast Agreement.";

    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class InjuryHistoryDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING INJURY HISTORY #1";
    public string RecordName { get; set; } = "Tommy Cornell — Torn ACL";
    public int WorkerUid { get; set; } = 1;
    public int InjuryUid { get; set; } = 1;
    public DateTime? InjuryDate { get; set; } = new DateTime(2025, 8, 19);
    public int CausedByUid { get; set; } = 2;

    public IReadOnlyList<WorkerOption> Workers { get; } = [new(0, "None"), new(1, "Tommy Cornell"), new(2, "Wolf Hawkins")];
    public IReadOnlyList<WorkerOption> CausedByWorkers { get; } = [new(0, "None / Accidental"), new(1, "Tommy Cornell"), new(2, "Wolf Hawkins")];
    public IReadOnlyList<WorkerOption> Injuries { get; } = [new(0, "None"), new(1, "Torn ACL"), new(2, "Separated Shoulder")];

    public string SummaryText => "Tommy Cornell  •  Torn ACL (2025-08-19)  •  Caused by Wolf Hawkins";
    public string Status => "Designer preview — Injury History.";

    public ICommand AutoNameCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class MediaGroupDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING MEDIA GROUP #1";
    public string Name { get; set; } = "Apex Global Media";
    public IReadOnlyList<string> MemberBroadcasters { get; } = ["CANe (Continental Action Network)", "Apex Sports PPV"];
    public string MembersSummary => "2 assigned broadcaster(s): CANe (Continental Action Network), Apex Sports PPV";
    public string Status => "Designer preview — Media Group.";

    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class CompanySponsorshipDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING SPONSORSHIP #1";
    public int CompanyUid { get; set; } = 1;
    public int BrandUid { get; set; } = 1;
    public int Significance { get; set; } = 3;
    public int SponsorshipType { get; set; } = 1;
    public string AnnualValue { get; set; } = "250000";
    public DateTime? StartDate { get; set; } = new DateTime(2026, 1, 1);
    public DateTime? ExpiryDate { get; set; } = new DateTime(2028, 12, 31);
    public int VenueUid { get; set; } = 1;
    public string OriginalVenueName { get; set; } = "Pennsylvania Park Arena";
    public string SponsoredVenueName { get; set; } = "Volt Energy Arena";

    public IReadOnlyList<WorkerOption> Companies { get; } = [new(0, "None"), new(1, "Supreme Wrestling Federation (SWF)")];
    public IReadOnlyList<WorkerOption> CommercialBrands { get; } = [new(0, "None"), new(1, "Volt Energy Drink")];
    public IReadOnlyList<WorkerOption> Venues { get; } = [new(0, "None"), new(1, "Pennsylvania Park Arena")];
    public IReadOnlyList<WorkerOption> SignificanceOptions { get; } = CompanySponsorshipEditorViewModel.DefaultSignificanceOptions;
    public IReadOnlyList<WorkerOption> SponsorshipTypeOptions { get; } = CompanySponsorshipEditorViewModel.DefaultSponsorshipTypeOptions;

    public string DealSummary => "Supreme Wrestling Federation (SWF)  ×  Volt Energy Drink  •  Venue Naming Rights ($250,000/yr)";
    public string Status => "Designer preview — Company Sponsorship.";

    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class WorkerRelationshipDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING WORKER RELATIONSHIP";
    public string RecordName { get; set; } = "Dorian Vale & Marissa Keene";
    public int Worker1Uid { get; set; } = 1;
    public int Worker2Uid { get; set; } = 2;
    public int FamilyRelationship { get; set; } = 0;
    public int PersonalRelationship { get; set; } = 1;
    public int ProfessionalRelationship { get; set; } = 1;
    public int RomanticRelationship { get; set; }
    public bool MentorProtege { get; set; } = true;

    public IReadOnlyList<WorkerOption> Workers { get; } = [new(0, "None"), new(1, "Dorian Vale"), new(2, "Marissa Keene")];
    public IReadOnlyList<WorkerOption> FamilyOptions { get; } = WorkerRelationshipEditorViewModel.DefaultFamilyOptions;
    public IReadOnlyList<WorkerOption> PersonalOptions { get; } = WorkerRelationshipEditorViewModel.DefaultPersonalOptions;
    public IReadOnlyList<WorkerOption> ProfessionalOptions { get; } = WorkerRelationshipEditorViewModel.DefaultProfessionalOptions;
    public IReadOnlyList<WorkerOption> RomanticOptions { get; } = WorkerRelationshipEditorViewModel.DefaultRomanticOptions;

    public string SummaryText => "Sam Strong & Alicia Strong  —  Parent / Child  •  Best Friends  •  Loyal  •  Mentor / Protégé";
    public string Status => "Designer preview — Worker Relationship.";

    public ICommand AutoNameCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class TrainingFacilityDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING FACILITY #1";
    public string Name { get; set; } = "SWF Supreme Dojo";
    public string Logo { get; set; } = "swf_dojo.png";
    public System.Windows.Media.Imaging.BitmapSource? LogoPreview => null;
    public string Profile { get; set; } = "Premier developmental training center operated by Supreme Wrestling Federation, specializing in television-ready entertainers and sound technical fundamentals.";
    public int FacilityType { get; set; } = 1;
    public int OwnerCompanyUid { get; set; } = 1;
    public int ManagingCompanyUid { get; set; } = 1;
    public int Location { get; set; } = 1;
    public int Training { get; set; } = 60;
    public int Facilities { get; set; } = 80;
    public int Graduates { get; set; } = 3;
    public int AiGraduateHiring { get; set; } = 2;
    public int Graduation { get; set; } = 1;
    public int TryoutDuration { get; set; } = 2;
    public bool AllowGraduations { get; set; } = true;
    public DateTime? SetToOpen { get; set; } = new DateTime(2004, 1, 1);
    public DateTime? SetToClose { get; set; }
    public int ClosureType { get; set; } = 1;
    public string MinGraduateWeight { get; set; } = "165";
    public string MaxGraduateWeight { get; set; } = "290";

    public bool StyleRegular { get; set; } = true;
    public bool StyleEntertainer { get; set; } = true;
    public bool StyleComedy { get; set; }
    public bool StylePowerhouse { get; set; } = true;
    public bool StyleImpactful { get; set; }
    public bool StyleStriker { get; set; }
    public bool StyleBrawler { get; set; } = true;
    public bool StyleHardcore { get; set; }
    public bool StylePsychopath { get; set; }
    public bool StyleLuchador { get; set; }
    public bool StyleHighFlyer { get; set; }
    public bool StyleTechnician { get; set; } = true;
    public bool StyleTechnicianFlyer { get; set; }
    public bool StyleTechnicianStriker { get; set; }
    public bool StyleDaredevil { get; set; }
    public bool StyleMmaCrossover { get; set; }

    public IReadOnlyList<WorkerOption> Companies { get; } = [new(0, "None (Independent)"), new(1, "Supreme Wrestling Federation (SWF)")];
    public IReadOnlyList<WorkerOption> GameAreas { get; } = BroadcasterEditorViewModel.DefaultGameAreaOptions;
    public IReadOnlyList<WorkerOption> FacilityTypeOptions { get; } = TrainingFacilityEditorViewModel.DefaultFacilityTypeOptions;
    public IReadOnlyList<WorkerOption> RatingTierOptions { get; } = TrainingFacilityEditorViewModel.DefaultRatingTierOptions;
    public IReadOnlyList<WorkerOption> GraduatesRateOptions { get; } = TrainingFacilityEditorViewModel.DefaultGraduatesRateOptions;
    public IReadOnlyList<WorkerOption> AiHiringOptions { get; } = TrainingFacilityEditorViewModel.DefaultAiHiringOptions;
    public IReadOnlyList<WorkerOption> GraduationTypeOptions { get; } = TrainingFacilityEditorViewModel.DefaultGraduationTypeOptions;
    public IReadOnlyList<WorkerOption> TryoutDurationOptions { get; } = TrainingFacilityEditorViewModel.DefaultTryoutDurationOptions;
    public IReadOnlyList<WorkerOption> ClosureTypeOptions { get; } = TrainingFacilityEditorViewModel.DefaultClosureTypeOptions;

    public string ActiveStylesCountText => "5 of 16 Styles Enabled";
    public string FacilitySummary => "SWF Supreme Dojo\nOwner: Supreme Wrestling Federation (SWF)  •  Region: United States";
    public string Status => "Designer preview — Training Facility.";

    public ICommand PickLogoCommand { get; } = new RelayCommand(() => { });
    public ICommand SelectAllStylesCommand { get; } = new RelayCommand(() => { });
    public ICommand ClearAllStylesCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class VenuesAndLocationsDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING VENUE #1";
    public string RecordName { get; set; } = "The Garden (Tri State)";
    public string InGameName { get; set; } = "The Garden";
    public string Description { get; set; } = "Historic metropolitan arena renowned for packed sellout crowds, raucous atmosphere, and landmark championship bouts spanning five decades.";
    public int Region { get; set; } = 9;
    public int VenueType { get; set; } = 1;
    public string Capacity { get; set; } = "20000";
    public int Importance { get; set; } = 4;
    public int OwnedBy { get; set; }
    public bool WrestlingHotbed { get; set; } = true;
    public bool OneCompanyPerNight { get; set; } = true;
    public DateTime? SetToOpen { get; set; } = new DateTime(1968, 2, 11);
    public DateTime? SetToClose { get; set; }
    public int ClosureType { get; set; } = 1;
    public int ManagementType { get; set; } = 2;
    public string HireCost { get; set; } = "45000";

    public IReadOnlyList<WorkerOption> Companies { get; } = [new(0, "None (Public / Independent)"), new(1, "Supreme Wrestling Federation (SWF)")];
    public IReadOnlyList<WorkerOption> RegionOptions { get; } = VenuesAndLocationsEditorViewModel.DefaultRegionOptions;
    public IReadOnlyList<WorkerOption> VenueTypeOptions { get; } = VenuesAndLocationsEditorViewModel.DefaultVenueTypeOptions;
    public IReadOnlyList<WorkerOption> ImportanceOptions { get; } = VenuesAndLocationsEditorViewModel.DefaultImportanceOptions;
    public IReadOnlyList<WorkerOption> ClosureTypeOptions { get; } = VenuesAndLocationsEditorViewModel.DefaultClosureTypeOptions;
    public IReadOnlyList<WorkerOption> ManagementTypeOptions { get; } = VenuesAndLocationsEditorViewModel.DefaultManagementTypeOptions;

    public string VenueSummary => "The Garden  •  Arena  •  United States — Tri State  •  Cap: 20,000";
    public string EconomicsSummary => "Hire Cost: $45,000 ($2.25/seat)  •  Owner: None (Public / Independent)  •  Wrestling Hotbed";
    public string Status => "Designer preview — Venues & Locations.";

    public ICommand AutoNameCommand { get; } = new RelayCommand(() => { });
    public ICommand ClearOpenDateCommand { get; } = new RelayCommand(() => { });
    public ICommand ClearCloseDateCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class MatchTypeDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING MATCH TYPE #1";
    public string RecordName { get; set; } = "1 vs 1: Hell Inside The Cell";
    public string MatchName { get; set; } = "Hell Inside The Cell";
    public string Description { get; set; } = "Brutal enclosed steel structure match with no disqualifications, no count-outs, and high injury risk reserved for major rivalry blowoffs.";
    public int MatchType { get; set; } = 1;
    public int MatchPrestige { get; set; } = 4;
    public int MinCompanySize { get; set; } = 3;
    public int MatchHeld { get; set; } = 1;
    public int MatchEntrances { get; set; } = 1;
    public int MatchRules { get; set; } = 1;
    public int InjuryRisk { get; set; } = 4;
    public int ContentRisk { get; set; } = 3;
    public bool HasNameValue { get; set; } = true;
    public bool DefaultMatch { get; set; }
    public bool BasicMatch { get; set; }
    public string NonWrestlingTime { get; set; } = "4";
    public string MinimumTime { get; set; } = "15";
    public string MaximumTime { get; set; } = "45";

    public bool SteelCage { get; set; }
    public bool SteelCell { get; set; } = true;
    public bool SteelChamber { get; set; }
    public bool Tables { get; set; } = true;
    public bool Ladders { get; set; }
    public bool OverheadWires { get; set; }
    public bool Pole { get; set; }
    public bool BarbedWire { get; set; }
    public bool Scaffold { get; set; }
    public bool Fire { get; set; }
    public bool TrappingItem { get; set; }
    public bool LightTubes { get; set; }
    public bool BedOfNails { get; set; }
    public bool Thumbtacks { get; set; }
    public bool BarbedWireCage { get; set; }
    public bool BarbedWireBoards { get; set; }
    public bool Weapons { get; set; } = true;
    public bool Glass { get; set; }
    public bool Explosives { get; set; }
    public bool StrapChain { get; set; }
    public bool DoubleRing { get; set; }
    public bool TripleRing { get; set; }
    public bool SteelChain { get; set; }
    public bool ElectrifiedCage { get; set; }
    public bool NoRopes { get; set; }
    public bool WeaponsCage { get; set; }
    public bool SharkCage { get; set; }
    public bool Lumberjacks { get; set; }

    public bool Pinfall { get; set; } = true;
    public bool Submission { get; set; } = true;
    public bool CountOut { get; set; }
    public bool Disqualification { get; set; }
    public bool TimeLimit { get; set; }
    public bool Stoppage { get; set; } = true;
    public bool TableBreak { get; set; }
    public bool ItemRetrieval { get; set; }
    public bool CageEscape { get; set; }
    public bool ThrowFromRing { get; set; }
    public bool FirstBlood { get; set; }
    public bool TrapWithinItem { get; set; }
    public bool Strip { get; set; }
    public bool TenCount { get; set; }
    public bool TenCountFollowingPinfall { get; set; }
    public bool ThrowFromScaffold { get; set; }
    public bool KnockOut { get; set; } = true;
    public bool SetOnFire { get; set; }
    public bool TouchEachCorner { get; set; }
    public bool Surrender { get; set; }
    public bool JudgesDecision { get; set; }
    public bool CrossFinishLine { get; set; }

    public IReadOnlyList<WorkerOption> MatchFormatOptions { get; } = MatchTypeEditorViewModel.DefaultMatchFormatOptions;
    public IReadOnlyList<WorkerOption> MatchPrestigeOptions { get; } = MatchTypeEditorViewModel.DefaultMatchPrestigeOptions;
    public IReadOnlyList<WorkerOption> MinCompanySizeOptions { get; } = BroadcasterEditorViewModel.DefaultCompanySizeOptions;
    public IReadOnlyList<WorkerOption> MatchHeldOptions { get; } = MatchTypeEditorViewModel.DefaultMatchHeldOptions;
    public IReadOnlyList<WorkerOption> MatchEntrancesOptions { get; } = MatchTypeEditorViewModel.DefaultMatchEntrancesOptions;
    public IReadOnlyList<WorkerOption> MatchRulesOptions { get; } = MatchTypeEditorViewModel.DefaultMatchRulesOptions;
    public IReadOnlyList<WorkerOption> RiskOptions { get; } = MatchTypeEditorViewModel.DefaultRiskOptions;

    public string EquipmentCountText => "3 of 28 Equipment / Stipulations Enabled";
    public string VictoryCountText => "4 of 22 Victory Conditions Enabled";
    public string Status => "Designer preview — Match Types.";

    public ICommand AutoNameCommand { get; } = new RelayCommand(() => { });
    public ICommand ClearEquipmentCommand { get; } = new RelayCommand(() => { });
    public ICommand StandardVictoryCommand { get; } = new RelayCommand(() => { });
    public ICommand ClearVictoryCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class FreePictureDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING PICTURE: MaskedLuchador_01.jpg";
    public string Picture { get; set; } = "MaskedLuchador_01.jpg";
    public System.Windows.Media.Imaging.BitmapSource? PicturePreview => null;
    public int Gender { get; set; }
    public bool DeleteAfterUse { get; set; } = true;
    public DateTime? AvailableFrom { get; set; } = new DateTime(1995, 1, 1);
    public DateTime? AvailableUntil { get; set; }
    public bool Masked { get; set; } = true;
    public int MaskColour { get; set; } = 3;
    public bool Bald { get; set; }

    public bool Wrestler { get; set; } = true;
    public bool Referee { get; set; }
    public bool Announcer { get; set; }
    public bool ColourCommentator { get; set; }
    public bool Manager { get; set; } = true;
    public bool Producer { get; set; }
    public bool Personality { get; set; }

    public string MinimumWeight { get; set; } = "165";
    public string MaximumWeight { get; set; } = "235";
    public int MinimumHeight { get; set; } = 2;
    public int MaximumHeight { get; set; } = 4;

    public IReadOnlyList<WorkerOption> GenderOptions { get; } = FreePictureEditorViewModel.DefaultGenderOptions;
    public IReadOnlyList<WorkerOption> MaskColourOptions { get; } = FreePictureEditorViewModel.DefaultMaskColourOptions;
    public IReadOnlyList<WorkerOption> HeightOptions { get; } = FreePictureEditorViewModel.DefaultHeightOptions;

    public string ActiveRolesCountText => "2 of 7 Worker Roles Eligible";
    public string PictureSummary => "MaskedLuchador_01.jpg  •  Male  •  Masked";
    public string Status => "Designer preview — Free Pictures.";

    public ICommand PickPictureCommand { get; } = new RelayCommand(() => { });
    public ICommand ClearPictureCommand { get; } = new RelayCommand(() => { });
    public ICommand ClearFromDateCommand { get; } = new RelayCommand(() => { });
    public ICommand ClearUntilDateCommand { get; } = new RelayCommand(() => { });
    public ICommand SelectAllRolesCommand { get; } = new RelayCommand(() => { });
    public ICommand ClearAllRolesCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class ShowHistoryDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING SHOW HISTORY #1";
    public string RecordName { get; set; } = "SWF Supreme Challenge 45 (2025)";
    public string ShowName { get; set; } = "SWF Supreme Challenge 45";
    public int FedUid { get; set; } = 1;
    public int ShowType { get; set; } = 1;
    public int ShowUid { get; set; } = 1;
    public int Brand { get; set; }
    public DateTime? ShowDate { get; set; } = new DateTime(2025, 7, 13);
    public DateTime? BroadcastDate { get; set; } = new DateTime(2025, 7, 13);
    public int Region { get; set; } = 9;
    public int Venue { get; set; } = 1;
    public string Attendance { get; set; } = "19500";
    public string OverallRating { get; set; } = "92";
    public bool SellOut { get; set; } = true;
    public string ShowDuration { get; set; } = "180";
    public string ShowDescription { get; set; } = "Flagship annual pay-per-view emanated from a sold-out Empire Center Arena in Tri State. Headlined by Tommy Cornell defending the SWF World Heavyweight Championship against Wolf Hawkins in a 28-minute classic.";

    public IReadOnlyList<WorkerOption> Companies { get; } = [new(0, "None / Independent"), new(1, "Supreme Wrestling Federation")];
    public IReadOnlyList<WorkerOption> ShowTypeOptions { get; } = ShowHistoryEditorViewModel.DefaultShowTypeOptions;
    public IReadOnlyList<WorkerOption> PlacementOptions { get; } = ShowHistoryEditorViewModel.DefaultPlacementOptions;
    public IReadOnlyList<WorkerOption> MatchResultOptions { get; } = ShowHistoryEditorViewModel.DefaultMatchResultOptions;
    public IReadOnlyList<WorkerOption> WinningSideOptions { get; } = ShowHistoryEditorViewModel.DefaultWinningSideOptions;
    public IReadOnlyList<WorkerOption> SideOptions { get; } = ShowHistoryEditorViewModel.DefaultSideOptions;
    public IReadOnlyList<WorkerOption> LinkedShows { get; } = [new(0, "None / One-Off Show"), new(1, "SWF Supreme Challenge")];
    public IReadOnlyList<WorkerOption> Brands { get; } = [new(0, "None (All)"), new(1, "Supreme Brand")];
    public IReadOnlyList<WorkerOption> RegionOptions { get; } = VenuesAndLocationsEditorViewModel.DefaultRegionOptions;
    public IReadOnlyList<WorkerOption> Venues { get; } = [new(0, "Unspecified Venue"), new(1, "Empire Center Arena")];
    public IReadOnlyList<WorkerOption> Broadcasters { get; } = [new(0, "None"), new(1, "CANe Pay-Per-View"), new(2, "EuroSport Combat")];
    public IReadOnlyList<WorkerOption> MatchTypes { get; } = [new(0, "Standard Match"), new(1, "1 vs 1 Singles")];
    public IReadOnlyList<WorkerOption> Workers { get; } = [new(0, ""), new(1, "Tommy Cornell"), new(2, "Wolf Hawkins")];
    public IReadOnlyList<WorkerOption> Titles { get; } = [new(0, "None"), new(1, "SWF World Heavyweight")];

    public IReadOnlyList<ShowCardSegmentRow> CardSegments { get; } =
    [
        new(1, "Pre", true, "KC Glenn def. Spencer Spade (Singles)", 11, 79, null, null),
        new(2, "Main", false, "Opening Promo — Tommy Cornell & Wolf Hawkins", 9, 89, null, null),
        new(3, "Main", true, "SWF Tag Titles: The Bumfholes def. Awesomeness (Retained)", 16, 85, null, null),
        new(4, "Main", true, "North American Title: Jay Chord def. Joey Morgan (NEW)", 19, 88, null, null),
        new(5, "Main", false, "Backstage Confrontation — Christian Faith & Remo", 6, 84, null, null),
        new(6, "Main", true, "SWF World Title: Tommy Cornell def. Wolf Hawkins", 28, 95, null, null)
    ];

    public IReadOnlyList<ShowHistoryBroadcastRow> BroadcastHistoryItems { get; } =
    [
        new(1, 1, "CANe Pay-Per-View", new DateTime(2025, 7, 13), 0, 485200),
        new(2, 2, "EuroSport Combat", new DateTime(2025, 7, 14), 1120000, 0)
    ];

    public IReadOnlyList<MatchCompetitorDraft> MatchCompetitors { get; } =
    [
        new(1, "Tommy Cornell", 1, 1, 95),
        new(2, "Wolf Hawkins", 2, 2, 92)
    ];

    public IReadOnlyList<AngleParticipantDraft> AngleParticipants { get; } =
    [
        new(1, "Tommy Cornell", 1, 94),
        new(2, "Wolf Hawkins", 2, 91)
    ];

    public ShowCardSegmentRow? SelectedCardSegment { get; set; }
    public ShowHistoryBroadcastRow? SelectedBroadcast { get; set; }
    public MatchCompetitorDraft? SelectedMatchCompetitor { get; set; }
    public AngleParticipantDraft? SelectedAngleParticipant { get; set; }

    public bool IsBroadcastPopupOpen => false;
    public bool IsMatchPopupOpen => false;
    public bool IsAnglePopupOpen => false;
    public bool IsCompetitorEditorOpen => false;
    public string CompetitorEditorTitle => "ADD COMPETITOR";
    public bool IsParticipantEditorOpen => false;
    public string ParticipantEditorTitle => "ADD PARTICIPANT";

    public string BroadcastPopupTitle => "ADD / EDIT BROADCAST HISTORY";
    public int BcBroadcasterUid { get; set; } = 1;
    public DateTime? BcBroadcastDate { get; set; } = new DateTime(2025, 7, 13);
    public string BcViewers { get; set; } = "0";
    public string BcPpvBuys { get; set; } = "485200";

    public string MatchPopupTitle => "ADD / EDIT MATCH HISTORY";
    public string MRecordName { get; set; } = "SWF World Title: Tommy Cornell def. Wolf Hawkins";
    public string MOrder { get; set; } = "6";
    public int MPlacement { get; set; } = 2;
    public int MMatchTypeUid { get; set; } = 1;
    public string MDuration { get; set; } = "28";
    public string MRating { get; set; } = "95";
    public int MResult { get; set; } = 1;
    public int MWinningSide { get; set; } = 1;
    public IReadOnlyList<WorkerOption> CompetitorResultOptions { get; } = [new(0, "None"), new(1, "Tommy Cornell"), new(2, "Wolf Hawkins")];
    public int? MVictorOrder { get; set; } = 1;
    public int? MDefeatedOrder { get; set; } = 2;
    public int MTitle1Uid { get; set; } = 1;
    public bool MTitle1Changed { get; set; }
    public int MTitle2Uid { get; set; }
    public bool MTitle2Changed { get; set; }
    public int MTitle3Uid { get; set; }
    public bool MTitle3Changed { get; set; }
    public string MNotes { get; set; } = "Five-star championship classic.";
    public int MCompWorkerUid { get; set; } = 0;
    public bool IsMatchCustomWorker => MCompWorkerUid == 0;
    public string MCompCustomName { get; set; } = "";
    public int MCompSide { get; set; } = 1;
    public string MCompRating { get; set; } = "95";

    public string AnglePopupTitle => "ADD / EDIT ANGLE HISTORY";
    public string ARecordName { get; set; } = "Opening Promo — Tommy Cornell & Wolf Hawkins";
    public string AOrder { get; set; } = "2";
    public int APlacement { get; set; } = 2;
    public string ADuration { get; set; } = "9";
    public string ARating { get; set; } = "89";
    public string AOutput { get; set; } = "Heated war of words before the main event.";
    public int APartWorkerUid { get; set; } = 0;
    public bool IsAngleCustomWorker => APartWorkerUid == 0;
    public string APartCustomName { get; set; } = "";
    public string APartOrder { get; set; } = "1";
    public string APartRating { get; set; } = "94";

    public string CardSummaryText => "Matches: 4  •  Angles: 2  •  Broadcasts: 2";
    public string Status => "Designer preview — Show History.";

    public ICommand AutoNameCommand { get; } = new RelayCommand(() => { });
    public ICommand ClearBroadcastDateCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
    public ICommand AddBroadcastCommand { get; } = new RelayCommand(() => { });
    public ICommand EditBroadcastCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteBroadcastCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveBroadcastPopupCommand { get; } = new RelayCommand(() => { });
    public ICommand AddMatchCommand { get; } = new RelayCommand(() => { });
    public ICommand EditMatchCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteMatchCommand { get; } = new RelayCommand(() => { });
    public ICommand AddMatchCompetitorCommand { get; } = new RelayCommand(() => { });
    public ICommand RemoveMatchCompetitorCommand { get; } = new RelayCommand(() => { });
    public ICommand OpenAddCompetitorCommand { get; } = new RelayCommand(() => { });
    public ICommand OpenEditCompetitorCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCompetitorEditorCommand { get; } = new RelayCommand(() => { });
    public ICommand CancelCompetitorEditorCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveMatchPopupCommand { get; } = new RelayCommand(() => { });
    public ICommand AddAngleCommand { get; } = new RelayCommand(() => { });
    public ICommand EditAngleCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteAngleCommand { get; } = new RelayCommand(() => { });
    public ICommand AddAngleParticipantCommand { get; } = new RelayCommand(() => { });
    public ICommand RemoveAngleParticipantCommand { get; } = new RelayCommand(() => { });
    public ICommand OpenAddParticipantCommand { get; } = new RelayCommand(() => { });
    public ICommand OpenEditParticipantCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveParticipantEditorCommand { get; } = new RelayCommand(() => { });
    public ICommand CancelParticipantEditorCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAnglePopupCommand { get; } = new RelayCommand(() => { });
    public ICommand EditSelectedSegmentCommand { get; } = new RelayCommand(() => { });
    public ICommand RemoveSelectedSegmentCommand { get; } = new RelayCommand(() => { });
    public ICommand MoveSegmentUpCommand { get; } = new RelayCommand(() => { });
    public ICommand MoveSegmentDownCommand { get; } = new RelayCommand(() => { });
    public ICommand ClosePopupCommand { get; } = new RelayCommand(() => { });

    public ShowHistoryDesignData()
    {
        SelectedCardSegment = CardSegments[5];
        SelectedBroadcast = BroadcastHistoryItems[0];
        SelectedMatchCompetitor = MatchCompetitors[0];
        SelectedAngleParticipant = AngleParticipants[0];
    }
}

public sealed class Power500DesignData
{
    public bool IsExistingYear => true;
    public string ScreenSubtitle => "EDITING 2025 POWER 500";
    public string RankingYear { get; set; } = "2025";
    public string EntryPosition { get; set; } = "1";
    public int EntryWorkerUid { get; set; } = 1;
    public string WorkerFilterText { get; set; } = "";
    public string ListFilterText { get; set; } = "";

    public IReadOnlyList<WorkerOption> FilteredWorkers { get; } =
    [
        new(0, "Select Worker..."),
        new(1, "Tommy Cornell"),
        new(2, "Wolf Hawkins"),
        new(3, "Jay Chord"),
        new(4, "KC Glenn"),
        new(5, "Spencer Spade")
    ];

    public IReadOnlyList<Power500EntryRow> FilteredRankings { get; } =
    [
        new(1, 1, "Tommy Cornell"),
        new(2, 2, "Wolf Hawkins"),
        new(3, 3, "Jay Chord"),
        new(4, 4, "KC Glenn"),
        new(5, 5, "Spencer Spade")
    ];

    public Power500EntryRow? SelectedEntry { get; set; }
    public string SummaryText => "Year 2025  •  5 / 500 Ranked  •  #1: Tommy Cornell";
    public string Status => "Designer preview — Power 500.";

    public ICommand LoadYearCommand { get; } = new RelayCommand(() => { });
    public ICommand AddOrUpdateRankCommand { get; } = new RelayCommand(() => { });
    public ICommand MoveRankUpCommand { get; } = new RelayCommand(() => { });
    public ICommand MoveRankDownCommand { get; } = new RelayCommand(() => { });
    public ICommand RemoveRankCommand { get; } = new RelayCommand(() => { });
    public ICommand ClearYearCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });

    public Power500DesignData()
    {
        SelectedEntry = FilteredRankings[0];
    }
}

public sealed class OnThisDayDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING ON THIS DAY #1";
    public string RecordName { get; set; } = "Jul 13, 2005 — Tommy Cornell Wins SWF World Title";
    public int Category { get; set; } = 2;
    public DateTime? HistoricalDate { get; set; } = new DateTime(2005, 7, 13);
    public string HistoricalText { get; set; } = "On this day in 2005, Tommy Cornell defeated Sam Strong in front of a sold-out Empire Center Arena crowd to capture the SWF World Heavyweight Championship for the first time, ushering in a new era for the promotion.";

    public IReadOnlyList<WorkerOption> CategoryOptions { get; } = OnThisDayEditorViewModel.DefaultCategoryOptions;
    public string AnniversarySummary => "Championship History  •  Triggers every July 13 (Original: 2005-07-13)  •  214 chars";
    public string Status => "Designer preview — On This Day.";

    public ICommand AutoNameCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class TributeShowDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING TRIBUTE SHOW #1";
    public string Name { get; set; } = "Sam Strong Memorial Cup";
    public string Logo { get; set; } = "";
    public System.Windows.Media.Imaging.BitmapSource? LogoPreview => null;
    public int TributeToWorkerUid { get; set; } = 1;
    public int TributeToFedUid { get; set; }
    public int Size { get; set; } = 2;
    public int TributeDivision { get; set; }
    public string Postfix { get; set; } = "12";
    public bool Numerals { get; set; } = true;
    public string NumeralsLabel => "Use Roman Numerals (XII)";

    public int Held { get; set; }
    public int SchedulePosition { get; set; } = 20;
    public int EventShift { get; set; }
    public int EventLockMonth { get; set; } = 5;
    public DateTime? NextTributeDate { get; set; } = new DateTime(2026, 5, 16);
    public int AreaUid { get; set; }

    public bool Usa { get; set; } = true;
    public bool Canada { get; set; } = true;
    public bool Mexico { get; set; } = true;
    public bool BritishIsles { get; set; }
    public bool Europe { get; set; }
    public bool Japan { get; set; } = true;
    public bool India { get; set; }
    public bool Oceania { get; set; }
    public bool SouthAmerica { get; set; }
    public bool Africa { get; set; }
    public bool ContinentalAsia { get; set; }

    public IReadOnlyList<WorkerOption> Workers { get; } = [new(0, "None"), new(1, "Sam Strong")];
    public IReadOnlyList<WorkerOption> Companies { get; } = [new(0, "None"), new(1, "Supreme Wrestling Federation")];
    public IReadOnlyList<WorkerOption> ShowSizeOptions { get; } = TributeShowEditorViewModel.DefaultShowSizeOptions;
    public IReadOnlyList<WorkerOption> TributeDivisionOptions { get; } = TributeShowEditorViewModel.DefaultTributeDivisionOptions;
    public IReadOnlyList<WorkerOption> HeldOptions { get; } = TributeShowEditorViewModel.DefaultHeldOptions;
    public IReadOnlyList<WorkerOption> SchedulePositionOptions { get; } = TributeShowEditorViewModel.DefaultSchedulePositionOptions;
    public IReadOnlyList<WorkerOption> EventShiftOptions { get; } = TributeShowEditorViewModel.DefaultEventShiftOptions;
    public IReadOnlyList<WorkerOption> MonthOptions { get; } = TributeShowEditorViewModel.DefaultMonthOptions;
    public IReadOnlyList<WorkerOption> GameAreaOptions { get; } = TributeShowEditorViewModel.DefaultGameAreaOptions;

    public string Status => "Designer preview — Tribute Shows.";

    public ICommand PickLogoCommand { get; } = new RelayCommand(() => { });
    public ICommand ClearLogoCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class WrestlingMoveDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING MOVE #1";
    public string MoveName { get; set; } = "Rough Ride";
    public string ShortDescription { get; set; } = "High-impact elevated shoulder breaker dropped across the knee.";
    public int MoveType { get; set; }
    public bool CanCauseBlood { get; set; }
    public bool CanBeDoneOntoChair { get; set; } = true;
    public bool CanBeDoneThroughTable { get; set; } = true;
    public bool CanBeDoneOffLadders { get; set; }
    public bool CanBeDoneInRing { get; set; } = true;
    public bool CanBeDoneOutsideRing { get; set; } = true;
    public int CanBeDoneOn { get; set; } = 1;
    public string MaximumWeightDifference { get; set; } = "80";
    public string MaximumVictimWeight { get; set; } = "320";

    public IReadOnlyList<WorkerOption> MoveTypeOptions { get; } = WrestlingMoveEditorViewModel.DefaultMoveTypeOptions;
    public IReadOnlyList<WorkerOption> CanBeDoneOnOptions { get; } = WrestlingMoveEditorViewModel.DefaultCanBeDoneOnOptions;
    public string MoveSummary => "Rough Ride  •  Impact  •  In-Ring, Outside, Chair, Table\nMax Diff: 80 lbs  •  Max Victim: 320 lbs";
    public string Status => "Designer preview — Wrestling Moves.";

    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class MoveSetDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING MOVESET #1";
    public string RecordName { get; set; } = "Tommy Cornell — Classic Technician";
    public string MoveFilterText { get; set; } = "";
    public string ArsenalFilterText { get; set; } = "";
    public int SelectedMoveUid { get; set; } = 1;
    public int SelectedFinisherType { get; set; } = 3;

    public IReadOnlyList<WorkerOption> FinisherTypeOptions { get; } = MoveSetEditorViewModel.DefaultFinisherTypeOptions;
    public IReadOnlyList<WorkerOption> FilteredMoves { get; } =
    [
        new(0, "Select Wrestling Move..."),
        new(1, "Rough Ride (Impact)"),
        new(2, "Guilt Trip (Submission)"),
        new(3, "Cornellplex (Suplex / Throw)"),
        new(4, "Running Enzuigiri (Strike / Kick)")
    ];

    public IReadOnlyList<MoveSetArsenalRow> FilteredArsenal { get; } =
    [
        new(1, "Rough Ride", "Impact", 3, "Primary Finisher"),
        new(2, "Guilt Trip", "Submission", 2, "Secondary Finisher"),
        new(3, "Cornellplex", "Suplex / Throw", 1, "Signature Move"),
        new(4, "Running Enzuigiri", "Strike / Kick", 0, "Regular / Arsenal Move")
    ];

    public MoveSetArsenalRow? SelectedArsenalRow { get; set; }
    public string ArsenalCountText => "4 Moves";
    public string SummaryText => "Tommy Cornell — Classic Technician  •  4 Total Moves\nPrimary: 1  •  Secondary: 1  •  Signature: 1  •  Regular: 1";
    public string Status => "Designer preview — Movesets.";

    public ICommand AddOrUpdateMoveCommand { get; } = new RelayCommand(() => { });
    public ICommand RemoveMoveCommand { get; } = new RelayCommand(() => { });
    public ICommand ClearArsenalCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });

    public MoveSetDesignData()
    {
        SelectedArsenalRow = FilteredArsenal[0];
    }
}

public sealed class InjuryDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING INJURY #1";
    public string SeverityBadge => "MAJOR";

    public string InjuryName { get; set; } = "Torn Anterior Cruciate Ligament (ACL)";
    public int InjuryCategory { get; set; } = 3;
    public int InjuryType { get; set; } = 1;
    public int InjuryLevel { get; set; } = 2;
    public int InjuryCanOccur { get; set; } = 1;
    public int InjurySeverity { get; set; } = 2;
    public int EffectOnMatch { get; set; } = 4;
    public int InjuryFrequency { get; set; } = 1;
    public int RecoveryTime { get; set; } = 3;
    public int Surgery { get; set; } = 3;
    public int Affects { get; set; } = 0;
    public bool SingleUse { get; set; } = false;
    public DateTime? FirstAppears { get; set; } = null;
    public DateTime? CeasesAfter { get; set; } = null;

    public string TempHeadDamage { get; set; } = "0";
    public string TempBodyDamage { get; set; } = "0";
    public string TempArmDamage { get; set; } = "0";
    public string TempLegDamage { get; set; } = "35";
    public string PermHeadDamage { get; set; } = "0";
    public string PermBodyDamage { get; set; } = "0";
    public string PermArmDamage { get; set; } = "0";
    public string PermLegDamage { get; set; } = "12";

    public IReadOnlyList<WorkerOption> CategoryOptions { get; } = InjuryEditorViewModel.DefaultCategoryOptions;
    public IReadOnlyList<WorkerOption> TypeOptions { get; } = InjuryEditorViewModel.DefaultTypeOptions;
    public IReadOnlyList<WorkerOption> LevelOptions { get; } = InjuryEditorViewModel.DefaultLevelOptions;
    public IReadOnlyList<WorkerOption> CanOccurOptions { get; } = InjuryEditorViewModel.DefaultCanOccurOptions;
    public IReadOnlyList<WorkerOption> SeverityOptions { get; } = InjuryEditorViewModel.DefaultSeverityOptions;
    public IReadOnlyList<WorkerOption> EffectOnMatchOptions { get; } = InjuryEditorViewModel.DefaultEffectOnMatchOptions;
    public IReadOnlyList<WorkerOption> FrequencyOptions { get; } = InjuryEditorViewModel.DefaultFrequencyOptions;
    public IReadOnlyList<WorkerOption> RecoveryTimeOptions { get; } = InjuryEditorViewModel.DefaultRecoveryTimeOptions;
    public IReadOnlyList<WorkerOption> SurgeryOptions { get; } = InjuryEditorViewModel.DefaultSurgeryOptions;
    public IReadOnlyList<WorkerOption> AffectsOptions { get; } = InjuryEditorViewModel.DefaultAffectsOptions;

    public string SummaryText => "Torn Anterior Cruciate Ligament (ACL)  •  Leg / Knee / Ankle  •  Major\nRecovery: Long Term (6–12m)  •  Surgery: Required  •  Temp Dmg: 35  •  Perm Dmg: 12";
    public string Status => "Designer preview — Injuries.";

    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class MaskHairHistoryDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING HISTORY #1";
    public bool IsMaskLoss => true;

    public string RecordName { get; set; } = "El Leon lost Mask to Champagne Lover (2025)";
    public int WorkerUid { get; set; } = 1;
    public string WorkerAka { get; set; } = "El Leon";
    public int VictorUid { get; set; } = 2;
    public string VictorAka { get; set; } = "Champagne Lover";
    public int EventUid { get; set; } = 1;
    public DateTime? LossDate { get; set; } = new DateTime(2025, 9, 16);
    public int LossType { get; set; } = 0;
    public int MaskOwnerUid { get; set; } = 2;
    public string MaskPrestige { get; set; } = "88";

    public IReadOnlyList<WorkerOption> LossTypeOptions { get; } = MaskHairHistoryEditorViewModel.DefaultLossTypeOptions;
    public IReadOnlyList<WorkerOption> Workers { get; } =
    [
        new(0, "None / Unspecified"),
        new(1, "El Leon"),
        new(2, "Champagne Lover"),
        new(3, "Soul Taker")
    ];
    public IReadOnlyList<WorkerOption> Events { get; } =
    [
        new(0, "None / Independent Show"),
        new(1, "SOTBPW LuchaFest")
    ];

    public string SummaryText => "El Leon lost Mask to Champagne Lover at SOTBPW LuchaFest (2025-09-16)  •  Mask Prestige: 88";
    public string Status => "Designer preview — Mask & Hair History.";

    public ICommand AutoNameCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}

public sealed class GimmickIdeaDesignData
{
    public bool IsExistingRecord => true;
    public string ScreenSubtitle => "EDITING GIMMICK #1";
    public string Name { get; set; } = "Cocky Aristocrat";
    public string Profile { get; set; } = "An arrogant, wealthy elitist who looks down on the crowd and relies on sharp promos and technical precision.";
    public bool FaceGimmick { get; set; } = false;
    public bool HeelGimmick { get; set; } = true;
    public int GimmickBasis { get; set; } = 1;
    public string MinimumAge { get; set; } = "22";
    public string MaximumAge { get; set; } = "45";
    public string MinimumWeight { get; set; } = "180";
    public string MaximumWeight { get; set; } = "290";
    public int Gender { get; set; } = 0;
    public string SelectedCategory { get; set; } = "All";

    public IReadOnlyList<WorkerOption> GimmickBasisOptions { get; } = WorkerContractPresentation.GimmickBasisOptions;
    public IReadOnlyList<WorkerOption> GenderOptions { get; } = GimmickIdeaEditorViewModel.DefaultGenderOptions;
    public IReadOnlyList<string> CategoryFilters { get; } = GimmickIdeaEditorViewModel.SkillCategories;

    public IReadOnlyList<GimmickSkillRangeRow> FilteredSkillRanges { get; } =
    [
        new("Charisma", "Entertainment", "MinCharisma", "MaxCharisma", () => { }, 70, 100),
        new("Microphone", "Entertainment", "MinMicrophone", "MaxMicrophone", () => { }, 65, 100),
        new("Acting", "Entertainment", "MinActing", "MaxActing", () => { }, 60, 100),
        new("Technical", "In-Ring", "MinTechnical", "MaxTechnical", () => { }, 50, 100),
        new("Psychology", "In-Ring", "MinPsychology", "MaxPsychology", () => { }, 0, 100),
        new("Star Quality", "Entertainment", "MinStarQuality", "MaxStarQuality", () => { }, 60, 100)
    ];

    public string ActiveRequirementsText => "5 Active Rules";
    public string Status => "Designer preview — Gimmick Ideas.";

    public ICommand ResetSkillRangesCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveAndContinueCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
}