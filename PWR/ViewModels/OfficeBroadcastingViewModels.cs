using PWR.Editor;
using PWR.Services;
using PWR.Views;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;

namespace PWR.ViewModels;

// =============================================================================
// SHARED COVERAGE TIER BRUSH HELPER
// =============================================================================

internal static class CoverageBrushHelper
{
    private static readonly SolidColorBrush BrushBlue = Freeze(0x60, 0xB4, 0xFF);    // Enormous / Huge
    private static readonly SolidColorBrush BrushGreen = Freeze(0x4A, 0xDE, 0x80);   // Very Big / Big / Medium
    private static readonly SolidColorBrush BrushYellow = Freeze(0xFA, 0xCC, 0x15);  // Small
    private static readonly SolidColorBrush BrushOrange = Freeze(0xFB, 0x92, 0x3C);  // Very Small / Tiny
    private static readonly SolidColorBrush BrushRed = Freeze(0xEF, 0x44, 0x44);     // None

    private static SolidColorBrush Freeze(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    public static Brush ForSizeCode(int sizeCode) => sizeCode switch
    {
        >= 7 => BrushBlue,
        >= 4 => BrushGreen,
        3 => BrushYellow,
        1 or 2 => BrushOrange,
        _ => BrushRed
    };
}

// =============================================================================
// 1. COMMENTARY (ANNOUNCERS) VIEWMODEL
// =============================================================================

public class OfficeCommentaryViewModel : ViewModelBase
{
    private static readonly CommentaryWorkerOption NoneOption = new(0, "None", 0, 0, true, null, string.Empty);

    private readonly string? _databasePath;
    private readonly int _companyUid;
    private readonly string? _pictureFolder;
    private readonly Action? _close;
    private readonly Action? _openChemistry;

    private CommentarySnapshot _snapshot;
    private CommentaryAssignment? _selectedTarget;
    private bool _onlyShowCommentators;
    private CommentaryWorkerOption? _slot1Worker;
    private CommentaryWorkerOption? _slot2Worker;
    private CommentaryWorkerOption? _slot3Worker;

    public ImageSource? BackgroundImage => SkinAssets.OfficeAnnouncersBackground;

    public ObservableCollection<CommentaryAssignment> Targets { get; } = [];
    public ObservableCollection<CommentaryWorkerOption> AvailableWorkers { get; } = [];

    public CommentaryAssignment? SelectedTarget
    {
        get => _selectedTarget;
        set
        {
            if (Set(ref _selectedTarget, value))
                ApplySelectedTarget();
        }
    }

    public bool OnlyShowCommentators
    {
        get => _onlyShowCommentators;
        set
        {
            if (Set(ref _onlyShowCommentators, value))
                RebuildAvailableWorkers();
        }
    }

    public CommentaryWorkerOption? Slot1Worker
    {
        get => _slot1Worker;
        set
        {
            if (Set(ref _slot1Worker, value))
                RaiseSlotProperties(1);
        }
    }

    public CommentaryWorkerOption? Slot2Worker
    {
        get => _slot2Worker;
        set
        {
            if (Set(ref _slot2Worker, value))
                RaiseSlotProperties(2);
        }
    }

    public CommentaryWorkerOption? Slot3Worker
    {
        get => _slot3Worker;
        set
        {
            if (Set(ref _slot3Worker, value))
                RaiseSlotProperties(3);
        }
    }

    // Slot 1 display helpers
    public bool HasSlot1 => Slot1Worker is { IsNone: false };
    public ImageSource? Slot1Portrait => HasSlot1 ? (Slot1Worker!.Portrait ?? SkinAssets.NoPicture) : null;
    public string Slot1PlayByPlayText => HasSlot1 ? Slot1Worker!.PlayByPlay.ToString() : string.Empty;
    public string Slot1ColourText => HasSlot1 ? Slot1Worker!.Colour.ToString() : string.Empty;

    // Slot 2 display helpers
    public bool HasSlot2 => Slot2Worker is { IsNone: false };
    public ImageSource? Slot2Portrait => HasSlot2 ? (Slot2Worker!.Portrait ?? SkinAssets.NoPicture) : null;
    public string Slot2PlayByPlayText => HasSlot2 ? Slot2Worker!.PlayByPlay.ToString() : string.Empty;
    public string Slot2ColourText => HasSlot2 ? Slot2Worker!.Colour.ToString() : string.Empty;

    // Slot 3 display helpers
    public bool HasSlot3 => Slot3Worker is { IsNone: false };
    public ImageSource? Slot3Portrait => HasSlot3 ? (Slot3Worker!.Portrait ?? SkinAssets.NoPicture) : null;
    public string Slot3PlayByPlayText => HasSlot3 ? Slot3Worker!.PlayByPlay.ToString() : string.Empty;
    public string Slot3ColourText => HasSlot3 ? Slot3Worker!.Colour.ToString() : string.Empty;

    public string ExperienceLineText => BuildExperienceLine();
    public Brush ExperienceLineBrush => BuildExperienceBrush();

    public ICommand CloseCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand ChemistryCommand { get; }
    public ICommand ViewSlot1ProfileCommand { get; }
    public ICommand ViewSlot2ProfileCommand { get; }
    public ICommand ViewSlot3ProfileCommand { get; }

    public OfficeCommentaryViewModel(
        string? databasePath,
        int companyUid,
        string? pictureFolder,
        Action? close = null,
        Action? openChemistry = null)
    {
        _databasePath = databasePath;
        _companyUid = companyUid;
        _pictureFolder = pictureFolder;
        _close = close;
        _openChemistry = openChemistry;

        CloseCommand = new RelayCommand(() => _close?.Invoke());
        SaveCommand = new RelayCommand(SaveCurrentTarget);
        ChemistryCommand = new RelayCommand(() => _openChemistry?.Invoke());
        ViewSlot1ProfileCommand = new RelayCommand(() => ShowProfile(Slot1Worker));
        ViewSlot2ProfileCommand = new RelayCommand(() => ShowProfile(Slot2Worker));
        ViewSlot3ProfileCommand = new RelayCommand(() => ShowProfile(Slot3Worker));

        _snapshot = OfficeBroadcastingService.LoadCommentary(_databasePath, _companyUid, _pictureFolder);
        PopulateFromSnapshot();
    }

    protected OfficeCommentaryViewModel(CommentarySnapshot designSnapshot)
    {
        _snapshot = designSnapshot;
        CloseCommand = OfficeBindingCommands.Unavailable;
        SaveCommand = OfficeBindingCommands.Unavailable;
        ChemistryCommand = OfficeBindingCommands.Unavailable;
        ViewSlot1ProfileCommand = OfficeBindingCommands.Unavailable;
        ViewSlot2ProfileCommand = OfficeBindingCommands.Unavailable;
        ViewSlot3ProfileCommand = OfficeBindingCommands.Unavailable;
        PopulateFromSnapshot();
    }

    private void PopulateFromSnapshot()
    {
        Targets.Clear();
        foreach (var t in _snapshot.Targets)
            Targets.Add(t);

        RebuildAvailableWorkers();
        SelectedTarget = Targets.FirstOrDefault();
    }

    private void RebuildAvailableWorkers()
    {
        var prev1 = Slot1Worker?.WorkerUid ?? 0;
        var prev2 = Slot2Worker?.WorkerUid ?? 0;
        var prev3 = Slot3Worker?.WorkerUid ?? 0;

        AvailableWorkers.Clear();
        AvailableWorkers.Add(NoneOption);
        var source = OnlyShowCommentators
            ? _snapshot.RosterWorkers.Where(w => w.IsCommentatorRole)
            : _snapshot.RosterWorkers;

        foreach (var w in source)
            AvailableWorkers.Add(w);

        // Keep currently assigned workers selectable even if filter is toggled
        foreach (var uid in new[] { prev1, prev2, prev3 }.Where(id => id > 0))
        {
            if (AvailableWorkers.All(w => w.WorkerUid != uid))
            {
                var found = _snapshot.RosterWorkers.FirstOrDefault(w => w.WorkerUid == uid);
                if (found is not null) AvailableWorkers.Add(found);
            }
        }

        _slot1Worker = ResolveOption(prev1);
        _slot2Worker = ResolveOption(prev2);
        _slot3Worker = ResolveOption(prev3);
        RaiseAllSlotProperties();
    }

    private void ApplySelectedTarget()
    {
        if (SelectedTarget is null)
        {
            Slot1Worker = NoneOption;
            Slot2Worker = NoneOption;
            Slot3Worker = NoneOption;
            return;
        }

        _slot1Worker = ResolveOption(SelectedTarget.Slot1Uid);
        _slot2Worker = ResolveOption(SelectedTarget.Slot2Uid);
        _slot3Worker = ResolveOption(SelectedTarget.Slot3Uid);
        RaiseAllSlotProperties();
    }

    private CommentaryWorkerOption ResolveOption(int workerUid)
    {
        if (workerUid <= 0) return NoneOption;
        return AvailableWorkers.FirstOrDefault(w => w.WorkerUid == workerUid)
            ?? _snapshot.RosterWorkers.FirstOrDefault(w => w.WorkerUid == workerUid)
            ?? NoneOption;
    }

    private void RaiseSlotProperties(int slot)
    {
        if (slot == 1)
        {
            OnPropertyChanged(nameof(HasSlot1));
            OnPropertyChanged(nameof(Slot1Portrait));
            OnPropertyChanged(nameof(Slot1PlayByPlayText));
            OnPropertyChanged(nameof(Slot1ColourText));
        }
        else if (slot == 2)
        {
            OnPropertyChanged(nameof(HasSlot2));
            OnPropertyChanged(nameof(Slot2Portrait));
            OnPropertyChanged(nameof(Slot2PlayByPlayText));
            OnPropertyChanged(nameof(Slot2ColourText));
        }
        else
        {
            OnPropertyChanged(nameof(HasSlot3));
            OnPropertyChanged(nameof(Slot3Portrait));
            OnPropertyChanged(nameof(Slot3PlayByPlayText));
            OnPropertyChanged(nameof(Slot3ColourText));
        }

        OnPropertyChanged(nameof(ExperienceLineText));
        OnPropertyChanged(nameof(ExperienceLineBrush));
    }

    private void RaiseAllSlotProperties()
    {
        OnPropertyChanged(nameof(Slot1Worker));
        OnPropertyChanged(nameof(Slot2Worker));
        OnPropertyChanged(nameof(Slot3Worker));
        RaiseSlotProperties(1);
        RaiseSlotProperties(2);
        RaiseSlotProperties(3);
    }

    private void SaveCurrentTarget()
    {
        if (SelectedTarget is null) return;

        var activeIds = new[] { Slot1Worker?.WorkerUid ?? 0, Slot2Worker?.WorkerUid ?? 0, Slot3Worker?.WorkerUid ?? 0 }
            .Where(id => id > 0)
            .ToList();
        if (activeIds.Count != activeIds.Distinct().Count())
        {
            PwrMessageBox.ShowError("You cannot assign the same worker to more than one commentary slot.", "Commentary Team");
            return;
        }

        var updated = SelectedTarget with
        {
            Slot1Uid = Slot1Worker?.WorkerUid ?? 0,
            Slot2Uid = Slot2Worker?.WorkerUid ?? 0,
            Slot3Uid = Slot3Worker?.WorkerUid ?? 0
        };

        OfficeBroadcastingService.SaveCommentary(_databasePath, _companyUid, updated);

        var idx = Targets.IndexOf(SelectedTarget);
        if (idx >= 0)
        {
            Targets[idx] = updated;
            _selectedTarget = updated;
            OnPropertyChanged(nameof(SelectedTarget));
        }

        PwrMessageBox.ShowMessage($"Commentary team saved for {updated.TargetLabel}.", "Commentary Team");
    }

    private static void ShowProfile(CommentaryWorkerOption? worker)
    {
        if (worker is null || worker.IsNone) return;
        PwrMessageBox.ShowMessage(worker.ProfileSummary, worker.Name);
    }

    private string BuildExperienceLine()
    {
        var active = new[] { Slot1Worker, Slot2Worker, Slot3Worker }
            .Where(w => w is { IsNone: false })
            .Cast<CommentaryWorkerOption>()
            .ToList();

        if (active.Count == 0)
            return "No commentary team is currently assigned.";
        if (active.Count == 1)
            return $"{active[0].Name} is working solo in the booth.";

        // Evaluate every pair against tblCommentaryExperience
        var pairScores = new List<int>();
        var anyFound = false;
        for (var i = 0; i < active.Count; i++)
        {
            for (var j = i + 1; j < active.Count; j++)
            {
                var exp = _snapshot.ExperienceLinks.FirstOrDefault(e =>
                    (e.Worker1Uid == active[i].WorkerUid && e.Worker2Uid == active[j].WorkerUid) ||
                    (e.Worker1Uid == active[j].WorkerUid && e.Worker2Uid == active[i].WorkerUid));
                if (exp is not null && exp.LevelCode > 0)
                {
                    anyFound = true;
                    pairScores.Add(exp.LevelCode);
                }
                else
                {
                    pairScores.Add(0);
                }
            }
        }

        if (!anyFound)
            return "This line-up has no experience together.";

        var avgCode = Math.Clamp((int)Math.Round(pairScores.Average()), 1, 4);
        return avgCode switch
        {
            4 => "This line-up has excellent experience together.",
            3 => "This line-up has adequate experience together.",
            2 => "This line-up has low experience together.",
            _ => "This line-up has very low experience together."
        };
    }

    private Brush BuildExperienceBrush()
    {
        var text = ExperienceLineText;
        if (text.Contains("no experience", StringComparison.OrdinalIgnoreCase) || text.Contains("No commentary", StringComparison.OrdinalIgnoreCase))
            return new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44));
        if (text.Contains("very low", StringComparison.OrdinalIgnoreCase))
            return new SolidColorBrush(Color.FromRgb(0xFB, 0x92, 0x3C));
        if (text.Contains("low experience", StringComparison.OrdinalIgnoreCase) || text.Contains("solo", StringComparison.OrdinalIgnoreCase))
            return new SolidColorBrush(Color.FromRgb(0xFA, 0xCC, 0x15));
        return new SolidColorBrush(Color.FromRgb(0x4A, 0xDE, 0x80));
    }
}

public sealed class OfficeCommentaryDesignData : OfficeCommentaryViewModel
{
    public OfficeCommentaryDesignData() : base(new CommentarySnapshot(
        "DNA Wrestling",
        "DNA",
        [new("EVENTS", "Events", 1, 2, 0, 92)],
        [
            new(1, "Matthew Griffiths", 98, 92, true, SkinAssets.NoPicture, "Matthew Griffiths"),
            new(2, "Daniel Fairbanks", 86, 95, true, SkinAssets.NoPicture, "Daniel Fairbanks")
        ],
        [],
        [new(1, 2, 4, "Excellent")]))
    {
    }
}

// =============================================================================
// 2. BROADCASTING VIEWMODEL
// =============================================================================

public sealed record BroadcastListEntry(
    string DisplayText,
    bool IsHeader,
    BroadcastDealRecord? Deal,
    BroadcasterInfo? Broadcaster);

public sealed record BroadcasterCoverageDisplayRow(
    string RegionName,
    string SizeLabel,
    Brush SizeBrush);

public class OfficeBroadcastingViewModel : ViewModelBase
{
    private readonly string? _databasePath;
    private readonly int _companyUid;
    private readonly string? _pictureFolder;
    private readonly Action? _close;
    private readonly Action? _openCoverage;

    private BroadcastingSnapshot _snapshot;
    private bool _isViewingAllBroadcasters;
    private BroadcastListEntry? _selectedEntry;
    private bool _isNegotiateModalOpen;

    // Negotiation modal fields
    private string _draftDealTarget = "Events";
    private string _draftTimeSlot = "On Demand";
    private int _draftLengthMonths = 12;
    private int _draftRevenueShare = 40;
    private bool _draftRetainsOwnRights = true;

    public ImageSource? BackgroundImage => SkinAssets.OfficeBroadcastingBackground;
    public ImageSource? PopupBackgroundImage => SkinAssets.GenericPopup760x520Background;

    public ObservableCollection<BroadcastListEntry> ListEntries { get; } = [];
    public ObservableCollection<BroadcasterCoverageDisplayRow> SelectedCoverageRows { get; } = [];
    public ObservableCollection<string> DealTargetOptions { get; } = [];
    public IReadOnlyList<string> TimeSlotOptions { get; } =
        DatabaseClassificationCatalog.BroadcastTimeSlot.Select(o => o.Label).ToArray();
    public IReadOnlyList<int> LengthMonthOptions { get; } = [6, 12, 18, 24, 36];

    public bool IsViewingAllBroadcasters
    {
        get => _isViewingAllBroadcasters;
        set
        {
            if (Set(ref _isViewingAllBroadcasters, value))
            {
                OnPropertyChanged(nameof(LeftPanelHeading));
                OnPropertyChanged(nameof(ToggleDirectoryButtonText));
                RebuildList();
            }
        }
    }

    public string LeftPanelHeading => IsViewingAllBroadcasters ? "ALL BROADCASTERS" : "CURRENT DEALS";
    public string ToggleDirectoryButtonText => IsViewingAllBroadcasters ? "VIEW CURRENT DEALS" : "VIEW ALL BROADCASTERS";

    public BroadcastListEntry? SelectedEntry
    {
        get => _selectedEntry;
        set
        {
            if (value is { IsHeader: true }) return;
            if (Set(ref _selectedEntry, value))
                RefreshSelectedDetails();
        }
    }

    public BroadcasterInfo? ActiveBroadcaster => SelectedEntry?.Deal?.Broadcaster ?? SelectedEntry?.Broadcaster;
    public BroadcastDealRecord? ActiveDeal => SelectedEntry?.Deal;
    public bool HasSelection => ActiveBroadcaster is not null;
    public bool HasActiveDeal => ActiveDeal is not null;

    public string BroadcasterHeaderTitle => ActiveBroadcaster?.HeaderSubtitle ?? "No Broadcaster Selected";
    public ImageSource? BroadcasterLogo => ActiveBroadcaster?.Logo ?? SkinAssets.Placeholder;
    public string BroadcasterFoundedText => ActiveBroadcaster?.FoundedText ?? string.Empty;
    public string BroadcasterStyleText => ActiveBroadcaster is not null ? $"Broadcast style: {ActiveBroadcaster.Style}" : string.Empty;
    public string BroadcasterStanceText => ActiveBroadcaster is not null ? $"{ActiveBroadcaster.WrestlingStance} wrestling" : string.Empty;
    public string BroadcasterRiskText => ActiveBroadcaster is not null ? $"{ActiveBroadcaster.RiskLevel} risk" : string.Empty;

    public bool CanNegotiate => ActiveBroadcaster is not null && PassesRequirements(ActiveBroadcaster);
    public string NegotiationSummaryText => BuildNegotiationSummary();

    // Current Deal Details column
    public string DealForLine => ActiveDeal is null ? string.Empty : ActiveDeal.IsForEvents ? "...Is for events" : $"...Is for {ActiveDeal.ShowName}";
    public string DealSlotLine => ActiveDeal is null ? string.Empty : $"...to be shown {ActiveDeal.TimeSlot.ToLowerInvariant()}";
    public string DealExpiryLine => ActiveDeal is null ? string.Empty : $"...It expires on {ActiveDeal.ExpiryDateText}";
    public string DealEpisodeLimitLine => ActiveDeal is null ? string.Empty : $"...{ActiveDeal.EpisodeLimitText}";
    public string DealMinQualityValue => ActiveDeal is null ? string.Empty : ActiveDeal.MinQuality.ToString();
    public string DealRevenueText => ActiveDeal is null ? string.Empty : $"{ActiveDeal.RevenueSharePercent}% of the revenue generated from this deal is going to {_snapshot.CompanyInitials}.";
    public string DealOwnRightsText => ActiveDeal is null
        ? string.Empty
        : ActiveDeal.RetainsOwnPlatformRights
            ? $"{_snapshot.CompanyInitials} have retained the right to show footage on their own broadcasting platforms."
            : $"{_snapshot.CompanyInitials} do not hold own-platform footage rights under this agreement.";
    public string NoDealPlaceholderText => HasSelection && !HasActiveDeal
        ? $"{_snapshot.CompanyInitials} do not currently hold an active deal with {ActiveBroadcaster!.Name}. Use NEGOTIATE to propose an agreement."
        : string.Empty;

    // Negotiation modal state
    public bool IsNegotiateModalOpen { get => _isNegotiateModalOpen; set => Set(ref _isNegotiateModalOpen, value); }
    public string DraftDealTarget { get => _draftDealTarget; set => Set(ref _draftDealTarget, value); }
    public string DraftTimeSlot { get => _draftTimeSlot; set => Set(ref _draftTimeSlot, value); }
    public int DraftLengthMonths { get => _draftLengthMonths; set => Set(ref _draftLengthMonths, value); }
    public int DraftRevenueShare { get => _draftRevenueShare; set => Set(ref _draftRevenueShare, value); }
    public bool DraftRetainsOwnRights { get => _draftRetainsOwnRights; set => Set(ref _draftRetainsOwnRights, value); }

    public ICommand CloseCommand { get; }
    public ICommand OpenCoverageCommand { get; }
    public ICommand ToggleAllBroadcastersCommand { get; }
    public ICommand OpenNegotiateCommand { get; }
    public ICommand CloseNegotiateCommand { get; }
    public ICommand ConfirmNegotiateCommand { get; }
    public ICommand CancelDealCommand { get; }
    public ICommand HelpCommand { get; }

    public OfficeBroadcastingViewModel(
        string? databasePath,
        int companyUid,
        string? pictureFolder,
        Action? close = null,
        Action? openCoverage = null)
    {
        _databasePath = databasePath;
        _companyUid = companyUid;
        _pictureFolder = pictureFolder;
        _close = close;
        _openCoverage = openCoverage;

        CloseCommand = new RelayCommand(() => _close?.Invoke());
        OpenCoverageCommand = new RelayCommand(() => _openCoverage?.Invoke());
        ToggleAllBroadcastersCommand = new RelayCommand(() => IsViewingAllBroadcasters = !IsViewingAllBroadcasters);
        OpenNegotiateCommand = new RelayCommand(OpenNegotiateModal);
        CloseNegotiateCommand = new RelayCommand(() => IsNegotiateModalOpen = false);
        ConfirmNegotiateCommand = new RelayCommand(ConfirmNegotiate);
        CancelDealCommand = new RelayCommand(CancelActiveDeal);
        HelpCommand = new RelayCommand(() => PwrMessageBox.ShowMessage(
            "Review your active event and TV broadcasting agreements, check regional reach, or negotiate new deals with broadcasters.",
            "Broadcasting"));

        _snapshot = OfficeBroadcastingService.LoadBroadcasting(_databasePath, _companyUid, _pictureFolder);
        PopulateShowTargets();
        RebuildList();
    }

    protected OfficeBroadcastingViewModel(BroadcastingSnapshot designSnapshot)
    {
        _snapshot = designSnapshot;
        CloseCommand = OfficeBindingCommands.Unavailable;
        OpenCoverageCommand = OfficeBindingCommands.Unavailable;
        ToggleAllBroadcastersCommand = OfficeBindingCommands.Unavailable;
        OpenNegotiateCommand = OfficeBindingCommands.Unavailable;
        CloseNegotiateCommand = OfficeBindingCommands.Unavailable;
        ConfirmNegotiateCommand = OfficeBindingCommands.Unavailable;
        CancelDealCommand = OfficeBindingCommands.Unavailable;
        HelpCommand = OfficeBindingCommands.Unavailable;
        PopulateShowTargets();
        RebuildList();
    }

    private void PopulateShowTargets()
    {
        DealTargetOptions.Clear();
        DealTargetOptions.Add("Events");
        foreach (var show in _snapshot.CompanyShows)
            DealTargetOptions.Add(show.Name);
    }

    private void RebuildList()
    {
        ListEntries.Clear();

        if (IsViewingAllBroadcasters)
        {
            foreach (var b in _snapshot.AllBroadcasters)
            {
                var existing = _snapshot.CurrentDeals.FirstOrDefault(d => d.BroadcasterUid == b.BroadcasterUid);
                ListEntries.Add(new BroadcastListEntry(b.Name, false, existing, b));
            }
        }
        else
        {
            var eventDeals = _snapshot.CurrentDeals.Where(d => d.IsForEvents).ToList();
            var tvDeals = _snapshot.CurrentDeals.Where(d => !d.IsForEvents).ToList();

            if (eventDeals.Count > 0)
            {
                ListEntries.Add(new BroadcastListEntry("--- For events...", true, null, null));
                foreach (var d in eventDeals)
                    ListEntries.Add(new BroadcastListEntry(d.BroadcasterName, false, d, d.Broadcaster));
            }

            if (tvDeals.Count > 0)
            {
                ListEntries.Add(new BroadcastListEntry("--- For TV shows...", true, null, null));
                foreach (var d in tvDeals)
                {
                    var label = string.IsNullOrWhiteSpace(d.ShowName)
                        ? d.BroadcasterName
                        : $"{d.BroadcasterName} ({d.ShowName})";
                    ListEntries.Add(new BroadcastListEntry(label, false, d, d.Broadcaster));
                }
            }
        }

        SelectedEntry = ListEntries.FirstOrDefault(e => !e.IsHeader);
        if (SelectedEntry is null)
            RefreshSelectedDetails();
    }

    private void RefreshSelectedDetails()
    {
        SelectedCoverageRows.Clear();
        if (ActiveBroadcaster is not null)
        {
            foreach (var r in ActiveBroadcaster.RegionCoverage.Where(r => r.HasCoverage))
            {
                SelectedCoverageRows.Add(new BroadcasterCoverageDisplayRow(
                    r.RegionName,
                    r.SizeLabel,
                    CoverageBrushHelper.ForSizeCode(r.SizeCode)));
            }
        }

        OnPropertyChanged(nameof(ActiveBroadcaster));
        OnPropertyChanged(nameof(ActiveDeal));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(HasActiveDeal));
        OnPropertyChanged(nameof(BroadcasterHeaderTitle));
        OnPropertyChanged(nameof(BroadcasterLogo));
        OnPropertyChanged(nameof(BroadcasterFoundedText));
        OnPropertyChanged(nameof(BroadcasterStyleText));
        OnPropertyChanged(nameof(BroadcasterStanceText));
        OnPropertyChanged(nameof(BroadcasterRiskText));
        OnPropertyChanged(nameof(CanNegotiate));
        OnPropertyChanged(nameof(NegotiationSummaryText));
        OnPropertyChanged(nameof(DealForLine));
        OnPropertyChanged(nameof(DealSlotLine));
        OnPropertyChanged(nameof(DealExpiryLine));
        OnPropertyChanged(nameof(DealEpisodeLimitLine));
        OnPropertyChanged(nameof(DealMinQualityValue));
        OnPropertyChanged(nameof(DealRevenueText));
        OnPropertyChanged(nameof(DealOwnRightsText));
        OnPropertyChanged(nameof(NoDealPlaceholderText));
    }

    private bool PassesRequirements(BroadcasterInfo broadcaster)
    {
        if (_snapshot.CompanyPrestige < broadcaster.MinPrestige) return false;
        if (_snapshot.CompanySizeCode < broadcaster.MinSizeCode) return false;
        return true;
    }

    private string BuildNegotiationSummary()
    {
        if (ActiveBroadcaster is null)
            return "Select a broadcaster to view negotiation eligibility.";

        if (PassesRequirements(ActiveBroadcaster))
            return $"{ActiveBroadcaster.Name} are open to negotiations with {_snapshot.CompanyInitials} as you pass all of their requirements.";

        var reasons = new List<string>();
        if (_snapshot.CompanyPrestige < ActiveBroadcaster.MinPrestige)
            reasons.Add($"minimum prestige of {ActiveBroadcaster.MinPrestige}");
        if (_snapshot.CompanySizeCode < ActiveBroadcaster.MinSizeCode)
            reasons.Add("higher company size");

        return $"{ActiveBroadcaster.Name} are not currently open to negotiations with {_snapshot.CompanyInitials} (requires {string.Join(" and ", reasons)}).";
    }

    private void OpenNegotiateModal()
    {
        if (ActiveBroadcaster is null) return;
        DraftDealTarget = ActiveDeal is not null && !ActiveDeal.IsForEvents && !string.IsNullOrWhiteSpace(ActiveDeal.ShowName)
            ? ActiveDeal.ShowName
            : "Events";
        DraftTimeSlot = ActiveDeal?.TimeSlot ?? "On Demand";
        DraftLengthMonths = 12;
        DraftRevenueShare = ActiveDeal?.RevenueSharePercent ?? ActiveBroadcaster.DefaultRevenueShare;
        DraftRetainsOwnRights = ActiveDeal?.RetainsOwnPlatformRights ?? true;
        IsNegotiateModalOpen = true;
    }

    private void ConfirmNegotiate()
    {
        if (ActiveBroadcaster is null) return;

        var isForEvents = string.Equals(DraftDealTarget, "Events", StringComparison.OrdinalIgnoreCase);
        var show = isForEvents
            ? null
            : _snapshot.CompanyShows.FirstOrDefault(s => s.Name.Equals(DraftDealTarget, StringComparison.OrdinalIgnoreCase));

        OfficeBroadcastingService.SaveBroadcastDeal(
            _databasePath,
            _companyUid,
            ActiveBroadcaster.BroadcasterUid,
            isForEvents,
            show?.ShowUid ?? 0,
            isForEvents ? string.Empty : (show?.Name ?? DraftDealTarget),
            DraftTimeSlot,
            _snapshot.GameDate.AddMonths(Math.Max(1, DraftLengthMonths)),
            0,
            ActiveBroadcaster.MinQuality,
            Math.Clamp(DraftRevenueShare, 10, 90),
            DraftRetainsOwnRights);

        IsNegotiateModalOpen = false;
        var prevBroadcasterUid = ActiveBroadcaster.BroadcasterUid;
        _snapshot = OfficeBroadcastingService.LoadBroadcasting(_databasePath, _companyUid, _pictureFolder);
        RebuildList();
        SelectedEntry = ListEntries.FirstOrDefault(e => !e.IsHeader && (e.Broadcaster?.BroadcasterUid == prevBroadcasterUid || e.Deal?.BroadcasterUid == prevBroadcasterUid))
            ?? ListEntries.FirstOrDefault(e => !e.IsHeader);
    }

    private void CancelActiveDeal()
    {
        if (ActiveDeal is null) return;
        OfficeBroadcastingService.CancelBroadcastDeal(
            _databasePath,
            _companyUid,
            ActiveDeal.DealUid,
            ActiveDeal.BroadcasterUid,
            ActiveDeal.IsForEvents,
            ActiveDeal.ShowUid);

        _snapshot = OfficeBroadcastingService.LoadBroadcasting(_databasePath, _companyUid, _pictureFolder);
        RebuildList();
    }
}

public sealed class OfficeBroadcastingDesignData : OfficeBroadcastingViewModel
{
    public OfficeBroadcastingDesignData() : base(BuildDesign()) { }

    private static BroadcastingSnapshot BuildDesign()
    {
        var regions = new List<RegionCoverageEntry>
        {
            new("Canada", "CoverageTheMaritimes", "The Maritimes", 7, "Huge"),
            new("Canada", "CoverageQuebec", "Quebec", 7, "Huge"),
            new("Canada", "CoverageOntario", "Ontario", 7, "Huge"),
            new("Canada", "CoverageAlberta", "Alberta", 7, "Huge"),
            new("Canada", "CoverageSaskatchewan", "Saskatchewan", 7, "Huge"),
            new("Canada", "CoverageManitoba", "Manitoba", 7, "Huge"),
            new("Canada", "CoverageBritishColumbia", "British Columbia", 7, "Huge")
        };
        var crave = new BroadcasterInfo(
            1, "Crave", "Internet Subscription", "Subscription", "Internet", "Mainstream",
            "Neutral", "Medium", "01 January 2014 - Present", "", SkinAssets.Placeholder,
            30, 2, 38, 40, regions);
        var deal = new BroadcastDealRecord(
            1, 1, "Crave", true, 0, "", "On Demand", "Sunday 30 October 2022",
            "It has no episode limit", 38, 40, true, crave);
        return new BroadcastingSnapshot("DNA Wrestling", "DNA", 70, 5, new DateTime(2022, 8, 1), [deal], [crave], []);
    }
}

// =============================================================================
// 3. BROADCAST COVERAGE VIEWMODEL
// =============================================================================

public sealed record CoverageRegionRow(
    string RegionName,
    string SizeLabel,
    Brush SizeBrush);

public class OfficeCoverageViewModel : ViewModelBase
{
    private readonly BroadcastingSnapshot _snapshot;
    private readonly Action? _close;
    private readonly Action? _backToBroadcasting;

    private string _selectedShowFilter = "All Shows";
    private string _selectedMethodFilter = "All Methods";
    private string _selectedTypeFilter = "All Types";

    public ImageSource? BackgroundImage => SkinAssets.OfficeCoverageBackground;

    public ObservableCollection<string> ShowFilterOptions { get; } = [];
    public IReadOnlyList<string> MethodFilterOptions { get; } =
        ["All Methods", "Pay Per View", "Commercial", "Subscription", "Public"];
    public IReadOnlyList<string> TypeFilterOptions { get; } =
        ["All Types", "Terrestrial", "Cable", "Internet", "Satellite"];

    public string SelectedShowFilter
    {
        get => _selectedShowFilter;
        set { if (Set(ref _selectedShowFilter, value)) RecomputeCoverage(); }
    }

    public string SelectedMethodFilter
    {
        get => _selectedMethodFilter;
        set { if (Set(ref _selectedMethodFilter, value)) RecomputeCoverage(); }
    }

    public string SelectedTypeFilter
    {
        get => _selectedTypeFilter;
        set { if (Set(ref _selectedTypeFilter, value)) RecomputeCoverage(); }
    }

    // 11 Area Collections matching Office_Coverage.png cards
    public ObservableCollection<CoverageRegionRow> UnitedStatesRows { get; } = [];
    public ObservableCollection<CoverageRegionRow> CanadaRows { get; } = [];
    public ObservableCollection<CoverageRegionRow> MexicoRows { get; } = [];
    public ObservableCollection<CoverageRegionRow> BritishIslesRows { get; } = [];
    public ObservableCollection<CoverageRegionRow> EuropeRows { get; } = [];
    public ObservableCollection<CoverageRegionRow> JapanRows { get; } = [];
    public ObservableCollection<CoverageRegionRow> IndiaRows { get; } = [];
    public ObservableCollection<CoverageRegionRow> OceaniaRows { get; } = [];
    public ObservableCollection<CoverageRegionRow> SouthAmericaRows { get; } = [];
    public ObservableCollection<CoverageRegionRow> AfricaRows { get; } = [];
    public ObservableCollection<CoverageRegionRow> ContinentalAsiaRows { get; } = [];

    public ICommand CloseCommand { get; }
    public ICommand BackToBroadcastingCommand { get; }
    public ICommand HelpCommand { get; }

    public OfficeCoverageViewModel(
        string? databasePath,
        int companyUid,
        string? pictureFolder,
        Action? close = null,
        Action? backToBroadcasting = null)
    {
        _close = close;
        _backToBroadcasting = backToBroadcasting;

        CloseCommand = new RelayCommand(() => _close?.Invoke());
        BackToBroadcastingCommand = new RelayCommand(() => (_backToBroadcasting ?? _close)?.Invoke());
        HelpCommand = new RelayCommand(() => PwrMessageBox.ShowMessage(
            "View your combined global broadcast coverage across all 11 areas. Filter by show, delivery method, or network type.",
            "Broadcast Coverage"));

        _snapshot = OfficeBroadcastingService.LoadBroadcasting(databasePath, companyUid, pictureFolder);
        PopulateFilters();
        RecomputeCoverage();
    }

    protected OfficeCoverageViewModel(BroadcastingSnapshot designSnapshot)
    {
        _snapshot = designSnapshot;
        CloseCommand = OfficeBindingCommands.Unavailable;
        BackToBroadcastingCommand = OfficeBindingCommands.Unavailable;
        HelpCommand = OfficeBindingCommands.Unavailable;
        PopulateFilters();
        RecomputeCoverage();
    }

    private void PopulateFilters()
    {
        ShowFilterOptions.Clear();
        ShowFilterOptions.Add("All Shows");
        ShowFilterOptions.Add("Events");
        foreach (var show in _snapshot.CompanyShows)
            ShowFilterOptions.Add(show.Name);
    }

    private void RecomputeCoverage()
    {
        var matchingDeals = _snapshot.CurrentDeals.Where(d =>
        {
            if (SelectedShowFilter == "Events" && !d.IsForEvents) return false;
            if (SelectedShowFilter != "All Shows" && SelectedShowFilter != "Events" &&
                !string.Equals(d.ShowName, SelectedShowFilter, StringComparison.OrdinalIgnoreCase))
                return false;
            if (SelectedMethodFilter != "All Methods" &&
                !string.Equals(d.Broadcaster.MethodCategory, SelectedMethodFilter, StringComparison.OrdinalIgnoreCase))
                return false;
            if (SelectedTypeFilter != "All Types" &&
                !string.Equals(d.Broadcaster.TypeCategory, SelectedTypeFilter, StringComparison.OrdinalIgnoreCase))
                return false;
            return true;
        }).ToList();

        // Compute max coverage tier per region column across matching deals
        var bestByCol = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var deal in matchingDeals)
        {
            foreach (var reg in deal.Broadcaster.RegionCoverage)
            {
                if (!bestByCol.TryGetValue(reg.ColumnName, out var cur) || reg.SizeCode > cur)
                    bestByCol[reg.ColumnName] = reg.SizeCode;
            }
        }

        void FillArea(ObservableCollection<CoverageRegionRow> target, string areaName, params string[]? customOrder)
        {
            target.Clear();
            var defs = OfficeBroadcastingService.AllCoverageRegions
                .Where(r => r.Area.Equals(areaName, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (customOrder is { Length: > 0 })
            {
                defs = defs
                    .OrderBy(d =>
                    {
                        var idx = Array.FindIndex(customOrder, o => o.Equals(d.DisplayName, StringComparison.OrdinalIgnoreCase));
                        return idx >= 0 ? idx : 999;
                    })
                    .ToList();
            }

            foreach (var def in defs)
            {
                var code = bestByCol.TryGetValue(def.ColumnName, out var c) ? c : 0;
                var label = code <= 0
                    ? "None"
                    : DatabaseClassificationCatalog.BroadcasterSize.FirstOrDefault(o => o.Code == code)?.Label ?? "Small";
                target.Add(new CoverageRegionRow(def.DisplayName, label, CoverageBrushHelper.ForSizeCode(code)));
            }
        }

        FillArea(UnitedStatesRows, "United States");
        FillArea(CanadaRows, "Canada");
        FillArea(MexicoRows, "Mexico");
        FillArea(BritishIslesRows, "British Isles", "Midlands", "Northern England", "Southern England", "Ireland", "Scotland", "Wales");
        FillArea(EuropeRows, "Europe");
        FillArea(JapanRows, "Japan");
        FillArea(IndiaRows, "India", "Eastern India", "Northern India", "Southern India", "Western India");
        FillArea(OceaniaRows, "Oceania", "New South Wales", "New Zealand", "Queensland", "South Australia", "Tasmania", "Victoria", "Western Australia");
        FillArea(SouthAmericaRows, "South America");
        FillArea(AfricaRows, "Africa");
        FillArea(ContinentalAsiaRows, "Continental Asia");
    }
}

public sealed class OfficeCoverageDesignData : OfficeCoverageViewModel
{
    public OfficeCoverageDesignData() : base(BuildDesign()) { }

    private static BroadcastingSnapshot BuildDesign()
    {
        var regions = OfficeBroadcastingService.AllCoverageRegions.Select(r =>
        {
            var code = r.Area switch
            {
                "United States" => 8,
                "Canada" => 7,
                "Mexico" or "British Isles" or "Europe" or "Japan" or "Oceania" => 4,
                "South America" => r.DisplayName == "Brazil" ? 4 : r.DisplayName == "Other South America" ? 0 : 3,
                "Africa" => r.DisplayName == "Southern Africa" ? 3 : 0,
                "Continental Asia" => r.DisplayName == "Korea" ? 4 : r.DisplayName is "China" or "Southeast Asia" ? 3 : 0,
                _ => 0
            };
            var label = code <= 0 ? "None" : DatabaseClassificationCatalog.BroadcasterSize.First(o => o.Code == code).Label;
            return new RegionCoverageEntry(r.Area, r.ColumnName, r.DisplayName, code, label);
        }).ToList();

        var b = new BroadcasterInfo(1, "Global Network", "Internet Subscription", "Subscription", "Internet", "Mainstream", "Pro", "Medium", "01 January 2014 - Present", "", null, 0, 1, 38, 40, regions);
        var deal = new BroadcastDealRecord(1, 1, "Global Network", true, 0, "", "On Demand", "Sunday 30 October 2022", "It has no episode limit", 38, 40, true, b);
        return new BroadcastingSnapshot("DNA Wrestling", "DNA", 70, 5, new DateTime(2022, 8, 1), [deal], [b], []);
    }
}