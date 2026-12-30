using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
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
    public ImageSource? ActivePortrait => _showHeir ? _snapshot.HeirPortrait : _snapshot.FigureheadPortrait;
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

    public string SelectedContractTypeSummary =>
        FindContractField("Contract Type", "Type") is { Length: > 0 } t ? t
        : SelectedWorker?.EmploymentStatusText is { Length: > 0 } e ? e : "Contracted";

    public string SelectedContractPaySummary
    {
        get
        {
            var raw = FindContractField("Wage", "Monthly Pay", "Pay", "Salary", "Appearance Fee");
            if (string.IsNullOrWhiteSpace(raw)) return "—";
            var formatted = FormatCurrencyValue(raw);
            var payType = FindContractField("Pay Type");
            if (payType.Equals("Monthly", StringComparison.OrdinalIgnoreCase))
                return $"{formatted} / month";
            if (payType.Contains("Appearance", StringComparison.OrdinalIgnoreCase) || payType.Contains("Show", StringComparison.OrdinalIgnoreCase))
                return $"{formatted} / show";
            return formatted;
        }
    }

    public IReadOnlyList<OfficeRosterField> SelectedContractDetailsDisplay =>
        SelectedWorker?.ContractDetails.Select(f =>
        {
            var val = f.Value;
            if (IsCurrencyField(f.Label))
                val = FormatCurrencyValue(val);
            else if (val.EndsWith(" 00:00:00", StringComparison.Ordinal))
                val = val[..^9];
            return new OfficeRosterField(f.Label, val);
        }).ToList() ?? [];

    private static bool IsCurrencyField(string label) =>
        label.Contains("Wage", StringComparison.OrdinalIgnoreCase)
        || label.Contains("Salary", StringComparison.OrdinalIgnoreCase)
        || label.Contains("Pay", StringComparison.OrdinalIgnoreCase) && !label.Contains("Type", StringComparison.OrdinalIgnoreCase)
        || label.Contains("Downside", StringComparison.OrdinalIgnoreCase)
        || label.Contains("Bonus", StringComparison.OrdinalIgnoreCase)
        || label.Contains("Fee", StringComparison.OrdinalIgnoreCase);

    private static string FormatCurrencyValue(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "—";
        var cleaned = raw.Replace("$", "").Replace(",", "").Trim();
        return decimal.TryParse(cleaned, out var amount)
            ? amount.ToString("$#,##0", System.Globalization.CultureInfo.InvariantCulture)
            : raw;
    }

    public string SelectedContractExpirySummary =>
        FindContractField("Expires", "Expiry", "Contract Expiry", "End Date", "Expiry Date") is { Length: > 0 } d ? d : "—";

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
            nameof(SelectedContractTypeSummary), nameof(SelectedContractPaySummary), nameof(SelectedContractExpirySummary), nameof(SelectedContractDetailsDisplay),
            nameof(SelectedHealthSummary), nameof(SelectedFatigueText), nameof(SelectedCurrentInjuriesText)
        })
        {
            OnPropertyChanged(prop);
        }
    }

    private string FindContractField(params string[] labels)
    {
        var details = SelectedWorker?.ContractDetails;
        if (details is null || details.Count == 0) return "";
        foreach (var wanted in labels)
        {
            var match = details.FirstOrDefault(f => f.Label.Equals(wanted, StringComparison.OrdinalIgnoreCase)
                || f.Label.Contains(wanted, StringComparison.OrdinalIgnoreCase));
            if (match is not null && !string.IsNullOrWhiteSpace(match.Value))
                return match.Value;
        }
        return "";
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

    public OfficeRosterViewModel(string? databasePath, int companyUid, string? pictureFolder, Action close, IReadOnlyList<InsiderStory>? news = null)
    {
        _databasePath = databasePath;
        _companyUid = companyUid;
        _pictureFolder = pictureFolder;
        _news = news;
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
        ActionNoticeCommand = new ParameterRelayCommand<string>(ShowActionNotice);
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
    public string Perception { get; init; } = "Unimportant";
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

    public override string ToString() => $"{Name} ({Alignment}, {Perception})";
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
                new() { WorkerUid = 0, Name = "None", Alignment = "", Perception = "" }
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
                    Perception = p.Perception,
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
                Perception = w.Perception,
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
                            WorkerUid = 1, Name = "Aaron Knight", Alignment = "Heel", Perception = "Star",
                            Role = "Major Role", SuccessLabel = "Fairly Poor", JoinedDateText = "Saturday 25 June 2022"
                        },
                        new StorylineParticipantItem
                        {
                            WorkerUid = 2, Name = "Kristopher Kash", Alignment = "Face", Perception = "Star",
                            Role = "Major Role", SuccessLabel = "Good", JoinedDateText = "Saturday 25 June 2022"
                        }
                    }
                }
            ],
            [
                new StorylineParticipantItem { WorkerUid = 1, Name = "Aaron Knight", Alignment = "Heel", Perception = "Star" },
                new StorylineParticipantItem { WorkerUid = 2, Name = "Kristopher Kash", Alignment = "Face", Perception = "Star" }
            ])
    {
    }
}