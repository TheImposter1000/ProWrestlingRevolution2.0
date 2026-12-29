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
    public string CategoryDescription => ""; // No approved category description supplied by the existing service.
    public IReadOnlyList<CreativeEntry> Entries => SelectedCategory?.Workers.Select((w, i) =>
        new CreativeEntry(i + 1, w.Name, w.Subtitle + (string.IsNullOrWhiteSpace(w.MetricLabel) ? "" : " • " + w.MetricLabel), w.Portrait)).ToArray() ?? [];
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
            new("Franchise Players", FranchisePlayers),
            new("Next Big Things", NextBigThings),
            new("Hot Prospects", HotProspects),
            new("Talk the Talk", TalkTheTalk),
            new("Show Stoppers", ShowStoppers),
            new("Ring Generals", RingGenerals),
            new("Time Decline", TimeDecline),
            new("Hidden Gems", HiddenGems)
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
    public IReadOnlyList<CreativeMeetingWorkerItem> FranchisePlayers { get; } = [new(1, "Aaron Andrews", "36 yrs • Pop 88", "SQ 92", null)];
    public IReadOnlyList<CreativeMeetingWorkerItem> NextBigThings { get; } = [new(2, "Travis Hayes", "26 yrs • Rising Star", "SQ 86", null)];
    public IReadOnlyList<CreativeMeetingWorkerItem> HotProspects { get; } = [new(3, "Ty Gentry", "22 yrs • Prospect", "BAS 79", null)];
    public IReadOnlyList<CreativeMeetingWorkerItem> TalkTheTalk { get; } = [new(4, "Brock Larkin", "Mic 91 • Cha 90", "MIC 91", null)];
    public IReadOnlyList<CreativeMeetingWorkerItem> ShowStoppers { get; } = [new(5, "Paloma Ashford", "Sell 88 • Flash 85", "SEL 88", null)];
    public IReadOnlyList<CreativeMeetingWorkerItem> RingGenerals { get; } = [new(6, "Alaric Steele", "Psy 94 • Bas 91", "PSY 94", null)];
    public IReadOnlyList<CreativeMeetingWorkerItem> TimeDecline { get; } = [new(7, "Graham Whitaker", "46 yrs • Veteran", "AGE 46", null)];
    public IReadOnlyList<CreativeMeetingWorkerItem> HiddenGems { get; } = [new(8, "Caleb Hale", "Pop 49 • Underpushed", "PSY 83", null)];
    public IReadOnlyList<OfficeCreativeViewModel.CreativeCategory> Categories =>
    [
        new("Franchise Players", FranchisePlayers), new("Next Big Things", NextBigThings),
        new("Hot Prospects", HotProspects), new("Talk the Talk", TalkTheTalk),
        new("Show Stoppers", ShowStoppers), new("Ring Generals", RingGenerals),
        new("Time Decline", TimeDecline), new("Hidden Gems", HiddenGems)
    ];
    public OfficeCreativeViewModel.CreativeCategory? SelectedCategory { get; set; }
    public OfficeCreativeDesignData() => SelectedCategory = Categories[0];
    public string CategoryDescription => "";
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
        public string ButtonLabel => $"{Brand.Name} ({Brand.RosterCount})";
        public string AssignLabel => $"ASSIGN TO {Brand.Name}";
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
    public string SelectedBrandHeader => SelectedBrand is null ? "ASSIGNED ROSTER" : SelectedBrand.Name + " — ASSIGNED ROSTER";
    public string AssignedPanelHeading => $"ASSIGNED TO {SelectedBrand?.Name ?? "BRAND"} ({AssignedWorkers.Count})";
    public IReadOnlyList<BrandRosterWorker> AssignedWorkers => SelectedBrand is null ? Array.Empty<BrandRosterWorker>() : (SortMode == "Name" ? FilteredWorkers.OrderBy(w => w.Name) : FilteredWorkers.OrderByDescending(w => w.Popularity).ThenBy(w => w.Name)).ToArray();
    public bool HasSelectedWorker => SelectedWorker is not null;
    public string SelectedWorkerName => SelectedWorker?.Name ?? "";
    public string SelectedWorkerSubtitle => SelectedWorker is null ? "" : $"{SelectedWorker.Perception} • {SelectedWorker.Alignment} • {SelectedWorker.BrandName}";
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
        _selectedWorker = Workers.FirstOrDefault(w => w.ContractUid == workerUid);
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
        new(1, 1, "Aaron Andrews", 1, "Red Brand", "Face", "a major star", 88, null),
        new(2, 2, "Travis Hayes", 2, "Gold Brand", "Heel", "a star", 76, null)
    ];
    public string StatusMessage => "Select a worker to move between brands.";
    public IReadOnlyList<OfficeBrandSplitViewModel.BrandButton> BrandButtons => Brands
        .Select((b,i) => new OfficeBrandSplitViewModel.BrandButton(b, i == 0, FilteredWorkers.Count(w => w.BrandSlot == b.SlotIndex && w.IsMajorStar))).ToArray();
    public bool IsBrandSplitActive => Brands.Count > 0;
    public string ActiveButtonText => "BRAND SPLIT: ACTIVE";
    public string SplitStatusText => "Active";
    public string ActiveBrandsHeading => $"ACTIVE BRANDS ({Brands.Count})";
    public IReadOnlyList<BrandRosterWorker> UnassignedWorkers => FilteredWorkers.Where(w => w.BrandSlot == 0).ToArray();
    public int UnassignedCount => UnassignedWorkers.Count;
    public string UnassignedButtonText => $"UNASSIGNED ROSTER ({UnassignedCount})";
    public string UnassignedPanelHeading => $"UNASSIGNED WORKERS ({UnassignedCount})";
    public string SelectedBrandHeader => Brands[0].Name + " — ASSIGNED ROSTER";
    public IReadOnlyList<BrandRosterWorker> AssignedWorkers => FilteredWorkers.Where(w => w.BrandSlot == Brands[0].SlotIndex).ToArray();
    public string AssignedPanelHeading => $"ASSIGNED TO {Brands[0].Name} ({AssignedWorkers.Count})";
    public BrandRosterWorker? SelectedWorker { get; set; }
    public bool HasSelectedWorker => SelectedWorker is not null;
    public string SelectedWorkerName => SelectedWorker?.Name ?? "";
    public string SelectedWorkerSubtitle => SelectedWorker?.Perception ?? "";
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
    private readonly ChemistrySnapshot _snapshot;
    private string _selectedCategory = "All";
    private string _searchText = string.Empty;

    public ImageSource? BackgroundImage => SkinAssets.OfficeChemistryBackground;
    public string CompanyName => _snapshot.CompanyName;
    public IReadOnlyList<string> Categories { get; }

    public record ChemistryTab(string Key, string Label);
    public IReadOnlyList<ChemistryTab> Tabs => Categories.Select(c => new ChemistryTab(c,c)).ToArray();
    public string SelectedType { get => SelectedCategory; set => SelectedCategory = value; }
    public IReadOnlyList<string> QualityOptions => new[] { "All" }.Concat(PWR.Editor.DatabaseClassificationCatalog.ChemistryLevel.Select(o => o.Label)).ToArray();
    public IReadOnlyList<string> WorkerOptions => new[] { "All" }.Concat(_snapshot.Entries.SelectMany(e => new[] { e.Worker1Name, e.Worker2Name }).Distinct().OrderBy(n => n)).ToArray();
    public string[] SortOptions => ["Participants", "Type", "Quality"];
    private string _quality = "All", _worker = "All", _sort = "Participants";
    public string SelectedQuality { get => _quality; set { if (Set(ref _quality,value)) Refresh(); } }
    public string SelectedWorker { get => _worker; set { if (Set(ref _worker,value)) Refresh(); } }
    public string SelectedSort { get => _sort; set { if (Set(ref _sort,value)) Refresh(); } }
    private ChemistryEntry? _selectedEntry;
    public ChemistryEntry? SelectedEntry { get => _selectedEntry; set => Set(ref _selectedEntry,value); }
    public string TableHeader => $"ROSTER CHEMISTRY ({FilteredEntries.Count})";
    public bool HasNoEntries => FilteredEntries.Count == 0;
    public ICommand SearchCommand { get; }
    public ICommand ResetCommand { get; }
    private void Refresh() { OnPropertyChanged(nameof(FilteredEntries)); OnPropertyChanged(nameof(TableHeader)); OnPropertyChanged(nameof(HasNoEntries)); }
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

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (Set(ref _searchText, value ?? string.Empty))
                Refresh();
        }
    }

    public IReadOnlyList<ChemistryEntry> FilteredEntries =>
        _snapshot.Entries
            .Where(e => SelectedCategory == "All" || e.Category.Equals(SelectedCategory, StringComparison.OrdinalIgnoreCase))
            .Where(e => string.IsNullOrWhiteSpace(SearchText)
                        || e.Worker1Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase)
                        || e.Worker2Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase) || e.Note.Contains(SearchText, StringComparison.OrdinalIgnoreCase))
            .Where(e => SelectedQuality == "All" || e.RatingLabel == SelectedQuality)
            .Where(e => SelectedWorker == "All" || e.Worker1Name == SelectedWorker || e.Worker2Name == SelectedWorker)
            .OrderBy(e => SelectedSort == "Type" ? e.Category : SelectedSort == "Quality" ? e.RatingLabel : e.Worker1Name)
            .ThenBy(e => e.Worker2Name).ToList();

    public ICommand CloseCommand { get; }

    public OfficeChemistryViewModel(string? databasePath, int companyUid, Action close)
        : this(databasePath, companyUid, null, close)
    {
    }

    public OfficeChemistryViewModel(string? databasePath, int companyUid, string? pictureFolder, Action close)
    {
        _snapshot = OfficeCreativeService.LoadChemistry(databasePath, companyUid);
        var cats = new List<string> { "All" };
        cats.AddRange(PWR.Editor.DatabaseClassificationCatalog.ChemistryType.Select(o => o.Label));
        Categories = cats;
        SearchCommand = new RelayCommand(Refresh);
        ResetCommand = new RelayCommand(() => { SelectedCategory = "All"; OnPropertyChanged(nameof(SelectedType)); SelectedQuality = "All"; SelectedWorker = "All"; SelectedSort = "Participants"; SearchText = ""; Refresh(); });
        CloseCommand = new RelayCommand(close);
    }
}

public class OfficeChemistryDesignData
{
    public ImageSource? BackgroundImage => SkinAssets.OfficeChemistryBackground;
    public string CompanyName => "Crownline Pro Wrestling";
    public IReadOnlyList<string> Categories { get; } = ["All", "Opponents", "Tag Team", "Manager"];
    public string SelectedCategory => "All";
    public IReadOnlyList<ChemistryEntry> FilteredEntries { get; } =
    [
        new(1, "Alaric Steele", 2, "Caleb Hale", "Opponents", "Great Chemistry", true),
        new(3, "Brock Larkin", 4, "Nolan Briggs", "Tag Team", "Excellent Experience", true)
    ];
    public IReadOnlyList<OfficeChemistryViewModel.ChemistryTab> Tabs => Categories.Select(c => new OfficeChemistryViewModel.ChemistryTab(c,c)).ToArray();
    public string SelectedType { get; set; } = "All";
    public string[] QualityOptions => ["All"];
    public string[] WorkerOptions => ["All"];
    public string[] SortOptions => ["Participants"];
    public string SelectedQuality { get; set; } = "All";
    public string SelectedWorker { get; set; } = "All";
    public string SelectedSort { get; set; } = "Participants";
    public string SearchText { get; set; } = "";
    public ChemistryEntry? SelectedEntry { get; set; }
    public bool HasNoEntries => FilteredEntries.Count == 0;
    public string TableHeader => $"ROSTER CHEMISTRY ({FilteredEntries.Count})";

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
    public string IntroParagraph => $"{CompanyName} {RoleName}";
    public string CurrentStatusParagraph => HasActiveAssignment ? ActiveName : "";
    public string RemoveButtonLabel => $"REMOVE {RoleName.ToUpperInvariant()}";
    public string ReplaceButtonLabel => $"ASSIGN {RoleName.ToUpperInvariant()}";
    public string PotentialBanner => $"POTENTIAL {RoleName.ToUpperInvariant()}";
    public string EvaluationHeading => SelectedCandidate?.Name ?? "";
    public string EvaluationSummary => SelectedCandidate?.FanPerceptionText ?? "";
    public IReadOnlyList<BookingTeamDynamic> EvaluationLines => [];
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
    public string RemoveButtonLabel => "REMOVE FIGUREHEAD";
    public string ReplaceButtonLabel => "ASSIGN FIGUREHEAD";
    public string PotentialBanner => "POTENTIAL FIGUREHEAD";
    public string EvaluationHeading => SelectedCandidate.Name;
    public string EvaluationSummary => "";
    public IReadOnlyList<BookingTeamDynamic> EvaluationLines => [];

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
        set => Set(ref _selectedWorker, value);
    }

    public IReadOnlyList<OfficeRosterWorkerItem> FilteredWorkers =>
        _snapshot.Workers
            .Where(w => SelectedBrand == "All Brands" || w.BrandName.Equals(SelectedBrand, StringComparison.OrdinalIgnoreCase))
            .Where(w => SelectedAlignment == "All" || w.Alignment.Equals(SelectedAlignment, StringComparison.OrdinalIgnoreCase))
            .Where(w => string.IsNullOrWhiteSpace(SearchText) || w.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase))
            .ToList();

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
    public ICommand ActionNoticeCommand => OfficeBindingCommands.Unavailable;
    public ICommand HandleTurnCommand => OfficeBindingCommands.Unavailable;

    private void SelectTab(string? tab)
    {
        if (tab is not ("CompanyStatus" or "Skills" or "Popularity" or "Attributes" or "Contract" or "RecentNews")) return;
        _activeTab = tab;
        foreach (var property in new[] { nameof(IsCompanyStatusTab), nameof(IsSkillsTab), nameof(IsPopularityTab),
            nameof(IsAttributesTab), nameof(IsContractTab), nameof(IsRecentNewsTab) }) OnPropertyChanged(property);
    }

    public OfficeRosterViewModel(string? databasePath, int companyUid, string? pictureFolder, Action close, IReadOnlyList<InsiderStory>? news = null)
    {
        _databasePath = databasePath;
        _companyUid = companyUid;
        _pictureFolder = pictureFolder;
        _snapshot = OfficeCreativeService.LoadRoster(databasePath, companyUid, pictureFolder, news);
        SelectTabCommand = new ParameterRelayCommand<string>(SelectTab);
        OverviewCommand = new RelayCommand(() => SelectTab("CompanyStatus"));
        SearchCommand = new RelayCommand(() =>
        {
            OnPropertyChanged(nameof(FilteredWorkers));
            if (!FilteredWorkers.Contains(SelectedWorker!)) SelectedWorker = FilteredWorkers.FirstOrDefault();
        });
        _selectedWorker = _snapshot.Workers.FirstOrDefault();

        CloseCommand = new RelayCommand(close);
        ToggleAlignmentCommand = OfficeBindingCommands.Unavailable;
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