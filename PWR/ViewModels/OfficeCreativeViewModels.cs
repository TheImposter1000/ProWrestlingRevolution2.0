using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using PWR.Services;
using PWR.Views;

namespace PWR.ViewModels;

public sealed class ParameterRelayCommand<T>(Action<T?> execute, Func<T?, bool>? canExecute = null) : ICommand
{
    public event EventHandler? CanExecuteChanged;
    public bool CanExecute(object? parameter) => canExecute?.Invoke(parameter is T value ? value : default) ?? true;
    public void Execute(object? parameter) => execute(parameter is T value ? value : default);
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

internal static class OfficeBindingCommands
{
    // A binding exists, but the approved runtime action is not available.
    public static ICommand Unavailable { get; } = new ParameterRelayCommand<object>(_ => { }, _ => false);
}

// =============================================================================
// 1. BOOKING TEAM
// =============================================================================
public class OfficeBookingTeamViewModel : ViewModelBase
{
    private readonly string? _databasePath;
    private readonly int _companyUid;
    private readonly string? _pictureFolder;
    private BookingTeamSnapshot _snapshot;
    private bool _isAlterOpen;
    private BookingTeamMember? _selectedCandidate;
    private string _candidateSearchText = string.Empty;

    public ImageSource? BackgroundImage => SkinAssets.OfficeBookingTeamBackground;
    public ImageSource? SelectionBackgroundImage => SkinAssets.OfficeBookingTeamSelectionBackground;

    public IReadOnlyList<BookingTeamMember> TeamMembers { get; private set; } = [];
    public IReadOnlyList<BookingTeamDynamic> Dynamics => _snapshot.Dynamics;
    public IReadOnlyList<BookingTeamMember> EligibleRoster => _snapshot.EligibleRoster;
    public ObservableCollection<BookingTeamMember> DraftAssistants { get; } = [];

    public bool IsAlterOpen
    {
        get => _isAlterOpen;
        private set => Set(ref _isAlterOpen, value);
    }

    public string CandidateSearchText
    {
        get => _candidateSearchText;
        set
        {
            if (Set(ref _candidateSearchText, value ?? string.Empty))
                RefreshFilteredCandidates();
        }
    }

    public IReadOnlyList<BookingTeamMember> FilteredEligibleRoster { get; private set; } = [];

    public BookingTeamMember? SelectedCandidate
    {
        get => _selectedCandidate;
        set
        {
            if (Set(ref _selectedCandidate, value))
                RaiseCandidateSelectionProperties();
        }
    }

    public bool HasSelectedCandidate => SelectedCandidate is not null;

    public bool IsSelectedCandidateOnTeam =>
        SelectedCandidate is not null && _snapshot.Assistants.Any(a => a.WorkerUid == SelectedCandidate.WorkerUid);

    public string CandidateActionLabel => IsSelectedCandidateOnTeam ? "REMOVE FROM TEAM" : "ADD TO TEAM";

    public IReadOnlyList<BookingTeamDynamic> SelectedCandidateNotes =>
        SelectedCandidate?.CandidateNotes is { Count: > 0 } notes
            ? notes
            : [new BookingTeamDynamic("No notable backstage relationships with the current booking team.", true, false)];

    public string OverviewText
    {
        get
        {
            if (_snapshot.HeadBooker is null)
                return "No head booker is currently assigned to this company.";
            var teamText = _snapshot.Assistants.Count > 0
                ? string.Join("; ", _snapshot.Assistants.Select(a => $"{a.Name} ({a.BookingSkill})")) + "."
                : "none assigned.";
            return $"As head booker, {_snapshot.HeadBooker.Name} leads the booking team. Your booking skill is currently {_snapshot.HeadBooker.BookingSkill}. Your team (with booking skill in brackets) consists of: {teamText}";
        }
    }

    public string CreativeEnergyText =>
        (_snapshot.StoredCreativeEnergy <= 0
            ? "You have no stored Creative Energy (CE)."
            : $"You currently have {_snapshot.StoredCreativeEnergy:N0} stored Creative Energy (CE).")
        + $" Each show (excluding throwaway or tour events and 'B' television shows) costs 20 CE per hour to avoid being penalised. Based on your current team, you can expect to be generating approximately {_snapshot.EstimatedCePerMeeting:N0} CE per meeting.";

    public ICommand CloseCommand { get; }
    public ICommand AlterTeamCommand { get; }
    public ICommand CancelAlterTeamCommand { get; }
    public ICommand SearchCandidateCommand { get; }
    public ICommand ToggleCandidateTeamCommand { get; }
    public ICommand AddAssistantCommand { get; }
    public ICommand RemoveAssistantCommand { get; }
    public ICommand SaveAlterTeamCommand { get; }
    public ICommand StoredIdeasCommand => OfficeBindingCommands.Unavailable;
    public ICommand SpendEnergyCommand => OfficeBindingCommands.Unavailable;

    public OfficeBookingTeamViewModel(string? databasePath, int companyUid, string? pictureFolder, Action close)
    {
        _databasePath = databasePath;
        _companyUid = companyUid;
        _pictureFolder = pictureFolder;
        _snapshot = OfficeCreativeService.LoadBookingTeam(databasePath, companyUid, pictureFolder);

        CloseCommand = new RelayCommand(close);
        AlterTeamCommand = new RelayCommand(OpenAlterTeam);
        CancelAlterTeamCommand = new RelayCommand(() => IsAlterOpen = false);
        SearchCandidateCommand = new RelayCommand(RefreshFilteredCandidates);
        ToggleCandidateTeamCommand = new RelayCommand(ToggleSelectedCandidate);
        AddAssistantCommand = new RelayCommand(AddSelectedToDraft);
        RemoveAssistantCommand = new ParameterRelayCommand<BookingTeamMember>(m => { if (m is not null) DraftAssistants.Remove(m); });
        SaveAlterTeamCommand = new RelayCommand(SaveDraftAssistants);

        ApplySnapshot(_snapshot, preserveCandidateUid: null);
    }

    private void OpenAlterTeam()
    {
        DraftAssistants.Clear();
        foreach (var a in _snapshot.Assistants)
            DraftAssistants.Add(a);

        CandidateSearchText = string.Empty;
        RefreshFilteredCandidates();
        SelectedCandidate = FilteredEligibleRoster.FirstOrDefault();
        IsAlterOpen = true;
    }

    private void RefreshFilteredCandidates()
    {
        var q = CandidateSearchText.Trim();
        FilteredEligibleRoster = string.IsNullOrWhiteSpace(q)
            ? _snapshot.EligibleRoster
            : _snapshot.EligibleRoster
                .Where(m => m.Name.Contains(q, StringComparison.OrdinalIgnoreCase))
                .ToList();

        OnPropertyChanged(nameof(FilteredEligibleRoster));

        if (SelectedCandidate is null || FilteredEligibleRoster.All(m => m.WorkerUid != SelectedCandidate.WorkerUid))
            SelectedCandidate = FilteredEligibleRoster.FirstOrDefault();
    }

    private void ToggleSelectedCandidate()
    {
        if (SelectedCandidate is null) return;

        var selectedUid = SelectedCandidate.WorkerUid;
        var currentIds = _snapshot.Assistants.Select(a => a.WorkerUid).ToList();

        if (currentIds.Contains(selectedUid))
        {
            currentIds.Remove(selectedUid);
        }
        else
        {
            if (currentIds.Count >= 5) return;
            currentIds.Add(selectedUid);
        }

        _snapshot = OfficeCreativeService.LoadBookingTeam(_databasePath, _companyUid, _pictureFolder, currentIds);
        ApplySnapshot(_snapshot, selectedUid);
    }

    private void AddSelectedToDraft()
    {
        if (SelectedCandidate is null || DraftAssistants.Count >= 5) return;
        if (DraftAssistants.Any(a => a.WorkerUid == SelectedCandidate.WorkerUid)) return;
        DraftAssistants.Add(SelectedCandidate);
    }

    private void SaveDraftAssistants()
    {
        var ids = DraftAssistants.Select(a => a.WorkerUid).ToList();
        _snapshot = OfficeCreativeService.LoadBookingTeam(_databasePath, _companyUid, _pictureFolder, ids);
        ApplySnapshot(_snapshot, SelectedCandidate?.WorkerUid);
        IsAlterOpen = false;
    }

    private void ApplySnapshot(BookingTeamSnapshot snapshot, int? preserveCandidateUid)
    {
        _snapshot = snapshot;
        var members = new List<BookingTeamMember>();
        if (_snapshot.HeadBooker is not null) members.Add(_snapshot.HeadBooker);
        members.AddRange(_snapshot.Assistants);
        TeamMembers = members;

        DraftAssistants.Clear();
        foreach (var a in _snapshot.Assistants)
            DraftAssistants.Add(a);

        OnPropertyChanged(nameof(TeamMembers));
        OnPropertyChanged(nameof(Dynamics));
        OnPropertyChanged(nameof(EligibleRoster));
        OnPropertyChanged(nameof(OverviewText));
        OnPropertyChanged(nameof(CreativeEnergyText));

        RefreshFilteredCandidates();
        if (preserveCandidateUid.HasValue)
            SelectedCandidate = FilteredEligibleRoster.FirstOrDefault(m => m.WorkerUid == preserveCandidateUid.Value)
                                ?? FilteredEligibleRoster.FirstOrDefault();

        RaiseCandidateSelectionProperties();
    }

    private void RaiseCandidateSelectionProperties()
    {
        OnPropertyChanged(nameof(HasSelectedCandidate));
        OnPropertyChanged(nameof(IsSelectedCandidateOnTeam));
        OnPropertyChanged(nameof(CandidateActionLabel));
        OnPropertyChanged(nameof(SelectedCandidateNotes));
    }
}

public class OfficeBookingTeamDesignData
{
    public ImageSource? BackgroundImage => SkinAssets.OfficeBookingTeamBackground;
    public ImageSource? SelectionBackgroundImage => SkinAssets.OfficeBookingTeamSelectionBackground;
    public bool IsAlterOpen => true;
    public string CandidateSearchText { get; set; } = string.Empty;

    public IReadOnlyList<BookingTeamMember> TeamMembers { get; } =
    [
        new(1, "Paxton Grey", 96, true, null, "Driven", 39, "a major star", "Is happy", "Currently available"),
        new(2, "Marco DeLuca", 91, false, null, "Professional", 42, "a star", "Is pleased", "Currently available"),
        new(3, "Austin Grey", 75, false, null, "Stalwart", 33, "a star", "Is happy", "Currently available"),
        new(4, "Graham Whitaker", 94, false, null, "Professional", 46, "a recognizable performer", "Is pleased", "Currently available")
    ];

    public IReadOnlyList<BookingTeamMember> FilteredEligibleRoster { get; } =
    [
        new(10, "Aaron Andrews", 60, false, null, "Stalwart", 36, "a major star", "Is happy", "Currently available",
            [new BookingTeamDynamic("He has mutual respect with Paxton Grey.", true, true)]),
        new(3, "Austin Grey", 75, false, null, "Stalwart", 33, "a star", "Is happy", "Currently available"),
        new(11, "Christian Grey", 68, false, null, "Professional", 34, "a star", "Is pleased", "Currently available"),
        new(4, "Graham Whitaker", 94, false, null, "Professional", 46, "a recognizable performer", "Is pleased", "Currently available"),
        new(12, "Malachi King", 58, false, null, "Driven", 31, "a well known performer", "Is pleased", "Currently available"),
        new(2, "Marco DeLuca", 91, false, null, "Professional", 42, "a star", "Is pleased", "Currently available")
    ];

    public BookingTeamMember SelectedCandidate => FilteredEligibleRoster[0];
    public bool HasSelectedCandidate => true;
    public bool IsSelectedCandidateOnTeam => false;
    public string CandidateActionLabel => "ADD TO TEAM";
    public IReadOnlyList<BookingTeamDynamic> SelectedCandidateNotes => SelectedCandidate.CandidateNotes!;
    public IReadOnlyList<BookingTeamDynamic> Dynamics { get; } =
    [
        new("Paxton Grey and Austin Grey share strong loyalty.", true, true),
        new("Marco DeLuca and Graham Whitaker work smoothly in creative meetings.", true, false)
    ];

    public string OverviewText =>
        "As head booker, you lead the booking team. Your booking skill is currently 96. Your team (with booking skill in brackets) consists of: Marco DeLuca (91); Austin Grey (75); Graham Whitaker (94).";

    public string CreativeEnergyText =>
        "You currently have 120 stored Creative Energy (CE). Based on your current team, you can expect to be generating approximately 42 CE per meeting.";
    public ICommand? AlterTeamCommand => null;
    public ICommand? CancelAlterTeamCommand => null;
    public ICommand? CloseCommand => null;
    public ICommand? SearchCandidateCommand => null;
    public ICommand? SpendEnergyCommand => null;
    public ICommand? StoredIdeasCommand => null;
    public ICommand? ToggleCandidateTeamCommand => null;

}

// =============================================================================
// 2. CREATIVE MEETING
// =============================================================================
public class OfficeCreativeViewModel : ViewModelBase
{
    private readonly CreativeMeetingSnapshot _snapshot;

    public ImageSource? BackgroundImage => SkinAssets.OfficeCreativeBackground;
    public string CompanyName { get; }
    public string CompanyInitials { get; }
    public ImageSource? CompanyLogo { get; }
    public ImageSource? Logo => CompanyLogo;

    public IReadOnlyList<CreativeMeetingWorkerItem> FranchisePlayers => _snapshot.FranchisePlayers;
    public IReadOnlyList<CreativeMeetingWorkerItem> NextBigThings => _snapshot.NextBigThings;
    public IReadOnlyList<CreativeMeetingWorkerItem> HotProspects => _snapshot.HotProspects;
    public IReadOnlyList<CreativeMeetingWorkerItem> TalkTheTalk => _snapshot.TalkTheTalk;
    public IReadOnlyList<CreativeMeetingWorkerItem> ShowStoppers => _snapshot.ShowStoppers;
    public IReadOnlyList<CreativeMeetingWorkerItem> RingGenerals => _snapshot.RingGenerals;
    public IReadOnlyList<CreativeMeetingWorkerItem> TimeDecline => _snapshot.TimeDecline;
    public IReadOnlyList<CreativeMeetingWorkerItem> HiddenGems => _snapshot.HiddenGems;

    public sealed record CreativeCategory(string Label, IReadOnlyList<CreativeMeetingWorkerItem> Workers);
    public sealed record CreativeEntry(int Rank, string Name, string Blurb, ImageSource? Portrait);
    public IReadOnlyList<CreativeCategory> Categories { get; }
    private CreativeCategory? _selectedCategory;
    public CreativeCategory? SelectedCategory
    {
        get => _selectedCategory;
        set
        {
            if (!Set(ref _selectedCategory, value)) return;
            OnPropertyChanged(nameof(Entries));
            OnPropertyChanged(nameof(CategoryDescription));
        }
    }

    public string CategoryDescription
    {
        get
        {
            var tag = string.IsNullOrWhiteSpace(CompanyInitials) ? CompanyName : CompanyInitials;
            return SelectedCategory?.Label switch
            {
                "FRANCHISE PLAYERS" => $"Franchise Players are the stars most closely associated with {CompanyName}, the wrestlers from the main event scene; it is they who most of the fans come to see, they are in essence the face of the company. Below is a list showing who the creative team think are the best of the {tag} best, the ones who should be the focus of the company.",
                "NEXT BIG THINGS" => $"Next Big Things are the young performers with the highest ceiling in {CompanyName}. Below is a list of the rising talents under 29 who creative believes have the star presence and charisma to carry the promotion in the years ahead.",
                "HOT PROSPECTS" => $"Hot Prospects highlights the sharpest developing athletes on the {CompanyName} roster. Below are the standout talents under 27 who are already showing impressive fundamentals, ring psychology, and athleticism.",
                "TALK THE TALK" => $"Talk the Talk showcases the strongest microphone workers in {CompanyName}. These are the performers creative trusts to carry promos, hype major matches, and elevate angles with their charisma and delivery.",
                "SHOW STOPPERS" => $"Show Stoppers features the performers in {CompanyName} most capable of stealing the show on any given night. Creative ranks these talents highest for their selling, flashiness, and crowd-pleasing in-ring excitement.",
                "RING GENERALS" => $"Ring Generals are the steady hands on the {CompanyName} roster who can guide opponents to great matches. Below is a list of the workers creative rates highest for ring psychology and overall fundamentals.",
                "TIME DECLINE" => $"Time Decline flags the veteran members of {CompanyName} who are entering the later stages of their in-ring careers. Creative recommends monitoring their schedules carefully to protect match quality and longevity.",
                "HIDDEN GEMS" => $"Hidden Gems identifies underpushed or overlooked talents on the {CompanyName} roster whose in-ring ability and star presence exceed their current popularity. These workers could thrive with a sustained push.",
                _ => string.Empty
            };
        }
    }

    public IReadOnlyList<CreativeEntry> Entries => SelectedCategory?.Workers.Select((w, i) =>
        new CreativeEntry(i + 1, w.Name, w.Subtitle, w.Portrait)).ToArray() ?? [];

    public ICommand CloseCommand { get; }

    public OfficeCreativeViewModel(string? databasePath, int companyUid, Action close)
        : this(databasePath, companyUid, null, null, null, null, close)
    {
    }

    public OfficeCreativeViewModel(string? databasePath, int companyUid, string? pictureFolder, Action close)
        : this(databasePath, companyUid, null, null, null, pictureFolder, close)
    {
    }

    public OfficeCreativeViewModel(
        string? databasePath,
        int companyUid,
        string? companyName,
        string? companyInitials,
        ImageSource? companyLogo,
        string? pictureFolder,
        Action close)
    {
        _snapshot = OfficeCreativeService.LoadCreativeMeeting(databasePath, companyUid, pictureFolder);
        CompanyName = !string.IsNullOrWhiteSpace(companyName) ? companyName : _snapshot.CompanyName;
        CompanyInitials = companyInitials ?? string.Empty;
        CompanyLogo = companyLogo;
        Categories =
        [
            new("FRANCHISE PLAYERS", FranchisePlayers),
            new("NEXT BIG THINGS", NextBigThings),
            new("HOT PROSPECTS", HotProspects),
            new("TALK THE TALK", TalkTheTalk),
            new("SHOW STOPPERS", ShowStoppers),
            new("RING GENERALS", RingGenerals),
            new("TIME DECLINE", TimeDecline),
            new("HIDDEN GEMS", HiddenGems)
        ];
        _selectedCategory = Categories.FirstOrDefault();
        CloseCommand = new RelayCommand(close);
    }
}

public class OfficeCreativeDesignData
{
    public ImageSource? BackgroundImage => SkinAssets.OfficeCreativeBackground;
    public string CompanyName => "Crownline Pro Wrestling";
    public string CompanyInitials => "CPW";
    public ImageSource? CompanyLogo => null;
    public ImageSource? Logo => null;
    public IReadOnlyList<CreativeMeetingWorkerItem> FranchisePlayers { get; } =
    [
        new(1, "Aaron Andrews", "The insanely popular Aaron Andrews is currently 36 years old. He has exceptional star presence and exceptional charisma. In terms of his appeal and ability to draw fans in, there is no question that he is currently our number one wrestler.", string.Empty, null)
    ];
    public IReadOnlyList<CreativeMeetingWorkerItem> NextBigThings { get; } =
    [
        new(2, "Travis Hayes", "At just 26 years old, Travis Hayes is viewed as a major future star for Crownline Pro Wrestling. He already shows exceptional star presence and very strong charisma.", string.Empty, null)
    ];
    public IReadOnlyList<CreativeMeetingWorkerItem> HotProspects { get; } =
    [
        new(3, "Ty Gentry", "Ty Gentry (22) stands out as one of the sharpest young prospects on the roster. He displays extremely impressive fundamentals, solid ring psychology, and very strong athleticism.", string.Empty, null)
    ];
    public IReadOnlyList<CreativeMeetingWorkerItem> TalkTheTalk { get; } =
    [
        new(4, "Brock Larkin", "Brock Larkin is one of the strongest promo artists in Crownline Pro Wrestling. He brings exceptional microphone skills and exceptional charisma to every angle and interview.", string.Empty, null)
    ];
    public IReadOnlyList<CreativeMeetingWorkerItem> ShowStoppers { get; } =
    [
        new(5, "Paloma Ashford", "Known for stealing the spotlight, Paloma Ashford consistently delivers crowd-pleasing action. She combines exceptional selling with exceptional flashiness inside the ring.", string.Empty, null)
    ];
    public IReadOnlyList<CreativeMeetingWorkerItem> RingGenerals { get; } =
    [
        new(6, "Alaric Steele", "A steady hand between the ropes, Alaric Steele is trusted to anchor big matches. He possesses exceptional ring psychology and exceptional fundamentals, making Alaric Steele a true ring general.", string.Empty, null)
    ];
    public IReadOnlyList<CreativeMeetingWorkerItem> TimeDecline { get; } =
    [
        new(7, "Graham Whitaker", "At 46 years old, Graham Whitaker is entering the twilight of his in-ring career. Creative advises managing his workload carefully to protect his physical condition and preserve match quality.", string.Empty, null)
    ];
    public IReadOnlyList<CreativeMeetingWorkerItem> HiddenGems { get; } =
    [
        new(8, "Caleb Hale", "Currently well known with fans, Caleb Hale may be one of the most overlooked talents on the roster. He quietly boasts extremely impressive ring psychology and solid star presence.", string.Empty, null)
    ];
    public IReadOnlyList<OfficeCreativeViewModel.CreativeCategory> Categories =>
    [
        new("FRANCHISE PLAYERS", FranchisePlayers), new("NEXT BIG THINGS", NextBigThings),
        new("HOT PROSPECTS", HotProspects), new("TALK THE TALK", TalkTheTalk),
        new("SHOW STOPPERS", ShowStoppers), new("RING GENERALS", RingGenerals),
        new("TIME DECLINE", TimeDecline), new("HIDDEN GEMS", HiddenGems)
    ];
    public OfficeCreativeViewModel.CreativeCategory? SelectedCategory { get; set; }
    public OfficeCreativeDesignData() => SelectedCategory = Categories[0];
    public string CategoryDescription => "Franchise Players are the stars most closely associated with Crownline Pro Wrestling, the wrestlers from the main event scene; it is they who most of the fans come to see, they are in essence the face of the company. Below is a list showing who the creative team think are the best of the CPW best, the ones who should be the focus of the company.";
    public IReadOnlyList<OfficeCreativeViewModel.CreativeEntry> Entries => SelectedCategory?.Workers
        .Select((w, i) => new OfficeCreativeViewModel.CreativeEntry(i + 1, w.Name, w.Subtitle, w.Portrait)).ToArray() ?? [];

    public ICommand? CloseCommand => null;

}

// =============================================================================
// 3. BRAND SPLIT
// =============================================================================
public class OfficeBrandSplitViewModel : ViewModelBase
{
    private readonly string? _databasePath;
    private readonly int _companyUid;
    private readonly string? _pictureFolder;
    private BrandSplitSnapshot _snapshot;
    private BrandInfo? _selectedBrand;
    private BrandRosterWorker? _selectedWorker;
    private string _newBrandName = string.Empty;
    private string _statusMessage = string.Empty;

    public ImageSource? BackgroundImage => SkinAssets.OfficeBrandSplitBackground;
    public string CompanyName { get; }
    public string CompanyInitials { get; }
    public IReadOnlyList<BrandInfo> Brands => _snapshot.Brands;
    public IReadOnlyList<BrandRosterWorker> Workers => _snapshot.Workers;

    public sealed record BrandButton(BrandInfo Brand, bool IsSelected, int Stars)
    {
        public string ButtonLabel => $"{Brand.Name.ToUpperInvariant()} ({Brand.RosterCount})";
        public string AssignLabel => $"ASSIGN TO {Brand.Name.ToUpperInvariant()}";
        public string SummaryLabel => Brand.Name + ":";
        public string SummaryValue => $"{Brand.RosterCount} Workers ({Stars} Major Stars)";
    }
    public IReadOnlyList<BrandButton> BrandButtons => Brands.Select(b => new BrandButton(b, b.BrandUid == SelectedBrand?.BrandUid, Workers.Count(w => w.BrandSlot == b.SlotIndex && w.IsMajorStar))).ToArray();
    public bool IsBrandSplitActive => Brands.Count > 0;
    public string ActiveButtonText => IsBrandSplitActive ? "BRAND SPLIT: ACTIVE" : "BRAND SPLIT: INACTIVE";
    public string SplitStatusText => IsBrandSplitActive ? "Active" : "Inactive";
    public string ActiveBrandsHeading => $"ACTIVE BRANDS ({Brands.Count})";
    public int UnassignedCount => Workers.Count(w => w.BrandSlot == 0);
    public string UnassignedButtonText => $"UNASSIGNED ROSTER ({UnassignedCount})";
    public string UnassignedPanelHeading => $"UNASSIGNED WORKERS ({UnassignedCount})";
    public IReadOnlyList<BrandRosterWorker> UnassignedWorkers => Workers.Where(w => w.BrandSlot == 0).ToArray();
    public string SelectedBrandHeader => SelectedBrand is null ? "ASSIGNED ROSTER" : SelectedBrand.Name.ToUpperInvariant() + " — ASSIGNED ROSTER";
    public string AssignedPanelHeading => $"ASSIGNED TO {(SelectedBrand?.Name ?? "BRAND").ToUpperInvariant()} ({AssignedWorkers.Count})";
    public IReadOnlyList<BrandRosterWorker> AssignedWorkers => SelectedBrand is null ? Array.Empty<BrandRosterWorker>() : (SortMode == "Name" ? FilteredWorkers.OrderBy(w => w.Name) : FilteredWorkers.OrderByDescending(w => w.Popularity).ThenBy(w => w.Name)).ToArray();
    public bool HasSelectedWorker => SelectedWorker is not null;
    public string SelectedWorkerName => SelectedWorker?.Name ?? "";
    public string SelectedWorkerSubtitle => SelectedWorker is null
        ? ""
        : string.Join(" • ", new[] { SelectedWorker.Perception, SelectedWorker.Alignment, SelectedWorker.BrandName }.Where(s => !string.IsNullOrWhiteSpace(s)));
    public string[] UnassignedFilters => ["All Unassigned Workers"];
    public string UnassignedFilter { get; set; } = "All Unassigned Workers";
    public string[] RoleFilters => new[] { "All Roster Roles" }.Concat(Workers.Select(w => w.Role).Where(r => r.Length > 0).Distinct().OrderBy(r => r)).ToArray();
    private string _roleFilter = "All Roster Roles";
    public string RoleFilter { get => _roleFilter; set { if (Set(ref _roleFilter, value)) { OnPropertyChanged(nameof(AssignedWorkers)); OnPropertyChanged(nameof(AssignedPanelHeading)); } } }
    public string[] SortModes => ["Perception", "Name"];
    private string _sortMode = "Perception";
    public string SortMode { get => _sortMode; set { if (Set(ref _sortMode, value)) NotifyBrandBindings(); } }
    public ICommand SelectBrandCommand { get; }
    public ICommand AssignToBrandCommand { get; }
    public ICommand RemoveFromBrandCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand ToggleActiveCommand => OfficeBindingCommands.Unavailable;
    public ICommand RunDraftCommand => OfficeBindingCommands.Unavailable;
    public ICommand AutoAssignCommand => OfficeBindingCommands.Unavailable;
    public ICommand ClearAllCommand { get; }
    private void NotifyBrandBindings()
    {
        foreach (var name in new[] { nameof(BrandButtons), nameof(RoleFilters), nameof(ActiveButtonText), nameof(IsBrandSplitActive), nameof(SplitStatusText), nameof(ActiveBrandsHeading), nameof(UnassignedCount), nameof(UnassignedButtonText), nameof(UnassignedPanelHeading), nameof(UnassignedWorkers), nameof(SelectedBrandHeader), nameof(AssignedPanelHeading), nameof(AssignedWorkers), nameof(HasSelectedWorker), nameof(SelectedWorkerName), nameof(SelectedWorkerSubtitle) })
            OnPropertyChanged(name);
    }

    public BrandInfo? SelectedBrand
    {
        get => _selectedBrand;
        set
        {
            if (Set(ref _selectedBrand, value))
            { OnPropertyChanged(nameof(FilteredWorkers)); NotifyBrandBindings(); }
        }
    }

    public BrandRosterWorker? SelectedWorker
    {
        get => _selectedWorker;
        set
        {
            if (value is null && _selectedWorker is not null) return;
            if (!Set(ref _selectedWorker, value)) return;
            OnPropertyChanged(nameof(HasSelectedWorker));
            OnPropertyChanged(nameof(SelectedWorkerName));
            OnPropertyChanged(nameof(SelectedWorkerSubtitle));
        }
    }

    public string NewBrandName
    {
        get => _newBrandName;
        set => Set(ref _newBrandName, value ?? string.Empty);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => Set(ref _statusMessage, value);
    }

    public IReadOnlyList<BrandRosterWorker> FilteredWorkers =>
        SelectedBrand is null
            ? _snapshot.Workers
            : _snapshot.Workers.Where(w => w.BrandSlot == SelectedBrand.SlotIndex && (RoleFilter == "All Roster Roles" || w.Role == RoleFilter)).ToList();

    private bool _isBrandDialogOpen;
    private bool _editingBrand;
    public bool IsBrandDialogOpen { get => _isBrandDialogOpen; private set => Set(ref _isBrandDialogOpen, value); }
    public string BrandDialogTitle => _editingBrand ? "MODIFY BRAND" : "CREATE NEW BRAND";
    public string BrandDialogName { get => NewBrandName; set => NewBrandName = value; }
    public ICommand OpenCreateBrandCommand { get; }
    public ICommand OpenModifyBrandCommand { get; }
    public ICommand CancelBrandDialogCommand { get; }
    public ICommand SaveBrandDialogCommand { get; }
    public ICommand CloseCommand { get; }
    public ICommand CreateBrandCommand { get; }
    public ICommand RenameBrandCommand { get; }
    public ICommand DeleteBrandCommand { get; }
    public ICommand AssignWorkerBrandCommand { get; }

    public OfficeBrandSplitViewModel(string? databasePath, int companyUid, string? pictureFolder, Action close)
        : this(databasePath, companyUid, null, null, close, pictureFolder)
    {
    }

    public OfficeBrandSplitViewModel(
        string? databasePath,
        int companyUid,
        string? companyName,
        string? companyInitials,
        Action close,
        string? pictureFolder = null)
    {
        _databasePath = databasePath;
        _companyUid = companyUid;
        _pictureFolder = pictureFolder;
        _snapshot = OfficeCreativeService.LoadBrandSplit(databasePath, companyUid, pictureFolder);
        CompanyName = !string.IsNullOrWhiteSpace(companyName) ? companyName : _snapshot.CompanyName;
        CompanyInitials = companyInitials ?? string.Empty;

        _selectedBrand = Brands.FirstOrDefault();
        _selectedWorker = UnassignedWorkers.FirstOrDefault() ?? AssignedWorkers.FirstOrDefault();
        SelectBrandCommand = new ParameterRelayCommand<BrandButton>(b => SelectedBrand = b?.Brand);
        AssignToBrandCommand = new ParameterRelayCommand<BrandButton>(b => { if (b is not null) AssignWorkerToBrand(b.Brand); });
        RemoveFromBrandCommand = new RelayCommand(() => AssignWorkerToBrand(null));
        RefreshCommand = new RelayCommand(Reload);
        ClearAllCommand = new RelayCommand(() =>
        {
            if (OfficeCreativeService.ClearContractBrands(_databasePath, _companyUid)) Reload();
        });
        OpenCreateBrandCommand = new RelayCommand(() => OpenBrandDialog(false));
        OpenModifyBrandCommand = new RelayCommand(() => OpenBrandDialog(true));
        CancelBrandDialogCommand = new RelayCommand(() => IsBrandDialogOpen = false);
        SaveBrandDialogCommand = new RelayCommand(() => {
            if (_editingBrand) RenameBrand(); else CreateBrand();
            if (string.IsNullOrWhiteSpace(NewBrandName)) IsBrandDialogOpen = false;
        });
        CloseCommand = new RelayCommand(close);
        CreateBrandCommand = new RelayCommand(CreateBrand);
        RenameBrandCommand = new RelayCommand(RenameBrand);
        DeleteBrandCommand = new RelayCommand(DeleteBrand);
        AssignWorkerBrandCommand = new ParameterRelayCommand<BrandInfo>(AssignWorkerToBrand);
    }

    private void OpenBrandDialog(bool edit)
    {
        if (edit && SelectedBrand is null) return;
        _editingBrand = edit;
        NewBrandName = edit ? SelectedBrand!.Name : string.Empty;
        OnPropertyChanged(nameof(BrandDialogName));
        OnPropertyChanged(nameof(BrandDialogTitle));
        IsBrandDialogOpen = true;
    }

    private void CreateBrand()
    {
        if (string.IsNullOrWhiteSpace(NewBrandName)) return;
        if (OfficeCreativeService.CreateBrand(_databasePath, _companyUid, NewBrandName))
        {
            StatusMessage = $"Created brand '{NewBrandName.Trim()}'.";
            NewBrandName = string.Empty;
            Reload();
        }
    }

    private void RenameBrand()
    {
        if (SelectedBrand is null || string.IsNullOrWhiteSpace(NewBrandName)) return;
        if (OfficeCreativeService.RenameBrand(_databasePath, SelectedBrand.BrandUid, NewBrandName))
        {
            StatusMessage = $"Renamed brand to '{NewBrandName.Trim()}'.";
            NewBrandName = string.Empty;
            Reload();
        }
    }

    private void DeleteBrand()
    {
        if (SelectedBrand is null) return;
        if (OfficeCreativeService.DeleteBrand(_databasePath, SelectedBrand.BrandUid))
        {
            StatusMessage = $"Deleted brand '{SelectedBrand.Name}'.";
            SelectedBrand = null;
            Reload();
        }
    }

    private void AssignWorkerToBrand(BrandInfo? brand)
    {
        if (SelectedWorker is null) return;
        var slot = brand?.SlotIndex ?? 0;
        if (OfficeCreativeService.SaveContractBrand(_databasePath, SelectedWorker.ContractUid, slot))
        {
            StatusMessage = $"Assigned {SelectedWorker.Name} to {(brand?.Name ?? "Unassigned")}.";
            Reload();
        }
    }

    private void Reload()
    {
        _snapshot = OfficeCreativeService.LoadBrandSplit(_databasePath, _companyUid, _pictureFolder);
        var brandUid = _selectedBrand?.BrandUid;
        var workerUid = _selectedWorker?.ContractUid;
        _selectedBrand = Brands.FirstOrDefault(b => b.BrandUid == brandUid) ?? Brands.FirstOrDefault();
        OnPropertyChanged(nameof(Brands));
        OnPropertyChanged(nameof(Workers));
        OnPropertyChanged(nameof(SelectedBrand));
        OnPropertyChanged(nameof(FilteredWorkers));
        NotifyBrandBindings();
        _selectedWorker = Workers.FirstOrDefault(w => w.ContractUid == workerUid)
            ?? UnassignedWorkers.FirstOrDefault()
            ?? AssignedWorkers.FirstOrDefault();
        OnPropertyChanged(nameof(SelectedWorker));
        OnPropertyChanged(nameof(HasSelectedWorker));
        OnPropertyChanged(nameof(SelectedWorkerName));
        OnPropertyChanged(nameof(SelectedWorkerSubtitle));
    }
}

public class OfficeBrandSplitDesignData
{
    public ImageSource? BackgroundImage => SkinAssets.OfficeBrandSplitBackground;
    public string CompanyName => "Crownline Pro Wrestling";
    public string CompanyInitials => "CPW";
    public IReadOnlyList<BrandInfo> Brands { get; } = [new(1, 1, "Red Brand", 24), new(2, 2, "Gold Brand", 22)];
    public IReadOnlyList<BrandRosterWorker> FilteredWorkers { get; } =
    [
        new(1, 1, "Aaron Andrews", 1, "Red Brand", "Face", "Major Star", 88, null),
        new(2, 2, "Travis Hayes", 2, "Gold Brand", "Heel", "Star", 76, null)
    ];
    public string StatusMessage => "Select a worker to move between brands.";
    public IReadOnlyList<OfficeBrandSplitViewModel.BrandButton> BrandButtons => Brands
        .Select((b, i) => new OfficeBrandSplitViewModel.BrandButton(b, i == 0, FilteredWorkers.Count(w => w.BrandSlot == b.SlotIndex && w.IsMajorStar))).ToArray();
    public bool IsBrandSplitActive => Brands.Count > 0;
    public string ActiveButtonText => "BRAND SPLIT: ACTIVE";
    public string SplitStatusText => "Active";
    public string ActiveBrandsHeading => $"ACTIVE BRANDS ({Brands.Count})";
    public IReadOnlyList<BrandRosterWorker> UnassignedWorkers => FilteredWorkers.Where(w => w.BrandSlot == 0).ToArray();
    public int UnassignedCount => UnassignedWorkers.Count;
    public string UnassignedButtonText => $"UNASSIGNED ROSTER ({UnassignedCount})";
    public string UnassignedPanelHeading => $"UNASSIGNED WORKERS ({UnassignedCount})";
    public string SelectedBrandHeader => Brands[0].Name.ToUpperInvariant() + " — ASSIGNED ROSTER";
    public IReadOnlyList<BrandRosterWorker> AssignedWorkers => FilteredWorkers.Where(w => w.BrandSlot == Brands[0].SlotIndex).ToArray();
    public string AssignedPanelHeading => $"ASSIGNED TO {Brands[0].Name.ToUpperInvariant()} ({AssignedWorkers.Count})";
    public BrandRosterWorker? SelectedWorker { get; set; }
    public OfficeBrandSplitDesignData() => SelectedWorker = FilteredWorkers[0];
    public bool HasSelectedWorker => SelectedWorker is not null;
    public string SelectedWorkerName => SelectedWorker?.Name ?? "";
    public string SelectedWorkerSubtitle => SelectedWorker is null
        ? ""
        : string.Join(" • ", new[] { SelectedWorker.Perception, SelectedWorker.Alignment, SelectedWorker.BrandName }.Where(s => !string.IsNullOrWhiteSpace(s)));
    public string[] UnassignedFilters => ["All Unassigned Workers"];
    public string UnassignedFilter { get; set; } = "All Unassigned Workers";
    public string[] RoleFilters => ["All Roster Roles"];
    public string RoleFilter { get; set; } = "All Roster Roles";
    public string[] SortModes => ["Perception", "Name"];
    public string SortMode { get; set; } = "Perception";
    public bool IsBrandDialogOpen => false;
    public string BrandDialogTitle => "";
    public string BrandDialogName { get; set; } = "";

    public ICommand? AssignToBrandCommand => null;
    public ICommand? AutoAssignCommand => null;
    public ICommand? CancelBrandDialogCommand => null;
    public ICommand? ClearAllCommand => null;
    public ICommand? CloseCommand => null;
    public ICommand? DeleteBrandCommand => null;
    public ICommand? OpenCreateBrandCommand => null;
    public ICommand? OpenModifyBrandCommand => null;
    public ICommand? RefreshCommand => null;
    public ICommand? RemoveFromBrandCommand => null;
    public ICommand? RunDraftCommand => null;
    public ICommand? SaveBrandDialogCommand => null;
    public ICommand? SelectBrandCommand => null;
    public ICommand? ToggleActiveCommand => null;

}

// =============================================================================
// 4. CHEMISTRY
// =============================================================================
public class OfficeChemistryViewModel : ViewModelBase
{
    private const string AllQualityLabel = "Quality: All Ratings";
    private const string AllWorkerLabel = "Worker: All Roster Members";
    private const string SortStrongest = "Sort: Strongest First";
    private const string SortWeakest = "Sort: Weakest First";
    private const string SortParticipants = "Sort: Participants (A-Z)";
    private const string SortType = "Sort: Type";

    private readonly ChemistrySnapshot _snapshot;
    private string _selectedCategory = "All";
    private string _searchText = string.Empty;
    private string _quality = AllQualityLabel;
    private string _worker = AllWorkerLabel;
    private string _sort = SortStrongest;
    private ChemistryEntry? _selectedEntry;

    public ImageSource? BackgroundImage => SkinAssets.OfficeChemistryBackground;
    public string CompanyName => _snapshot.CompanyName;
    public IReadOnlyList<string> Categories { get; } = ["All", "Opponents", "Tag Partners", "Manager", "Announce Team"];

    public record ChemistryTab(string Key, string Label);

    public IReadOnlyList<ChemistryTab> Tabs { get; } =
    [
        new("All", "ALL CHEMISTRY"),
        new("Opponents", "OPPONENTS"),
        new("Tag Partners", "TAG PARTNERS"),
        new("Manager", "MANAGERS"),
        new("Announce Team", "ANNOUNCE TEAMS")
    ];

    public string SelectedType
    {
        get => _selectedCategory;
        set => SelectedCategory = value;
    }

    public string SelectedCategory
    {
        get => _selectedCategory;
        set
        {
            if (Set(ref _selectedCategory, value))
            {
                OnPropertyChanged(nameof(SelectedType));
                Refresh();
            }
        }
    }

    public IReadOnlyList<string> QualityOptions { get; }
    public IReadOnlyList<string> WorkerOptions { get; }
    public string[] SortOptions { get; } = [SortStrongest, SortWeakest, SortParticipants, SortType];

    public string SelectedQuality { get => _quality; set { if (Set(ref _quality, value)) Refresh(); } }
    public string SelectedWorker { get => _worker; set { if (Set(ref _worker, value)) Refresh(); } }
    public string SelectedSort { get => _sort; set { if (Set(ref _sort, value)) Refresh(); } }
    public ChemistryEntry? SelectedEntry { get => _selectedEntry; set => Set(ref _selectedEntry, value); }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (Set(ref _searchText, value ?? string.Empty))
                Refresh();
        }
    }

    public string TableHeader
    {
        get
        {
            var count = FilteredEntries.Count;
            return $"DISCOVERED ROSTER CHEMISTRY ({count} {(count == 1 ? "NOTE" : "NOTES")})";
        }
    }

    public bool HasNoEntries => FilteredEntries.Count == 0;
    public ICommand SearchCommand { get; }
    public ICommand ResetCommand { get; }
    public ICommand CloseCommand { get; }

    public IReadOnlyList<ChemistryEntry> FilteredEntries
    {
        get
        {
            var qualityValue = _quality.StartsWith("Quality: ") ? _quality["Quality: ".Length..] : _quality;
            var workerValue = _worker.StartsWith("Worker: ") ? _worker["Worker: ".Length..] : _worker;

            IEnumerable<ChemistryEntry> query = _snapshot.Entries
                .Where(e => SelectedCategory == "All" || e.TypeLabel.Equals(SelectedCategory, StringComparison.OrdinalIgnoreCase))
                .Where(e => string.IsNullOrWhiteSpace(SearchText)
                            || e.Worker1Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase)
                            || e.Worker2Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase)
                            || e.Note.Contains(SearchText, StringComparison.OrdinalIgnoreCase))
                .Where(e => _quality == AllQualityLabel || e.RatingLabel.Equals(qualityValue, StringComparison.OrdinalIgnoreCase))
                .Where(e => _worker == AllWorkerLabel || e.Worker1Name == workerValue || e.Worker2Name == workerValue);

            query = SelectedSort switch
            {
                SortStrongest => query.OrderByDescending(e => e.EffectRank).ThenBy(e => e.Worker1Name).ThenBy(e => e.Worker2Name),
                SortWeakest => query.OrderBy(e => e.EffectRank).ThenBy(e => e.Worker1Name).ThenBy(e => e.Worker2Name),
                SortType => query.OrderBy(e => e.TypeLabel).ThenByDescending(e => e.EffectRank).ThenBy(e => e.Worker1Name),
                _ => query.OrderBy(e => e.Worker1Name).ThenBy(e => e.Worker2Name)
            };

            return query.ToList();
        }
    }

    private void Refresh()
    {
        OnPropertyChanged(nameof(FilteredEntries));
        OnPropertyChanged(nameof(TableHeader));
        OnPropertyChanged(nameof(HasNoEntries));
    }

    public OfficeChemistryViewModel(string? databasePath, int companyUid, Action close)
        : this(databasePath, companyUid, null, close)
    {
    }

    public OfficeChemistryViewModel(string? databasePath, int companyUid, string? pictureFolder, Action close)
    {
        _snapshot = OfficeCreativeService.LoadChemistry(databasePath, companyUid);

        QualityOptions = new[] { AllQualityLabel }
            .Concat(PWR.Editor.DatabaseClassificationCatalog.ChemistryLevel.Select(o => $"Quality: {o.Label}"))
            .ToArray();

        WorkerOptions = new[] { AllWorkerLabel }
            .Concat(_snapshot.Entries
                .SelectMany(e => new[] { e.Worker1Name, e.Worker2Name })
                .Distinct()
                .OrderBy(n => n)
                .Select(n => $"Worker: {n}"))
            .ToArray();

        _selectedEntry = FilteredEntries.FirstOrDefault();

        SearchCommand = new RelayCommand(Refresh);
        ResetCommand = new RelayCommand(() =>
        {
            SelectedCategory = "All";
            SelectedQuality = AllQualityLabel;
            SelectedWorker = AllWorkerLabel;
            SelectedSort = SortStrongest;
            SearchText = string.Empty;
            Refresh();
        });
        CloseCommand = new RelayCommand(close);
    }
}

public class OfficeChemistryDesignData
{
    public ImageSource? BackgroundImage => SkinAssets.OfficeChemistryBackground;
    public string CompanyName => "Crownline Pro Wrestling";
    public IReadOnlyList<string> Categories { get; } = ["All", "Opponents", "Tag Partners", "Manager", "Announce Team"];
    public string SelectedCategory => "All";
    public IReadOnlyList<ChemistryEntry> FilteredEntries { get; } =
    [
        new(1, "Alaric Steele", 2, "Caleb Hale", "Opponents", "Great", true),
        new(3, "Brock Larkin", 4, "Nolan Briggs", "Tag Partners", "Good", true),
        new(5, "Levi Walker", 6, "Paxton Tanner", "Opponents", "Poor", false)
    ];
    public IReadOnlyList<OfficeChemistryViewModel.ChemistryTab> Tabs { get; } =
    [
        new("All", "ALL CHEMISTRY"),
        new("Opponents", "OPPONENTS"),
        new("Tag Partners", "TAG PARTNERS"),
        new("Manager", "MANAGERS"),
        new("Announce Team", "ANNOUNCE TEAMS")
    ];
    public string SelectedType { get; set; } = "All";
    public string[] QualityOptions => ["Quality: All Ratings"];
    public string[] WorkerOptions => ["Worker: All Roster Members"];
    public string[] SortOptions => ["Sort: Strongest First"];
    public string SelectedQuality { get; set; } = "Quality: All Ratings";
    public string SelectedWorker { get; set; } = "Worker: All Roster Members";
    public string SelectedSort { get; set; } = "Sort: Strongest First";
    public string SearchText { get; set; } = "";
    public ChemistryEntry? SelectedEntry { get; set; }
    public OfficeChemistryDesignData() => SelectedEntry = FilteredEntries[0];
    public bool HasNoEntries => FilteredEntries.Count == 0;
    public string TableHeader => $"DISCOVERED ROSTER CHEMISTRY ({FilteredEntries.Count} NOTES)";

    public ICommand? CloseCommand => null;
    public ICommand? ResetCommand => null;
    public ICommand? SearchCommand => null;
}

// =============================================================================
// 5. END OF YEAR AWARDS
// =============================================================================
public class OfficeAwardsViewModel : ViewModelBase
{
    private readonly OfficeAwardsSnapshot _snapshot;
    private int _selectedIndex;

    public ImageSource? BackgroundImage => SkinAssets.OfficeAwardsBackground;
    public string CompanyName => _snapshot.CompanyName;
    public IReadOnlyList<OfficeYearAwardsSnapshot> Years => _snapshot.Years;

    public OfficeYearAwardsSnapshot? SelectedYear
    {
        get => _snapshot.Years.Count > 0 && _selectedIndex >= 0 && _selectedIndex < _snapshot.Years.Count
            ? _snapshot.Years[_selectedIndex]
            : null;
        set
        {
            if (value is null) return;
            var idx = _snapshot.Years.ToList().FindIndex(y => y.Year == value.Year);
            if (idx >= 0 && Set(ref _selectedIndex, idx))
                RaiseYearChanged();
        }
    }

    public string HeaderTitle =>
        SelectedYear is null
            ? $"{CompanyName} — End of Year Awards"
            : $"{CompanyName} — End of Year Awards ({SelectedYear.Year})";

    public IReadOnlyList<OfficeAwardRow> Rows => SelectedYear?.Rows ?? [];
    public IReadOnlyList<OfficeAwardRow> CurrentRows => Rows;
    public bool CanPreviousYear => CanGoPrevious;
    public bool CanNextYear => CanGoNext;
    public bool CanGoPrevious => _selectedIndex < _snapshot.Years.Count - 1;
    public bool CanGoNext => _selectedIndex > 0;

    public ICommand CloseCommand { get; }
    public ICommand PreviousYearCommand { get; }
    public ICommand NextYearCommand { get; }

    public OfficeAwardsViewModel(string? databasePath, int companyUid, Action close)
        : this(databasePath, companyUid, null, close)
    {
    }

    public OfficeAwardsViewModel(string? databasePath, int companyUid, string? pictureFolder, Action close)
    {
        _snapshot = OfficeCreativeService.LoadAwards(databasePath, companyUid);
        _selectedIndex = 0;

        CloseCommand = new RelayCommand(close);
        PreviousYearCommand = new RelayCommand(() =>
        {
            if (!CanGoPrevious) return;
            _selectedIndex++;
            RaiseYearChanged();
        });
        NextYearCommand = new RelayCommand(() =>
        {
            if (!CanGoNext) return;
            _selectedIndex--;
            RaiseYearChanged();
        });
    }

    private void RaiseYearChanged()
    {
        OnPropertyChanged(nameof(SelectedYear));
        OnPropertyChanged(nameof(HeaderTitle));
        OnPropertyChanged(nameof(Rows));
        OnPropertyChanged(nameof(CurrentRows));
        OnPropertyChanged(nameof(CanPreviousYear));
        OnPropertyChanged(nameof(CanNextYear));
        OnPropertyChanged(nameof(CanGoPrevious));
        OnPropertyChanged(nameof(CanGoNext));
    }
}

public class OfficeAwardsDesignData
{
    public ImageSource? BackgroundImage => SkinAssets.OfficeAwardsBackground;
    public string HeaderTitle => "Crownline Pro Wrestling — End of Year Awards (2026)";
    public IReadOnlyList<OfficeYearAwardsSnapshot> Years { get; } =
    [
        new(2026, "Crownline Pro Wrestling",
        [
            new("Wrestler of the Year", "Brock Larkin", true),
            new("Female Wrestler of the Year", "Paloma Ashford", true),
            new("Match of the Year", "Alaric Steele vs. Caleb Hale — CPW Crownfall", true),
            new("Event of the Year", "CPW Crownfall", true)
        ])
    ];
    public OfficeYearAwardsSnapshot SelectedYear => Years[0];
    public IReadOnlyList<OfficeAwardRow> Rows => SelectedYear.Rows;
    public bool CanGoPrevious => false;
    public bool CanGoNext => false;
    public bool CanPreviousYear => CanGoPrevious;
    public bool CanNextYear => CanGoNext;
    public IReadOnlyList<OfficeAwardRow> CurrentRows => Rows;
    public ICommand? CloseCommand => null;
    public ICommand? NextYearCommand => null;
    public ICommand? PreviousYearCommand => null;

}

// =============================================================================
// 6. FIGUREHEAD
// =============================================================================
public class OfficeFigureheadViewModel : ViewModelBase
{
    private readonly string? _databasePath;
    private readonly int _companyUid;
    private readonly string? _pictureFolder;
    private OfficeFigureheadSnapshot _snapshot;
    private OfficeWorkerOption? _selectedCandidate;
    private bool _showHeir;
    public ImageSource? BackgroundImage => SkinAssets.OfficeFigureheadBackground;
    public string CompanyName => _snapshot.CompanyName;
    public string FigureheadName => _snapshot.FigureheadName;
    public ImageSource? FigureheadPortrait => _snapshot.FigureheadPortrait;
    public string SummaryText => _snapshot.SummaryText;
    public string PopularityLine => _snapshot.PopularityLine;
    public string MerchandiseLine => _snapshot.MerchandiseLine;
    public string MoraleLine => _snapshot.MoraleLine;
    public IReadOnlyList<OfficeWorkerOption> Candidates => _snapshot.Candidates;
    public bool IsFigureheadView => !_showHeir;
    public bool IsHeirView => _showHeir;
    private string RoleName => _showHeir ? "Heir" : "Figurehead";
    private int? ActiveUid => _showHeir ? _snapshot.HeirUid : _snapshot.FigureheadUid;
    public bool HasActiveAssignment => ActiveUid is > 0;
    public string ActiveName => _showHeir ? _snapshot.HeirName : _snapshot.FigureheadName;
    public ImageSource? ActivePortrait => (_showHeir ? _snapshot.HeirPortrait : _snapshot.FigureheadPortrait) ?? SelectedCandidate?.Portrait;
    public string IntroParagraph => _showHeir
        ? "The figurehead heir is the rising star being groomed to eventually take over as the face of the company. Naming an heir helps prepare the next generation to carry the promotion's marketing, merchandising, and main event scene."
        : "The company figurehead, also known as the 'ace' in Japan, is the worker who is positioned as the face of the company; not only do shows generally revolve around them, but they are also the primary focus of all the marketing and merchandising that the company does. A strong figurehead can massively boost business and help a company prosper.";

    public string CurrentStatusParagraph
    {
        get
        {
            var roleLower = _showHeir ? "figurehead heir" : "figurehead";
            if (!HasActiveAssignment)
                return $"No {roleLower} is currently assigned for {CompanyName}. Select a worker below to evaluate them and assign the role.";
            return $"{ActiveName} is the current {roleLower} of {CompanyName}.";
        }
    }

    public string RemoveButtonLabel => $"REMOVE AS {RoleName.ToUpperInvariant()}";
    public string ReplaceButtonLabel => HasActiveAssignment
        ? $"REPLACE {RoleName.ToUpperInvariant()}"
        : $"ASSIGN {RoleName.ToUpperInvariant()}";
    public string PotentialBanner => $"YOUR POTENTIAL {RoleName.ToUpperInvariant()}S...";
    public string EvaluationHeading => SelectedCandidate is null
        ? ""
        : $"{RoleName.ToUpperInvariant()} EVALUATION — {SelectedCandidate.Name.ToUpperInvariant()}";

    public string EvaluationSummary
    {
        get
        {
            if (SelectedCandidate is null) return string.Empty;
            var w = SelectedCandidate;
            var roleLower = _showHeir ? "figurehead heir" : "figurehead";
            var avg = (w.StarQuality + w.Charisma + w.Popularity) / 3.0;
            if (avg >= 78)
                return $"{w.Name} has the star presence, charisma, and fan appeal to be an outstanding {roleLower}.";
            if (avg >= 62)
                return $"{w.Name} has several strong qualities and could develop into a solid {roleLower}.";
            return $"{w.Name} has some good qualities but ultimately is lacking too much to be a successful {roleLower}.";
        }
    }

    public IReadOnlyList<BookingTeamDynamic> EvaluationLines
    {
        get
        {
            if (SelectedCandidate is null) return [];
            var w = SelectedCandidate;
            var lines = new List<BookingTeamDynamic>();

            // Star Quality
            if (w.StarQuality >= 80) lines.Add(new("(+) Exceptional star quality", true));
            else if (w.StarQuality >= 68) lines.Add(new("(+) Good star quality", true));
            else if (w.StarQuality >= 55) lines.Add(new("(-) Slightly lacking in star quality", false));
            else lines.Add(new("(-) Lacking in star quality", false));

            // Charisma
            if (w.Charisma >= 80) lines.Add(new("(+) Exceptional charisma", true));
            else if (w.Charisma >= 68) lines.Add(new("(+) Good charisma", true));
            else if (w.Charisma >= 55) lines.Add(new("(-) Slightly lacking in charisma", false));
            else lines.Add(new("(-) Lacking in charisma", false));

            // Popularity / Overness
            if (w.Popularity >= 75) lines.Add(new("(+) Extremely over", true));
            else if (w.Popularity >= 60) lines.Add(new("(+) Very over with the fans", true));
            else if (w.Popularity >= 45) lines.Add(new("(+) Moderately over with the fans", true));
            else lines.Add(new("(-) Not yet over enough with the fans", false));

            // Compare against current holder & top stronger rival(s)
            var rivals = new List<OfficeWorkerOption>();
            var activeHolder = ActiveUid is > 0
                ? Candidates.FirstOrDefault(c => c.WorkerUid == ActiveUid.Value)
                : null;
            if (activeHolder is not null && activeHolder.WorkerUid != w.WorkerUid)
                rivals.Add(activeHolder);

            var topOthers = Candidates
                .Where(c => c.WorkerUid != w.WorkerUid && (activeHolder is null || c.WorkerUid != activeHolder.WorkerUid))
                .OrderByDescending(c => c.StarQuality + c.Charisma + c.Popularity)
                .Take(activeHolder is null ? 2 : 1);
            rivals.AddRange(topOthers);

            foreach (var r in rivals)
            {
                if (r.StarQuality - w.StarQuality >= 10)
                    lines.Add(new($"(-) {r.Name} has much more star quality", false));
                else if (r.StarQuality - w.StarQuality >= 3)
                    lines.Add(new($"(-) {r.Name} has more star quality", false));

                if (r.Charisma - w.Charisma >= 12)
                    lines.Add(new($"(-) {r.Name} is far more charismatic", false));
                else if (r.Charisma - w.Charisma >= 3)
                    lines.Add(new($"(-) {r.Name} is more charismatic", false));

                if (r.Popularity - w.Popularity >= 12)
                    lines.Add(new($"(-) {r.Name} is much more over", false));
                else if (r.Popularity - w.Popularity >= 3)
                    lines.Add(new($"(-) {r.Name} is a little more over", false));
            }

            return lines;
        }
    }
    public OfficeWorkerOption? SelectedCandidate
    {
        get => _selectedCandidate;
        set
        {
            if (!Set(ref _selectedCandidate, value)) return;
            OnPropertyChanged(nameof(ActivePortrait));
            OnPropertyChanged(nameof(EvaluationHeading));
            OnPropertyChanged(nameof(EvaluationSummary));
            OnPropertyChanged(nameof(EvaluationLines));
        }
    }

    public ICommand CloseCommand { get; }
    public ICommand AssignFigureheadCommand { get; }
    public ICommand ClearFigureheadCommand { get; }
    public ICommand ShowFigureheadViewCommand { get; }
    public ICommand ShowHeirViewCommand { get; }
    public ICommand RemoveCommand => ClearFigureheadCommand;
    public ICommand ReplaceCommand => AssignFigureheadCommand;
    public OfficeFigureheadViewModel(string? databasePath, int companyUid, string? pictureFolder, Action close)
    {
        _databasePath = databasePath;
        _companyUid = companyUid;
        _pictureFolder = pictureFolder;
        _snapshot = OfficeCreativeService.LoadFigurehead(databasePath, companyUid, pictureFolder);
        _selectedCandidate = Candidates.FirstOrDefault(c => c.WorkerUid == ActiveUid) ?? Candidates.FirstOrDefault();
        CloseCommand = new RelayCommand(close);
        AssignFigureheadCommand = new RelayCommand(() =>
        {
            if (SelectedCandidate is not null && OfficeCreativeService.SaveFigurehead(_databasePath, _companyUid, SelectedCandidate.WorkerUid, _showHeir))
                Reload();
        });
        ClearFigureheadCommand = new RelayCommand(() =>
        {
            if (HasActiveAssignment && OfficeCreativeService.SaveFigurehead(_databasePath, _companyUid, null, _showHeir))
                Reload();
        });
        ShowFigureheadViewCommand = new RelayCommand(() => SelectView(false));
        ShowHeirViewCommand = new RelayCommand(() => SelectView(true));
    }

    private void SelectView(bool heir)
    {
        _showHeir = heir;
        RaiseBindings();
        SelectedCandidate = Candidates.FirstOrDefault(c => c.WorkerUid == ActiveUid) ?? Candidates.FirstOrDefault();
    }
    private void Reload()
    {
        var selectedUid = SelectedCandidate?.WorkerUid;
        _snapshot = OfficeCreativeService.LoadFigurehead(_databasePath, _companyUid, _pictureFolder);
        RaiseBindings();
        SelectedCandidate = Candidates.FirstOrDefault(c => c.WorkerUid == selectedUid) ?? Candidates.FirstOrDefault();
    }
    private void RaiseBindings()
    {
        foreach (var property in new[] { nameof(FigureheadName), nameof(FigureheadPortrait), nameof(SummaryText),
            nameof(PopularityLine), nameof(MerchandiseLine), nameof(MoraleLine), nameof(Candidates),
            nameof(IsFigureheadView), nameof(IsHeirView), nameof(HasActiveAssignment), nameof(ActiveName),
            nameof(ActivePortrait), nameof(IntroParagraph), nameof(CurrentStatusParagraph), nameof(RemoveButtonLabel),
            nameof(ReplaceButtonLabel), nameof(PotentialBanner), nameof(EvaluationHeading), nameof(EvaluationSummary), nameof(EvaluationLines) })
            OnPropertyChanged(property);
    }
}

public class OfficeFigureheadDesignData
{
    public ImageSource? BackgroundImage => SkinAssets.OfficeFigureheadBackground;
    public string CompanyName => "Crownline Pro Wrestling";
    public string FigureheadName => "Aaron Andrews";
    public ImageSource? FigureheadPortrait => null;
    public string SummaryText => "Aaron Andrews currently serves as the public face and figurehead of Crownline Pro Wrestling.";
    public string PopularityLine => "Fan Standing: Is considered a major star by the fans";
    public string MerchandiseLine => "Merchandise Boost: Active for company figurehead";
    public string MoraleLine => "Morale & Respect: Is happy (Respect 88)";
    public IReadOnlyList<OfficeWorkerOption> Candidates { get; } = [new(1, "Aaron Andrews"), new(2, "Brock Larkin")];
    public OfficeWorkerOption SelectedCandidate => Candidates[0];
    public string StatusMessage => string.Empty;
    public bool IsFigureheadView => true;
    public bool IsHeirView => false;
    public bool HasActiveAssignment => true;
    public string ActiveName => FigureheadName;
    public ImageSource? ActivePortrait => FigureheadPortrait;
    public string IntroParagraph => CompanyName;
    public string CurrentStatusParagraph => SummaryText;
    public string RemoveButtonLabel => "REMOVE AS FIGUREHEAD";
    public string ReplaceButtonLabel => "REPLACE FIGUREHEAD";
    public string PotentialBanner => "YOUR POTENTIAL FIGUREHEADS...";
    public string EvaluationHeading => $"FIGUREHEAD EVALUATION — {SelectedCandidate.Name.ToUpperInvariant()}";
    public string EvaluationSummary => $"{SelectedCandidate.Name} has some good qualities but ultimately is lacking too much to be a successful figurehead.";
    public IReadOnlyList<BookingTeamDynamic> EvaluationLines { get; } =
    [
        new("(+) Good star quality", true),
        new("(-) Slightly lacking in charisma", false),
        new("(+) Extremely over", true)
    ];

    public ICommand? CloseCommand => null;
    public ICommand? RemoveCommand => null;
    public ICommand? ReplaceCommand => null;
    public ICommand? ShowFigureheadViewCommand => null;
    public ICommand? ShowHeirViewCommand => null;

}

// =============================================================================
// 7. INNER CIRCLE
// =============================================================================
public class OfficeInnerCircleViewModel : ViewModelBase
{
    private readonly string? _databasePath;
    private readonly int _companyUid;
    private readonly string? _pictureFolder;
    private OfficeInnerCircleSnapshot _snapshot;
    private bool _isPickerOpen;
    private string _editingRoleKey = string.Empty;
    private string _editingRoleTitle = string.Empty;
    private int _editingRoleMaxMembers = 1;
    private OfficeWorkerOption? _selectedPickerWorker;
    private string _pickerSearchText = string.Empty;

    public ImageSource? BackgroundImage => SkinAssets.OfficeInnerCircleBackground;
    public ImageSource? SelectionBackgroundImage => SkinAssets.OfficeInnerCircleSelectionBackground;
    public string CompanyName => _snapshot.CompanyName;
    public IReadOnlyList<InnerCircleRoleSlot> Roles => _snapshot.Roles;
    public ImageSource? CompanyLogo { get; }
    public string SectionTitle => "INNER CIRCLE";
    private IReadOnlyList<string> Names(string role) => Roles.FirstOrDefault(r => r.RoleKey == role)?.Members.Select(m => m.Name).ToArray() ?? [];
    private string NameFor(string role) => string.Join(", ", Names(role));
    public IReadOnlyList<string> LockerRoomLeaders => Names(nameof(LockerRoomLeaders));
    public IReadOnlyList<string> ChiefEnforcers => Names(nameof(ChiefEnforcers));
    public string HeadOfTalentRelations => NameFor(nameof(HeadOfTalentRelations));
    public string MoraleOfficer => NameFor(nameof(MoraleOfficer));
    public string SeniorProducer => NameFor(nameof(SeniorProducer));
    public string SeniorReferee => NameFor(nameof(SeniorReferee));
    public string HeadMensTrainer => NameFor(nameof(HeadMensTrainer));
    public string HeadWomensTrainer => NameFor(nameof(HeadWomensTrainer));
    public string TravelOrganiser => NameFor(nameof(TravelOrganiser));
    public string Stooge => NameFor(nameof(Stooge));
    public string HeadOfTalentDevelopment => NameFor(nameof(HeadOfTalentDevelopment));
    public string EditingRoleTitle => _editingRoleTitle;
    public IReadOnlyList<OfficeWorkerOption> PickerRoster => FilteredPickerRoster;
    public ICommand EditRoleCommand { get; }
    public ICommand ExplainRoleCommand { get; }
    public ICommand ClearRoleCommand => OfficeBindingCommands.Unavailable;

    public bool IsPickerOpen
    {
        get => _isPickerOpen;
        private set => Set(ref _isPickerOpen, value);
    }

    public string PickerSearchText
    {
        get => _pickerSearchText;
        set
        {
            if (Set(ref _pickerSearchText, value ?? string.Empty))
                RefreshFilteredPickerRoster();
        }
    }

    public IReadOnlyList<OfficeWorkerOption> FilteredPickerRoster { get; private set; } = [];

    public OfficeWorkerOption? SelectedPickerWorker
    {
        get => _selectedPickerWorker;
        set
        {
            if (Set(ref _selectedPickerWorker, value))
                RaisePickerSelectionProperties();
        }
    }

    public bool HasSelectedPickerWorker => SelectedPickerWorker is not null;

    public string PickerBannerText
    {
        get
        {
            var slot = _snapshot.Roles.FirstOrDefault(r => r.RoleKey.Equals(_editingRoleKey, StringComparison.OrdinalIgnoreCase));
            var title = slot?.Title ?? _editingRoleTitle;
            if (slot is null || slot.Members.Count == 0)
                return $"You are altering your inner circle's {title}. Currently this position is vacant.";

            var names = slot.Members.Select(m => m.Name).ToList();
            var holders = names.Count switch
            {
                1 => names[0],
                2 => $"{names[0]} and {names[1]}",
                _ => $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}"
            };
            return $"You are altering your inner circle's {title}. Currently this position is held by {holders}.";
        }
    }

    public bool IsSelectedPickerAssigned
    {
        get
        {
            if (SelectedPickerWorker is null) return false;
            var slot = _snapshot.Roles.FirstOrDefault(r => r.RoleKey.Equals(_editingRoleKey, StringComparison.OrdinalIgnoreCase));
            return slot?.Members.Any(m => m.WorkerUid == SelectedPickerWorker.WorkerUid) == true;
        }
    }

    public string PickerActionLabel
    {
        get
        {
            var singular = GetSingularRoleTitle(_editingRoleKey, _editingRoleTitle).ToUpperInvariant();
            return IsSelectedPickerAssigned ? $"REMOVE AS {singular}" : $"ASSIGN AS {singular}";
        }
    }

    public IReadOnlyList<BookingTeamDynamic> SelectedPickerNotes =>
        SelectedPickerWorker is null
            ? []
            : BuildInnerCircleNotes(SelectedPickerWorker, _editingRoleKey);

    public ICommand CloseCommand { get; }
    public ICommand OpenRolePickerCommand { get; }
    public ICommand CancelPickerCommand { get; }
    public ICommand SearchPickerCommand { get; }
    public ICommand ConfirmAssignCommand { get; }

    public OfficeInnerCircleViewModel(string? databasePath, int companyUid, string? pictureFolder, Action close, ImageSource? companyLogo = null)
    {
        _databasePath = databasePath;
        _companyUid = companyUid;
        _pictureFolder = pictureFolder;
        _snapshot = OfficeCreativeService.LoadInnerCircle(databasePath, companyUid, pictureFolder);
        CompanyLogo = companyLogo;
        EditRoleCommand = new ParameterRelayCommand<string>(key => OpenPicker(Roles.FirstOrDefault(r => r.RoleKey == key)));
        ExplainRoleCommand = new ParameterRelayCommand<string>(key =>
        {
            var role = Roles.FirstOrDefault(r => r.RoleKey == key);
            if (role is not null && !string.IsNullOrWhiteSpace(role.Description))
                PwrMessageBox.ShowMessage(role.Description, role.Title);
        }, key => Roles.Any(r => r.RoleKey == key && !string.IsNullOrWhiteSpace(r.Description)));

        CloseCommand = new RelayCommand(close);
        OpenRolePickerCommand = new ParameterRelayCommand<InnerCircleRoleSlot>(OpenPicker);
        CancelPickerCommand = new RelayCommand(() => IsPickerOpen = false);
        SearchPickerCommand = new RelayCommand(RefreshFilteredPickerRoster);
        ConfirmAssignCommand = OfficeBindingCommands.Unavailable;

        RefreshFilteredPickerRoster();
    }

    private void OpenPicker(InnerCircleRoleSlot? slot)
    {
        if (slot is null) return;
        _editingRoleKey = slot.RoleKey;
        _editingRoleTitle = slot.Title;
        OnPropertyChanged(nameof(EditingRoleTitle));
        _editingRoleMaxMembers = Math.Max(1, slot.MaxMembers);
        PickerSearchText = string.Empty;

        RefreshFilteredPickerRoster();
        var firstAssigned = slot.Members.FirstOrDefault();
        SelectedPickerWorker = firstAssigned is not null
            ? FilteredPickerRoster.FirstOrDefault(w => w.WorkerUid == firstAssigned.WorkerUid) ?? FilteredPickerRoster.FirstOrDefault()
            : FilteredPickerRoster.FirstOrDefault();

        OnPropertyChanged(nameof(PickerBannerText));
        RaisePickerSelectionProperties();
        IsPickerOpen = true;
    }

    private void RefreshFilteredPickerRoster()
    {
        var q = PickerSearchText.Trim();
        FilteredPickerRoster = string.IsNullOrWhiteSpace(q)
            ? _snapshot.EligibleWorkers
            : _snapshot.EligibleWorkers
                .Where(w => w.Name.Contains(q, StringComparison.OrdinalIgnoreCase))
                .ToList();

        OnPropertyChanged(nameof(FilteredPickerRoster));
        OnPropertyChanged(nameof(PickerRoster));

        if (SelectedPickerWorker is null || FilteredPickerRoster.All(w => w.WorkerUid != SelectedPickerWorker.WorkerUid))
            SelectedPickerWorker = FilteredPickerRoster.FirstOrDefault();
    }

    private void RaisePickerSelectionProperties()
    {
        OnPropertyChanged(nameof(HasSelectedPickerWorker));
        OnPropertyChanged(nameof(IsSelectedPickerAssigned));
        OnPropertyChanged(nameof(PickerActionLabel));
        OnPropertyChanged(nameof(SelectedPickerNotes));
    }

    private static string GetSingularRoleTitle(string roleKey, string fallbackTitle) =>
        roleKey switch
        {
            "LockerRoomLeaders" => "Locker Room Leader",
            "ChiefEnforcers" => "Chief Enforcer",
            "HeadRoadAgent" => "Head Road Agent",
            "HeadTrainer" => "Head Trainer",
            "HeadScout" => "Head Scout",
            "HeadOfMedical" => "Head of Medical",
            _ => fallbackTitle.EndsWith("s", StringComparison.OrdinalIgnoreCase) && fallbackTitle.Length > 1
                ? fallbackTitle[..^1]
                : fallbackTitle
        };

    private static IReadOnlyList<BookingTeamDynamic> BuildInnerCircleNotes(OfficeWorkerOption w, string roleKey)
    {
        var subj = w.IsFemale ? "She" : "He";
        var poss = w.IsFemale ? "Her" : "His";
        var notes = new List<BookingTeamDynamic>();

        switch (roleKey)
        {
            case "ChiefEnforcers":
                if (w.Personality is "Driven" or "Stalwart" or "Professional")
                    notes.Add(new BookingTeamDynamic($"{poss} {w.Personality} personality is well-suited to this role.", true, true));
                if (w.Toughness >= 70)
                    notes.Add(new BookingTeamDynamic($"{subj} is considered one of the toughest people in the locker room.", true, notes.Count == 0));
                if (w.Respect >= 70)
                    notes.Add(new BookingTeamDynamic($"{subj} commands strong backstage respect ({w.Respect}).", true, notes.Count == 0));
                break;

            case "LockerRoomLeaders":
                if (w.Respect >= 70)
                    notes.Add(new BookingTeamDynamic($"{poss} strong backstage respect ({w.Respect}) makes {poss.ToLowerInvariant()} voice carry weight.", true, true));
                if (w.Personality is "Stalwart" or "Professional" or "Driven")
                    notes.Add(new BookingTeamDynamic($"{poss} {w.Personality} personality sets a steady example backstage.", true, notes.Count == 0));
                if (w.Experience >= 10)
                    notes.Add(new BookingTeamDynamic($"{subj} brings {w.Experience} years of veteran experience to the locker room.", true, notes.Count == 0));
                break;

            case "HeadRoadAgent":
                if (w.Psychology >= 75)
                    notes.Add(new BookingTeamDynamic($"{poss} ring psychology ({w.Psychology}) is well-suited to structuring matches.", true, true));
                if (w.Experience >= 10)
                    notes.Add(new BookingTeamDynamic($"{subj} has {w.Experience} years of ring experience to guide talent.", true, notes.Count == 0));
                break;

            case "HeadTrainer":
                if (w.Basics >= 75)
                    notes.Add(new BookingTeamDynamic($"{poss} fundamentals ({w.Basics} Basics) make {poss.ToLowerInvariant()} coaching especially effective.", true, true));
                if (w.Psychology >= 70)
                    notes.Add(new BookingTeamDynamic($"{subj} can pass along high-level ring psychology ({w.Psychology}).", true, notes.Count == 0));
                break;

            default:
                if (w.Personality is "Professional" or "Driven" or "Stalwart")
                    notes.Add(new BookingTeamDynamic($"{poss} {w.Personality} personality is well-suited to this role.", true, true));
                if (w.Respect >= 65)
                    notes.Add(new BookingTeamDynamic($"{subj} is well-regarded backstage (Respect {w.Respect}).", true, notes.Count == 0));
                break;
        }

        if (notes.Count == 0)
        {
            notes.Add(new BookingTeamDynamic(
                $"{subj} has no standout bonuses or penalties recorded for this inner circle position.",
                true,
                false));
        }

        return notes;
    }
}

public class OfficeInnerCircleDesignData
{
    public ImageSource? BackgroundImage => SkinAssets.OfficeInnerCircleBackground;
    public ImageSource? SelectionBackgroundImage => SkinAssets.OfficeInnerCircleSelectionBackground;
    public string CompanyName => "Crownline Pro Wrestling";
    public bool IsPickerOpen => true;
    public string PickerSearchText { get; set; } = string.Empty;

    public string PickerBannerText =>
        "You are altering your inner circle's Chief Enforcers. Currently this position is held by Luka Laradeo, Rex \"All-American\" Riot and Travis Hayes.";

    public IReadOnlyList<InnerCircleRoleSlot> Roles { get; } =
    [
        new("LockerRoomLeaders", "Locker Room Leaders", "Respected veterans who set the backstage standard.", 5,
            [new(1, "Aaron Andrews", null), new(2, "Alaric Steele", null)]),
        new("ChiefEnforcers", "Chief Enforcers", "Tough locker room figures who deter backstage incidents.", 3,
            [new(3, "Luka Laradeo", null), new(4, "Rex \"All-American\" Riot", null), new(5, "Travis Hayes", null)])
    ];

    public IReadOnlyList<OfficeWorkerOption> FilteredPickerRoster { get; } =
    [
        new(5, "Travis Hayes", null, "Driven", 26, "a star", "Is pleased", "Currently available", 86, 74, 72, 78, 6, false),
        new(4, "Rex \"All-American\" Riot", null, "Stalwart", 34, "a star", "Is happy", "Currently available", 90, 81, 70, 76, 11, false),
        new(3, "Luka Laradeo", null, "Professional", 31, "a well known performer", "Is pleased", "Currently available", 82, 72, 75, 80, 9, false)
    ];

    public OfficeWorkerOption SelectedPickerWorker => FilteredPickerRoster[0];
    public bool HasSelectedPickerWorker => true;
    public bool IsSelectedPickerAssigned => true;
    public string PickerActionLabel => "REMOVE AS CHIEF ENFORCER";

    public IReadOnlyList<BookingTeamDynamic> SelectedPickerNotes { get; } =
    [
        new("His Driven personality is well-suited to this role.", true, true),
        new("He is considered one of the toughest people in the locker room.", true, false)
    ];
    public ImageSource? CompanyLogo => null;
    public string SectionTitle => "INNER CIRCLE";
    public string EditingRoleTitle => Roles[1].Title;
    public IReadOnlyList<OfficeWorkerOption> PickerRoster => FilteredPickerRoster;
    public IReadOnlyList<string> LockerRoomLeaders => Roles[0].Members.Select(m => m.Name).ToArray();
    public IReadOnlyList<string> ChiefEnforcers => Roles[1].Members.Select(m => m.Name).ToArray();
    public string HeadOfTalentRelations => "";
    public string MoraleOfficer => "";
    public string SeniorProducer => "";
    public string SeniorReferee => "";
    public string HeadMensTrainer => "";
    public string HeadWomensTrainer => "";
    public string TravelOrganiser => "";
    public string Stooge => "";
    public string HeadOfTalentDevelopment => "";

    public ICommand? CancelPickerCommand => null;
    public ICommand? ClearRoleCommand => null;
    public ICommand? CloseCommand => null;
    public ICommand? ConfirmAssignCommand => null;
    public ICommand? EditRoleCommand => null;
    public ICommand? ExplainRoleCommand => null;

}

// =============================================================================
// 8. ROSTER
// =============================================================================
public sealed record OfficeRosterMetric(string Label, string Value, Brush ValueBrush);
public sealed record OfficeRosterAreaGroup(string AreaName, IReadOnlyList<OfficeRosterMetric> Regions);

public class OfficeRosterViewModel : ViewModelBase
{
    private readonly string? _databasePath;
    private readonly int _companyUid;
    private readonly string? _pictureFolder;
    private OfficeRosterSnapshot _snapshot;
    private string _selectedBrand = "All Brands";
    private string _selectedAlignment = "All";
    private string _searchText = string.Empty;
    private OfficeRosterWorkerItem? _selectedWorker;

    public ImageSource? BackgroundImage => SkinAssets.OfficeRosterBackground;
    public string CompanyName => _snapshot.CompanyName;
    public IReadOnlyList<string> BrandNames => _snapshot.BrandNames;
    public IReadOnlyList<string> AlignmentFilters { get; } = ["All", "Face", "Heel"];

    public string SelectedBrand
    {
        get => _selectedBrand;
        set
        {
            if (Set(ref _selectedBrand, value))
                OnPropertyChanged(nameof(FilteredWorkers));
        }
    }

    public string SelectedAlignment
    {
        get => _selectedAlignment;
        set
        {
            if (Set(ref _selectedAlignment, value))
                OnPropertyChanged(nameof(FilteredWorkers));
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (Set(ref _searchText, value ?? string.Empty))
                OnPropertyChanged(nameof(FilteredWorkers));
        }
    }

    public OfficeRosterWorkerItem? SelectedWorker
    {
        get => _selectedWorker;
        set
        {
            if (Set(ref _selectedWorker, value))
                NotifySelectedWorkerTabsChanged();
        }
    }

    // Exact palette from AvatarSelectionViewModel
    private static readonly Brush AvatarCyanBrush = FreezeBrush(new SolidColorBrush(Color.FromRgb(0x5B, 0xC0, 0xF8)));
    private static readonly Brush AvatarGreenBrush = FreezeBrush(new SolidColorBrush(Color.FromRgb(0x4A, 0xDE, 0x80)));
    private static readonly Brush AvatarLimeBrush = FreezeBrush(new SolidColorBrush(Color.FromRgb(0x9B, 0xE0, 0x40)));
    private static readonly Brush AvatarGoldBrush = FreezeBrush(new SolidColorBrush(Color.FromRgb(0xE6, 0xB8, 0x4C)));
    private static readonly Brush AvatarOrangeBrush = FreezeBrush(new SolidColorBrush(Color.FromRgb(0xF0, 0x8A, 0x38)));
    private static readonly Brush AvatarRedBrush = FreezeBrush(new SolidColorBrush(Color.FromRgb(0xD9, 0x4B, 0x4B)));
    private static readonly Brush AvatarMutedBrush = FreezeBrush(new SolidColorBrush(Color.FromRgb(0xAE, 0xB6, 0xC2)));

    public bool SelectedHasAttributes => SelectedWorker?.Attributes.Count > 0;
    public bool SelectedHasRecentNews => SelectedWorker?.RecentNews.Count > 0;

    // 4-card Skills matching AvatarSelectionViewModel
    public IReadOnlyList<OfficeRosterMetric> SelectedPrimaryMentalSkills => BuildSkillGroup(
        ("Brawling", ["Brawling"]),
        ("Puroresu", ["Puroresu"]),
        ("Hardcore", ["Hardcore"]),
        ("Technical", ["Technical"]),
        ("Aerial", ["Aerial"]),
        ("Flashiness", ["Flashiness"]),
        ("Psychology", ["Psychology"]),
        ("Experience", ["Experience"]),
        ("Respect", ["Respect"]),
        ("Reputation", ["Reputation"]));

    public IReadOnlyList<OfficeRosterMetric> SelectedFundamentalPhysicalSkills => BuildSkillGroup(
        ("Basics", ["Basics"]),
        ("Selling", ["Selling"]),
        ("Consistency", ["Consistency"]),
        ("Safety", ["Safety"]),
        ("Stamina", ["Stamina"]),
        ("Athleticism", ["Athleticism"]),
        ("Power", ["Power"]),
        ("Toughness", ["Toughness"]),
        ("Resilience", ["Resilience"]));

    public IReadOnlyList<OfficeRosterMetric> SelectedPerformanceSkills => BuildSkillGroup(
        ("Charisma", ["Charisma"]),
        ("Microphone", ["Microphone"]),
        ("Acting", ["Acting"]),
        ("Star Quality", ["StarQuality", "Star Quality"]),
        ("Sex Appeal", ["SexAppeal", "Sex Appeal"]),
        ("Menace", ["Menace"]));

    public IReadOnlyList<OfficeRosterMetric> SelectedOtherSkills => BuildOtherSkillGroup();

    // 4-column Popularity matching AvatarSelectionViewModel (exact uppercase headers + region order)
    public IReadOnlyList<OfficeRosterAreaGroup> SelectedPopCol1Areas => BuildPopColumn(
        ("UNITED STATES", ["Great Lakes", "Mid Atlantic", "Mid South", "Mid West", "New England", "North West", "South East", "South West", "Tri State", "Puerto Rico", "Hawaii"]),
        ("CANADA", ["Alberta", "British Columbia", "Manitoba", "Ontario", "Quebec", "Saskatchewan", "The Maritimes"]));

    public IReadOnlyList<OfficeRosterAreaGroup> SelectedPopCol2Areas => BuildPopColumn(
        ("MEXICO", ["Centro", "Noreste", "Noroccidente", "Occidente", "Sur", "Sureste"]),
        ("BRITISH ISLES", ["Midlands", "Northern England", "Southern England", "Ireland", "Scotland", "Wales"]),
        ("EUROPE", ["Central Europe", "Eastern Europe", "Eastern-Central Europe", "Iberia", "Northern Europe", "Southern Europe", "Southern Mediterranean", "Western Europe"]));

    public IReadOnlyList<OfficeRosterAreaGroup> SelectedPopCol3Areas => BuildPopColumn(
        ("JAPAN", ["Chubu", "Chugoku", "Hokkaido", "Kansai", "Kanto", "Kyushu", "Shikoku", "Tohoku"]),
        ("INDIA", ["Eastern India", "Northern India", "Southern India", "Western India"]),
        ("OCEANIA", ["New South Wales", "New Zealand", "Queensland", "South Australia", "Tasmania", "Victoria", "Western Australia"]));

    public IReadOnlyList<OfficeRosterAreaGroup> SelectedPopCol4Areas => BuildPopColumn(
        ("SOUTH AMERICA", ["Northern South America", "Andean Region", "Brazil", "Southern Cone", "Other South America"]),
        ("AFRICA", ["North Africa", "West Africa", "Central Africa", "East Africa", "Southern Africa"]),
        ("CONTINENTAL ASIA", ["China", "Korea", "Southeast Asia", "Central Asia", "Western Asia"]));

    // Body Health properties matching AvatarSelectionViewModel
    public int HeadCondition => 100;
    public int BodyCondition => 100;
    public int ArmsCondition => 100;
    public int LegsCondition => 100;

    public string HeadConditionText => $"{HeadCondition}%";
    public string BodyConditionText => $"{BodyCondition}%";
    public string ArmsConditionText => $"{ArmsCondition}%";
    public string LegsConditionText => $"{LegsCondition}%";

    public Brush HeadConditionBrush => GetHealthBrush(HeadCondition);
    public Brush BodyConditionBrush => GetHealthBrush(BodyCondition);
    public Brush ArmsConditionBrush => GetHealthBrush(ArmsCondition);
    public Brush LegsConditionBrush => GetHealthBrush(LegsCondition);

    public ImageSource? HeadHealthImage => SkinAssets.GetBodyHealthPartImage("Head", GetHealthColorName(HeadCondition));
    public ImageSource? BodyHealthImage => SkinAssets.GetBodyHealthPartImage("Body", GetHealthColorName(BodyCondition));
    public ImageSource? ArmsHealthImage => SkinAssets.GetBodyHealthPartImage("Arms", GetHealthColorName(ArmsCondition));
    public ImageSource? LegsHealthImage => SkinAssets.GetBodyHealthPartImage("Legs", GetHealthColorName(LegsCondition));

    public string SelectedContractTypeSummary => SelectedWorker?.Contract?.Type ?? "Unavailable";
    public string SelectedContractPaySummary => SelectedWorker?.Contract?.Pay ?? "Unavailable";
    public string SelectedContractExpirySummary => SelectedWorker?.Contract?.Expires ?? "Unavailable";
    public IReadOnlyList<string> SelectedContractKeyPoints => SelectedWorker?.Contract?.KeyPoints ?? [];

    public string SelectedHealthSummary
    {
        get
        {
            if (SelectedWorker is null) return string.Empty;
            int min = Math.Min(Math.Min(HeadCondition, BodyCondition), Math.Min(ArmsCondition, LegsCondition));
            string poss = SelectedWorker.IsFemale ? "her" : "his";
            if (!SelectedWorker.IsActive)
                return $"{SelectedWorker.Name} is currently unavailable ({SelectedWorker.AvailabilityText}).";
            if (min >= 90)
                return $"{SelectedWorker.Name} is considered to have excellent physical health. It does not have any negative impact upon {poss} ability to perform.";
            if (min >= 75)
                return $"{SelectedWorker.Name} is in good physical health with only minor wear and tear.";
            if (min >= 55)
                return $"{SelectedWorker.Name} is showing noticeable physical wear that may gradually affect {poss} performance.";
            return $"{SelectedWorker.Name} has significant physical wear and tear that negatively impacts {poss} in-ring performance.";
        }
    }

    public string SelectedFatigueText
    {
        get
        {
            if (SelectedWorker is null) return string.Empty;
            string subj = SelectedWorker.IsFemale ? "she" : "he";
            return $"At the moment {subj} is not fatigued at all.";
        }
    }

    public string SelectedCurrentInjuriesText
    {
        get
        {
            if (SelectedWorker is null) return string.Empty;
            return SelectedWorker.IsActive
                ? $"{SelectedWorker.Name} does not currently have any injuries."
                : SelectedWorker.AvailabilityText;
        }
    }

    private void NotifySelectedWorkerTabsChanged()
    {
        foreach (var prop in new[]
        {
            nameof(SelectedHasAttributes), nameof(SelectedHasRecentNews),
            nameof(SelectedPrimaryMentalSkills), nameof(SelectedFundamentalPhysicalSkills),
            nameof(SelectedPerformanceSkills), nameof(SelectedOtherSkills),
            nameof(SelectedPopCol1Areas), nameof(SelectedPopCol2Areas),
            nameof(SelectedPopCol3Areas), nameof(SelectedPopCol4Areas),
            nameof(HeadCondition), nameof(BodyCondition), nameof(ArmsCondition), nameof(LegsCondition),
            nameof(HeadConditionText), nameof(BodyConditionText), nameof(ArmsConditionText), nameof(LegsConditionText),
            nameof(HeadConditionBrush), nameof(BodyConditionBrush), nameof(ArmsConditionBrush), nameof(LegsConditionBrush),
            nameof(HeadHealthImage), nameof(BodyHealthImage), nameof(ArmsHealthImage), nameof(LegsHealthImage),
            nameof(SelectedContractTypeSummary), nameof(SelectedContractPaySummary), nameof(SelectedContractExpirySummary), nameof(SelectedContractKeyPoints),
            nameof(SelectedHealthSummary), nameof(SelectedFatigueText), nameof(SelectedCurrentInjuriesText)
        })
        {
            OnPropertyChanged(prop);
        }
    }



    private static readonly HashSet<string> CategorizedSkillNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Brawling", "Puroresu", "Hardcore", "Technical", "Aerial", "Flashiness",
        "Psychology", "Experience", "Respect", "Reputation",
        "Basics", "Selling", "Consistency", "Safety", "Stamina",
        "Athleticism", "Power", "Toughness", "Resilience",
        "Charisma", "Microphone", "Acting", "StarQuality", "Star Quality",
        "SexAppeal", "Sex Appeal", "Menace",
        "Announcing", "PlayByPlay", "Play By Play",
        "ColorCommentary", "ColourCommentary", "Colour",
        "Refereeing", "BusinessReputation", "Business Reputation",
        "BookingReputation", "Booking Reputation",
        "BookingSkill", "Booking Skill"
    };

    private IReadOnlyList<OfficeRosterMetric> BuildSkillGroup(params (string DisplayLabel, string[] Keys)[] items)
    {
        var skills = SelectedWorker?.Skills;
        var list = new List<OfficeRosterMetric>(items.Length);
        foreach (var (displayLabel, keys) in items)
        {
            var raw = FindSkillValue(skills, keys);
            list.Add(new OfficeRosterMetric(displayLabel, raw, GetSkillBrush(raw)));
        }
        return list;
    }

    private IReadOnlyList<OfficeRosterMetric> BuildOtherSkillGroup()
    {
        var skills = SelectedWorker?.Skills;
        var list = new List<OfficeRosterMetric>
        {
            new("Play By Play", FindSkillValue(skills, "Announcing", "PlayByPlay", "Play By Play"), GetSkillBrush(FindSkillValue(skills, "Announcing", "PlayByPlay", "Play By Play"))),
            new("Colour", FindSkillValue(skills, "ColorCommentary", "ColourCommentary", "Colour"), GetSkillBrush(FindSkillValue(skills, "ColorCommentary", "ColourCommentary", "Colour"))),
            new("Refereeing", FindSkillValue(skills, "Refereeing"), GetSkillBrush(FindSkillValue(skills, "Refereeing"))),
            new("Business Reputation", FindSkillValue(skills, "BusinessReputation", "Business Reputation"), GetSkillBrush(FindSkillValue(skills, "BusinessReputation", "Business Reputation"))),
            new("Booking Reputation", FindSkillValue(skills, "BookingReputation", "Booking Reputation"), GetSkillBrush(FindSkillValue(skills, "BookingReputation", "Booking Reputation"))),
            new("Booking Skill", FindSkillValue(skills, "BookingSkill", "Booking Skill"), GetSkillBrush(FindSkillValue(skills, "BookingSkill", "Booking Skill")))
        };
        return list;
    }

    private static string FindSkillValue(IReadOnlyList<OfficeRosterField>? skills, params string[] keys)
    {
        if (skills is null || skills.Count == 0) return "0";
        foreach (var key in keys)
        {
            var norm = NormalizeKey(key);
            var match = skills.FirstOrDefault(s => NormalizeKey(s.Label) == norm);
            if (match is not null && !string.IsNullOrWhiteSpace(match.Value))
                return match.Value;
        }
        return "0";
    }

    private IReadOnlyList<OfficeRosterAreaGroup> BuildPopColumn(params (string AreaName, string[] RegionNames)[] definitions)
    {
        var pop = SelectedWorker?.PopularityAreas;
        var result = new List<OfficeRosterAreaGroup>();
        foreach (var (areaName, regionNames) in definitions)
        {
            var regions = new List<OfficeRosterMetric>(regionNames.Length);
            foreach (var regionName in regionNames)
            {
                var norm = NormalizeKey(regionName);
                var field = pop?.FirstOrDefault(p => NormalizeKey(p.Label) == norm);
                var val = field is not null && !string.IsNullOrWhiteSpace(field.Value) ? field.Value : "0";
                regions.Add(new OfficeRosterMetric(regionName, val, GetPopularityBrush(val)));
            }
            result.Add(new OfficeRosterAreaGroup(areaName, regions));
        }
        return result;
    }

    private static string NormalizeKey(string value) =>
        new string((value ?? string.Empty).Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

    private static Brush GetSkillBrush(string rawValue)
    {
        if (!int.TryParse(rawValue, out var v))
            return AvatarMutedBrush;
        if (v >= 80) return AvatarCyanBrush;
        if (v >= 65) return AvatarGreenBrush;
        if (v >= 45) return AvatarGoldBrush;
        if (v >= 25) return AvatarOrangeBrush;
        return AvatarRedBrush;
    }

    private static Brush GetPopularityBrush(string rawValue)
    {
        if (!int.TryParse(rawValue, out var v))
            return AvatarMutedBrush;
        if (v >= 75) return AvatarCyanBrush;
        if (v >= 50) return AvatarGreenBrush;
        if (v >= 36) return AvatarGoldBrush;
        return AvatarMutedBrush;
    }

    private static string GetHealthColorName(int pct)
    {
        if (pct >= 90) return "Green";
        if (pct >= 75) return "Lime";
        if (pct >= 55) return "Yellow";
        if (pct >= 35) return "Orange";
        if (pct > 0) return "Red";
        return "White";
    }

    private static Brush GetHealthBrush(int pct)
    {
        if (pct >= 90) return AvatarGreenBrush;
        if (pct >= 75) return AvatarLimeBrush;
        if (pct >= 55) return AvatarGoldBrush;
        if (pct >= 35) return AvatarOrangeBrush;
        if (pct > 0) return AvatarRedBrush;
        return AvatarMutedBrush;
    }

    private static Brush FreezeBrush(SolidColorBrush b)
    {
        b.Freeze();
        return b;
    }

    public IReadOnlyList<OfficeRosterWorkerItem> FilteredWorkers =>
        _snapshot.Workers
            .Where(w => SelectedBrand == "All Brands" || w.BrandName.Equals(SelectedBrand, StringComparison.OrdinalIgnoreCase))
            .Where(w => SelectedAlignment == "All" || w.Alignment.Equals(SelectedAlignment, StringComparison.OrdinalIgnoreCase))
            .Where(w => string.IsNullOrWhiteSpace(SearchText) || w.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase))
            .ToList();

    private readonly IReadOnlyList<InsiderStory>? _news;

    public ICommand CloseCommand { get; }
    public ICommand ToggleAlignmentCommand { get; }
    public string RosterHeader => $"{CompanyName.ToUpperInvariant()} ROSTER";
    private string _activeTab = "CompanyStatus";
    public bool IsCompanyStatusTab => _activeTab == "CompanyStatus";
    public bool IsSkillsTab => _activeTab == "Skills";
    public bool IsPopularityTab => _activeTab == "Popularity";
    public bool IsAttributesTab => _activeTab == "Attributes";
    public bool IsContractTab => _activeTab == "Contract";
    public bool IsRecentNewsTab => _activeTab == "RecentNews";
    public ICommand SelectTabCommand { get; }
    public ICommand SearchCommand { get; }
    public ICommand OverviewCommand { get; }
    public ICommand ActionNoticeCommand { get; }
    public ICommand HandleTurnCommand { get; }

    private void SelectTab(string? tab)
    {
        if (tab is not ("CompanyStatus" or "Skills" or "Popularity" or "Attributes" or "Contract" or "RecentNews")) return;
        _activeTab = tab;
        foreach (var property in new[] { nameof(IsCompanyStatusTab), nameof(IsSkillsTab), nameof(IsPopularityTab),
            nameof(IsAttributesTab), nameof(IsContractTab), nameof(IsRecentNewsTab) }) OnPropertyChanged(property);
    }

    private void HandleTurn()
    {
        if (SelectedWorker is null) return;
        var current = SelectedWorker.Alignment.Equals("Heel", StringComparison.OrdinalIgnoreCase) ? "Heel" : "Face";
        var target = current == "Heel" ? "Face" : "Heel";
        if (!PwrMessageBox.Confirm($"Turn {SelectedWorker.Name} from {current} to {target}?", "Handle Turn"))
            return;

        if (!OfficeCreativeService.ToggleWorkerAlignment(_databasePath, SelectedWorker.ContractUid, target))
        {
            PwrMessageBox.ShowError($"Could not update {SelectedWorker.Name}'s alignment in the database.", "Handle Turn");
            return;
        }

        var selectedContractUid = SelectedWorker.ContractUid;
        _snapshot = OfficeCreativeService.LoadRoster(_databasePath, _companyUid, _pictureFolder, _news);
        OnPropertyChanged(nameof(FilteredWorkers));
        SelectedWorker = _snapshot.Workers.FirstOrDefault(w => w.ContractUid == selectedContractUid)
            ?? FilteredWorkers.FirstOrDefault();
    }

    public ICommand NegotiateContractCommand { get; }
    public ICommand ReleaseContractCommand { get; }

    private void ReloadRoster(int? selectedContractUid = null)
    {
        _snapshot = OfficeCreativeService.LoadRoster(_databasePath, _companyUid, _pictureFolder, _news);
        OnPropertyChanged(nameof(FilteredWorkers));
        OnPropertyChanged(nameof(BrandNames));
        SelectedWorker = _snapshot.Workers.FirstOrDefault(w => w.ContractUid == selectedContractUid)
            ?? FilteredWorkers.FirstOrDefault();
    }

    private void NegotiateContract()
    {
        if (SelectedWorker is not { } worker || string.IsNullOrWhiteSpace(_databasePath)) return;
        try
        {
            var context = ContractSaveService.Negotiation(_databasePath, _companyUid, worker.ContractUid);
            var dialog = new PwrContractOfferWindow(worker.Name, context);
            var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w.IsVisible);
            if (owner is not null) dialog.Owner = owner;
            if (dialog.ShowDialog() != true || dialog.Offer is not { } terms) return;
            var offer = ContractSaveService.SubmitOffer(_databasePath, _companyUid, worker.ContractUid, terms);
            PwrMessageBox.ShowMessage($"Offer submitted. {worker.Name} is considering the terms. A response is due on {offer.DueDate:dd MMM yyyy}. The existing agreement remains in effect.", "Contract Negotiation");
            ReloadRoster(worker.ContractUid);
        }
        catch (Exception ex) { PwrMessageBox.ShowError(ex.Message, "Contract Negotiation"); }
    }

    private void ReleaseContract()
    {
        if (SelectedWorker is not { } worker || string.IsNullOrWhiteSpace(_databasePath)) return;
        try
        {
            var quote = ContractSaveService.QuoteRelease(_databasePath, _companyUid, worker.ContractUid);
            var message = $"Release {worker.Name} from their contract?\n\nTermination fee: {quote.Fee:C0}\nEarned compensation: {quote.Earned:C0}\nTotal immediate cost: {quote.Total:C0}";
            if (!PwrMessageBox.Confirm(message, "Release Worker", "RELEASE", "CANCEL")) return;
            ContractSaveService.Release(_databasePath, _companyUid, quote);
            ReloadRoster();
            PwrMessageBox.ShowMessage($"{worker.Name} has been released from their contract.", "Release Worker");
        }
        catch (Exception ex) { PwrMessageBox.ShowError(ex.Message, "Release Worker"); }
    }

    private void ShowActionNotice(string? action)
    {
        if (SelectedWorker is null || string.IsNullOrWhiteSpace(action)) return;
        var w = SelectedWorker;
        var message = action switch
        {
            "Personal Details" => $"{w.Headline}\nBuild: {w.BuildText}\nStyle: {w.StyleText}\nExperience: {w.ExperienceText}\nBased In: {w.BasedInText}\nPersonality: {w.PersonalityText}",
            "Gimmick Details" => string.IsNullOrWhiteSpace(w.GimmickText) ? $"{w.Name} does not have a gimmick assigned." : $"{w.Name}\nCurrent Gimmick: {w.GimmickText}",
            "View Morale Details" => $"{w.Name}\nCurrent Morale: {w.MoraleText}",
            "Title History" => $"{w.Name}\nCurrent Titles & Honours: {w.TitlesAndHonoursText}",
            _ => $"{action} for {w.Name} is not wired up yet — coming in the gameplay pass."
        };
        PwrMessageBox.ShowMessage(message, action);
    }

    public OfficeRosterViewModel(string? databasePath, int companyUid, string? pictureFolder, Action close, IReadOnlyList<InsiderStory>? news = null, bool openContractTab = false)
    {
        _databasePath = databasePath;
        _companyUid = companyUid;
        _pictureFolder = pictureFolder;
        _news = news;
        // Opening the roster is read-only. Contract initialization happens on a staged new save.
        _snapshot = OfficeCreativeService.LoadRoster(databasePath, companyUid, pictureFolder, news);
        SelectTabCommand = new ParameterRelayCommand<string>(SelectTab);
        OverviewCommand = new RelayCommand(() => SelectTab("CompanyStatus"));
        SearchCommand = new RelayCommand(() =>
        {
            OnPropertyChanged(nameof(FilteredWorkers));
            if (!FilteredWorkers.Contains(SelectedWorker!)) SelectedWorker = FilteredWorkers.FirstOrDefault();
        });
        _selectedWorker = _snapshot.Workers.FirstOrDefault();
        NotifySelectedWorkerTabsChanged();

        CloseCommand = new RelayCommand(close);
        HandleTurnCommand = new RelayCommand(HandleTurn);
        ToggleAlignmentCommand = HandleTurnCommand;
        NegotiateContractCommand = new RelayCommand(NegotiateContract);
        ReleaseContractCommand = new RelayCommand(ReleaseContract);
        ActionNoticeCommand = new ParameterRelayCommand<string>(ShowActionNotice);
        if (openContractTab) SelectTab("Contract");
    }

}

public class OfficeRosterDesignData
{
    public ImageSource? BackgroundImage => SkinAssets.OfficeRosterBackground;
    public string CompanyName => "Crownline Pro Wrestling";
    public IReadOnlyList<string> BrandNames { get; } = ["All Brands", "Red Brand", "Gold Brand"];
    public IReadOnlyList<string> AlignmentFilters { get; } = ["All", "Face", "Heel"];
    public string SelectedBrand => "All Brands";
    public string SelectedAlignment => "All";
    public IReadOnlyList<OfficeRosterWorkerItem> FilteredWorkers { get; } =
    [
        new(1, 1, "Aaron Andrews", "Face", "Wrestler", "Red Brand", "a major star", 88, 78, true, false, null),
        new(2, 2, "Paloma Ashford", "Face", "Wrestler", "Gold Brand", "a star", 81, 82, true, true, null)
    ];
    public OfficeRosterWorkerItem SelectedWorker => FilteredWorkers[0];
    public string RosterHeader => $"{CompanyName.ToUpperInvariant()} ROSTER";
    public string SearchText { get; set; } = "";
    public bool IsCompanyStatusTab => true;
    public bool IsSkillsTab => false;
    public bool IsPopularityTab => false;
    public bool IsAttributesTab => false;
    public bool IsContractTab => false;
    public bool IsRecentNewsTab => false;

    public ICommand? ActionNoticeCommand => null;
    public ICommand? CloseCommand => null;
    public ICommand? HandleTurnCommand => null;
    public ICommand? OverviewCommand => null;
    public ICommand? SearchCommand => null;
    public ICommand? SelectTabCommand => null;

}

// =============================================================================
// 9. STABLES
// =============================================================================
public class OfficeStablesViewModel : ViewModelBase
{
    private readonly string? _databasePath;
    private readonly int _companyUid;
    private readonly string? _pictureFolder;
    private OfficeStablesSnapshot _snapshot;
    private OfficeStableItem? _selectedStable;
    private bool _isCreateOpen;
    private string _newStableName = string.Empty;
    private string _newStableAlignment = "Heel";
    private OfficeWorkerOption? _selectedCandidate;

    public ImageSource? BackgroundImage => SkinAssets.OfficeStablesBackground;
    public string CompanyName => _snapshot.CompanyName;
    public IReadOnlyList<OfficeStableItem> Stables => _snapshot.Stables;
    public IReadOnlyList<OfficeWorkerOption> EligibleWorkers => _snapshot.EligibleWorkers;
    public IReadOnlyList<string> AlignmentOptions { get; } = ["Face", "Heel", "Tweener"];
    public ObservableCollection<OfficeWorkerOption> DraftMembers { get; } = [];

    public OfficeStableItem? SelectedStable
    {
        get => _selectedStable;
        set { if (Set(ref _selectedStable, value)) { OnPropertyChanged(nameof(HasSelectedStable)); OnPropertyChanged(nameof(ToggleActiveLabel)); } }
    }

    public bool IsAddModalOpen => IsCreateOpen;
    public ICommand OpenAddModalCommand => OpenCreateCommand;
    public ICommand CancelAddModalCommand => CancelCreateCommand;
    public ICommand ToggleActiveCommand => ToggleStableActiveCommand;
    public ICommand ConfirmAddStableCommand => SaveCreateCommand;
    public ICommand ModifyStableCommand { get; }
    private string _newStableDescription = "";
    public string NewStableDescription { get => _newStableDescription; set => Set(ref _newStableDescription, value ?? ""); }
    private OfficeWorkerOption? _newLeader;
    public OfficeWorkerOption? NewLeader { get => _newLeader; set => Set(ref _newLeader, value); }
    public bool HasSelectedStable => SelectedStable is not null;
    public string ToggleActiveLabel => SelectedStable?.IsActive == true ? "DEACTIVATE STABLE" : "ACTIVATE STABLE";
    private string _searchText = "";
    public string SearchText { get => _searchText; set { if (Set(ref _searchText, value ?? "")) OnPropertyChanged(nameof(FilteredStables)); } }
    public IReadOnlyList<OfficeStableItem> FilteredStables => Stables.Where(x => x.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase)).ToArray();
    public IReadOnlyList<OfficeWorkerOption> RosterWorkers => EligibleWorkers;
    public bool IsCreateOpen
    {
        get => _isCreateOpen;
        private set { if (Set(ref _isCreateOpen, value)) OnPropertyChanged(nameof(IsAddModalOpen)); }
    }

    public string NewStableName
    {
        get => _newStableName;
        set => Set(ref _newStableName, value ?? string.Empty);
    }

    public string NewStableAlignment
    {
        get => _newStableAlignment;
        set => Set(ref _newStableAlignment, value);
    }

    public OfficeWorkerOption? SelectedCandidate
    {
        get => _selectedCandidate;
        set => Set(ref _selectedCandidate, value);
    }

    public ICommand CloseCommand { get; }
    public ICommand OpenCreateCommand { get; }
    public ICommand CancelCreateCommand { get; }
    public ICommand AddDraftMemberCommand { get; }
    public ICommand RemoveDraftMemberCommand { get; }
    public ICommand SaveCreateCommand { get; }
    public ICommand ToggleStableActiveCommand { get; }
    public ICommand DeleteStableCommand { get; }

    public OfficeStablesViewModel(string? databasePath, int companyUid, string? pictureFolder, Action close, Action<int>? modify = null)
    {
        _databasePath = databasePath;
        _companyUid = companyUid;
        _pictureFolder = pictureFolder;
        _snapshot = OfficeCreativeService.LoadStables(databasePath, companyUid, pictureFolder);
        _selectedStable = _snapshot.Stables.FirstOrDefault();
        _selectedCandidate = _snapshot.EligibleWorkers.FirstOrDefault();

        CloseCommand = new RelayCommand(close);
        ModifyStableCommand = modify is null ? OfficeBindingCommands.Unavailable : new RelayCommand(() =>
        {
            if (SelectedStable is not null) modify(SelectedStable.StableUid);
        });
        OpenCreateCommand = new RelayCommand(() =>
        {
            NewStableName = string.Empty;
            NewStableDescription = string.Empty;
            NewLeader = null;
            NewStableAlignment = "Heel";
            DraftMembers.Clear();
            IsCreateOpen = true;
        });
        CancelCreateCommand = new RelayCommand(() => IsCreateOpen = false);
        AddDraftMemberCommand = new RelayCommand(() =>
        {
            if (SelectedCandidate is null || DraftMembers.Count >= 10) return;
            if (DraftMembers.Any(m => m.WorkerUid == SelectedCandidate.WorkerUid)) return;
            DraftMembers.Add(SelectedCandidate);
        });
        RemoveDraftMemberCommand = new ParameterRelayCommand<OfficeWorkerOption>(m => { if (m is not null) DraftMembers.Remove(m); });
        SaveCreateCommand = new RelayCommand(SaveNewStable);
        ToggleStableActiveCommand = new RelayCommand(ToggleActive);
        DeleteStableCommand = new RelayCommand(DeleteSelectedStable);
    }

    private void SaveNewStable()
    {
        if (string.IsNullOrWhiteSpace(NewStableName)) return;
        if (OfficeCreativeService.CreateStable(_databasePath, _companyUid, NewStableName, NewStableDescription, NewLeader?.WorkerUid))
        {
            IsCreateOpen = false;
            Reload();
        }
    }

    private void ToggleActive()
    {
        if (SelectedStable is null) return;
        if (OfficeCreativeService.SetStableActive(_databasePath, SelectedStable.StableUid, !SelectedStable.IsActive))
            Reload();
    }

    private void DeleteSelectedStable()
    {
        if (SelectedStable is null) return;
        if (OfficeCreativeService.DeleteStable(_databasePath, SelectedStable.StableUid))
            Reload();
    }

    public void Reload()
    {
        var selectedUid = SelectedStable?.StableUid;
        _snapshot = OfficeCreativeService.LoadStables(_databasePath, _companyUid, _pictureFolder);
        OnPropertyChanged(nameof(Stables));
        OnPropertyChanged(nameof(FilteredStables));
        OnPropertyChanged(nameof(RosterWorkers));
        SelectedStable = _snapshot.Stables.FirstOrDefault(s => s.StableUid == selectedUid) ?? _snapshot.Stables.FirstOrDefault();
    }
}

public class OfficeStablesDesignData
{
    public ImageSource? BackgroundImage => SkinAssets.OfficeStablesBackground;
    public string CompanyName => "Crownline Pro Wrestling";
    public IReadOnlyList<OfficeStableItem> Stables { get; } =
    [
        new(1, "The Sovereign", true, "Heel", "Jan 2026",
            [new OfficeStableMemberItem(1, "Brock Larkin", "Leader", null) { SlotIndex = 1 }, new OfficeStableMemberItem(2, "Nolan Briggs", "Member", null) { SlotIndex = 2 }])
    ];
    public OfficeStableItem SelectedStable => Stables[0];
    public bool IsCreateOpen => false;
    public bool IsAddModalOpen => IsCreateOpen;
    public bool HasSelectedStable => SelectedStable is not null;
    public string ToggleActiveLabel => "DEACTIVATE STABLE";
    public string SearchText { get; set; } = "";
    public IReadOnlyList<OfficeStableItem> FilteredStables => Stables;
    public string NewStableName { get; set; } = "";
    public string NewStableDescription { get; set; } = "";
    public OfficeWorkerOption? NewLeader { get; set; }
    public IReadOnlyList<OfficeWorkerOption> RosterWorkers => [];

    public ICommand? CancelAddModalCommand => null;
    public ICommand? CloseCommand => null;
    public ICommand? ConfirmAddStableCommand => null;
    public ICommand? DeleteStableCommand => null;
    public ICommand? ModifyStableCommand => null;
    public ICommand? OpenAddModalCommand => null;
    public ICommand? ToggleActiveCommand => null;

}

// =============================================================================
// 10. STORYLINES
// =============================================================================
public sealed record StorylineSegmentItem(string DateText, string Summary);

public sealed class StorylineParticipantItem : ViewModelBase
{
    private string _role = "Major Role";
    private string _successLabel = "Neutral";
    private string _alignedWith = string.Empty;

    public int WorkerUid { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Alignment { get; init; } = "Face";
    public string Push { get; init; } = "Opener";
    public string JoinedDateText { get; init; } = string.Empty;
    public ImageSource? Portrait { get; init; }

    public string Role
    {
        get => _role;
        set { if (Set(ref _role, value)) OnPropertyChanged(nameof(RoleLine)); }
    }

    public string SuccessLabel
    {
        get => _successLabel;
        set { if (Set(ref _successLabel, value)) OnPropertyChanged(nameof(SuccessLine)); }
    }

    public string AlignedWith
    {
        get => _alignedWith;
        set { if (Set(ref _alignedWith, value)) OnPropertyChanged(nameof(AlignmentLine)); }
    }

    public string JoinedLine => string.IsNullOrWhiteSpace(JoinedDateText)
        ? $"{Name} is part of this storyline."
        : $"{Name} joined this storyline on {JoinedDateText}.";

    public string RoleLine => $"Currently has a {Role.Replace(" Role", "", StringComparison.OrdinalIgnoreCase)} role.";
    public string SuccessLine => $"Success level is currently rated as {SuccessLabel}.";
    public string AlignmentLine => string.IsNullOrWhiteSpace(AlignedWith)
        ? $"{Name} is not aligned with any other worker in this storyline."
        : $"{Name} is currently aligned with {AlignedWith}.";

    public override string ToString() => WorkerUid <= 0 ? Name : $"{Name} ({Alignment}, {Push})";
}

public sealed class StorylineItem : ViewModelBase
{
    private string _name = string.Empty;
    private string _storylineType = "Personal Feud";
    private string _description = string.Empty;
    private int _heat = 50;
    private string _importance = "Major";
    private string _status = "Active";
    private string _progressionStatus = "Build";
    private string _lastAdvancedText = "This storyline has yet to be advanced.";
    private string _lastMajorText = "This storyline has yet to have a major advancement.";

    public int StorylineUid { get; init; }
    public string StartedDateText { get; init; } = string.Empty;

    public string Name { get => _name; set => Set(ref _name, value); }
    public string StorylineType { get => _storylineType; set => Set(ref _storylineType, value); }
    public string Description { get => _description; set => Set(ref _description, value); }
    public int Heat { get => _heat; set { if (Set(ref _heat, value)) OnPropertyChanged(nameof(HeatText)); } }
    public string Importance { get => _importance; set => Set(ref _importance, value); }
    public string Status { get => _status; set { if (Set(ref _status, value)) OnPropertyChanged(nameof(IsActive)); } }
    public string ProgressionStatus { get => _progressionStatus; set => Set(ref _progressionStatus, value); }
    public string LastAdvancedText { get => _lastAdvancedText; set => Set(ref _lastAdvancedText, value); }
    public string LastMajorText { get => _lastMajorText; set => Set(ref _lastMajorText, value); }

    public bool IsActive => Status.Equals("Active", StringComparison.OrdinalIgnoreCase);

    public string StartedLine => string.IsNullOrWhiteSpace(StartedDateText)
        ? "Start date not recorded."
        : $"This storyline was started on {StartedDateText}.";

    public string HeatText => Heat switch
    {
        >= 85 => $"Blazing Hot ({Heat})",
        >= 70 => $"Extremely Hot ({Heat})",
        >= 55 => $"Hot ({Heat})",
        >= 40 => $"Warm ({Heat})",
        >= 25 => $"Cool ({Heat})",
        _ => $"Cold ({Heat})"
    };

    public ObservableCollection<StorylineSegmentItem> PreviousSegments { get; } = [];
    public ObservableCollection<StorylineParticipantItem> Participants { get; } = [];
}

public class OfficeStorylinesViewModel : ViewModelBase
{
    private readonly string? _databasePath;
    private readonly int _companyUid;
    private readonly string? _pictureFolder;
    private readonly Action _close;

    private string _companyName = "CPW";
    private StorylineItem? _selectedStoryline;
    private StorylineParticipantItem? _selectedParticipant;
    private StorylineParticipantItem? _switchAlignmentTarget;
    private bool _isNewModalOpen;
    private bool _isEditingExisting;
    private string _draftName = string.Empty;
    private string _draftType = "Personal Feud";
    private string _draftDescription = string.Empty;
    private StorylineParticipantItem? _draftProtagonist1;
    private StorylineParticipantItem? _draftProtagonist2;
    private StorylineParticipantItem? _draftProtagonist3;
    private StorylineParticipantItem? _draftProtagonist4;
    private string _draftRole1 = "Major Role";
    private string _draftRole2 = "Major Role";
    private string _draftRole3 = "Major Role";
    private string _draftRole4 = "Major Role";

    public ImageSource? BackgroundImage => SkinAssets.OfficeStorylinesMainBackground;
    public ImageSource? NewModalBackgroundImage => SkinAssets.OfficeStorylinesNewBackground;

    public string CompanyName { get => _companyName; private set { if (Set(ref _companyName, value)) OnPropertyChanged(nameof(GuidanceBannerText)); } }
    public string GuidanceBannerText =>
        $"Based on their current style, {CompanyName} need to have at least 2 storylines rated Hot or above in order to meet the demands of the fans. " +
        "You are expected to advance at least one storyline per show (except B shows) with either a match or major angle.";

    public ObservableCollection<StorylineItem> Storylines { get; } = [];
    public ObservableCollection<StorylineParticipantItem> AvailableWorkers { get; } = [];

    public IReadOnlyList<string> StorylineTypes { get; } =
    [
        "Personal Feud",
        "Championship Chase",
        "Rivalry",
        "Respect / Competition",
        "Authority vs. Rebel",
        "Stable Warfare",
        "Betrayal",
        "Tournament Build"
    ];

    public IReadOnlyList<string> RoleOptions { get; } =
    [
        "Major Role",
        "Supporting Role",
        "Minor Role"
    ];

    public IReadOnlyList<string> ProgressionOptions { get; } =
    [
        "Build",
        "Escalation",
        "Peak",
        "Wind Down",
        "Blow Off"
    ];

    public IReadOnlyList<StorylineParticipantItem> DraftWorkerChoices
    {
        get
        {
            var list = new List<StorylineParticipantItem>
            {
                new() { WorkerUid = 0, Name = "None", Alignment = "", Push = "" }
            };
            list.AddRange(AvailableWorkers);
            return list;
        }
    }

    public StorylineItem? SelectedStoryline
    {
        get => _selectedStoryline;
        set
        {
            if (Set(ref _selectedStoryline, value))
            {
                SelectedParticipant = value?.Participants.FirstOrDefault();
                OnPropertyChanged(nameof(HasSelectedStoryline));
                OnPropertyChanged(nameof(SwitchAlignmentOptions));
            }
        }
    }

    public StorylineParticipantItem? SelectedParticipant
    {
        get => _selectedParticipant;
        set
        {
            if (Set(ref _selectedParticipant, value))
            {
                OnPropertyChanged(nameof(HasSelectedParticipant));
                OnPropertyChanged(nameof(SwitchAlignmentOptions));
                SwitchAlignmentTarget = SwitchAlignmentOptions.FirstOrDefault();
            }
        }
    }

    public StorylineParticipantItem? SwitchAlignmentTarget
    {
        get => _switchAlignmentTarget;
        set => Set(ref _switchAlignmentTarget, value);
    }

    public IReadOnlyList<StorylineParticipantItem> SwitchAlignmentOptions =>
        SelectedStoryline?.Participants
            .Where(p => p.WorkerUid != SelectedParticipant?.WorkerUid)
            .ToList() ?? [];

    public bool HasSelectedStoryline => SelectedStoryline is not null;
    public bool HasSelectedParticipant => SelectedParticipant is not null;

    public bool IsNewModalOpen
    {
        get => _isNewModalOpen;
        set => Set(ref _isNewModalOpen, value);
    }

    public string DraftModalButtonText => _isEditingExisting ? "SAVE STORYLINE" : "START STORYLINE";
    public string DraftName { get => _draftName; set => Set(ref _draftName, value); }
    public string DraftType { get => _draftType; set => Set(ref _draftType, value); }
    public string DraftDescription { get => _draftDescription; set => Set(ref _draftDescription, value); }
    public StorylineParticipantItem? DraftProtagonist1 { get => _draftProtagonist1; set => Set(ref _draftProtagonist1, value); }
    public StorylineParticipantItem? DraftProtagonist2 { get => _draftProtagonist2; set => Set(ref _draftProtagonist2, value); }
    public StorylineParticipantItem? DraftProtagonist3 { get => _draftProtagonist3; set => Set(ref _draftProtagonist3, value); }
    public StorylineParticipantItem? DraftProtagonist4 { get => _draftProtagonist4; set => Set(ref _draftProtagonist4, value); }
    public string DraftRole1 { get => _draftRole1; set => Set(ref _draftRole1, value); }
    public string DraftRole2 { get => _draftRole2; set => Set(ref _draftRole2, value); }
    public string DraftRole3 { get => _draftRole3; set => Set(ref _draftRole3, value); }
    public string DraftRole4 { get => _draftRole4; set => Set(ref _draftRole4, value); }

    public ICommand CloseCommand { get; }
    public ICommand OpenAddStorylineCommand { get; }
    public ICommand OpenAlterStorylineCommand { get; }
    public ICommand CancelNewModalCommand { get; }
    public ICommand ConfirmNewModalCommand { get; }
    public ICommand DeployCreativeIdeaCommand { get; }
    public ICommand AddWorkerCommand { get; }
    public ICommand RemoveWorkerCommand { get; }
    public ICommand EndStorylineCommand { get; }
    public ICommand ChangeAlignmentCommand { get; }
    public ICommand UpdateProgressionCommand { get; }

    public OfficeStorylinesViewModel(string? databasePath, int companyUid, string? pictureFolder, Action close)
    {
        _databasePath = databasePath;
        _companyUid = companyUid;
        _pictureFolder = pictureFolder;
        _close = close;

        CloseCommand = new RelayCommand(_close);
        OpenAddStorylineCommand = new RelayCommand(OpenAddModal);
        OpenAlterStorylineCommand = new RelayCommand(OpenAlterModal);
        CancelNewModalCommand = new RelayCommand(() => IsNewModalOpen = false);
        ConfirmNewModalCommand = new RelayCommand(ConfirmModal);
        DeployCreativeIdeaCommand = new RelayCommand(() =>
        {
            if (SelectedStoryline is null) return;
            PwrMessageBox.ShowMessage($"Creative ideas for \"{SelectedStoryline.Name}\" are coming in the gameplay pass.", "Deploy Creative Idea");
        });
        AddWorkerCommand = new RelayCommand(() =>
        {
            if (SelectedStoryline is null) return;
            PwrMessageBox.ShowMessage($"Add Worker picker for \"{SelectedStoryline.Name}\" is coming in the gameplay pass.", "Add Worker");
        });
        RemoveWorkerCommand = new RelayCommand(RemoveSelectedWorker);
        EndStorylineCommand = new RelayCommand(EndSelectedStoryline);
        ChangeAlignmentCommand = new RelayCommand(ApplyAlignmentSwitch);
        UpdateProgressionCommand = new RelayCommand(ApplyProgressionStatus);

        Reload();
    }

    protected OfficeStorylinesViewModel(
        string companyName,
        IEnumerable<StorylineItem> storylines,
        IEnumerable<StorylineParticipantItem> availableWorkers)
    {
        _close = () => { };
        _companyName = companyName;
        foreach (var s in storylines) Storylines.Add(s);
        foreach (var w in availableWorkers) AvailableWorkers.Add(w);
        CloseCommand = OfficeBindingCommands.Unavailable;
        OpenAddStorylineCommand = OfficeBindingCommands.Unavailable;
        OpenAlterStorylineCommand = OfficeBindingCommands.Unavailable;
        CancelNewModalCommand = OfficeBindingCommands.Unavailable;
        ConfirmNewModalCommand = OfficeBindingCommands.Unavailable;
        DeployCreativeIdeaCommand = OfficeBindingCommands.Unavailable;
        AddWorkerCommand = OfficeBindingCommands.Unavailable;
        RemoveWorkerCommand = OfficeBindingCommands.Unavailable;
        EndStorylineCommand = OfficeBindingCommands.Unavailable;
        ChangeAlignmentCommand = OfficeBindingCommands.Unavailable;
        UpdateProgressionCommand = OfficeBindingCommands.Unavailable;
        SelectedStoryline = Storylines.FirstOrDefault();
    }

    private void Reload(int? selectStorylineUid = null)
    {
        var snap = OfficeCreativeService.LoadStorylines(_databasePath, _companyUid, _pictureFolder);
        CompanyName = snap.CompanyName;

        Storylines.Clear();
        foreach (var s in snap.Storylines)
        {
            var item = new StorylineItem
            {
                StorylineUid = s.StorylineUid,
                Name = s.Name,
                StorylineType = s.StorylineType,
                Description = s.Description,
                Heat = s.Heat,
                Importance = s.Importance,
                Status = s.Status,
                ProgressionStatus = s.ProgressionStage,
                StartedDateText = s.StartDateText
            };
            foreach (var p in s.Participants)
            {
                item.Participants.Add(new StorylineParticipantItem
                {
                    WorkerUid = p.WorkerUid,
                    Name = p.Name,
                    Alignment = p.Alignment,
                    Push = p.Push,
                    Role = p.Role,
                    JoinedDateText = p.JoinedDateText,
                    SuccessLabel = p.SuccessLabel,
                    Portrait = p.Portrait
                });
            }
            Storylines.Add(item);
        }

        AvailableWorkers.Clear();
        foreach (var w in snap.AvailableWorkers)
        {
            AvailableWorkers.Add(new StorylineParticipantItem
            {
                WorkerUid = w.WorkerUid,
                Name = w.Name,
                Alignment = w.Alignment,
                Push = w.Push,
                Role = w.Role,
                Portrait = w.Portrait
            });
        }
        OnPropertyChanged(nameof(DraftWorkerChoices));

        SelectedStoryline = (selectStorylineUid.HasValue
            ? Storylines.FirstOrDefault(s => s.StorylineUid == selectStorylineUid.Value)
            : null) ?? Storylines.FirstOrDefault();
    }

    private void OpenAddModal()
    {
        _isEditingExisting = false;
        DraftName = string.Empty;
        DraftType = StorylineTypes[0];
        DraftDescription = string.Empty;
        DraftProtagonist1 = DraftWorkerChoices.ElementAtOrDefault(1);
        DraftProtagonist2 = DraftWorkerChoices.ElementAtOrDefault(2);
        DraftProtagonist3 = DraftWorkerChoices.FirstOrDefault();
        DraftProtagonist4 = DraftWorkerChoices.FirstOrDefault();
        DraftRole1 = DraftRole2 = DraftRole3 = DraftRole4 = "Major Role";
        OnPropertyChanged(nameof(DraftModalButtonText));
        IsNewModalOpen = true;
    }

    private void OpenAlterModal()
    {
        if (SelectedStoryline is null) return;
        _isEditingExisting = true;
        DraftName = SelectedStoryline.Name;
        DraftType = SelectedStoryline.StorylineType;
        DraftDescription = SelectedStoryline.Description;
        OnPropertyChanged(nameof(DraftModalButtonText));
        IsNewModalOpen = true;
    }

    private void ConfirmModal()
    {
        if (string.IsNullOrWhiteSpace(DraftName))
        {
            PwrMessageBox.ShowError("Please enter a storyline name.", "Storylines");
            return;
        }

        if (_isEditingExisting && SelectedStoryline is not null)
        {
            if (OfficeCreativeService.UpdateStoryline(_databasePath, SelectedStoryline.StorylineUid, DraftName, DraftType, DraftDescription, SelectedStoryline.ProgressionStatus))
                Reload(SelectedStoryline.StorylineUid);
            else
                PwrMessageBox.ShowError("Could not update storyline in the database.", "Storylines");
            IsNewModalOpen = false;
            return;
        }

        var picks = new[]
        {
            (DraftProtagonist1, DraftRole1),
            (DraftProtagonist2, DraftRole2),
            (DraftProtagonist3, DraftRole3),
            (DraftProtagonist4, DraftRole4)
        }
        .Where(p => p.Item1 is not null && p.Item1.WorkerUid > 0)
        .Select(p => (p.Item1!.WorkerUid, p.Item2))
        .ToList();

        var newId = OfficeCreativeService.CreateStoryline(_databasePath, _companyUid, DraftName, DraftType, DraftDescription, picks);
        if (newId > 0)
            Reload(newId);
        else
            PwrMessageBox.ShowError("Could not create storyline in tblStartStoryline.", "Storylines");

        IsNewModalOpen = false;
    }

    private void RemoveSelectedWorker()
    {
        if (SelectedStoryline is null || SelectedParticipant is null) return;
        if (!PwrMessageBox.Confirm($"Remove {SelectedParticipant.Name} from \"{SelectedStoryline.Name}\"?", "Remove Worker"))
            return;

        if (OfficeCreativeService.RemoveStorylineParticipant(_databasePath, SelectedStoryline.StorylineUid, SelectedParticipant.WorkerUid))
            Reload(SelectedStoryline.StorylineUid);
        else
            PwrMessageBox.ShowError("Could not remove participant from tblStartStorylineParticipants.", "Remove Worker");
    }

    private void EndSelectedStoryline()
    {
        if (SelectedStoryline is null) return;
        if (!PwrMessageBox.Confirm($"End the storyline \"{SelectedStoryline.Name}\"?", "End Storyline"))
            return;

        if (OfficeCreativeService.DeleteStoryline(_databasePath, SelectedStoryline.StorylineUid))
            Reload();
        else
            PwrMessageBox.ShowError("Could not delete storyline from tblStartStoryline.", "End Storyline");
    }

    private void ApplyAlignmentSwitch()
    {
        if (SelectedParticipant is null || SwitchAlignmentTarget is null) return;
        SelectedParticipant.AlignedWith = SwitchAlignmentTarget.Name;
    }

    private void ApplyProgressionStatus()
    {
        if (SelectedStoryline is null || string.IsNullOrWhiteSpace(SelectedStoryline.ProgressionStatus)) return;
        if (OfficeCreativeService.UpdateStoryline(
            _databasePath,
            SelectedStoryline.StorylineUid,
            SelectedStoryline.Name,
            SelectedStoryline.StorylineType,
            SelectedStoryline.Description,
            SelectedStoryline.ProgressionStatus))
        {
            PwrMessageBox.ShowMessage(
                $"Progression status for \"{SelectedStoryline.Name}\" updated to {SelectedStoryline.ProgressionStatus}.",
                "Storylines");
        }
        else
        {
            PwrMessageBox.ShowError("Could not update progression status in tblStartStoryline.", "Storylines");
        }
    }
}

public class OfficeStorylinesDesignData : OfficeStorylinesViewModel
{
    public OfficeStorylinesDesignData()
        : base(
            "CPW",
            [
                new StorylineItem
                {
                    StorylineUid = 1,
                    Name = "The Demon vs The A-Game",
                    StorylineType = "Personal Feud",
                    Description = "Targeting the reputation of the company's top technician, pushing for a high-stakes showdown at the next pay-per-view.",
                    Heat = 72,
                    Importance = "Major",
                    Status = "Active",
                    StartedDateText = "Saturday 25 June 2022",
                    Participants =
                    {
                        new StorylineParticipantItem
                        {
                            WorkerUid = 1, Name = "Aaron Knight", Alignment = "Heel", Push = "Main Eventer",
                            Role = "Major Role", SuccessLabel = "Fairly Poor", JoinedDateText = "Saturday 25 June 2022"
                        },
                        new StorylineParticipantItem
                        {
                            WorkerUid = 2, Name = "Kristopher Kash", Alignment = "Face", Push = "Main Eventer",
                            Role = "Major Role", SuccessLabel = "Good", JoinedDateText = "Saturday 25 June 2022"
                        }
                    }
                }
            ],
            [
                new StorylineParticipantItem { WorkerUid = 1, Name = "Aaron Knight", Alignment = "Heel", Push = "Main Eventer" },
                new StorylineParticipantItem { WorkerUid = 2, Name = "Kristopher Kash", Alignment = "Face", Push = "Main Eventer" }
            ])
    {
    }
}

// =============================================================================
// 11. TEAMS (Office_Teams.png, Office_Tag_Add.png, Office_Tag_Global.png, Worker_Profile_Match_History.png)
// =============================================================================
public class TagTeamWorkerItem
{
    public int WorkerUid { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Alignment { get; set; } = "Face";
    public string Push { get; set; } = "Midcarder";
    public ImageSource? Portrait { get; set; }
    public override string ToString() => WorkerUid <= 0 ? "None" : Name;
}

public class TagTeamMatchHistoryItem
{
    public string DateText { get; set; } = string.Empty;
    public string YearText { get; set; } = string.Empty;
    public string CompanyInitials { get; set; } = string.Empty;
    public string ShowName { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string Rating { get; set; } = string.Empty;
    public bool IsTitleMatch { get; set; }
}

public class TagTeamItem : ViewModelBase
{
    private string _teamName = string.Empty;
    private string _teamType = "Permanent Unit";
    private string _formedText = string.Empty;
    private string _finisher = string.Empty;
    private string _finisherDescription = string.Empty;
    private string _biography = string.Empty;

    public int TeamUid { get; set; }
    public int FedUid { get; set; }
    public string TeamName { get => _teamName; set => Set(ref _teamName, value); }
    public string RecordName { get; set; } = string.Empty;
    public int Partner1Uid { get; set; }
    public string Partner1Name { get; set; } = string.Empty;
    public string Partner1Alignment { get; set; } = "Face";
    public string Partner1Push { get; set; } = "Midcarder";
    public ImageSource? Partner1Portrait { get; set; }
    public int Partner2Uid { get; set; }
    public string Partner2Name { get; set; } = string.Empty;
    public string Partner2Alignment { get; set; } = "Face";
    public string Partner2Push { get; set; } = "Midcarder";
    public ImageSource? Partner2Portrait { get; set; }
    public string TeamType { get => _teamType; set => Set(ref _teamType, value); }
    public string FormedText { get => _formedText; set => Set(ref _formedText, value); }
    public string DisbandedText { get; set; } = string.Empty;
    public string ReformedText { get; set; } = string.Empty;
    public bool IsDisbanded { get; set; }
    public int ManagerUid { get; set; }
    public string ManagerName { get; set; } = "None";
    public string Finisher { get => _finisher; set => Set(ref _finisher, value); }
    public string FinisherDescription { get => _finisherDescription; set => Set(ref _finisherDescription, value); }
    public string Biography { get => _biography; set => Set(ref _biography, value); }
    public int Experience { get; set; }
    public string CompanyName { get; set; } = string.Empty;
    public string CompanyInitials { get; set; } = string.Empty;
    public ObservableCollection<string> TitlesHeld { get; } = [];
    public ObservableCollection<TagTeamMatchHistoryItem> MatchHistory { get; } = [];

    public string MembersPairText => $"{Partner1Name} & {Partner2Name}";
    public string CompanyColumnText =>
        FedUid > 0 && !string.IsNullOrWhiteSpace(CompanyInitials) ? CompanyInitials : "No company";

    public string GlobalListLabel =>
        FedUid > 0 && !string.IsNullOrWhiteSpace(CompanyInitials)
            ? $"{TeamName} ({CompanyInitials})"
            : TeamName;

    public string MembersSummaryLine
    {
        get
        {
            var a1 = Partner1Alignment.ToLowerInvariant();
            var a2 = Partner2Alignment.ToLowerInvariant();
            if (a1 == a2 && Partner1Push.Equals(Partner2Push, StringComparison.OrdinalIgnoreCase))
                return $"{Partner1Name} and {Partner2Name} ({a1}s, both pushed as {Partner1Push})";
            return $"{Partner1Name} ({Partner1Push}, {Partner1Alignment}) and {Partner2Name} ({Partner2Push}, {Partner2Alignment})";
        }
    }

    public string ExperienceText => $"{Experience}";

    public string GlobalStatusLine
    {
        get
        {
            var where = FedUid > 0 && !string.IsNullOrWhiteSpace(CompanyName)
                ? $"currently active in {CompanyName}" + (!string.IsNullOrWhiteSpace(CompanyInitials) ? $" ({CompanyInitials})" : "")
                : "currently a free agent unit";
            return $"{Partner1Name} and {Partner2Name} — {TeamType} {where}.";
        }
    }

    public string GlobalFormedLine
    {
        get
        {
            var dateStr = DateTime.TryParse(FormedText, out var dt) ? dt.ToString("d MMMM yyyy") : (string.IsNullOrWhiteSpace(FormedText) ? "an unknown date" : FormedText);
            return $"Formed on {dateStr} with {Experience} tag team experience.";
        }
    }

    public string GlobalFinisherLine
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Finisher)) return "Tag Finisher: None recorded.";
            return string.IsNullOrWhiteSpace(FinisherDescription)
                ? $"Tag Finisher: {Finisher}."
                : $"Tag Finisher: {Finisher} ({FinisherDescription}).";
        }
    }
}

public class OfficeTeamsViewModel : ViewModelBase
{
    private readonly string? _databasePath;
    private readonly int _companyUid;
    private readonly string? _pictureFolder;
    private readonly Action? _openChemistry;

    private string _companyName = "CPW";
    private bool _isGlobalMode;
    private bool _isMatchHistoryOpen;
    private bool _isAddModalOpen;
    private bool _isSearchOpen;
    private TagTeamItem? _selectedTeam;
    private TagTeamItem? _selectedGlobalTeam;
    private TagTeamItem? _matchHistoryTeam;
    private TagTeamMatchHistoryItem? _selectedMatch;
    private TagTeamItem? _selectedUnpairedTeam;
    private string _searchText = string.Empty;
    private string _matchSearchText = string.Empty;
    private bool _isMatchSearchOpen;
    private string _matchFilterYear = "All";
    private string _matchFilterCompany = "All";
    private string _matchFilterAlsoInvolving = "All";
    private string _matchFilterTitleOnly = "No";

    private string _draftTeamName = string.Empty;
    private string _draftType = "Permanent Unit";
    private string _draftFinisher = string.Empty;
    private string _draftFinisherDesc = string.Empty;
    private TagTeamWorkerItem? _draftPartner1;
    private TagTeamWorkerItem? _draftPartner2;

    public ImageSource? BackgroundImage => SkinAssets.OfficeTeamsBackground;
    public ImageSource? AddModalBackgroundImage => SkinAssets.OfficeTagAddBackground;
    public ImageSource? GlobalBackgroundImage => SkinAssets.OfficeTagGlobalBackground;
    public ImageSource? MatchHistoryBackgroundImage => SkinAssets.WorkerProfileMatchHistoryBackground;

    public string CompanyName { get => _companyName; private set { if (Set(ref _companyName, value)) OnPropertyChanged(nameof(DraftMembersStatusText)); } }
    public string SearchText
    {
        get => _searchText;
        set { if (Set(ref _searchText, value)) ApplyFilter(); }
    }
    public bool IsSearchOpen { get => _isSearchOpen; set => Set(ref _isSearchOpen, value); }

    public string MatchSearchText
    {
        get => _matchSearchText;
        set { if (Set(ref _matchSearchText, value)) RefreshFilteredMatches(); }
    }
    public bool IsMatchSearchOpen { get => _isMatchSearchOpen; set => Set(ref _isMatchSearchOpen, value); }

    public ObservableCollection<string> MatchYearOptions { get; } = ["All"];
    public ObservableCollection<string> MatchCompanyOptions { get; } = ["All"];
    public ObservableCollection<string> MatchInvolvingOptions { get; } = ["All"];
    public IReadOnlyList<string> MatchTitleOnlyOptions { get; } = ["No", "Yes"];

    public string MatchFilterYear { get => _matchFilterYear; set { if (Set(ref _matchFilterYear, value)) RefreshFilteredMatches(); } }
    public string MatchFilterCompany { get => _matchFilterCompany; set { if (Set(ref _matchFilterCompany, value)) RefreshFilteredMatches(); } }
    public string MatchFilterAlsoInvolving { get => _matchFilterAlsoInvolving; set { if (Set(ref _matchFilterAlsoInvolving, value)) RefreshFilteredMatches(); } }
    public string MatchFilterTitleOnly { get => _matchFilterTitleOnly; set { if (Set(ref _matchFilterTitleOnly, value)) RefreshFilteredMatches(); } }

    public ObservableCollection<TagTeamItem> CompanyTeams { get; } = [];
    public ObservableCollection<TagTeamItem> FilteredCompanyTeams { get; } = [];
    public ObservableCollection<TagTeamItem> GlobalTeams { get; } = [];
    public ObservableCollection<TagTeamItem> FilteredGlobalTeams { get; } = [];
    public ObservableCollection<TagTeamItem> AvailableExistingTeams { get; } = [];
    public ObservableCollection<TagTeamWorkerItem> RosterWorkers { get; } = [];
    public ObservableCollection<TagTeamMatchHistoryItem> FilteredMatches { get; } = [];

    public IReadOnlyList<string> TeamTypes { get; } =
        PWR.Editor.DatabaseClassificationCatalog.CompanyRecords.TeamType.Select(o => o.Label).ToList();

    public bool IsGlobalMode
    {
        get => _isGlobalMode;
        set
        {
            if (Set(ref _isGlobalMode, value))
                OnPropertyChanged(nameof(IsCompanyMode));
        }
    }
    public bool IsCompanyMode => !IsGlobalMode && !IsMatchHistoryOpen;

    public bool IsMatchHistoryOpen
    {
        get => _isMatchHistoryOpen;
        set
        {
            if (Set(ref _isMatchHistoryOpen, value))
                OnPropertyChanged(nameof(IsCompanyMode));
        }
    }

    public bool IsAddModalOpen { get => _isAddModalOpen; set => Set(ref _isAddModalOpen, value); }

    public TagTeamItem? SelectedTeam
    {
        get => _selectedTeam;
        set { if (Set(ref _selectedTeam, value)) OnPropertyChanged(nameof(HasSelectedTeam)); }
    }
    public bool HasSelectedTeam => SelectedTeam is not null;

    public TagTeamItem? SelectedGlobalTeam { get => _selectedGlobalTeam; set => Set(ref _selectedGlobalTeam, value); }

    public TagTeamItem? MatchHistoryTeam
    {
        get => _matchHistoryTeam;
        set
        {
            if (Set(ref _matchHistoryTeam, value))
            {
                RebuildMatchFilterOptions();
                OnPropertyChanged(nameof(MatchHistoryHeader));
                RefreshFilteredMatches();
            }
        }
    }
    public string MatchHistoryHeader => MatchHistoryTeam is null
        ? "Tag Team Match History"
        : $"{MatchHistoryTeam.TeamName} — Tag Team Match History ({FilteredMatches.Count} recorded matches)";

    public TagTeamMatchHistoryItem? SelectedMatch { get => _selectedMatch; set => Set(ref _selectedMatch, value); }

    public TagTeamItem? SelectedUnpairedTeam
    {
        get => _selectedUnpairedTeam;
        set
        {
            if (Set(ref _selectedUnpairedTeam, value) && value is not null)
            {
                DraftTeamName = value.TeamName;
                DraftPartner1 = RosterWorkers.FirstOrDefault(w => w.WorkerUid == value.Partner1Uid) ?? DraftPartner1;
                DraftPartner2 = RosterWorkers.FirstOrDefault(w => w.WorkerUid == value.Partner2Uid) ?? DraftPartner2;
                DraftType = TeamTypes.Contains(value.TeamType) ? value.TeamType : "Permanent Unit";
                DraftFinisher = value.Finisher;
                DraftFinisherDesc = value.FinisherDescription;
            }
        }
    }

    public string DraftTeamName { get => _draftTeamName; set => Set(ref _draftTeamName, value); }
    public string DraftType { get => _draftType; set => Set(ref _draftType, value); }
    public string DraftFinisher { get => _draftFinisher; set => Set(ref _draftFinisher, value); }
    public string DraftFinisherDesc { get => _draftFinisherDesc; set => Set(ref _draftFinisherDesc, value); }
    public TagTeamWorkerItem? DraftPartner1
    {
        get => _draftPartner1;
        set { if (Set(ref _draftPartner1, value)) OnPropertyChanged(nameof(DraftMembersStatusText)); }
    }
    public TagTeamWorkerItem? DraftPartner2
    {
        get => _draftPartner2;
        set { if (Set(ref _draftPartner2, value)) OnPropertyChanged(nameof(DraftMembersStatusText)); }
    }

    private static string FormatPushBlurb(TagTeamWorkerItem w, string company)
    {
        var push = string.IsNullOrWhiteSpace(w.Push) ? "Unpushed" : w.Push;
        var article = "AEIOUaeiou".Contains(push[0]) ? "an" : "a";
        return $"{w.Name} is pushed as {article} {push} in {company} and is currently a {w.Alignment.ToLowerInvariant()}.";
    }

    public string DraftMembersStatusText
    {
        get
        {
            var lines = new List<string>();
            if (DraftPartner1 is not null)
                lines.Add(FormatPushBlurb(DraftPartner1, CompanyName));
            if (DraftPartner2 is not null && DraftPartner2.WorkerUid != DraftPartner1?.WorkerUid)
                lines.Add(FormatPushBlurb(DraftPartner2, CompanyName));
            return string.Join("\n\n", lines);
        }
    }

    public ICommand CloseCommand { get; }
    public ICommand ToggleSearchCommand { get; }
    public ICommand ClearSearchCommand { get; }
    public ICommand SaveSelectedTeamCommand { get; }
    public ICommand DeleteTeamCommand { get; }
    public ICommand OpenAddTeamCommand { get; }
    public ICommand CancelAddModalCommand { get; }
    public ICommand ConfirmAddModalCommand { get; }
    public ICommand FillInFinisherCommand { get; }
    public ICommand AutoNameCommand { get; }
    public ICommand SuggestNameCommand { get; }
    public ICommand SetFormedTodayCommand { get; }
    public ICommand FormedHelpCommand { get; }
    public ICommand ChemistryCommand { get; }
    public ICommand OpenMatchHistoryCommand { get; }
    public ICommand CloseMatchHistoryCommand { get; }
    public ICommand ToggleMatchSearchCommand { get; }
    public ICommand ViewMatchDetailsCommand { get; }
    public ICommand OpenGlobalViewCommand { get; }
    public ICommand CloseGlobalViewCommand { get; }

    public OfficeTeamsViewModel(string? databasePath, int companyUid, string? pictureFolder, Action close, Action? openChemistry = null)
    {
        _databasePath = databasePath;
        _companyUid = companyUid;
        _pictureFolder = pictureFolder;
        _openChemistry = openChemistry;

        CloseCommand = new RelayCommand(close);
        ToggleSearchCommand = new RelayCommand(() => IsSearchOpen = !IsSearchOpen);
        ClearSearchCommand = new RelayCommand(() => { SearchText = string.Empty; IsSearchOpen = false; });
        SaveSelectedTeamCommand = new RelayCommand(SaveSelectedTeam);
        DeleteTeamCommand = new RelayCommand(DeleteSelectedTeam);
        OpenAddTeamCommand = new RelayCommand(OpenAddModal);
        CancelAddModalCommand = new RelayCommand(() => IsAddModalOpen = false);
        ConfirmAddModalCommand = new RelayCommand(ConfirmAddModal);
        FillInFinisherCommand = new RelayCommand(() =>
        {
            if (string.IsNullOrWhiteSpace(DraftFinisher)) DraftFinisher = "Double Impact";
            if (string.IsNullOrWhiteSpace(DraftFinisherDesc)) DraftFinisherDesc = "Coordinated tandem finisher.";
        });
        AutoNameCommand = new RelayCommand(AutoTeamName);
        SuggestNameCommand = new RelayCommand(SuggestTeamName);
        SetFormedTodayCommand = new RelayCommand(() =>
        {
            if (SelectedTeam is not null)
                SelectedTeam.FormedText = DateTime.Today.ToString("yyyy-MM-dd");
        });
        FormedHelpCommand = new RelayCommand(() =>
            PwrMessageBox.ShowMessage("Enter the date this tag team was formed (YYYY-MM-DD), or click CAL to set today's date.", "Formed Date"));
        ChemistryCommand = new RelayCommand(() =>
        {
            if (_openChemistry is not null)
            {
                _openChemistry();
                return;
            }
            if (SelectedTeam is null) return;
            PwrMessageBox.ShowMessage($"Tag team chemistry for \"{SelectedTeam.TeamName}\" ({SelectedTeam.Partner1Name} & {SelectedTeam.Partner2Name}) is available in Office Chemistry.", "Chemistry");
        });
        OpenMatchHistoryCommand = new RelayCommand(() =>
        {
            var target = IsGlobalMode ? SelectedGlobalTeam : SelectedTeam;
            if (target is null) return;
            MatchHistoryTeam = target;
            MatchSearchText = string.Empty;
            IsMatchSearchOpen = false;
            IsMatchHistoryOpen = true;
        });
        CloseMatchHistoryCommand = new RelayCommand(() => IsMatchHistoryOpen = false);
        ToggleMatchSearchCommand = new RelayCommand(() => IsMatchSearchOpen = !IsMatchSearchOpen);
        ViewMatchDetailsCommand = new RelayCommand(() =>
        {
            if (SelectedMatch is null)
            {
                PwrMessageBox.ShowMessage("Select a recorded match to view details.", "Match Details");
                return;
            }
            PwrMessageBox.ShowMessage($"{SelectedMatch.DateText} — {SelectedMatch.ShowName}\n{SelectedMatch.Summary}\nRating: {SelectedMatch.Rating}", "Match Details");
        });
        OpenGlobalViewCommand = new RelayCommand(() => IsGlobalMode = true);
        CloseGlobalViewCommand = new RelayCommand(() => IsGlobalMode = false);

        Reload();
    }

    protected OfficeTeamsViewModel(string companyName, IReadOnlyList<TagTeamItem> sampleTeams, IReadOnlyList<TagTeamWorkerItem> sampleWorkers)
    {
        _companyName = companyName;
        foreach (var t in sampleTeams)
        {
            CompanyTeams.Add(t);
            FilteredCompanyTeams.Add(t);
            GlobalTeams.Add(t);
            FilteredGlobalTeams.Add(t);
        }
        foreach (var w in sampleWorkers) RosterWorkers.Add(w);

        CloseCommand = OfficeBindingCommands.Unavailable;
        ToggleSearchCommand = OfficeBindingCommands.Unavailable;
        ClearSearchCommand = OfficeBindingCommands.Unavailable;
        SaveSelectedTeamCommand = OfficeBindingCommands.Unavailable;
        DeleteTeamCommand = OfficeBindingCommands.Unavailable;
        OpenAddTeamCommand = OfficeBindingCommands.Unavailable;
        CancelAddModalCommand = OfficeBindingCommands.Unavailable;
        ConfirmAddModalCommand = OfficeBindingCommands.Unavailable;
        FillInFinisherCommand = OfficeBindingCommands.Unavailable;
        AutoNameCommand = OfficeBindingCommands.Unavailable;
        SuggestNameCommand = OfficeBindingCommands.Unavailable;
        SetFormedTodayCommand = OfficeBindingCommands.Unavailable;
        FormedHelpCommand = OfficeBindingCommands.Unavailable;
        ChemistryCommand = OfficeBindingCommands.Unavailable;
        OpenMatchHistoryCommand = OfficeBindingCommands.Unavailable;
        CloseMatchHistoryCommand = OfficeBindingCommands.Unavailable;
        ToggleMatchSearchCommand = OfficeBindingCommands.Unavailable;
        ViewMatchDetailsCommand = OfficeBindingCommands.Unavailable;
        OpenGlobalViewCommand = OfficeBindingCommands.Unavailable;
        CloseGlobalViewCommand = OfficeBindingCommands.Unavailable;
        SelectedTeam = CompanyTeams.FirstOrDefault();
        SelectedGlobalTeam = GlobalTeams.FirstOrDefault();
    }

    private void Reload(int? selectTeamUid = null)
    {
        var snap = OfficeCreativeService.LoadTagTeams(_databasePath, _companyUid, _pictureFolder);
        CompanyName = snap.CompanyName;

        var workerLookup = snap.RosterWorkers.ToDictionary(w => w.WorkerUid);

        TagTeamItem Map(OfficeCreativeService.TagTeamData t)
        {
            workerLookup.TryGetValue(t.Partner1Uid, out var w1);
            workerLookup.TryGetValue(t.Partner2Uid, out var w2);
            var formedIso = DateTime.TryParse(t.FormedText, out var fdt) ? fdt.ToString("yyyy-MM-dd") : t.FormedText;
            var typeLabel = t.TeamType == "Regular" ? "Permanent Unit" : t.TeamType;
            return new TagTeamItem
            {
                TeamUid = t.TeamUid,
                FedUid = t.FedUid,
                TeamName = t.TeamName,
                RecordName = t.RecordName,
                Partner1Uid = t.Partner1Uid,
                Partner1Name = w1?.Name ?? t.Partner1Name,
                Partner1Alignment = w1?.Alignment ?? "Face",
                Partner1Push = w1?.Push ?? "Midcarder",
                Partner1Portrait = t.Partner1Portrait,
                Partner2Uid = t.Partner2Uid,
                Partner2Name = w2?.Name ?? t.Partner2Name,
                Partner2Alignment = w2?.Alignment ?? "Face",
                Partner2Push = w2?.Push ?? "Midcarder",
                Partner2Portrait = t.Partner2Portrait,
                TeamType = typeLabel,
                FormedText = formedIso,
                DisbandedText = t.DisbandedText,
                ReformedText = t.ReformedText,
                IsDisbanded = t.IsDisbanded,
                ManagerUid = t.ManagerUid,
                ManagerName = t.ManagerName,
                Finisher = t.Finisher,
                FinisherDescription = t.FinisherDescription,
                Biography = t.Biography,
                Experience = t.Experience,
                CompanyName = t.CompanyName,
                CompanyInitials = t.CompanyInitials
            };
        }

        CompanyTeams.Clear();
        foreach (var t in snap.CompanyTeams) CompanyTeams.Add(Map(t));

        GlobalTeams.Clear();
        foreach (var t in snap.GlobalTeams) GlobalTeams.Add(Map(t));

        RosterWorkers.Clear();
        foreach (var w in snap.RosterWorkers)
        {
            RosterWorkers.Add(new TagTeamWorkerItem
            {
                WorkerUid = w.WorkerUid,
                Name = w.Name,
                Alignment = w.Alignment,
                Push = w.Push,
                Portrait = w.Portrait
            });
        }

        var companyPairs = new HashSet<(int, int)>(CompanyTeams.Select(t =>
            t.Partner1Uid < t.Partner2Uid ? (t.Partner1Uid, t.Partner2Uid) : (t.Partner2Uid, t.Partner1Uid)));
        AvailableExistingTeams.Clear();
        foreach (var t in GlobalTeams)
        {
            if (t.FedUid == _companyUid) continue;
            if (!workerLookup.ContainsKey(t.Partner1Uid) || !workerLookup.ContainsKey(t.Partner2Uid)) continue;
            var key = t.Partner1Uid < t.Partner2Uid ? (t.Partner1Uid, t.Partner2Uid) : (t.Partner2Uid, t.Partner1Uid);
            if (!companyPairs.Contains(key))
                AvailableExistingTeams.Add(t);
        }

        ApplyFilter(selectTeamUid);
    }

    private void ApplyFilter(int? selectTeamUid = null)
    {
        var q = (SearchText ?? string.Empty).Trim();

        FilteredCompanyTeams.Clear();
        foreach (var t in CompanyTeams.Where(t => q.Length == 0 ||
            t.TeamName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
            t.Partner1Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
            t.Partner2Name.Contains(q, StringComparison.OrdinalIgnoreCase)))
        {
            FilteredCompanyTeams.Add(t);
        }

        FilteredGlobalTeams.Clear();
        foreach (var t in GlobalTeams.Where(t => q.Length == 0 ||
            t.TeamName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
            t.Partner1Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
            t.Partner2Name.Contains(q, StringComparison.OrdinalIgnoreCase)))
        {
            FilteredGlobalTeams.Add(t);
        }

        SelectedTeam = (selectTeamUid.HasValue
            ? FilteredCompanyTeams.FirstOrDefault(t => t.TeamUid == selectTeamUid.Value)
            : null) ?? FilteredCompanyTeams.FirstOrDefault();

        SelectedGlobalTeam ??= FilteredGlobalTeams.FirstOrDefault();
    }

    private void RebuildMatchFilterOptions()
    {
        MatchYearOptions.Clear();
        MatchYearOptions.Add("All");
        MatchCompanyOptions.Clear();
        MatchCompanyOptions.Add("All");
        MatchInvolvingOptions.Clear();
        MatchInvolvingOptions.Add("All");

        if (MatchHistoryTeam is not null)
        {
            foreach (var y in MatchHistoryTeam.MatchHistory.Select(m => m.YearText).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().OrderByDescending(s => s))
                MatchYearOptions.Add(y);
            foreach (var c in MatchHistoryTeam.MatchHistory.Select(m => m.CompanyInitials).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().OrderBy(s => s))
                MatchCompanyOptions.Add(c);
        }
        foreach (var w in RosterWorkers.Select(w => w.Name).Distinct())
            MatchInvolvingOptions.Add(w);

        _matchFilterYear = "All";
        _matchFilterCompany = "All";
        _matchFilterAlsoInvolving = "All";
        _matchFilterTitleOnly = "No";
        OnPropertyChanged(nameof(MatchFilterYear));
        OnPropertyChanged(nameof(MatchFilterCompany));
        OnPropertyChanged(nameof(MatchFilterAlsoInvolving));
        OnPropertyChanged(nameof(MatchFilterTitleOnly));
    }

    private void RefreshFilteredMatches()
    {
        FilteredMatches.Clear();
        if (MatchHistoryTeam is null) return;
        var q = (MatchSearchText ?? string.Empty).Trim();
        foreach (var m in MatchHistoryTeam.MatchHistory)
        {
            if (MatchFilterYear != "All" && !string.Equals(m.YearText, MatchFilterYear, StringComparison.OrdinalIgnoreCase))
                continue;
            if (MatchFilterCompany != "All" && !string.Equals(m.CompanyInitials, MatchFilterCompany, StringComparison.OrdinalIgnoreCase))
                continue;
            if (MatchFilterAlsoInvolving != "All" && !m.Summary.Contains(MatchFilterAlsoInvolving, StringComparison.OrdinalIgnoreCase))
                continue;
            if (MatchFilterTitleOnly == "Yes" && !m.IsTitleMatch)
                continue;
            if (q.Length > 0 &&
                !m.Summary.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !m.ShowName.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !m.DateText.Contains(q, StringComparison.OrdinalIgnoreCase))
                continue;
            FilteredMatches.Add(m);
        }
        SelectedMatch = FilteredMatches.FirstOrDefault();
        OnPropertyChanged(nameof(MatchHistoryHeader));
    }

    private void AutoTeamName()
    {
        var p1 = DraftPartner1?.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "Alpha";
        var p2 = DraftPartner2?.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "Omega";
        DraftTeamName = p1.Equals(p2, StringComparison.OrdinalIgnoreCase)
            ? $"The {p1} Brothers"
            : $"{p1} & {p2}";
    }

    private void SuggestTeamName()
    {
        var suggested = OfficeCreativeService.SuggestTagTeamName(
            _databasePath,
            _companyUid,
            DraftPartner1?.WorkerUid ?? 0,
            DraftPartner2?.WorkerUid ?? 0,
            DraftTeamName);

        if (!string.IsNullOrWhiteSpace(suggested))
        {
            DraftTeamName = suggested;
            return;
        }

        PwrMessageBox.ShowMessage("No tag team names were found in tblGenerateTeam.", "Suggest Name");
    }

    private void SaveSelectedTeam()
    {
        if (SelectedTeam is null) return;
        if (string.IsNullOrWhiteSpace(SelectedTeam.TeamName))
        {
            PwrMessageBox.ShowError("Please enter a team name.", "Teams");
            return;
        }

        if (OfficeCreativeService.UpdateTagTeam(
            _databasePath,
            SelectedTeam.TeamUid,
            _companyUid,
            SelectedTeam.TeamName,
            SelectedTeam.RecordName,
            SelectedTeam.Partner1Uid,
            SelectedTeam.Partner2Uid,
            SelectedTeam.TeamType,
            SelectedTeam.ManagerUid,
            SelectedTeam.Finisher,
            SelectedTeam.FinisherDescription,
            SelectedTeam.Biography,
            out var saveError))
        {
            PwrMessageBox.ShowMessage($"Saved changes to \"{SelectedTeam.TeamName}\".", "Teams");
            Reload(SelectedTeam.TeamUid);
        }
        else
        {
            var detail = string.IsNullOrWhiteSpace(saveError) ? string.Empty : $"\n\n{saveError}";
            PwrMessageBox.ShowError($"Could not save tag team to tblTagTeam.{detail}", "Teams");
        }
    }

    private void OpenAddModal()
    {
        DraftTeamName = string.Empty;
        DraftType = "Permanent Unit";
        DraftFinisher = string.Empty;
        DraftFinisherDesc = string.Empty;
        DraftPartner1 = RosterWorkers.FirstOrDefault();
        DraftPartner2 = RosterWorkers.ElementAtOrDefault(1) ?? RosterWorkers.FirstOrDefault();
        SelectedUnpairedTeam = null;
        IsAddModalOpen = true;
    }

    private void ConfirmAddModal()
    {
        if (string.IsNullOrWhiteSpace(DraftTeamName))
        {
            PwrMessageBox.ShowError("Please enter a team name.", "Teams");
            return;
        }
        var p1 = DraftPartner1?.WorkerUid ?? 0;
        var p2 = DraftPartner2?.WorkerUid ?? 0;
        if (p1 <= 0 || p2 <= 0 || p1 == p2)
        {
            PwrMessageBox.ShowError("Please select two different partners for the team.", "Teams");
            return;
        }

        var newId = OfficeCreativeService.CreateTagTeam(
            _databasePath, _companyUid,
            DraftTeamName, DraftTeamName, p1, p2, DraftType, 0,
            DraftFinisher, DraftFinisherDesc, string.Empty,
            out var createError);
        if (newId > 0)
        {
            Reload(newId);
            IsAddModalOpen = false;
        }
        else
        {
            var detail = string.IsNullOrWhiteSpace(createError) ? string.Empty : $"\n\n{createError}";
            PwrMessageBox.ShowError($"Could not create tag team in tblTagTeam.{detail}", "Teams");
        }
    }

    private void DeleteSelectedTeam()
    {
        if (SelectedTeam is null) return;
        if (!PwrMessageBox.Confirm($"Permanently delete \"{SelectedTeam.TeamName}\"?", "Delete Team"))
            return;

        if (OfficeCreativeService.DeleteTagTeam(_databasePath, SelectedTeam.TeamUid))
            Reload();
        else
            PwrMessageBox.ShowError("Could not delete team from tblTagTeam.", "Teams");
    }
}

public class OfficeTeamsDesignData : OfficeTeamsViewModel
{
    public OfficeTeamsDesignData()
        : base(
            "DNA",
            [
                new TagTeamItem
                {
                    TeamUid = 1, FedUid = 1, TeamName = "Aussie Express", RecordName = "Aussie Express",
                    Partner1Uid = 1, Partner1Name = "Brody Hart", Partner1Alignment = "Face", Partner1Push = "Midcarder",
                    Partner2Uid = 2, Partner2Name = "Flynn Hart", Partner2Alignment = "Face", Partner2Push = "Midcarder",
                    TeamType = "Permanent Unit", Experience = 37, FormedText = "2018-01-01",
                    Finisher = "Aussie Rush", FinisherDescription = "Spanish Fly into Frog Splash",
                    CompanyName = "Dynamic National Alliance", CompanyInitials = "DNA"
                }
            ],
            [
                new TagTeamWorkerItem { WorkerUid = 1, Name = "Brody Hart", Alignment = "Face", Push = "Midcarder" },
                new TagTeamWorkerItem { WorkerUid = 2, Name = "Flynn Hart", Alignment = "Face", Push = "Midcarder" }
            ])
    {
    }
}

// =============================================================================
// Office -> Titles
// =============================================================================

public class TitleReignItem
{
    public int OrderNumber { get; set; }
    public string ChampionDisplay { get; set; } = string.Empty;
    public int Holder1Uid { get; set; }
    public int Holder2Uid { get; set; }
    public int Holder3Uid { get; set; }
    public ImageSource? Holder1Portrait { get; set; }
    public DateTime? ReignBegan { get; set; }
    public DateTime? ReignEnded { get; set; }
    public int Days { get; set; }
    public int Defences { get; set; }
    public string DatesAndDefencesText { get; set; } = string.Empty;
}

public class TitleRecordItem
{
    public string Title { get; set; } = string.Empty;
    public string Line1 { get; set; } = string.Empty;
    public string Line2 { get; set; } = string.Empty;
    public string Line3 { get; set; } = string.Empty;
    public ImageSource? Portrait { get; set; }
}

public class TitlePrestigeMonthItem
{
    public string MonthLabel { get; set; } = string.Empty;
    public string ValueText { get; set; } = string.Empty;
    public Brush ValueBrush { get; set; } = Brushes.White;
}

public class ComparePrestigeRowItem
{
    public string PositionText { get; set; } = string.Empty;
    public string TitleName { get; set; } = string.Empty;
    public string CompanyInitials { get; set; } = string.Empty;
    public int Prestige { get; set; }
    public Brush PrestigeBrush { get; set; } = Brushes.White;
}

public class TitleBeltItem : ViewModelBase
{
    public int Uid { get; set; }
    public string TitleName { get; set; } = string.Empty;
    public int FedUid { get; set; }
    public string CompanyInitials { get; set; } = string.Empty;
    public string CompanyArea { get; set; } = string.Empty;
    public string PictureFile { get; set; } = string.Empty;
    public ImageSource? BeltImage { get; set; }
    public string Profile { get; set; } = string.Empty;
    public bool IsRetired { get; set; }
    public string TitleType { get; set; } = "Singles";
    public string MatchLimit { get; set; } = "Any";
    public string GenderLimit { get; set; } = "No Limit";
    public int DivisionLimitCode { get; set; }
    public string DivisionLimitName { get; set; } = "No Limit";
    public int MinimumWeight { get; set; }
    public int MaximumWeight { get; set; }
    public bool MinisOnly { get; set; }
    public string TitleLevel { get; set; } = "Primary";
    public int Prestige { get; set; }
    public string FixAreaRegion { get; set; } = "Unrestricted";
    public string TitleFunction { get; set; } = "Normal";
    public int BrandSlot { get; set; }
    public string BrandName { get; set; } = "None";
    public string EventFrequency { get; set; } = "Normal";
    public string TourFrequency { get; set; } = "Normal";
    public string TVFrequency { get; set; } = "Normal";
    public int Holder1Uid { get; set; }
    public int Holder2Uid { get; set; }
    public int Holder3Uid { get; set; }
    public string Holder1Name { get; set; } = string.Empty;
    public string Holder2Name { get; set; } = string.Empty;
    public string Holder3Name { get; set; } = string.Empty;
    public ImageSource? Holder1Portrait { get; set; }
    public ImageSource? Holder2Portrait { get; set; }
    public ImageSource? Holder3Portrait { get; set; }
    public DateTime? ReignBegan { get; set; }
    public int Defences { get; set; }
    public bool IsAchievement { get; set; }
    public bool AnnualCompetition { get; set; }
    public DateTime GameDate { get; set; } = DateTime.Today;

    public ObservableCollection<TitleReignItem> Lineage { get; } = [];
    public ObservableCollection<TitleRecordItem> Records { get; } = [];
    public ObservableCollection<TitlePrestigeMonthItem> MonthlyPrestige { get; } = [];
    public ObservableCollection<TagTeamMatchHistoryItem> DefenceMatches { get; } = [];

    public string ListLabel => IsRetired ? $"{TitleName} (Retired)" : TitleName;
    public string HistoryHeader => $"The history of the {TitleName}";
    public string RetireButtonText => IsRetired ? "UNRETIRE TITLE" : "RETIRE TITLE";

    public string CurrentChampionDisplay
    {
        get
        {
            var names = new[] { Holder1Name, Holder2Name, Holder3Name }
                .Where(n => !string.IsNullOrWhiteSpace(n)).ToArray();
            return names.Length > 0 ? string.Join(" & ", names) : "Vacant";
        }
    }

    public bool HasCurrentChampion => Holder1Uid > 0 || Holder2Uid > 0 || Holder3Uid > 0;

    public Brush PrestigeBrush => ResolvePrestigeBrush(Prestige);

    public string ProfileDisplay => string.IsNullOrWhiteSpace(Profile)
        ? $"{TitleName} is a championship contested in {CompanyInitials}."
        : Profile;

    public string EligibilitySummaryText
    {
        get
        {
            var levelText = TitleLevel.ToLowerInvariant();
            var kindText = IsAchievement ? "achievement" : "title";
            var typeText = TitleType switch
            {
                "Tag Team" => "tag teams",
                "Trios" => "trios",
                _ => "singles wrestlers"
            };
            var parts = new List<string>
            {
                $"The {TitleName} is a {levelText} level {kindText} for {typeText}."
            };
            if (MinimumWeight > 0 && MaximumWeight > 0 && MaximumWeight < 800)
                parts.Add($"There are weight limits for contenders, who must weigh between {MinimumWeight}lbs and {MaximumWeight}lbs.");
            else if (MaximumWeight > 0 && MaximumWeight < 800)
                parts.Add($"There are weight limits for contenders, who must be no heavier than {MaximumWeight}lbs.");
            else if (MinimumWeight > 80)
                parts.Add($"Contenders must weigh at least {MinimumWeight}lbs.");
            if (!string.Equals(GenderLimit, "No Limit", StringComparison.OrdinalIgnoreCase))
                parts.Add($"Restricted to {GenderLimit.ToLowerInvariant()} competitors.");
            if (!string.Equals(DivisionLimitName, "No Limit", StringComparison.OrdinalIgnoreCase))
                parts.Add($"Limited to the {DivisionLimitName} division.");
            if (!string.Equals(BrandName, "None", StringComparison.OrdinalIgnoreCase))
                parts.Add($"Exclusive to the {BrandName} brand.");
            if (IsRetired)
                parts.Add("This title is currently retired.");
            return string.Join(" ", parts);
        }
    }

    public string ReignSummaryText
    {
        get
        {
            if (!HasCurrentChampion)
                return "This title is currently vacant.";

            var began = ReignBegan ?? GameDate;
            var days = Math.Max(0, (int)(GameDate.Date - began.Date).TotalDays);
            var dayWord = days == 1 ? "day" : "days";
            var defPhrase = Defences switch
            {
                0 => "There have been no successful title defences so far.",
                1 => "There has been one successful title defence so far.",
                _ => $"There have been {Defences} successful title defences so far."
            };
            return $"This reign began on {began:dddd dd MMMM yyyy}. It has been going for {days} {dayWord}. {defPhrase}";
        }
    }

    public static Brush ResolvePrestigeBrush(int prestige)
    {
        var hex = prestige switch
        {
            >= 85 => "#4ECDC4",
            >= 70 => "#5CD65C",
            >= 50 => "#E5C158",
            >= 30 => "#E88D4F",
            _ => "#E84848"
        };
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return brush;
    }

    public void BuildDerivedData()
    {
        // 1. Build 13-month Prestige grid ending on GameDate
        MonthlyPrestige.Clear();
        var startMonth = new DateTime(GameDate.Year, GameDate.Month, 1).AddMonths(-12);
        var activeStart = ReignBegan ?? GameDate.AddMonths(-1);
        var earliestLineage = Lineage.Where(l => l.ReignBegan.HasValue).Select(l => l.ReignBegan!.Value).DefaultIfEmpty(activeStart).Min();
        var firstVisible = earliestLineage < activeStart ? earliestLineage : activeStart;
        var firstMonth = new DateTime(firstVisible.Year, firstVisible.Month, 1);

        for (var i = 0; i < 13; i++)
        {
            var m = startMonth.AddMonths(i);
            var showVal = m >= firstMonth || i >= 11;
            MonthlyPrestige.Add(new TitlePrestigeMonthItem
            {
                MonthLabel = m.ToString("MMM yy"),
                ValueText = showVal ? Prestige.ToString() : string.Empty,
                ValueBrush = PrestigeBrush
            });
        }

        // 2. Build Title Records
        Records.Clear();
        var allReigns = new List<(string Name, ImageSource? Portrait, DateTime? Began, DateTime? Ended, int Days, int Defences, bool IsCurrent)>();
        foreach (var l in Lineage)
            allReigns.Add((l.ChampionDisplay, l.Holder1Portrait, l.ReignBegan, l.ReignEnded, l.Days, l.Defences, false));
        if (HasCurrentChampion)
        {
            var began = ReignBegan ?? GameDate;
            var days = Math.Max(0, (int)(GameDate.Date - began.Date).TotalDays);
            allReigns.Add((CurrentChampionDisplay, Holder1Portrait, began, null, days, Defences, true));
        }

        if (allReigns.Count == 0)
        {
            Records.Add(new TitleRecordItem
            {
                Title = "No Records Yet",
                Line1 = $"No championship reigns have been recorded for the {TitleName} yet.",
                Line2 = "Assign a champion or book title matches to begin building this title's lineage.",
                Line3 = string.Empty
            });
            return;
        }

        var longest = allReigns.OrderByDescending(r => r.Days).ThenByDescending(r => r.Defences).First();
        Records.Add(new TitleRecordItem
        {
            Title = "Longest Single Reign",
            Portrait = longest.Portrait,
            Line1 = $"{longest.Name} held the {TitleName} for {longest.Days} days.",
            Line2 = longest.IsCurrent
                ? $"Reign: {longest.Began:dd MMMM yyyy} to present ({longest.Defences} successful defences)."
                : $"Reign: {longest.Began:dd MMMM yyyy} to {longest.Ended:dd MMMM yyyy} ({longest.Defences} successful defences).",
            Line3 = longest.IsCurrent ? "Active championship reign." : "Completed championship reign."
        });

        var mostCombined = allReigns
            .GroupBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new { Name = g.First().Name, Portrait = g.First().Portrait, Days = g.Sum(x => x.Days), Count = g.Count(), Defences = g.Sum(x => x.Defences) })
            .OrderByDescending(x => x.Days)
            .First();
        Records.Add(new TitleRecordItem
        {
            Title = "Most Combined Days",
            Portrait = mostCombined.Portrait,
            Line1 = $"{mostCombined.Name} has held the {TitleName} for a combined {mostCombined.Days} days.",
            Line2 = $"Accumulated across {mostCombined.Count} {(mostCombined.Count == 1 ? "reign" : "reigns")} with {mostCombined.Defences} total defences.",
            Line3 = string.Empty
        });

        var mostReigns = allReigns
            .GroupBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => new { Name = g.First().Name, Portrait = g.First().Portrait, Count = g.Count(), Days = g.Sum(x => x.Days) })
            .OrderByDescending(x => x.Count).ThenByDescending(x => x.Days)
            .First();
        Records.Add(new TitleRecordItem
        {
            Title = "Most Title Reigns",
            Portrait = mostReigns.Portrait,
            Line1 = $"{mostReigns.Name} has won the {TitleName} {mostReigns.Count} {(mostReigns.Count == 1 ? "time" : "times")}.",
            Line2 = $"Combined time as champion: {mostReigns.Days} days.",
            Line3 = string.Empty
        });

        var mostDefences = allReigns.OrderByDescending(r => r.Defences).ThenByDescending(r => r.Days).First();
        Records.Add(new TitleRecordItem
        {
            Title = "Most Successful Defences (Single Reign)",
            Portrait = mostDefences.Portrait,
            Line1 = $"{mostDefences.Name} recorded {mostDefences.Defences} successful {(mostDefences.Defences == 1 ? "defence" : "defences")} in one reign.",
            Line2 = mostDefences.IsCurrent
                ? $"Reign began on {mostDefences.Began:dd MMMM yyyy} ({mostDefences.Days} days and counting)."
                : $"Reign lasted {mostDefences.Days} days ({mostDefences.Began:dd MMMM yyyy} to {mostDefences.Ended:dd MMMM yyyy}).",
            Line3 = string.Empty
        });

        var shortest = allReigns.OrderBy(r => r.Days).First();
        Records.Add(new TitleRecordItem
        {
            Title = "Shortest Single Reign",
            Portrait = shortest.Portrait,
            Line1 = $"{shortest.Name} held the {TitleName} for {shortest.Days} {(shortest.Days == 1 ? "day" : "days")}.",
            Line2 = shortest.IsCurrent
                ? $"Current reign began on {shortest.Began:dd MMMM yyyy}."
                : $"Reign: {shortest.Began:dd MMMM yyyy} to {shortest.Ended:dd MMMM yyyy}.",
            Line3 = string.Empty
        });

        var first = allReigns.OrderBy(r => r.Began ?? DateTime.MaxValue).First();
        Records.Add(new TitleRecordItem
        {
            Title = "Inaugural Champion",
            Portrait = first.Portrait,
            Line1 = $"{first.Name} was the first recorded champion of the {TitleName}.",
            Line2 = first.Began.HasValue ? $"Reign began on {first.Began:dd MMMM yyyy} ({first.Days} days, {first.Defences} defences)." : string.Empty,
            Line3 = string.Empty
        });
    }
}

public class OfficeTitlesViewModel : ViewModelBase
{
    private readonly string? _databasePath;
    private readonly int _companyUid;
    private readonly string? _pictureFolder;

    private string _companyName = "Company";
    private string _companyInitials = "CPW";
    private DateTime _gameDate = DateTime.Today;
    private string _searchText = string.Empty;
    private bool _isSearchOpen;
    private TitleBeltItem? _selectedTitle;

    // Modals
    private bool _isAddEditModalOpen;
    private bool _isEditingTitle;
    private bool _isRecordsModalOpen;
    private int _currentRecordIndex;
    private bool _isPrestigeModalOpen;
    private bool _isCompareModalOpen;
    private bool _isAlterChampionModalOpen;
    private bool _isDefencesModalOpen;
    private bool _isMoveTitleModalOpen;

    // Add/Edit Draft fields
    private string _draftTitleName = string.Empty;
    private string _draftPictureFile = string.Empty;
    private ImageSource? _draftBeltImage;
    private string _draftProfile = string.Empty;
    private string _draftType = "Singles";
    private string _draftMatches = "Any";
    private string _draftGenderLimit = "No Limit";
    private string _draftDivisionLimit = "No Limit";
    private string _draftMinWeight = "60";
    private string _draftMaxWeight = "850";
    private bool _draftMinisOnly;
    private string _draftLevel = "Primary";
    private string _draftFixAreaRegion = "Unrestricted";
    private string _draftFunction = "Normal";
    private string _draftBrand = "None";
    private string _draftEventFreq = "Normal";
    private string _draftTourFreq = "Normal";
    private string _draftTvFreq = "Normal";
    private bool _draftIsAchievement;
    private bool _draftAnnualCompetition;

    // Alter Champion Draft
    private TagTeamWorkerItem? _alterHolder1;
    private TagTeamWorkerItem? _alterHolder2;
    private TagTeamWorkerItem? _alterHolder3;
    private string _alterReignBeganText = string.Empty;
    private string _alterDefencesText = "0";

    // Move Title Draft
    private string _moveBrand = "None";

    // Compare Prestige Filters
    private string _compareScopeFilter = "Active Titles";
    private string _compareAreaFilter = "Anywhere";
    private string _compareTypeFilter = "Any Type";

    // View Defences (Match History style) Filters
    private TagTeamMatchHistoryItem? _selectedDefenceMatch;
    private string _defenceSearchText = string.Empty;
    private bool _isDefenceSearchOpen;
    private string _defenceFilterYear = "All";
    private string _defenceFilterCompany = "All";
    private string _defenceFilterAlsoInvolving = "All";
    private string _defenceFilterTitleOnly = "Yes";

    public ImageSource? BackgroundImage => SkinAssets.OfficeTitlesBackground;
    public ImageSource? AddEditBackgroundImage => SkinAssets.OfficeTitlesAddEditBackground;
    public ImageSource? BeltRecordsBackgroundImage => SkinAssets.BeltRecordsBackground;
    public ImageSource? TitlePrestigeBackgroundImage => SkinAssets.TitlePrestigeBackground;
    public ImageSource? GlobalTitleRankingsBackgroundImage => SkinAssets.GlobalTitleRankingsBackground;
    public ImageSource? MatchHistoryBackgroundImage => SkinAssets.WorkerProfileMatchHistoryBackground;

    public ObservableCollection<TitleBeltItem> CompanyTitles { get; } = [];
    public ObservableCollection<TitleBeltItem> FilteredTitles { get; } = [];
    public ObservableCollection<TitleBeltItem> AllTitles { get; } = [];
    public ObservableCollection<TagTeamWorkerItem> RosterWorkers { get; } = [];
    public ObservableCollection<string> BrandOptions { get; } = ["None"];
    public ObservableCollection<string> DivisionOptions { get; } = ["No Limit"];
    public ObservableCollection<ComparePrestigeRowItem> CompareRows { get; } = [];
    public ObservableCollection<TagTeamMatchHistoryItem> FilteredDefences { get; } = [];
    public ObservableCollection<string> DefenceYearOptions { get; } = ["All"];
    public ObservableCollection<string> DefenceCompanyOptions { get; } = ["All"];
    public ObservableCollection<string> DefenceInvolvingOptions { get; } = ["All"];
    public IReadOnlyList<string> DefenceTitleOnlyOptions { get; } = ["Yes", "No"];

    public IReadOnlyList<string> TypeOptions { get; } = ["Singles", "Tag Team", "Trios"];
    public IReadOnlyList<string> MatchLimitOptions { get; } = ["Any", "Regular", "Hardcore", "Submission", "Cage"];
    public IReadOnlyList<string> GenderLimitOptions { get; } = ["No Limit", "Male Only", "Female Only"];
    public IReadOnlyList<string> LevelOptions { get; } = ["Primary", "Secondary", "Tertiary", "Floating"];
    public IReadOnlyList<string> AreaRegionOptions { get; } = ["Unrestricted", "USA", "Canada", "Mexico", "British Isles", "Japan", "Europe", "Oceania", "India", "South America", "Africa", "Continental Asia"];
    public IReadOnlyList<string> FunctionOptions { get; } = ["Normal", "Tournament", "MitB / Contract"];
    public IReadOnlyList<string> FrequencyOptions { get; } = ["Never", "Normal", "Often", "Always"];
    public IReadOnlyList<string> CompareScopeOptions { get; } = ["Active Titles", "Retired Titles", "All Titles"];
    public IReadOnlyList<string> CompareAreaOptions { get; } = ["Anywhere", "USA", "Canada", "Mexico", "British Isles", "Japan", "Europe", "Oceania", "India", "South America", "Africa", "Continental Asia"];
    public IReadOnlyList<string> CompareTypeOptions { get; } = ["Any Type", "Singles", "Tag Team", "Trios"];

    public string SearchText { get => _searchText; set { if (Set(ref _searchText, value)) ApplyFilter(); } }
    public bool IsSearchOpen { get => _isSearchOpen; set => Set(ref _isSearchOpen, value); }

    public TitleBeltItem? SelectedTitle
    {
        get => _selectedTitle;
        set
        {
            if (Set(ref _selectedTitle, value))
            {
                OnPropertyChanged(nameof(HasSelectedTitle));
                OnPropertyChanged(nameof(CurrentRecord));
                OnPropertyChanged(nameof(RecordCounterText));
            }
        }
    }
    public bool HasSelectedTitle => SelectedTitle is not null;

    public bool IsAddEditModalOpen { get => _isAddEditModalOpen; set => Set(ref _isAddEditModalOpen, value); }
    public bool IsEditingTitle { get => _isEditingTitle; set { if (Set(ref _isEditingTitle, value)) OnPropertyChanged(nameof(AddEditModalTitle)); } }
    public string AddEditModalTitle => IsEditingTitle ? "Editing Title" : "Adding New Title";

    public bool IsRecordsModalOpen { get => _isRecordsModalOpen; set => Set(ref _isRecordsModalOpen, value); }
    public TitleRecordItem? CurrentRecord =>
        SelectedTitle is not null && SelectedTitle.Records.Count > 0
            ? SelectedTitle.Records[Math.Clamp(_currentRecordIndex, 0, SelectedTitle.Records.Count - 1)]
            : null;
    public string RecordCounterText =>
        SelectedTitle is not null && SelectedTitle.Records.Count > 0
            ? $"Record {Math.Clamp(_currentRecordIndex, 0, SelectedTitle.Records.Count - 1) + 1} of {SelectedTitle.Records.Count}"
            : "Record 0 of 0";

    public bool IsPrestigeModalOpen { get => _isPrestigeModalOpen; set => Set(ref _isPrestigeModalOpen, value); }
    public bool IsCompareModalOpen { get => _isCompareModalOpen; set => Set(ref _isCompareModalOpen, value); }
    public bool IsAlterChampionModalOpen { get => _isAlterChampionModalOpen; set => Set(ref _isAlterChampionModalOpen, value); }
    public bool IsDefencesModalOpen
    {
        get => _isDefencesModalOpen;
        set
        {
            if (Set(ref _isDefencesModalOpen, value))
                OnPropertyChanged(nameof(IsMainTitlesVisible));
        }
    }
    public bool IsMainTitlesVisible => !IsDefencesModalOpen;

    public TagTeamMatchHistoryItem? SelectedDefenceMatch { get => _selectedDefenceMatch; set => Set(ref _selectedDefenceMatch, value); }
    public string DefenceSearchText { get => _defenceSearchText; set { if (Set(ref _defenceSearchText, value)) RefreshFilteredDefences(); } }
    public bool IsDefenceSearchOpen { get => _isDefenceSearchOpen; set => Set(ref _isDefenceSearchOpen, value); }
    public string DefenceFilterYear { get => _defenceFilterYear; set { if (Set(ref _defenceFilterYear, value)) RefreshFilteredDefences(); } }
    public string DefenceFilterCompany { get => _defenceFilterCompany; set { if (Set(ref _defenceFilterCompany, value)) RefreshFilteredDefences(); } }
    public string DefenceFilterAlsoInvolving { get => _defenceFilterAlsoInvolving; set { if (Set(ref _defenceFilterAlsoInvolving, value)) RefreshFilteredDefences(); } }
    public string DefenceFilterTitleOnly { get => _defenceFilterTitleOnly; set { if (Set(ref _defenceFilterTitleOnly, value)) RefreshFilteredDefences(); } }
    public string DefenceHistoryHeader => SelectedTitle is null
        ? "Title Defences"
        : $"{SelectedTitle.TitleName} — Title Defences ({FilteredDefences.Count} recorded matches)";
    public bool IsMoveTitleModalOpen { get => _isMoveTitleModalOpen; set => Set(ref _isMoveTitleModalOpen, value); }

    public bool ShowHolder2Picker => SelectedTitle is not null && (SelectedTitle.TitleType == "Tag Team" || SelectedTitle.TitleType == "Trios");
    public bool ShowHolder3Picker => SelectedTitle is not null && SelectedTitle.TitleType == "Trios";

    // Draft properties
    public string DraftTitleName { get => _draftTitleName; set => Set(ref _draftTitleName, value); }
    public string DraftPictureFile { get => _draftPictureFile; set => Set(ref _draftPictureFile, value); }
    public ImageSource? DraftBeltImage { get => _draftBeltImage; set => Set(ref _draftBeltImage, value); }
    public string DraftProfile { get => _draftProfile; set => Set(ref _draftProfile, value); }
    public string DraftType { get => _draftType; set => Set(ref _draftType, value); }
    public string DraftMatches { get => _draftMatches; set => Set(ref _draftMatches, value); }
    public string DraftGenderLimit { get => _draftGenderLimit; set => Set(ref _draftGenderLimit, value); }
    public string DraftDivisionLimit { get => _draftDivisionLimit; set => Set(ref _draftDivisionLimit, value); }
    public string DraftMinWeight { get => _draftMinWeight; set => Set(ref _draftMinWeight, value); }
    public string DraftMaxWeight { get => _draftMaxWeight; set => Set(ref _draftMaxWeight, value); }
    public bool DraftMinisOnly { get => _draftMinisOnly; set => Set(ref _draftMinisOnly, value); }
    public string DraftLevel { get => _draftLevel; set => Set(ref _draftLevel, value); }
    public string DraftFixAreaRegion { get => _draftFixAreaRegion; set => Set(ref _draftFixAreaRegion, value); }
    public string DraftFunction { get => _draftFunction; set => Set(ref _draftFunction, value); }
    public string DraftBrand { get => _draftBrand; set => Set(ref _draftBrand, value); }
    public string DraftEventFreq { get => _draftEventFreq; set => Set(ref _draftEventFreq, value); }
    public string DraftTourFreq { get => _draftTourFreq; set => Set(ref _draftTourFreq, value); }
    public string DraftTvFreq { get => _draftTvFreq; set => Set(ref _draftTvFreq, value); }
    public bool DraftIsAchievement { get => _draftIsAchievement; set => Set(ref _draftIsAchievement, value); }
    public bool DraftAnnualCompetition { get => _draftAnnualCompetition; set => Set(ref _draftAnnualCompetition, value); }

    public TagTeamWorkerItem? AlterHolder1 { get => _alterHolder1; set => Set(ref _alterHolder1, value); }
    public TagTeamWorkerItem? AlterHolder2 { get => _alterHolder2; set => Set(ref _alterHolder2, value); }
    public TagTeamWorkerItem? AlterHolder3 { get => _alterHolder3; set => Set(ref _alterHolder3, value); }
    public string AlterReignBeganText { get => _alterReignBeganText; set => Set(ref _alterReignBeganText, value); }
    public string AlterDefencesText { get => _alterDefencesText; set => Set(ref _alterDefencesText, value); }
    public string MoveBrand { get => _moveBrand; set => Set(ref _moveBrand, value); }

    public string CompareScopeFilter { get => _compareScopeFilter; set { if (Set(ref _compareScopeFilter, value)) RefreshCompareRows(); } }
    public string CompareAreaFilter { get => _compareAreaFilter; set { if (Set(ref _compareAreaFilter, value)) RefreshCompareRows(); } }
    public string CompareTypeFilter { get => _compareTypeFilter; set { if (Set(ref _compareTypeFilter, value)) RefreshCompareRows(); } }

    public ICommand CloseCommand { get; }
    public ICommand ToggleSearchCommand { get; }
    public ICommand ClearSearchCommand { get; }
    public ICommand OpenCreateTitleCommand { get; }
    public ICommand OpenEditTitleCommand { get; }
    public ICommand SaveTitleCommand { get; }
    public ICommand CancelAddEditCommand { get; }
    public ICommand PickBeltPictureCommand { get; }
    public ICommand PickSelectedBeltPictureCommand { get; }
    public ICommand ToggleRetireTitleCommand { get; }
    public ICommand OpenAlterChampionCommand { get; }
    public ICommand SaveAlterChampionCommand { get; }
    public ICommand CancelAlterChampionCommand { get; }
    public ICommand VacateTitleCommand { get; }
    public ICommand OpenMoveTitleCommand { get; }
    public ICommand SaveMoveTitleCommand { get; }
    public ICommand CancelMoveTitleCommand { get; }
    public ICommand OpenRecordsCommand { get; }
    public ICommand CloseRecordsCommand { get; }
    public ICommand PreviousRecordCommand { get; }
    public ICommand NextRecordCommand { get; }
    public ICommand OpenDefencesCommand { get; }
    public ICommand CloseDefencesCommand { get; }
    public ICommand ToggleDefenceSearchCommand { get; }
    public ICommand ViewDefenceDetailsCommand { get; }
    public ICommand OpenPrestigeCommand { get; }
    public ICommand ClosePrestigeCommand { get; }
    public ICommand OpenCompareCommand { get; }
    public ICommand CloseCompareCommand { get; }

    public OfficeTitlesViewModel(string? databasePath, int companyUid, string? pictureFolder, Action close)
    {
        _databasePath = databasePath;
        _companyUid = companyUid;
        _pictureFolder = pictureFolder;

        CloseCommand = new RelayCommand(close);
        ToggleSearchCommand = new RelayCommand(() => IsSearchOpen = !IsSearchOpen);
        ClearSearchCommand = new RelayCommand(() => { SearchText = string.Empty; IsSearchOpen = false; });

        OpenCreateTitleCommand = new RelayCommand(OpenCreateModal);
        OpenEditTitleCommand = new RelayCommand(OpenEditModal);
        SaveTitleCommand = new RelayCommand(SaveTitle);
        CancelAddEditCommand = new RelayCommand(() => IsAddEditModalOpen = false);
        PickBeltPictureCommand = new RelayCommand(PickDraftBeltPicture);
        PickSelectedBeltPictureCommand = new RelayCommand(PickSelectedBeltPicture);

        ToggleRetireTitleCommand = new RelayCommand(ToggleRetireTitle);
        OpenAlterChampionCommand = new RelayCommand(OpenAlterChampionModal);
        SaveAlterChampionCommand = new RelayCommand(SaveAlterChampion);
        CancelAlterChampionCommand = new RelayCommand(() => IsAlterChampionModalOpen = false);
        VacateTitleCommand = new RelayCommand(VacateSelectedTitle);
        OpenMoveTitleCommand = new RelayCommand(OpenMoveTitleModal);
        SaveMoveTitleCommand = new RelayCommand(SaveMoveTitle);
        CancelMoveTitleCommand = new RelayCommand(() => IsMoveTitleModalOpen = false);

        OpenRecordsCommand = new RelayCommand(() =>
        {
            if (SelectedTitle is null) return;
            _currentRecordIndex = 0;
            OnPropertyChanged(nameof(CurrentRecord));
            OnPropertyChanged(nameof(RecordCounterText));
            IsRecordsModalOpen = true;
        });
        CloseRecordsCommand = new RelayCommand(() => IsRecordsModalOpen = false);
        PreviousRecordCommand = new RelayCommand(() =>
        {
            if (SelectedTitle is null || SelectedTitle.Records.Count == 0) return;
            _currentRecordIndex = (_currentRecordIndex - 1 + SelectedTitle.Records.Count) % SelectedTitle.Records.Count;
            OnPropertyChanged(nameof(CurrentRecord));
            OnPropertyChanged(nameof(RecordCounterText));
        });
        NextRecordCommand = new RelayCommand(() =>
        {
            if (SelectedTitle is null || SelectedTitle.Records.Count == 0) return;
            _currentRecordIndex = (_currentRecordIndex + 1) % SelectedTitle.Records.Count;
            OnPropertyChanged(nameof(CurrentRecord));
            OnPropertyChanged(nameof(RecordCounterText));
        });

        OpenDefencesCommand = new RelayCommand(() =>
        {
            if (SelectedTitle is null) return;
            RebuildDefenceFilterOptions();
            RefreshFilteredDefences();
            IsDefencesModalOpen = true;
        });
        CloseDefencesCommand = new RelayCommand(() => { IsDefencesModalOpen = false; IsDefenceSearchOpen = false; });
        ToggleDefenceSearchCommand = new RelayCommand(() => IsDefenceSearchOpen = !IsDefenceSearchOpen);
        ViewDefenceDetailsCommand = new RelayCommand(() =>
        {
            if (SelectedDefenceMatch is null)
            {
                PwrMessageBox.ShowMessage("Select a match to view its details.", "Title Defences");
                return;
            }
            PwrMessageBox.ShowMessage(
                $"{SelectedDefenceMatch.ShowName} ({SelectedDefenceMatch.DateText})\n{SelectedDefenceMatch.Summary}\nRating: {SelectedDefenceMatch.Rating}",
                "Match Details");
        });
        OpenPrestigeCommand = new RelayCommand(() => { if (SelectedTitle is not null) IsPrestigeModalOpen = true; });
        ClosePrestigeCommand = new RelayCommand(() => IsPrestigeModalOpen = false);
        OpenCompareCommand = new RelayCommand(() => { RefreshCompareRows(); IsCompareModalOpen = true; });
        CloseCompareCommand = new RelayCommand(() => IsCompareModalOpen = false);

        Reload();
    }

    protected OfficeTitlesViewModel(string companyInitials, IEnumerable<TitleBeltItem> sampleTitles)
    {
        _companyInitials = companyInitials;
        foreach (var t in sampleTitles)
        {
            t.BuildDerivedData();
            CompanyTitles.Add(t);
            FilteredTitles.Add(t);
            AllTitles.Add(t);
        }
        SelectedTitle = CompanyTitles.FirstOrDefault();

        CloseCommand = OfficeBindingCommands.Unavailable;
        ToggleSearchCommand = OfficeBindingCommands.Unavailable;
        ClearSearchCommand = OfficeBindingCommands.Unavailable;
        OpenCreateTitleCommand = OfficeBindingCommands.Unavailable;
        OpenEditTitleCommand = OfficeBindingCommands.Unavailable;
        SaveTitleCommand = OfficeBindingCommands.Unavailable;
        CancelAddEditCommand = OfficeBindingCommands.Unavailable;
        PickBeltPictureCommand = OfficeBindingCommands.Unavailable;
        PickSelectedBeltPictureCommand = OfficeBindingCommands.Unavailable;
        ToggleRetireTitleCommand = OfficeBindingCommands.Unavailable;
        OpenAlterChampionCommand = OfficeBindingCommands.Unavailable;
        SaveAlterChampionCommand = OfficeBindingCommands.Unavailable;
        CancelAlterChampionCommand = OfficeBindingCommands.Unavailable;
        VacateTitleCommand = OfficeBindingCommands.Unavailable;
        OpenMoveTitleCommand = OfficeBindingCommands.Unavailable;
        SaveMoveTitleCommand = OfficeBindingCommands.Unavailable;
        CancelMoveTitleCommand = OfficeBindingCommands.Unavailable;
        OpenRecordsCommand = OfficeBindingCommands.Unavailable;
        CloseRecordsCommand = OfficeBindingCommands.Unavailable;
        PreviousRecordCommand = OfficeBindingCommands.Unavailable;
        NextRecordCommand = OfficeBindingCommands.Unavailable;
        OpenDefencesCommand = OfficeBindingCommands.Unavailable;
        CloseDefencesCommand = OfficeBindingCommands.Unavailable;
        ToggleDefenceSearchCommand = OfficeBindingCommands.Unavailable;
        ViewDefenceDetailsCommand = OfficeBindingCommands.Unavailable;
        OpenPrestigeCommand = OfficeBindingCommands.Unavailable;
        ClosePrestigeCommand = OfficeBindingCommands.Unavailable;
        OpenCompareCommand = OfficeBindingCommands.Unavailable;
        CloseCompareCommand = OfficeBindingCommands.Unavailable;
    }

    private void Reload(int? selectTitleUid = null)
    {
        var snap = OfficeCreativeService.LoadOfficeTitles(_databasePath, _companyUid, _pictureFolder);
        _companyName = snap.CompanyName;
        _companyInitials = snap.CompanyInitials;
        _gameDate = snap.GameDate;

        BrandOptions.Clear();
        foreach (var b in snap.Brands) BrandOptions.Add(b);
        DivisionOptions.Clear();
        foreach (var d in snap.Divisions) DivisionOptions.Add(d);

        RosterWorkers.Clear();
        RosterWorkers.Add(new TagTeamWorkerItem { WorkerUid = 0, Name = "None" });
        foreach (var w in snap.RosterWorkers)
        {
            RosterWorkers.Add(new TagTeamWorkerItem
            {
                WorkerUid = w.WorkerUid,
                Name = w.Name,
                Alignment = w.Alignment,
                Push = w.Push,
                Portrait = w.Portrait
            });
        }

        TitleBeltItem Map(OfficeCreativeService.TitleBeltData d)
        {
            var item = new TitleBeltItem
            {
                Uid = d.Uid,
                TitleName = d.TitleName,
                FedUid = d.FedUid,
                CompanyInitials = d.CompanyInitials,
                CompanyArea = d.CompanyArea,
                PictureFile = d.PictureFile,
                BeltImage = d.BeltImage,
                Profile = d.Profile,
                IsRetired = d.IsRetired,
                TitleType = d.TitleType,
                MatchLimit = d.MatchLimit,
                GenderLimit = d.GenderLimit,
                DivisionLimitCode = d.DivisionLimitCode,
                DivisionLimitName = d.DivisionLimitName,
                MinimumWeight = d.MinimumWeight,
                MaximumWeight = d.MaximumWeight,
                MinisOnly = d.MinisOnly,
                TitleLevel = d.TitleLevel,
                Prestige = d.Prestige,
                FixAreaRegion = d.FixAreaRegion,
                TitleFunction = d.TitleFunction,
                BrandSlot = d.BrandSlot,
                BrandName = d.BrandName,
                EventFrequency = d.EventFrequency,
                TourFrequency = d.TourFrequency,
                TVFrequency = d.TVFrequency,
                Holder1Uid = d.Holder1Uid,
                Holder2Uid = d.Holder2Uid,
                Holder3Uid = d.Holder3Uid,
                Holder1Name = d.Holder1Name,
                Holder2Name = d.Holder2Name,
                Holder3Name = d.Holder3Name,
                Holder1Portrait = d.Holder1Portrait,
                Holder2Portrait = d.Holder2Portrait,
                Holder3Portrait = d.Holder3Portrait,
                ReignBegan = d.ReignBegan,
                Defences = d.Defences,
                IsAchievement = d.IsAchievement,
                AnnualCompetition = d.AnnualCompetition,
                GameDate = snap.GameDate
            };
            foreach (var l in d.Lineage)
            {
                item.Lineage.Add(new TitleReignItem
                {
                    OrderNumber = l.OrderNumber,
                    ChampionDisplay = l.ChampionDisplay,
                    Holder1Uid = l.Holder1Uid,
                    Holder2Uid = l.Holder2Uid,
                    Holder3Uid = l.Holder3Uid,
                    Holder1Portrait = l.Holder1Portrait,
                    ReignBegan = l.ReignBegan,
                    ReignEnded = l.ReignEnded,
                    Days = l.Days,
                    Defences = l.Defences,
                    DatesAndDefencesText = l.DatesAndDefencesText
                });
            }
            item.BuildDerivedData();
            return item;
        }

        CompanyTitles.Clear();
        foreach (var d in snap.CompanyTitles) CompanyTitles.Add(Map(d));

        AllTitles.Clear();
        foreach (var d in snap.AllTitles) AllTitles.Add(Map(d));

        ApplyFilter(selectTitleUid ?? SelectedTitle?.Uid);
    }

    private void ApplyFilter(int? preferredUid = null)
    {
        var q = (SearchText ?? string.Empty).Trim();
        FilteredTitles.Clear();
        foreach (var t in CompanyTitles)
        {
            if (q.Length > 0 &&
                !t.TitleName.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !t.CurrentChampionDisplay.Contains(q, StringComparison.OrdinalIgnoreCase))
                continue;
            FilteredTitles.Add(t);
        }

        if (preferredUid.HasValue)
            SelectedTitle = FilteredTitles.FirstOrDefault(t => t.Uid == preferredUid.Value) ?? FilteredTitles.FirstOrDefault();
        else if (SelectedTitle is null || !FilteredTitles.Contains(SelectedTitle))
            SelectedTitle = FilteredTitles.FirstOrDefault();
    }

    private void OpenCreateModal()
    {
        IsEditingTitle = false;
        DraftTitleName = _companyInitials + " ";
        DraftPictureFile = string.Empty;
        DraftBeltImage = null;
        DraftProfile = $"This title was created on {_gameDate:dd MMMM yyyy}.";
        DraftType = "Singles";
        DraftMatches = "Any";
        DraftGenderLimit = "No Limit";
        DraftDivisionLimit = "No Limit";
        DraftMinWeight = "60";
        DraftMaxWeight = "850";
        DraftMinisOnly = false;
        DraftLevel = "Primary";
        DraftFixAreaRegion = "Unrestricted";
        DraftFunction = "Normal";
        DraftBrand = "None";
        DraftEventFreq = "Normal";
        DraftTourFreq = "Normal";
        DraftTvFreq = "Normal";
        DraftIsAchievement = false;
        DraftAnnualCompetition = false;
        IsAddEditModalOpen = true;
    }

    private void OpenEditModal()
    {
        if (SelectedTitle is null) return;
        IsEditingTitle = true;
        DraftTitleName = SelectedTitle.TitleName;
        DraftPictureFile = SelectedTitle.PictureFile;
        DraftBeltImage = SelectedTitle.BeltImage;
        DraftProfile = SelectedTitle.Profile;
        DraftType = TypeOptions.Contains(SelectedTitle.TitleType) ? SelectedTitle.TitleType : "Singles";
        DraftMatches = MatchLimitOptions.Contains(SelectedTitle.MatchLimit) ? SelectedTitle.MatchLimit : "Any";
        DraftGenderLimit = GenderLimitOptions.Contains(SelectedTitle.GenderLimit) ? SelectedTitle.GenderLimit : "No Limit";
        DraftDivisionLimit = DivisionOptions.Contains(SelectedTitle.DivisionLimitName) ? SelectedTitle.DivisionLimitName : "No Limit";
        DraftMinWeight = SelectedTitle.MinimumWeight > 0 ? SelectedTitle.MinimumWeight.ToString() : "60";
        DraftMaxWeight = SelectedTitle.MaximumWeight > 0 ? SelectedTitle.MaximumWeight.ToString() : "850";
        DraftMinisOnly = SelectedTitle.MinisOnly;
        DraftLevel = LevelOptions.Contains(SelectedTitle.TitleLevel) ? SelectedTitle.TitleLevel : "Primary";
        DraftFixAreaRegion = AreaRegionOptions.Contains(SelectedTitle.FixAreaRegion) ? SelectedTitle.FixAreaRegion : "Unrestricted";
        DraftFunction = FunctionOptions.Contains(SelectedTitle.TitleFunction) ? SelectedTitle.TitleFunction : "Normal";
        DraftBrand = BrandOptions.Contains(SelectedTitle.BrandName) ? SelectedTitle.BrandName : "None";
        DraftEventFreq = FrequencyOptions.Contains(SelectedTitle.EventFrequency) ? SelectedTitle.EventFrequency : "Normal";
        DraftTourFreq = FrequencyOptions.Contains(SelectedTitle.TourFrequency) ? SelectedTitle.TourFrequency : "Normal";
        DraftTvFreq = FrequencyOptions.Contains(SelectedTitle.TVFrequency) ? SelectedTitle.TVFrequency : "Normal";
        DraftIsAchievement = SelectedTitle.IsAchievement;
        DraftAnnualCompetition = SelectedTitle.AnnualCompetition;
        IsAddEditModalOpen = true;
    }

    private void SaveTitle()
    {
        if (string.IsNullOrWhiteSpace(DraftTitleName))
        {
            PwrMessageBox.ShowError("Please enter a Title Name.", "Titles");
            return;
        }
        int.TryParse(DraftMinWeight, out var minW);
        int.TryParse(DraftMaxWeight, out var maxW);
        var brandSlot = Math.Max(0, BrandOptions.IndexOf(DraftBrand));
        var divSlot = Math.Max(0, DivisionOptions.IndexOf(DraftDivisionLimit));

        if (IsEditingTitle && SelectedTitle is not null)
        {
            if (OfficeCreativeService.UpdateTitleBelt(
                _databasePath, SelectedTitle.Uid, DraftTitleName, DraftPictureFile, DraftProfile,
                DraftType, DraftMatches, DraftGenderLimit, divSlot, minW, maxW,
                DraftLevel, DraftFixAreaRegion, DraftFunction, brandSlot,
                DraftEventFreq, DraftTourFreq, DraftTvFreq, DraftIsAchievement, DraftAnnualCompetition,
                out var updateError))
            {
                IsAddEditModalOpen = false;
                Reload(SelectedTitle.Uid);
            }
            else
            {
                var detail = string.IsNullOrWhiteSpace(updateError) ? string.Empty : $"\n\n{updateError}";
                PwrMessageBox.ShowError($"Could not update title in tblTitleBelt.{detail}", "Titles");
            }
        }
        else
        {
            var newUid = OfficeCreativeService.CreateTitleBelt(
                _databasePath, _companyUid, DraftTitleName, DraftPictureFile, DraftProfile,
                DraftType, DraftMatches, DraftGenderLimit, divSlot, minW, maxW,
                DraftLevel, DraftFixAreaRegion, DraftFunction, brandSlot,
                DraftEventFreq, DraftTourFreq, DraftTvFreq, DraftIsAchievement, DraftAnnualCompetition,
                out var createError);
            if (newUid > 0)
            {
                IsAddEditModalOpen = false;
                Reload(newUid);
            }
            else
            {
                var detail = string.IsNullOrWhiteSpace(createError) ? string.Empty : $"\n\n{createError}";
                PwrMessageBox.ShowError($"Could not create title in tblTitleBelt.{detail}", "Titles");
            }
        }
    }

    private void PickDraftBeltPicture()
    {
        try
        {
            var (confirmed, fileName) = PwrPicturePickerWindow.ShowPicker("Belts", DraftPictureFile, _pictureFolder);
            if (!confirmed) return;
            DraftPictureFile = fileName ?? string.Empty;
            DraftBeltImage = OfficeCreativeService.LoadBeltPicture(_pictureFolder, DraftPictureFile);
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Could not open belt picture picker.\n\n{ex.Message}", "Titles");
        }
    }

    private void PickSelectedBeltPicture()
    {
        if (SelectedTitle is null) return;
        try
        {
            var (confirmed, fileName) = PwrPicturePickerWindow.ShowPicker("Belts", SelectedTitle.PictureFile, _pictureFolder);
            if (!confirmed) return;
            var picked = fileName ?? string.Empty;
            if (OfficeCreativeService.UpdateTitleBeltPicture(_databasePath, SelectedTitle.Uid, picked, out var err))
            {
                Reload(SelectedTitle.Uid);
            }
            else
            {
                var detail = string.IsNullOrWhiteSpace(err) ? string.Empty : $"\n\n{err}";
                PwrMessageBox.ShowError($"Could not update belt picture in tblTitleBelt.{detail}", "Titles");
            }
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Could not open belt picture picker.\n\n{ex.Message}", "Titles");
        }
    }

    private void ToggleRetireTitle()
    {
        if (SelectedTitle is null) return;
        var nextRetired = !SelectedTitle.IsRetired;
        var actionWord = nextRetired ? "retire" : "reactivate";
        if (!PwrMessageBox.Confirm($"Are you sure you want to {actionWord} \"{SelectedTitle.TitleName}\"?", "Titles"))
            return;

        if (OfficeCreativeService.SetTitleRetired(_databasePath, SelectedTitle.Uid, nextRetired))
            Reload(SelectedTitle.Uid);
        else
            PwrMessageBox.ShowError("Could not update title status in tblTitleBelt.", "Titles");
    }

    private void OpenAlterChampionModal()
    {
        if (SelectedTitle is null) return;
        AlterHolder1 = RosterWorkers.FirstOrDefault(w => w.WorkerUid == SelectedTitle.Holder1Uid) ?? RosterWorkers.FirstOrDefault();
        AlterHolder2 = RosterWorkers.FirstOrDefault(w => w.WorkerUid == SelectedTitle.Holder2Uid) ?? RosterWorkers.FirstOrDefault();
        AlterHolder3 = RosterWorkers.FirstOrDefault(w => w.WorkerUid == SelectedTitle.Holder3Uid) ?? RosterWorkers.FirstOrDefault();
        AlterReignBeganText = (SelectedTitle.ReignBegan ?? _gameDate).ToString("yyyy-MM-dd");
        AlterDefencesText = SelectedTitle.Defences.ToString();
        OnPropertyChanged(nameof(ShowHolder2Picker));
        OnPropertyChanged(nameof(ShowHolder3Picker));
        IsAlterChampionModalOpen = true;
    }

    private void SaveAlterChampion()
    {
        if (SelectedTitle is null) return;
        var h1 = AlterHolder1?.WorkerUid ?? 0;
        var h2 = ShowHolder2Picker ? (AlterHolder2?.WorkerUid ?? 0) : 0;
        var h3 = ShowHolder3Picker ? (AlterHolder3?.WorkerUid ?? 0) : 0;
        var began = DateTime.TryParse(AlterReignBeganText, out var dt) ? dt : _gameDate;
        int.TryParse(AlterDefencesText, out var defs);

        var sameChampion = h1 == SelectedTitle.Holder1Uid && h2 == SelectedTitle.Holder2Uid && h3 == SelectedTitle.Holder3Uid;
        if (OfficeCreativeService.AlterTitleChampion(_databasePath, SelectedTitle.Uid, h1, h2, h3, began, defs, !sameChampion))
        {
            IsAlterChampionModalOpen = false;
            Reload(SelectedTitle.Uid);
        }
        else
        {
            PwrMessageBox.ShowError("Could not update champion in tblTitleBelt.", "Alter Champion");
        }
    }

    private void VacateSelectedTitle()
    {
        if (SelectedTitle is null || !SelectedTitle.HasCurrentChampion) return;
        if (!PwrMessageBox.Confirm($"Vacate \"{SelectedTitle.TitleName}\" and archive the current reign?", "Vacate Title"))
            return;

        if (OfficeCreativeService.VacateTitle(_databasePath, SelectedTitle.Uid, _gameDate))
            Reload(SelectedTitle.Uid);
        else
            PwrMessageBox.ShowError("Could not vacate title in tblTitleBelt.", "Vacate Title");
    }

    private void OpenMoveTitleModal()
    {
        if (SelectedTitle is null) return;
        MoveBrand = BrandOptions.Contains(SelectedTitle.BrandName) ? SelectedTitle.BrandName : "None";
        IsMoveTitleModalOpen = true;
    }

    private void SaveMoveTitle()
    {
        if (SelectedTitle is null) return;
        var brandSlot = Math.Max(0, BrandOptions.IndexOf(MoveBrand));
        if (OfficeCreativeService.MoveTitleBrand(_databasePath, SelectedTitle.Uid, brandSlot))
        {
            IsMoveTitleModalOpen = false;
            Reload(SelectedTitle.Uid);
        }
        else
        {
            PwrMessageBox.ShowError("Could not move title brand in tblTitleBelt.", "Move Title");
        }
    }

    private void RefreshCompareRows()
    {
        CompareRows.Clear();
        var filtered = AllTitles.Where(t =>
        {
            if (CompareScopeFilter == "Active Titles" && t.IsRetired) return false;
            if (CompareScopeFilter == "Retired Titles" && !t.IsRetired) return false;
            if (CompareAreaFilter != "Anywhere" &&
                !string.Equals(t.CompanyArea, CompareAreaFilter, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(t.FixAreaRegion, CompareAreaFilter, StringComparison.OrdinalIgnoreCase))
                return false;
            if (CompareTypeFilter != "Any Type" &&
                !string.Equals(t.TitleType, CompareTypeFilter, StringComparison.OrdinalIgnoreCase))
                return false;
            return true;
        })
        .OrderByDescending(t => t.Prestige)
        .ThenBy(t => t.TitleName, StringComparer.OrdinalIgnoreCase)
        .ToList();

        int? prevPrestige = null;
        for (var i = 0; i < filtered.Count; i++)
        {
            var t = filtered[i];
            var posText = (prevPrestige.HasValue && prevPrestige.Value == t.Prestige) ? "=" : (i + 1).ToString();
            prevPrestige = t.Prestige;
            CompareRows.Add(new ComparePrestigeRowItem
            {
                PositionText = posText,
                TitleName = t.TitleName,
                CompanyInitials = string.IsNullOrWhiteSpace(t.CompanyInitials) ? "-" : t.CompanyInitials,
                Prestige = t.Prestige,
                PrestigeBrush = t.PrestigeBrush
            });
        }
    }

    private void RebuildDefenceFilterOptions()
    {
        DefenceYearOptions.Clear();
        DefenceYearOptions.Add("All");
        DefenceCompanyOptions.Clear();
        DefenceCompanyOptions.Add("All");
        DefenceInvolvingOptions.Clear();
        DefenceInvolvingOptions.Add("All");

        if (SelectedTitle is not null)
        {
            foreach (var y in SelectedTitle.DefenceMatches.Select(m => m.YearText).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().OrderByDescending(s => s))
                DefenceYearOptions.Add(y);
            foreach (var c in SelectedTitle.DefenceMatches.Select(m => m.CompanyInitials).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().OrderBy(s => s))
                DefenceCompanyOptions.Add(c);
            foreach (var w in RosterWorkers.Where(r => r.WorkerUid > 0).Select(r => r.Name).Distinct())
                DefenceInvolvingOptions.Add(w);
        }

        _defenceFilterYear = "All";
        _defenceFilterCompany = "All";
        _defenceFilterAlsoInvolving = "All";
        _defenceFilterTitleOnly = "Yes";
        _defenceSearchText = string.Empty;
        OnPropertyChanged(nameof(DefenceFilterYear));
        OnPropertyChanged(nameof(DefenceFilterCompany));
        OnPropertyChanged(nameof(DefenceFilterAlsoInvolving));
        OnPropertyChanged(nameof(DefenceFilterTitleOnly));
        OnPropertyChanged(nameof(DefenceSearchText));
    }

    private void RefreshFilteredDefences()
    {
        FilteredDefences.Clear();
        if (SelectedTitle is null) return;
        var q = (DefenceSearchText ?? string.Empty).Trim();
        foreach (var m in SelectedTitle.DefenceMatches)
        {
            if (DefenceFilterYear != "All" && !string.Equals(m.YearText, DefenceFilterYear, StringComparison.OrdinalIgnoreCase))
                continue;
            if (DefenceFilterCompany != "All" && !string.Equals(m.CompanyInitials, DefenceFilterCompany, StringComparison.OrdinalIgnoreCase))
                continue;
            if (DefenceFilterAlsoInvolving != "All" && !m.Summary.Contains(DefenceFilterAlsoInvolving, StringComparison.OrdinalIgnoreCase))
                continue;
            if (DefenceFilterTitleOnly == "Yes" && !m.IsTitleMatch)
                continue;
            if (q.Length > 0 &&
                !m.Summary.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !m.ShowName.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !m.DateText.Contains(q, StringComparison.OrdinalIgnoreCase))
                continue;
            FilteredDefences.Add(m);
        }
        SelectedDefenceMatch = FilteredDefences.FirstOrDefault();
        OnPropertyChanged(nameof(DefenceHistoryHeader));
    }
}

public class OfficeTitlesDesignData : OfficeTitlesViewModel
{
    public OfficeTitlesDesignData()
        : base("DNA",
            [
                new TitleBeltItem
                {
                    Uid = 1, TitleName = "DNA Elite", CompanyInitials = "DNA",
                    Profile = "The identity belt of the XGEN/Elite style — fast, innovative, and high-risk without being reckless.",
                    TitleType = "Singles", TitleLevel = "Tertiary", MaximumWeight = 210, Prestige = 17,
                    IsAchievement = true, Holder1Uid = 1, Holder1Name = "Azul Fenix",
                    ReignBegan = new DateTime(2022, 7, 4), GameDate = new DateTime(2022, 8, 1), Defences = 1
                }
            ])
    {
        CompareRows.Add(new ComparePrestigeRowItem { PositionText = "1", TitleName = "CPW Heavyweight Championship", CompanyInitials = "CPW", Prestige = 82, PrestigeBrush = TitleBeltItem.ResolvePrestigeBrush(82) });
        CompareRows.Add(new ComparePrestigeRowItem { PositionText = "2", TitleName = "FCW World Championship", CompanyInitials = "FCW", Prestige = 76, PrestigeBrush = TitleBeltItem.ResolvePrestigeBrush(76) });
        CompareRows.Add(new ComparePrestigeRowItem { PositionText = "3", TitleName = "DNA World Heavyweight", CompanyInitials = "DNA", Prestige = 71, PrestigeBrush = TitleBeltItem.ResolvePrestigeBrush(71) });
        CompareRows.Add(new ComparePrestigeRowItem { PositionText = "=", TitleName = "HLW Championship", CompanyInitials = "HLW", Prestige = 71, PrestigeBrush = TitleBeltItem.ResolvePrestigeBrush(71) });
        CompareRows.Add(new ComparePrestigeRowItem { PositionText = "5", TitleName = "CPW Women's Championship", CompanyInitials = "CPW", Prestige = 64, PrestigeBrush = TitleBeltItem.ResolvePrestigeBrush(64) });

        FilteredDefences.Add(new TagTeamMatchHistoryItem { DateText = "30 Jul 2022", YearText = "2022", CompanyInitials = "DNA", ShowName = "DNA Saturday Night", Summary = "Azul Fenix defeated Malachi King to retain the DNA Elite title.", Rating = "78", IsTitleMatch = true });
        FilteredDefences.Add(new TagTeamMatchHistoryItem { DateText = "04 Jul 2022", YearText = "2022", CompanyInitials = "DNA", ShowName = "DNA Independence Showdown", Summary = "Azul Fenix defeated Malachi King to win the DNA Elite title.", Rating = "81", IsTitleMatch = true });
    }
}

public class OfficeTitlesAddEditDesignData : OfficeTitlesDesignData
{
    public OfficeTitlesAddEditDesignData()
    {
        DraftTitleName = "DNA Elite";
        DraftProfile = "This title was created on 01 August 2022.";
        IsAddEditModalOpen = true;
    }
}

public class OfficeTitlesRecordsDesignData : OfficeTitlesDesignData
{
    public OfficeTitlesRecordsDesignData()
    {
        IsRecordsModalOpen = true;
    }
}

public class OfficeTitlesPrestigeDesignData : OfficeTitlesDesignData
{
    public OfficeTitlesPrestigeDesignData()
    {
        IsPrestigeModalOpen = true;
    }
}

public class OfficeTitlesCompareDesignData : OfficeTitlesDesignData
{
    public OfficeTitlesCompareDesignData()
    {
        IsCompareModalOpen = true;
    }
}

public class OfficeTitlesDefencesDesignData : OfficeTitlesDesignData
{
    public OfficeTitlesDefencesDesignData()
    {
        IsDefencesModalOpen = true;
    }
}

// =============================================================================
// 13. TOURNAMENTS
// =============================================================================
public enum TournamentModalKind
{
    None,
    Elimination,
    RoundRobin,
    BestOfSeven,
    Manage,
    RemainingMatches
}

public sealed class TournamentDraftSlot : ViewModelBase
{
    private string _sideA;
    private string _sideB;
    private string _status;

    public int Position { get; }
    public bool IsSingleEntrant { get; }

    public string SideA
    {
        get => _sideA;
        set
        {
            if (Set(ref _sideA, value))
            {
                OnPropertyChanged(nameof(DisplayMatch));
                OnPropertyChanged(nameof(DisplayEntrant));
            }
        }
    }

    public string SideB
    {
        get => _sideB;
        set
        {
            if (Set(ref _sideB, value))
                OnPropertyChanged(nameof(DisplayMatch));
        }
    }

    public string Status
    {
        get => _status;
        set
        {
            if (Set(ref _status, value))
                OnPropertyChanged(nameof(IsPending));
        }
    }

    public bool IsPending => Status.Equals("Pending", StringComparison.OrdinalIgnoreCase);

    public string DisplayMatch => $"{SideA} vs. {SideB}";
    public string DisplayEntrant => SideA;

    public TournamentDraftSlot(int position, string sideA, string sideB = "", string status = "Scheduled", bool isSingleEntrant = false)
    {
        Position = position;
        _sideA = sideA;
        _sideB = sideB;
        _status = status;
        IsSingleEntrant = isSingleEntrant;
    }
}

public sealed record TournamentEliminationRow(
    int MatchNumber,
    string RoundLabel,
    string CompetitorsText,
    string StatusText,
    bool IsPending,
    bool IsCompleted);

public sealed record TournamentRoundRobinRow(
    string RankLabel,
    string Name,
    int Played,
    int Won,
    int Drawn,
    int Lost,
    string PointsText,
    string DiffText,
    bool IsFirstPlace,
    bool IsLeader);

public sealed record TournamentSeriesRow(
    string MatchLabel,
    string DateEventText,
    string ResultText,
    string RatingText,
    string ScoreText,
    bool IsCompleted);

public sealed record TournamentRemainingRow(string Text, bool IsHeader);

public sealed class OfficeTournamentsViewModel : ViewModelBase
{
    private readonly string? _databasePath;
    private readonly int _companyUid;
    private readonly Action _close;
    private readonly Action<string>? _openRosterOrTeams;
    private readonly string? _pictureFolder;

    private IReadOnlyList<TournamentEntrantOption> _workers = [];
    private IReadOnlyList<TournamentEntrantOption> _teams = [];

    private OfficeTournamentRecord? _selectedTournament;
    private TournamentModalKind _activeModal = TournamentModalKind.None;

    private string _draftName = string.Empty;
    private string _selectedMatchType = "Singles";
    private string _selectedEliminationSize = "4 Person / Team Tournament";
    private string _selectedEliminationDrawRule = "Draws Cause Eliminations";
    private string _selectedRoundRobinSize = "3 Person / Side Tournament";
    private string _selectedWinPoints = "1 Point For A Win";
    private string _selectedDrawPoints = "0 Points For A Draw";
    private string _selectedSeriesFormat = "Best of 7 Series";
    private string _selectedSeriesDrawRule = "Draws Do Not Count";

    private bool _usingTeamsPool;
    private TournamentEntrantOption? _selectedEntrant;
    private string _selectedPositionOption = "To Position 1";
    private string _selectedSideOption = "To Side A";
    private string _statusMessage = string.Empty;

    // Active tournament view state
    private string _seriesCompetitorAName = string.Empty;
    private string _seriesCompetitorBName = string.Empty;
    private ImageSource? _seriesCompetitorAPortrait;
    private ImageSource? _seriesCompetitorBPortrait;
    private string _seriesScoreText = "0  -  0";
    private string _seriesLeadText = string.Empty;

    // Manage modal state
    private string _manageEditName = string.Empty;
    private string? _selectedRemoveEntrant;
    private string? _selectedReplaceEntrant;
    private TournamentEntrantOption? _selectedReplacementEntrant;
    private string _manageStatusMessage = string.Empty;

    public ImageSource? BackgroundImage => SkinAssets.OfficeTournamentsBackground;
    public ImageSource? EliminationBackgroundImage => SkinAssets.TournamentEliminationBackground;
    public ImageSource? RoundRobinBackgroundImage => SkinAssets.TournamentRoundRobinBackground;
    public ImageSource? BestOfSevenBackgroundImage => SkinAssets.TournamentBestOfSevenBackground;
    public ImageSource? ActiveElimBackgroundImage => SkinAssets.OfficeTournamentsElimBackground ?? SkinAssets.OfficeTournamentsBackground;
    public ImageSource? ActiveRobinBackgroundImage => SkinAssets.OfficeTournamentsRobinBackground ?? SkinAssets.OfficeTournamentsBackground;
    public ImageSource? ActiveBestOfSevenBackgroundImage => SkinAssets.OfficeTournamentsBestOfSevenBackground ?? SkinAssets.OfficeTournamentsBackground;
    public ImageSource? ManageBackgroundImage => SkinAssets.OfficeTournamentsManageBackground;
    public ImageSource? RemainingBackgroundImage => SkinAssets.OfficeTournamentsRemainingBackground;

    public ImageSource? ActiveMainBackgroundImage =>
        SelectedTournament is null ? BackgroundImage
        : IsSelectedRoundRobin ? ActiveRobinBackgroundImage
        : IsSelectedSeries ? ActiveBestOfSevenBackgroundImage
        : ActiveElimBackgroundImage;

    public ObservableCollection<OfficeTournamentRecord> Tournaments { get; } = [];
    public ObservableCollection<TournamentDraftSlot> DraftSlots { get; } = [];
    public ObservableCollection<TournamentEntrantOption> AvailableEntrants { get; } = [];
    public ObservableCollection<string> PositionOptions { get; } = [];

    // Active format display collections
    public ObservableCollection<TournamentEliminationRow> EliminationRows { get; } = [];
    public ObservableCollection<TournamentRoundRobinRow> RoundRobinStandings { get; } = [];
    public ObservableCollection<TournamentSeriesRow> SeriesRows { get; } = [];

    // Manage & Remaining modal collections
    public ObservableCollection<string> ActiveTournamentEntrants { get; } = [];
    public ObservableCollection<TournamentEntrantOption> ReplacementEntrants { get; } = [];
    public ObservableCollection<TournamentRemainingRow> RemainingMatchItems { get; } = [];

    public IReadOnlyList<string> MatchTypeOptions { get; } = ["Singles", "Tag Team", "Trios"];

    public IReadOnlyList<string> EliminationSizeOptions { get; } =
    [
        "4 Person / Team Tournament",
        "8 Person / Team Tournament",
        "16 Person / Team Tournament",
        "32 Person / Team Tournament"
    ];

    public IReadOnlyList<string> EliminationDrawOptions { get; } =
    [
        "Draws Cause Eliminations",
        "Draws Advance Both",
        "Draws Cause Rematch"
    ];

    public IReadOnlyList<string> RoundRobinSizeOptions { get; } =
    [
        "3 Person / Side Tournament",
        "4 Person / Side Tournament",
        "5 Person / Side Tournament",
        "6 Person / Side Tournament",
        "8 Person / Side Tournament",
        "10 Person / Side Tournament",
        "12 Person / Side Tournament"
    ];

    public IReadOnlyList<string> WinPointsOptions { get; } =
    [
        "1 Point For A Win",
        "2 Points For A Win",
        "3 Points For A Win"
    ];

    public IReadOnlyList<string> DrawPointsOptions { get; } =
    [
        "0 Points For A Draw",
        "0.5 Points For A Draw",
        "1 Point For A Draw"
    ];

    public IReadOnlyList<string> SeriesFormatOptions { get; } =
    [
        "Best of 7 Series",
        "Best of 5 Series",
        "Best of 3 Series"
    ];

    public IReadOnlyList<string> SeriesDrawOptions { get; } =
    [
        "Draws Do Not Count",
        "Draws Count As Half Point",
        "Draws End Series"
    ];

    public IReadOnlyList<string> SideOptions { get; } = ["To Side A", "To Side B"];

    public OfficeTournamentRecord? SelectedTournament
    {
        get => _selectedTournament;
        set
        {
            if (Set(ref _selectedTournament, value))
            {
                RebuildSelectedTournamentViews();
            }
        }
    }

    public bool HasTournaments => Tournaments.Count > 0;
    public bool HasSelectedTournament => SelectedTournament is not null;
    public bool ShowEmptyState => SelectedTournament is null;
    public bool IsSelectedRoundRobin => SelectedTournament?.Format.Equals("Round Robin", StringComparison.OrdinalIgnoreCase) == true;
    public bool IsSelectedSeries => SelectedTournament?.Format.Contains("Best of", StringComparison.OrdinalIgnoreCase) == true;
    public bool IsSelectedElimination => SelectedTournament is not null && !IsSelectedRoundRobin && !IsSelectedSeries;

    public IReadOnlyList<OfficeTournamentSlotRecord> SelectedTournamentSlots =>
        SelectedTournament?.Slots ?? [];

    public string SelectedTournamentName => SelectedTournament?.Name ?? string.Empty;

    public string SelectedTournamentSubtitle
    {
        get
        {
            if (SelectedTournament is null) return string.Empty;
            if (IsSelectedRoundRobin)
            {
                var size = ShortenSizeLabel(SelectedTournament.SizeLabel, "Round Robin");
                var winPts = ShortenPointsLabel(SelectedTournament.RuleLabel, "Win");
                var drawPts = ShortenPointsLabel(SelectedTournament.SecondaryRuleLabel, "Draw");
                return string.Join("  •  ", new[] { size, winPts, drawPts }.Where(s => !string.IsNullOrWhiteSpace(s)));
            }
            if (IsSelectedSeries)
            {
                return string.Join("  •  ", new[]
                {
                    SelectedTournament.Format,
                    SelectedTournament.MatchType,
                    SelectedTournament.RuleLabel
                }.Where(s => !string.IsNullOrWhiteSpace(s)));
            }
            var elimSize = ShortenSizeLabel(SelectedTournament.SizeLabel, "Elimination Tournament");
            return string.Join("  •  ", new[]
            {
                elimSize,
                SelectedTournament.MatchType,
                SelectedTournament.RuleLabel
            }.Where(s => !string.IsNullOrWhiteSpace(s)));
        }
    }

    public string SelectedTournamentStatusLine
    {
        get
        {
            if (SelectedTournament is null) return string.Empty;
            if (IsSelectedRoundRobin)
            {
                int remaining = CountRemainingRoundRobinMatches(SelectedTournament);
                return remaining > 0
                    ? $"Current Standings  •  {remaining} {(remaining == 1 ? "Match" : "Matches")} Remaining"
                    : "Final Standings  •  Tournament Complete";
            }
            if (IsSelectedElimination)
            {
                var pending = EliminationRows.Where(r => r.IsPending).ToList();
                if (pending.Count == 0)
                    return "Tournament Complete";
                var roundName = PluralizeRoundName(pending[0].RoundLabel);
                return $"Current Round: {roundName} ({pending.Count} {(pending.Count == 1 ? "match" : "matches")} remaining)";
            }
            return string.Empty;
        }
    }

    public string HeaderStatusText => SelectedTournament is not null
        ? $"{SelectedTournament.Name} — {SelectedTournament.SummaryLine}"
        : "No active tournaments selected. Choose an existing format or start a new tournament below.";

    public string SeriesCompetitorAName
    {
        get => _seriesCompetitorAName;
        private set => Set(ref _seriesCompetitorAName, value);
    }

    public string SeriesCompetitorBName
    {
        get => _seriesCompetitorBName;
        private set => Set(ref _seriesCompetitorBName, value);
    }

    public ImageSource? SeriesCompetitorAPortrait
    {
        get => _seriesCompetitorAPortrait;
        private set
        {
            if (Set(ref _seriesCompetitorAPortrait, value))
                OnPropertyChanged(nameof(HasSeriesPortraitA));
        }
    }

    public ImageSource? SeriesCompetitorBPortrait
    {
        get => _seriesCompetitorBPortrait;
        private set
        {
            if (Set(ref _seriesCompetitorBPortrait, value))
                OnPropertyChanged(nameof(HasSeriesPortraitB));
        }
    }

    public bool HasSeriesPortraitA => SeriesCompetitorAPortrait is not null;
    public bool HasSeriesPortraitB => SeriesCompetitorBPortrait is not null;

    public string SeriesScoreText
    {
        get => _seriesScoreText;
        private set => Set(ref _seriesScoreText, value);
    }

    public string SeriesLeadText
    {
        get => _seriesLeadText;
        private set => Set(ref _seriesLeadText, value);
    }

    public TournamentModalKind ActiveModal
    {
        get => _activeModal;
        private set
        {
            if (Set(ref _activeModal, value))
            {
                OnPropertyChanged(nameof(IsAnyModalOpen));
                OnPropertyChanged(nameof(IsEliminationModalOpen));
                OnPropertyChanged(nameof(IsRoundRobinModalOpen));
                OnPropertyChanged(nameof(IsBestOfSevenModalOpen));
                OnPropertyChanged(nameof(IsManageModalOpen));
                OnPropertyChanged(nameof(IsRemainingMatchesModalOpen));
            }
        }
    }

    public bool IsAnyModalOpen => ActiveModal != TournamentModalKind.None;
    public bool IsEliminationModalOpen => ActiveModal == TournamentModalKind.Elimination;
    public bool IsRoundRobinModalOpen => ActiveModal == TournamentModalKind.RoundRobin;
    public bool IsBestOfSevenModalOpen => ActiveModal == TournamentModalKind.BestOfSeven;
    public bool IsManageModalOpen => ActiveModal == TournamentModalKind.Manage;
    public bool IsRemainingMatchesModalOpen => ActiveModal == TournamentModalKind.RemainingMatches;

    public string ManageModalTitle => SelectedTournament is not null
        ? $"You are managing the '{SelectedTournament.Name}' tournament."
        : "Manage Tournament";

    public string ManageEditName
    {
        get => _manageEditName;
        set => Set(ref _manageEditName, value);
    }

    public string? SelectedRemoveEntrant
    {
        get => _selectedRemoveEntrant;
        set => Set(ref _selectedRemoveEntrant, value);
    }

    public string? SelectedReplaceEntrant
    {
        get => _selectedReplaceEntrant;
        set => Set(ref _selectedReplaceEntrant, value);
    }

    public TournamentEntrantOption? SelectedReplacementEntrant
    {
        get => _selectedReplacementEntrant;
        set => Set(ref _selectedReplacementEntrant, value);
    }

    public string ManageStatusMessage
    {
        get => _manageStatusMessage;
        private set => Set(ref _manageStatusMessage, value);
    }

    public string RemainingMatchesIntro => SelectedTournament is not null
        ? $"Below are all the confirmed matches that still remain to be completed in the '{SelectedTournament.Name}' tournament."
        : "Below are all the confirmed matches that still remain to be completed.";

    public string DraftName
    {
        get => _draftName;
        set => Set(ref _draftName, value);
    }

    public string SelectedMatchType
    {
        get => _selectedMatchType;
        set
        {
            if (Set(ref _selectedMatchType, value))
                UsingTeamsPool = !value.Equals("Singles", StringComparison.OrdinalIgnoreCase) && _teams.Count > 0;
        }
    }

    public string SelectedEliminationSize
    {
        get => _selectedEliminationSize;
        set
        {
            if (Set(ref _selectedEliminationSize, value) && ActiveModal == TournamentModalKind.Elimination)
                RebuildDraftSlots();
        }
    }

    public string SelectedEliminationDrawRule
    {
        get => _selectedEliminationDrawRule;
        set => Set(ref _selectedEliminationDrawRule, value);
    }

    public string SelectedRoundRobinSize
    {
        get => _selectedRoundRobinSize;
        set
        {
            if (Set(ref _selectedRoundRobinSize, value) && ActiveModal == TournamentModalKind.RoundRobin)
                RebuildDraftSlots();
        }
    }

    public string SelectedWinPoints
    {
        get => _selectedWinPoints;
        set => Set(ref _selectedWinPoints, value);
    }

    public string SelectedDrawPoints
    {
        get => _selectedDrawPoints;
        set => Set(ref _selectedDrawPoints, value);
    }

    public string SelectedSeriesFormat
    {
        get => _selectedSeriesFormat;
        set
        {
            if (Set(ref _selectedSeriesFormat, value) && ActiveModal == TournamentModalKind.BestOfSeven)
                RebuildDraftSlots();
        }
    }

    public string SelectedSeriesDrawRule
    {
        get => _selectedSeriesDrawRule;
        set => Set(ref _selectedSeriesDrawRule, value);
    }

    public bool UsingTeamsPool
    {
        get => _usingTeamsPool;
        private set
        {
            if (Set(ref _usingTeamsPool, value))
            {
                OnPropertyChanged(nameof(AddEntrantLabel));
                RefreshAvailableEntrants();
            }
        }
    }

    public string AddEntrantLabel => UsingTeamsPool ? "Add Team" : "Add Worker";

    public TournamentEntrantOption? SelectedEntrant
    {
        get => _selectedEntrant;
        set => Set(ref _selectedEntrant, value);
    }

    public string SelectedPositionOption
    {
        get => _selectedPositionOption;
        set => Set(ref _selectedPositionOption, value);
    }

    public string SelectedSideOption
    {
        get => _selectedSideOption;
        set => Set(ref _selectedSideOption, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => Set(ref _statusMessage, value);
    }

    public ICommand CloseCommand { get; }
    public ICommand OpenEliminationCommand { get; }
    public ICommand OpenRoundRobinCommand { get; }
    public ICommand OpenBestOfSevenCommand { get; }
    public ICommand OpenManageCommand { get; }
    public ICommand OpenRemainingMatchesCommand { get; }
    public ICommand CloseModalCommand { get; }
    public ICommand AddEntrantCommand { get; }
    public ICommand SwitchToRosterCommand { get; }
    public ICommand SwitchToTeamsCommand { get; }
    public ICommand CreateTournamentCommand { get; }
    public ICommand ChangeTournamentNameCommand { get; }
    public ICommand RemoveEntrantCommand { get; }
    public ICommand ReplaceEntrantCommand { get; }
    public ICommand DeleteSelectedTournamentCommand { get; }

    public OfficeTournamentsViewModel(
        string? databasePath,
        int companyUid,
        Action close,
        Action<string>? openRosterOrTeams = null,
        string? pictureFolder = null)
    {
        _databasePath = databasePath;
        _companyUid = companyUid;
        _close = close;
        _openRosterOrTeams = openRosterOrTeams;
        _pictureFolder = pictureFolder;

        CloseCommand = new RelayCommand(() => _close());
        OpenEliminationCommand = new RelayCommand(() => OpenCreateModal(TournamentModalKind.Elimination));
        OpenRoundRobinCommand = new RelayCommand(() => OpenCreateModal(TournamentModalKind.RoundRobin));
        OpenBestOfSevenCommand = new RelayCommand(() => OpenCreateModal(TournamentModalKind.BestOfSeven));
        OpenManageCommand = new RelayCommand(OpenManageModal);
        OpenRemainingMatchesCommand = new RelayCommand(OpenRemainingMatchesModal);
        CloseModalCommand = new RelayCommand(() =>
        {
            StatusMessage = string.Empty;
            ManageStatusMessage = string.Empty;
            ActiveModal = TournamentModalKind.None;
        });
        AddEntrantCommand = new RelayCommand(AddSelectedEntrant);
        SwitchToRosterCommand = new RelayCommand(() =>
        {
            UsingTeamsPool = false;
            StatusMessage = string.Empty;
        });
        SwitchToTeamsCommand = new RelayCommand(() =>
        {
            if (_teams.Count == 0)
            {
                StatusMessage = "No active tag teams found for this company.";
                return;
            }
            UsingTeamsPool = true;
            StatusMessage = string.Empty;
        });
        CreateTournamentCommand = new RelayCommand(CreateTournament);
        ChangeTournamentNameCommand = new RelayCommand(ChangeTournamentName);
        RemoveEntrantCommand = new RelayCommand(RemoveSelectedEntrant);
        ReplaceEntrantCommand = new RelayCommand(ReplaceSelectedEntrant);
        DeleteSelectedTournamentCommand = new RelayCommand(DeleteSelectedTournament);

        Reload();
    }

    public void Reload()
    {
        var snapshot = OfficeTournamentsService.LoadTournaments(_databasePath, _companyUid, _pictureFolder);
        _workers = snapshot.Workers;
        _teams = snapshot.Teams;

        var prevId = SelectedTournament?.Id;
        Tournaments.Clear();
        foreach (var t in snapshot.Tournaments)
            Tournaments.Add(t);

        OnPropertyChanged(nameof(HasTournaments));
        var next = prevId is not null
            ? Tournaments.FirstOrDefault(t => t.Id.Equals(prevId, StringComparison.OrdinalIgnoreCase)) ?? Tournaments.FirstOrDefault()
            : Tournaments.FirstOrDefault();

        if (ReferenceEquals(_selectedTournament, next))
            RebuildSelectedTournamentViews();
        else
            SelectedTournament = next;

        RefreshAvailableEntrants();
    }

    private void RebuildSelectedTournamentViews()
    {
        EliminationRows.Clear();
        RoundRobinStandings.Clear();
        SeriesRows.Clear();

        if (SelectedTournament is not null)
        {
            if (IsSelectedRoundRobin)
                BuildRoundRobinStandings(SelectedTournament);
            else if (IsSelectedSeries)
                BuildSeriesView(SelectedTournament);
            else
                BuildEliminationView(SelectedTournament);
        }

        OnPropertyChanged(nameof(HasSelectedTournament));
        OnPropertyChanged(nameof(ShowEmptyState));
        OnPropertyChanged(nameof(IsSelectedElimination));
        OnPropertyChanged(nameof(IsSelectedRoundRobin));
        OnPropertyChanged(nameof(IsSelectedSeries));
        OnPropertyChanged(nameof(ActiveMainBackgroundImage));
        OnPropertyChanged(nameof(SelectedTournamentName));
        OnPropertyChanged(nameof(SelectedTournamentSubtitle));
        OnPropertyChanged(nameof(SelectedTournamentStatusLine));
        OnPropertyChanged(nameof(HeaderStatusText));
        OnPropertyChanged(nameof(SelectedTournamentSlots));
        OnPropertyChanged(nameof(ManageModalTitle));
        OnPropertyChanged(nameof(RemainingMatchesIntro));
    }

    private void BuildEliminationView(OfficeTournamentRecord tournament)
    {
        var defaultRound = DefaultEliminationRoundName(tournament);
        int idx = 1;
        foreach (var slot in tournament.Slots.OrderBy(s => s.Position))
        {
            var round = string.IsNullOrWhiteSpace(slot.RoundName) ? defaultRound : slot.RoundName;
            var sideA = string.IsNullOrWhiteSpace(slot.SideA) ? "Bye" : slot.SideA;
            var sideB = string.IsNullOrWhiteSpace(slot.SideB) ? "Bye" : slot.SideB;
            var competitors = $"{sideA} vs. {sideB}";

            bool hasWinner = !string.IsNullOrWhiteSpace(slot.Winner);
            bool isBye = !hasWinner && (IsPlaceholderEntrant(sideA) || IsPlaceholderEntrant(sideB));
            string statusText = hasWinner
                ? $"{slot.Winner} won"
                : isBye
                    ? "Bye"
                    : string.IsNullOrWhiteSpace(slot.Status) ? "Pending" : slot.Status;
            bool isPending = !hasWinner && !isBye && !statusText.Equals("Completed", StringComparison.OrdinalIgnoreCase);

            EliminationRows.Add(new TournamentEliminationRow(
                slot.Position > 0 ? slot.Position : idx,
                round,
                competitors,
                statusText,
                isPending,
                hasWinner));
            idx++;
        }
    }

    private void BuildRoundRobinStandings(OfficeTournamentRecord tournament)
    {
        double winPts = ParseLeadingDouble(tournament.RuleLabel, 2.0);
        double drawPts = ParseLeadingDouble(tournament.SecondaryRuleLabel, 1.0);

        var entrants = ExtractActiveEntrantNames(tournament, includeEliminated: true);
        var stats = entrants.ToDictionary(
            name => name,
            name => (Played: 0, Won: 0, Drawn: 0, Lost: 0, Points: 0.0),
            StringComparer.OrdinalIgnoreCase);

        foreach (var slot in tournament.Slots)
        {
            if (IsPlaceholderEntrant(slot.SideA) || IsPlaceholderEntrant(slot.SideB))
                continue;
            if (!stats.ContainsKey(slot.SideA))
                stats[slot.SideA] = (0, 0, 0, 0, 0.0);
            if (!stats.ContainsKey(slot.SideB))
                stats[slot.SideB] = (0, 0, 0, 0, 0.0);

            bool isDraw = slot.Status.Equals("Draw", StringComparison.OrdinalIgnoreCase)
                || slot.Winner.Equals("Draw", StringComparison.OrdinalIgnoreCase);
            bool hasWinner = !isDraw && !string.IsNullOrWhiteSpace(slot.Winner);
            if (!isDraw && !hasWinner) continue;

            var a = stats[slot.SideA];
            var b = stats[slot.SideB];
            if (isDraw)
            {
                stats[slot.SideA] = (a.Played + 1, a.Won, a.Drawn + 1, a.Lost, a.Points + drawPts);
                stats[slot.SideB] = (b.Played + 1, b.Won, b.Drawn + 1, b.Lost, b.Points + drawPts);
            }
            else if (slot.Winner.Equals(slot.SideA, StringComparison.OrdinalIgnoreCase))
            {
                stats[slot.SideA] = (a.Played + 1, a.Won + 1, a.Drawn, a.Lost, a.Points + winPts);
                stats[slot.SideB] = (b.Played + 1, b.Won, b.Drawn, b.Lost + 1, b.Points);
            }
            else if (slot.Winner.Equals(slot.SideB, StringComparison.OrdinalIgnoreCase))
            {
                stats[slot.SideA] = (a.Played + 1, a.Won, a.Drawn, a.Lost + 1, a.Points);
                stats[slot.SideB] = (b.Played + 1, b.Won + 1, b.Drawn, b.Lost, b.Points + winPts);
            }
        }

        var ordered = stats
            .OrderByDescending(kvp => kvp.Value.Points)
            .ThenByDescending(kvp => kvp.Value.Won - kvp.Value.Lost)
            .ThenByDescending(kvp => kvp.Value.Won)
            .ThenBy(kvp => kvp.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();

        int rank = 1;
        foreach (var entry in ordered)
        {
            var s = entry.Value;
            int diff = s.Won - s.Lost;
            string diffText = diff > 0 ? $"+{diff}" : diff.ToString(CultureInfo.InvariantCulture);
            string ptsText = Math.Abs(s.Points - Math.Round(s.Points)) < 0.01
                ? ((int)Math.Round(s.Points)).ToString(CultureInfo.InvariantCulture)
                : s.Points.ToString("0.#", CultureInfo.InvariantCulture);

            RoundRobinStandings.Add(new TournamentRoundRobinRow(
                $"{rank}.",
                entry.Key,
                s.Played,
                s.Won,
                s.Drawn,
                s.Lost,
                ptsText,
                diffText,
                IsFirstPlace: rank == 1,
                IsLeader: rank <= 2 && s.Points > 0));
            rank++;
        }
    }

    private void BuildSeriesView(OfficeTournamentRecord tournament)
    {
        int totalMatches = tournament.Format.Contains('5') ? 5 : tournament.Format.Contains('3') ? 3 : 7;
        int winsNeeded = (totalMatches / 2) + 1;

        var firstSlot = tournament.Slots.OrderBy(s => s.Position).FirstOrDefault();
        var compA = !string.IsNullOrWhiteSpace(firstSlot?.SideA) && !IsPlaceholderEntrant(firstSlot.SideA)
            ? firstSlot.SideA
            : "Competitor A";
        var compB = !string.IsNullOrWhiteSpace(firstSlot?.SideB) && !IsPlaceholderEntrant(firstSlot.SideB)
            ? firstSlot.SideB
            : "Competitor B";

        SeriesCompetitorAName = compA;
        SeriesCompetitorBName = compB;
        SeriesCompetitorAPortrait = FindEntrantPortrait(compA);
        SeriesCompetitorBPortrait = FindEntrantPortrait(compB);

        var slotsByPos = tournament.Slots.ToDictionary(s => s.Position, s => s);
        int scoreA = 0;
        int scoreB = 0;
        int playedCount = 0;

        for (int i = 1; i <= totalMatches; i++)
        {
            if (slotsByPos.TryGetValue(i, out var slot) && !string.IsNullOrWhiteSpace(slot.Winner))
            {
                playedCount++;
                if (slot.Winner.Equals(compA, StringComparison.OrdinalIgnoreCase)) scoreA++;
                else if (slot.Winner.Equals(compB, StringComparison.OrdinalIgnoreCase)) scoreB++;
            }
        }

        int minTotalMatches = Math.Min(totalMatches, playedCount + Math.Max(0, winsNeeded - Math.Max(scoreA, scoreB)));
        int runA = 0;
        int runB = 0;

        for (int i = 1; i <= totalMatches; i++)
        {
            slotsByPos.TryGetValue(i, out var slot);
            bool completed = slot is not null && (!string.IsNullOrWhiteSpace(slot.Winner) || !string.IsNullOrWhiteSpace(slot.ResultText));
            if (completed && slot is not null)
            {
                if (slot.Winner.Equals(compA, StringComparison.OrdinalIgnoreCase)) runA++;
                else if (slot.Winner.Equals(compB, StringComparison.OrdinalIgnoreCase)) runB++;

                string loser = slot.Winner.Equals(compA, StringComparison.OrdinalIgnoreCase) ? compB : compA;
                string result = !string.IsNullOrWhiteSpace(slot.ResultText)
                    ? slot.ResultText
                    : $"{slot.Winner} def. {loser}";
                string dateEvent = !string.IsNullOrWhiteSpace(slot.EventDate) ? slot.EventDate : "Completed";
                string rating = !string.IsNullOrWhiteSpace(slot.Rating) ? slot.Rating : "—";

                SeriesRows.Add(new TournamentSeriesRow(
                    $"Match {i}",
                    dateEvent,
                    result,
                    rating,
                    $"{runA} - {runB}",
                    IsCompleted: true));
            }
            else
            {
                bool isIfNecessary = scoreA >= winsNeeded || scoreB >= winsNeeded || i > minTotalMatches;
                SeriesRows.Add(new TournamentSeriesRow(
                    $"Match {i}",
                    isIfNecessary ? "TBD (if necessary)" : "TBD",
                    $"{compA} vs. {compB}",
                    "—",
                    "—",
                    IsCompleted: false));
            }
        }

        SeriesScoreText = $"{scoreA}  -  {scoreB}";
        int remaining = Math.Max(0, totalMatches - playedCount);
        if (scoreA >= winsNeeded)
            SeriesLeadText = $"{ShortSurname(compA)} wins series {scoreA}-{scoreB}";
        else if (scoreB >= winsNeeded)
            SeriesLeadText = $"{ShortSurname(compB)} wins series {scoreB}-{scoreA}";
        else if (scoreA > scoreB)
            SeriesLeadText = $"{ShortSurname(compA)} leads {scoreA}-{scoreB} ({remaining} {(remaining == 1 ? "match" : "matches")} remaining)";
        else if (scoreB > scoreA)
            SeriesLeadText = $"{ShortSurname(compB)} leads {scoreB}-{scoreA} ({remaining} {(remaining == 1 ? "match" : "matches")} remaining)";
        else if (playedCount > 0)
            SeriesLeadText = $"Series tied {scoreA}-{scoreB} ({remaining} {(remaining == 1 ? "match" : "matches")} remaining)";
        else
            SeriesLeadText = $"Series starts at 0-0 ({totalMatches} matches scheduled)";
    }

    private ImageSource? FindEntrantPortrait(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        return _workers.FirstOrDefault(w => w.Name.Equals(name, StringComparison.OrdinalIgnoreCase))?.Portrait
            ?? _teams.FirstOrDefault(t => t.Name.Equals(name, StringComparison.OrdinalIgnoreCase))?.Portrait;
    }

    private void OpenCreateModal(TournamentModalKind kind)
    {
        StatusMessage = string.Empty;
        DraftName = string.Empty;
        SelectedMatchType = "Singles";
        UsingTeamsPool = false;
        SelectedSideOption = "To Side A";
        ActiveModal = kind;
        RebuildDraftSlots();
        RefreshAvailableEntrants();
    }

    private void OpenManageModal()
    {
        if (SelectedTournament is null) return;
        ManageStatusMessage = string.Empty;
        ManageEditName = SelectedTournament.Name;
        RefreshManageCollections();
        OnPropertyChanged(nameof(ManageModalTitle));
        ActiveModal = TournamentModalKind.Manage;
    }

    private void RefreshManageCollections()
    {
        ActiveTournamentEntrants.Clear();
        ReplacementEntrants.Clear();
        if (SelectedTournament is null) return;

        var activeNames = ExtractActiveEntrantNames(SelectedTournament, includeEliminated: false);
        foreach (var n in activeNames)
            ActiveTournamentEntrants.Add(n);

        var inTournament = new HashSet<string>(ExtractActiveEntrantNames(SelectedTournament, includeEliminated: true), StringComparer.OrdinalIgnoreCase);
        bool useTeams = !SelectedTournament.MatchType.Equals("Singles", StringComparison.OrdinalIgnoreCase) && _teams.Count > 0;
        var pool = useTeams ? _teams : _workers;
        foreach (var option in pool)
        {
            if (!inTournament.Contains(option.Name))
                ReplacementEntrants.Add(option);
        }

        SelectedRemoveEntrant = ActiveTournamentEntrants.FirstOrDefault();
        SelectedReplaceEntrant = ActiveTournamentEntrants.FirstOrDefault();
        SelectedReplacementEntrant = ReplacementEntrants.FirstOrDefault();
    }

    private void OpenRemainingMatchesModal()
    {
        if (SelectedTournament is null) return;
        RemainingMatchItems.Clear();

        if (IsSelectedRoundRobin)
        {
            var entrants = ExtractActiveEntrantNames(SelectedTournament, includeEliminated: true);
            var playedPairs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in SelectedTournament.Slots)
            {
                if (!IsPlaceholderEntrant(s.SideA) && !IsPlaceholderEntrant(s.SideB)
                    && (!string.IsNullOrWhiteSpace(s.Winner) || s.Status.Equals("Draw", StringComparison.OrdinalIgnoreCase)))
                {
                    playedPairs.Add(MakePairKey(s.SideA, s.SideB));
                }
            }

            var remainingPairs = new List<string>();
            for (int i = 0; i < entrants.Count; i++)
            {
                for (int j = i + 1; j < entrants.Count; j++)
                {
                    if (!playedPairs.Contains(MakePairKey(entrants[i], entrants[j])))
                        remainingPairs.Add($"{entrants[i]} vs. {entrants[j]}");
                }
            }

            if (remainingPairs.Count > 0)
            {
                RemainingMatchItems.Add(new TournamentRemainingRow("--- Round Robin Matches", IsHeader: true));
                foreach (var m in remainingPairs)
                    RemainingMatchItems.Add(new TournamentRemainingRow(m, IsHeader: false));
            }
        }
        else if (IsSelectedSeries)
        {
            var unplayed = SeriesRows.Where(r => !r.IsCompleted).ToList();
            if (unplayed.Count > 0)
            {
                RemainingMatchItems.Add(new TournamentRemainingRow($"--- {SelectedTournament.Format}", IsHeader: true));
                foreach (var row in unplayed)
                    RemainingMatchItems.Add(new TournamentRemainingRow($"{row.MatchLabel}: {row.ResultText}", IsHeader: false));
            }
        }
        else
        {
            var defaultRound = DefaultEliminationRoundName(SelectedTournament);
            var groups = SelectedTournament.Slots
                .OrderBy(s => s.Position)
                .Where(s => string.IsNullOrWhiteSpace(s.Winner)
                    && !IsPlaceholderEntrant(s.SideA)
                    && !IsPlaceholderEntrant(s.SideB))
                .GroupBy(s => PluralizeRoundName(string.IsNullOrWhiteSpace(s.RoundName) ? defaultRound : s.RoundName));

            foreach (var group in groups)
            {
                RemainingMatchItems.Add(new TournamentRemainingRow($"--- {group.Key}", IsHeader: true));
                foreach (var slot in group)
                    RemainingMatchItems.Add(new TournamentRemainingRow($"{slot.SideA} vs. {slot.SideB}", IsHeader: false));
            }
        }

        if (RemainingMatchItems.Count == 0)
            RemainingMatchItems.Add(new TournamentRemainingRow("No confirmed matches remain to be completed.", IsHeader: false));

        OnPropertyChanged(nameof(RemainingMatchesIntro));
        ActiveModal = TournamentModalKind.RemainingMatches;
    }

    private void ChangeTournamentName()
    {
        if (SelectedTournament is null) return;
        var trimmed = ManageEditName.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            ManageStatusMessage = "Enter a valid tournament name.";
            return;
        }

        SelectedTournament.Name = trimmed;
        OfficeTournamentsService.SaveTournament(_databasePath, _companyUid, SelectedTournament);
        Reload();
        OnPropertyChanged(nameof(ManageModalTitle));
        ManageStatusMessage = $"Tournament renamed to '{trimmed}'.";
    }

    private void RemoveSelectedEntrant()
    {
        if (SelectedTournament is null || string.IsNullOrWhiteSpace(SelectedRemoveEntrant))
        {
            ManageStatusMessage = "Select a worker to remove.";
            return;
        }

        var target = SelectedRemoveEntrant;
        if (IsSelectedRoundRobin)
        {
            SelectedTournament.Slots.RemoveAll(s =>
                s.SideA.Equals(target, StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(s.SideB));
            foreach (var slot in SelectedTournament.Slots)
            {
                if (!string.IsNullOrWhiteSpace(slot.Winner)) continue;
                if (slot.SideA.Equals(target, StringComparison.OrdinalIgnoreCase) && !IsPlaceholderEntrant(slot.SideB))
                {
                    slot.Winner = slot.SideB;
                    slot.Status = "Forfeit";
                }
                else if (slot.SideB.Equals(target, StringComparison.OrdinalIgnoreCase) && !IsPlaceholderEntrant(slot.SideA))
                {
                    slot.Winner = slot.SideA;
                    slot.Status = "Forfeit";
                }
            }
        }
        else
        {
            foreach (var slot in SelectedTournament.Slots)
            {
                if (!string.IsNullOrWhiteSpace(slot.Winner)) continue;
                if (slot.SideA.Equals(target, StringComparison.OrdinalIgnoreCase))
                {
                    slot.SideA = "Bye";
                    if (!IsPlaceholderEntrant(slot.SideB))
                    {
                        slot.Winner = slot.SideB;
                        slot.Status = "Bye (Forfeit)";
                        slot.ResultText = $"{slot.SideB} advances by forfeit";
                    }
                }
                else if (slot.SideB.Equals(target, StringComparison.OrdinalIgnoreCase))
                {
                    slot.SideB = "Bye";
                    if (!IsPlaceholderEntrant(slot.SideA))
                    {
                        slot.Winner = slot.SideA;
                        slot.Status = "Bye (Forfeit)";
                        slot.ResultText = $"{slot.SideA} advances by forfeit";
                    }
                }
            }
        }

        OfficeTournamentsService.SaveTournament(_databasePath, _companyUid, SelectedTournament);
        Reload();
        RefreshManageCollections();
        ManageStatusMessage = $"Removed {target} from the tournament.";
    }

    private void ReplaceSelectedEntrant()
    {
        if (SelectedTournament is null || string.IsNullOrWhiteSpace(SelectedReplaceEntrant) || SelectedReplacementEntrant is null)
        {
            ManageStatusMessage = "Select both a current entrant and a replacement.";
            return;
        }

        var oldName = SelectedReplaceEntrant;
        var newName = SelectedReplacementEntrant.Name;

        foreach (var slot in SelectedTournament.Slots)
        {
            if (!string.IsNullOrWhiteSpace(slot.Winner)) continue;
            if (slot.SideA.Equals(oldName, StringComparison.OrdinalIgnoreCase))
                slot.SideA = newName;
            if (slot.SideB.Equals(oldName, StringComparison.OrdinalIgnoreCase))
                slot.SideB = newName;
        }

        OfficeTournamentsService.SaveTournament(_databasePath, _companyUid, SelectedTournament);
        Reload();
        RefreshManageCollections();
        ManageStatusMessage = $"Replaced {oldName} with {newName}.";
    }

    private void RefreshAvailableEntrants()
    {
        var source = UsingTeamsPool ? _teams : _workers;
        AvailableEntrants.Clear();
        foreach (var item in source)
            AvailableEntrants.Add(item);
        SelectedEntrant = AvailableEntrants.FirstOrDefault();
    }

    private void RebuildDraftSlots()
    {
        DraftSlots.Clear();
        PositionOptions.Clear();

        if (ActiveModal == TournamentModalKind.Elimination)
        {
            int count = ParseLeadingInt(SelectedEliminationSize, 4);
            int matches = Math.Max(2, count / 2);
            for (int i = 1; i <= matches; i++)
            {
                DraftSlots.Add(new TournamentDraftSlot(i, "Bye", "Bye", "Pending", isSingleEntrant: false));
                PositionOptions.Add($"To Position {i}");
            }
        }
        else if (ActiveModal == TournamentModalKind.RoundRobin)
        {
            int count = ParseLeadingInt(SelectedRoundRobinSize, 3);
            for (int i = 1; i <= count; i++)
            {
                DraftSlots.Add(new TournamentDraftSlot(i, "Awaiting selection", "", "Pending", isSingleEntrant: true));
                PositionOptions.Add($"To Position {i}");
            }
        }
        else if (ActiveModal == TournamentModalKind.BestOfSeven)
        {
            int matches = SelectedSeriesFormat.Contains('5') ? 5 : SelectedSeriesFormat.Contains('3') ? 3 : 7;
            for (int i = 1; i <= matches; i++)
            {
                DraftSlots.Add(new TournamentDraftSlot(
                    i,
                    "Awaiting selection",
                    "Awaiting selection",
                    i == 1 ? "Pending" : "Scheduled",
                    isSingleEntrant: false));
            }
        }

        SelectedPositionOption = PositionOptions.FirstOrDefault() ?? "To Position 1";
    }

    private void AddSelectedEntrant()
    {
        if (SelectedEntrant is null)
        {
            StatusMessage = "Select a worker or team to add.";
            return;
        }

        StatusMessage = string.Empty;
        var name = SelectedEntrant.Name;

        if (ActiveModal == TournamentModalKind.Elimination)
        {
            int pos = ParseTrailingInt(SelectedPositionOption, 1);
            var slot = DraftSlots.FirstOrDefault(s => s.Position == pos);
            if (slot is null) return;

            if (SelectedSideOption.EndsWith("B", StringComparison.OrdinalIgnoreCase))
            {
                slot.SideB = name;
                SelectedSideOption = "To Side A";
                if (pos < DraftSlots.Count)
                    SelectedPositionOption = $"To Position {pos + 1}";
            }
            else
            {
                slot.SideA = name;
                SelectedSideOption = "To Side B";
            }
        }
        else if (ActiveModal == TournamentModalKind.RoundRobin)
        {
            int pos = ParseTrailingInt(SelectedPositionOption, 1);
            var slot = DraftSlots.FirstOrDefault(s => s.Position == pos);
            if (slot is null) return;
            slot.SideA = name;
            if (pos < DraftSlots.Count)
                SelectedPositionOption = $"To Position {pos + 1}";
        }
        else if (ActiveModal == TournamentModalKind.BestOfSeven)
        {
            var firstMatch = DraftSlots.FirstOrDefault();
            if (firstMatch is null) return;
            if (SelectedSideOption.EndsWith("B", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var s in DraftSlots) s.SideB = name;
                SelectedSideOption = "To Side A";
            }
            else
            {
                foreach (var s in DraftSlots) s.SideA = name;
                SelectedSideOption = "To Side B";
            }
        }
    }

    private void CreateTournament()
    {
        var name = DraftName.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            name = ActiveModal switch
            {
                TournamentModalKind.Elimination => $"{SelectedEliminationSize} ({SelectedMatchType})",
                TournamentModalKind.RoundRobin => $"{SelectedRoundRobinSize} ({SelectedMatchType})",
                TournamentModalKind.BestOfSeven => $"{SelectedSeriesFormat} ({SelectedMatchType})",
                _ => "Tournament"
            };
        }

        string defaultRound = ActiveModal == TournamentModalKind.Elimination
            ? RoundNameFromMatchCount(DraftSlots.Count)
            : string.Empty;

        var record = new OfficeTournamentRecord
        {
            Id = Guid.NewGuid().ToString("N"),
            CompanyUid = _companyUid,
            Name = name,
            Format = ActiveModal switch
            {
                TournamentModalKind.Elimination => "Elimination",
                TournamentModalKind.RoundRobin => "Round Robin",
                TournamentModalKind.BestOfSeven => SelectedSeriesFormat,
                _ => "Elimination"
            },
            SizeLabel = ActiveModal switch
            {
                TournamentModalKind.Elimination => SelectedEliminationSize,
                TournamentModalKind.RoundRobin => SelectedRoundRobinSize,
                TournamentModalKind.BestOfSeven => SelectedSeriesFormat,
                _ => string.Empty
            },
            MatchType = SelectedMatchType,
            RuleLabel = ActiveModal switch
            {
                TournamentModalKind.Elimination => SelectedEliminationDrawRule,
                TournamentModalKind.RoundRobin => SelectedWinPoints,
                TournamentModalKind.BestOfSeven => SelectedSeriesDrawRule,
                _ => string.Empty
            },
            SecondaryRuleLabel = ActiveModal == TournamentModalKind.RoundRobin ? SelectedDrawPoints : string.Empty,
            CreatedDate = DateTime.Now.ToString("yyyy-MM-dd"),
            IsActive = true,
            Slots = DraftSlots.Select(s => new OfficeTournamentSlotRecord
            {
                Position = s.Position,
                SideA = s.SideA,
                SideB = s.SideB,
                Status = s.Status,
                RoundName = defaultRound
            }).ToList()
        };

        OfficeTournamentsService.SaveTournament(_databasePath, _companyUid, record);
        ActiveModal = TournamentModalKind.None;
        Reload();
        SelectedTournament = Tournaments.FirstOrDefault(t => t.Id == record.Id) ?? Tournaments.FirstOrDefault();
    }

    private void DeleteSelectedTournament()
    {
        if (SelectedTournament is null) return;
        OfficeTournamentsService.DeleteTournament(_databasePath, _companyUid, SelectedTournament.Id);
        ActiveModal = TournamentModalKind.None;
        Reload();
    }

    private static List<string> ExtractActiveEntrantNames(OfficeTournamentRecord tournament, bool includeEliminated)
    {
        var names = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var eliminated = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!includeEliminated && tournament.Format.Equals("Elimination", StringComparison.OrdinalIgnoreCase))
        {
            foreach (var s in tournament.Slots)
            {
                if (string.IsNullOrWhiteSpace(s.Winner)) continue;
                if (!IsPlaceholderEntrant(s.SideA) && !s.SideA.Equals(s.Winner, StringComparison.OrdinalIgnoreCase))
                    eliminated.Add(s.SideA);
                if (!IsPlaceholderEntrant(s.SideB) && !s.SideB.Equals(s.Winner, StringComparison.OrdinalIgnoreCase))
                    eliminated.Add(s.SideB);
            }
        }

        foreach (var slot in tournament.Slots)
        {
            if (!IsPlaceholderEntrant(slot.SideA) && !eliminated.Contains(slot.SideA) && seen.Add(slot.SideA))
                names.Add(slot.SideA);
            if (!IsPlaceholderEntrant(slot.SideB) && !eliminated.Contains(slot.SideB) && seen.Add(slot.SideB))
                names.Add(slot.SideB);
        }

        return names;
    }

    private static int CountRemainingRoundRobinMatches(OfficeTournamentRecord tournament)
    {
        var entrants = ExtractActiveEntrantNames(tournament, includeEliminated: true);
        int totalPairs = entrants.Count * (entrants.Count - 1) / 2;
        int played = tournament.Slots.Count(s =>
            !IsPlaceholderEntrant(s.SideA) && !IsPlaceholderEntrant(s.SideB)
            && (!string.IsNullOrWhiteSpace(s.Winner) || s.Status.Equals("Draw", StringComparison.OrdinalIgnoreCase)));
        return Math.Max(0, totalPairs - played);
    }

    private static bool IsPlaceholderEntrant(string? name) =>
        string.IsNullOrWhiteSpace(name)
        || name.Equals("Bye", StringComparison.OrdinalIgnoreCase)
        || name.Equals("Awaiting selection", StringComparison.OrdinalIgnoreCase)
        || name.Equals("TBD", StringComparison.OrdinalIgnoreCase);

    private static string DefaultEliminationRoundName(OfficeTournamentRecord tournament)
    {
        int size = ParseLeadingInt(tournament.SizeLabel, tournament.Slots.Count * 2);
        return RoundNameFromMatchCount(Math.Max(1, size / 2));
    }

    private static string RoundNameFromMatchCount(int matches) => matches switch
    {
        1 => "Final",
        2 => "Semi-Final",
        4 => "Quarter-Final",
        8 => "Round of 16",
        16 => "Round of 32",
        _ => "Round 1"
    };

    private static string PluralizeRoundName(string round) => round switch
    {
        "Final" => "Finals",
        "Semi-Final" => "Semi-Finals",
        "Quarter-Final" => "Quarter-Finals",
        _ => round
    };

    private static string ShortenSizeLabel(string label, string suffix)
    {
        int n = ParseLeadingInt(label, 0);
        return n > 0 ? $"{n} Person {suffix}" : label;
    }

    private static string ShortenPointsLabel(string label, string kind)
    {
        if (string.IsNullOrWhiteSpace(label)) return string.Empty;
        double n = ParseLeadingDouble(label, -1);
        if (n < 0) return label;
        string numText = Math.Abs(n - Math.Round(n)) < 0.01
            ? ((int)Math.Round(n)).ToString(CultureInfo.InvariantCulture)
            : n.ToString("0.#", CultureInfo.InvariantCulture);
        string unit = Math.Abs(n - 1.0) < 0.01 ? "Pt" : "Pts";
        return $"{numText} {unit} {kind}";
    }

    private static string ShortSurname(string fullName)
    {
        var parts = (fullName ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > 0 ? parts[^1] : fullName ?? string.Empty;
    }

    private static string MakePairKey(string a, string b) =>
        string.Compare(a, b, StringComparison.OrdinalIgnoreCase) <= 0 ? $"{a}|{b}" : $"{b}|{a}";

    private static int ParseLeadingInt(string text, int fallback)
    {
        var token = (text ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return int.TryParse(token, out var value) ? value : fallback;
    }

    private static double ParseLeadingDouble(string text, double fallback)
    {
        var token = (text ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : fallback;
    }

    private static int ParseTrailingInt(string text, int fallback)
    {
        var token = (text ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
        return int.TryParse(token, out var value) ? value : fallback;
    }
}

public sealed class OfficeTournamentsDesignData
{
    public ImageSource? BackgroundImage => SkinAssets.OfficeTournamentsBackground;
    public ImageSource? ActiveMainBackgroundImage => SkinAssets.OfficeTournamentsElimBackground ?? SkinAssets.OfficeTournamentsBackground;
    public ImageSource? EliminationBackgroundImage => SkinAssets.TournamentEliminationBackground;
    public ImageSource? RoundRobinBackgroundImage => SkinAssets.TournamentRoundRobinBackground;
    public ImageSource? BestOfSevenBackgroundImage => SkinAssets.TournamentBestOfSevenBackground;
    public ImageSource? ManageBackgroundImage => SkinAssets.OfficeTournamentsManageBackground;
    public ImageSource? RemainingBackgroundImage => SkinAssets.OfficeTournamentsRemainingBackground;

    public string HeaderStatusText => "King of Kings 2026 — Elimination • Singles • 8 Person / Team Tournament";
    public string SelectedTournamentName => "King of Kings 2026";
    public string SelectedTournamentSubtitle => "8 Person Elimination Tournament  •  Singles  •  Draws Cause Eliminations";
    public string SelectedTournamentStatusLine => "Current Round: Quarter-Finals (4 matches remaining)";
    public bool HasTournaments => true;
    public bool HasSelectedTournament => true;
    public bool ShowEmptyState => false;
    public bool IsSelectedElimination => true;
    public bool IsSelectedRoundRobin => false;
    public bool IsSelectedSeries => false;
    public bool IsAnyModalOpen => false;
    public bool IsEliminationModalOpen => false;
    public bool IsRoundRobinModalOpen => false;
    public bool IsBestOfSevenModalOpen => false;
    public bool IsManageModalOpen => false;
    public bool IsRemainingMatchesModalOpen => false;

    public string SeriesCompetitorAName => "Aaron Knight";
    public string SeriesCompetitorBName => "Kristopher Kash";
    public string SeriesScoreText => "2  -  1";
    public string SeriesLeadText => "Knight leads 2-1 (4 matches remaining)";
    public string ManageModalTitle => "You are managing the 'King of Kings 2026' tournament.";
    public string ManageEditName => "King of Kings 2026";
    public string RemainingMatchesIntro => "Below are all the confirmed matches that still remain to be completed in the 'King of Kings 2026' tournament.";

    public IReadOnlyList<OfficeTournamentRecord> Tournaments { get; } =
    [
        new OfficeTournamentRecord { Name = "King of Kings 2026", Format = "Elimination" },
        new OfficeTournamentRecord { Name = "Round Robin Classic 2026", Format = "Round Robin" },
        new OfficeTournamentRecord { Name = "Proving Ground Series", Format = "Best of 7 Series" }
    ];

    public IReadOnlyList<TournamentEliminationRow> EliminationRows { get; } =
    [
        new(1, "Quarter-Final", "Aaron Knight vs. Kristopher Kash", "Pending", true, false),
        new(2, "Quarter-Final", "Jayden Cole vs. Derek Callahan", "Pending", true, false),
        new(3, "Quarter-Final", "Azul Fenix vs. Luka Laradeo", "Pending", true, false),
        new(4, "Quarter-Final", "Malachi King vs. Travis Hayes", "Pending", true, false)
    ];

    public IReadOnlyList<TournamentRoundRobinRow> RoundRobinStandings { get; } =
    [
        new("1.", "Aaron Knight", 3, 3, 0, 0, "6", "+3", true, true),
        new("2.", "Jayden Cole", 3, 2, 1, 0, "5", "+2", false, true),
        new("3.", "Derek Callahan", 3, 2, 0, 1, "4", "+1", false, false)
    ];

    public IReadOnlyList<TournamentSeriesRow> SeriesRows { get; } =
    [
        new("Match 1", "Jun 04 • DNA Collision #42", "Aaron Knight def. Kristopher Kash (14:18)", "76", "1 - 0", true),
        new("Match 2", "Jun 18 • DNA Collision #44", "Kristopher Kash def. Aaron Knight (16:04)", "79", "1 - 1", true),
        new("Match 3", "Jul 02 • DNA Summer Clash", "Aaron Knight def. Kristopher Kash (18:22)", "82", "2 - 1", true),
        new("Match 4", "TBD", "Aaron Knight vs. Kristopher Kash", "—", "—", false)
    ];

    public IReadOnlyList<TournamentRemainingRow> RemainingMatchItems { get; } =
    [
        new("--- Semi Finals", true),
        new("Aiden Viiperii vs. AJ Cassidy", false),
        new("Aleksander Skyberg vs. Alexander Andersen", false)
    ];
}