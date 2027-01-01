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

/// <summary>
/// Standalone global Broadcasters screen (sidebar antenna icon, Broadcasters.png).
/// Completely independent from Office Broadcasting.
/// </summary>
public class BroadcastersViewModel : ViewModelBase
{
    private readonly string? _databasePath;
    private readonly int _companyUid;
    private readonly string? _pictureFolder;
    private readonly Action? _close;
    private readonly Action? _openCoverage;

    private BroadcastingSnapshot _snapshot;
    private string _broadcasterSearchText = string.Empty;
    private BroadcastListEntry? _selectedEntry;

    // Modal visibility states
    private bool _isNegotiateHubOpen;
    private bool _isNegotiationModalOpen;
    private bool _isRequirementsModalOpen;
    private bool _isTimeSlotModalOpen;

    // Hub dropdown selections
    private string? _hubExtendDealTarget;
    private string? _hubNewDealTarget;
    private string? _hubTimeSlotDealTarget;
    private string? _hubPurposeDealTarget;
    private string? _hubCancelDealTarget;

    // Negotiation modal state
    private bool _isExtendingDeal;
    private string _negotiationTargetName = "Events";
    private string _draftLengthLabel = "1 Year";
    private string _draftEpisodesLabel = "Unlimited";
    private string _draftTimeSlot = "Prime Time";
    private string _draftPurpose = "Default";
    private string _draftRevenueSplitLabel = "40% To Company";

    // Adjust Time Slot modal state
    private BroadcastDealRecord? _adjustingDeal;
    private string _adjustTimeSlotSelection = "On Demand";

    public string TopScreenTitle => "BROADCASTERS";

    public ImageSource? WideDirectoryBackgroundImage =>
        SkinAssets.BroadcastersDirectoryBackground ?? SkinAssets.OfficeOtherMediaBackground;
    public ImageSource? NegotiateHubBackgroundImage => SkinAssets.BroadcasterNegotiateBackground;
    public ImageSource? NegotiationBackgroundImage => SkinAssets.BroadcasterNegotiationBackground;
    public ImageSource? RequirementsBackgroundImage => SkinAssets.BroadcasterRequirementsBackground;
    public ImageSource? TimeSlotBackgroundImage => SkinAssets.BroadcasterTimeSlotBackground;

    public ImageSource? CompanyLogo => _snapshot.CompanyLogo ?? SkinAssets.Placeholder;
    public string CompanyInitials => _snapshot.CompanyInitials;

    public ObservableCollection<BroadcastListEntry> ListEntries { get; } = [];
    public ObservableCollection<BroadcasterCoverageDisplayRow> SelectedCoverageRows { get; } = [];
    public ObservableCollection<BroadcastListEntry> OtherMediaCurrentDeals { get; } = [];
    public ObservableCollection<string> BroadcasterExistingDealLabels { get; } = [];
    public ObservableCollection<string> NewDealTargetOptions { get; } = [];
    public ObservableCollection<string> MinimumRequirementLines { get; } = [];
    public ObservableCollection<RequirementAnalysisLine> AnalysisLines { get; } = [];

    public IReadOnlyList<string> DealLengthOptions { get; } = ["3 Months", "6 Months", "1 Year", "18 Months", "2 Years", "3 Years"];
    public IReadOnlyList<string> EpisodeLimitOptions { get; } = ["Unlimited", "4 Episodes", "8 Episodes", "12 Episodes", "24 Episodes", "52 Episodes"];
    public IReadOnlyList<string> TimeSlotOptions { get; } =
        DatabaseClassificationCatalog.BroadcastTimeSlot.Select(o => o.Label).ToArray();
    public IReadOnlyList<string> PurposeOptions { get; } =
        DatabaseClassificationCatalog.BroadcastPurpose.Select(o => o.Label).ToArray();
    public IReadOnlyList<string> RevenueSplitOptions { get; } =
        Enumerable.Range(2, 17).Select(i => $"{i * 5}% To Company").ToArray();

    public string BroadcasterSearchText
    {
        get => _broadcasterSearchText;
        set
        {
            if (Set(ref _broadcasterSearchText, value ?? string.Empty))
                RebuildList();
        }
    }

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

    public BroadcasterInfo? ActiveBroadcaster => SelectedEntry?.Broadcaster ?? SelectedEntry?.Deal?.Broadcaster;
    public string BroadcasterName => ActiveBroadcaster?.Name ?? "Broadcaster";
    public string BroadcasterHeaderTitle => ActiveBroadcaster?.HeaderSubtitle ?? "No Broadcaster Selected";
    public string BroadcasterDescription => ActiveBroadcaster?.Description ?? string.Empty;
    public string NegotiateHubTitle => ActiveBroadcaster is not null ? $"{ActiveBroadcaster.Name} — Negotiate" : "Negotiate";
    public ImageSource? BroadcasterLogo => ActiveBroadcaster?.Logo ?? SkinAssets.Placeholder;
    public string BroadcasterFoundedText => ActiveBroadcaster?.FoundedText ?? string.Empty;
    public string BroadcasterStyleText => ActiveBroadcaster is not null ? $"Broadcast style: {ActiveBroadcaster.Style}" : string.Empty;
    public string BroadcasterStanceText => ActiveBroadcaster is not null ? $"{ActiveBroadcaster.WrestlingStance} wrestling" : string.Empty;
    public string BroadcasterRiskText => ActiveBroadcaster is not null ? $"{ActiveBroadcaster.RiskLevel} risk" : string.Empty;

    public bool CanNegotiate => ActiveBroadcaster is not null && PassesRequirements(ActiveBroadcaster);
    public string NegotiationSummaryText => BuildNegotiationSummary();
    public Brush NegotiationSummaryBrush => CanNegotiate
        ? new SolidColorBrush(Color.FromRgb(0xDC, 0xE0, 0xE8))
        : new SolidColorBrush(Color.FromRgb(0xE0, 0x4F, 0x5F));

    // Modal visibility
    public bool IsNegotiateHubOpen { get => _isNegotiateHubOpen; set => Set(ref _isNegotiateHubOpen, value); }
    public bool IsNegotiationModalOpen { get => _isNegotiationModalOpen; set => Set(ref _isNegotiationModalOpen, value); }
    public bool IsRequirementsModalOpen { get => _isRequirementsModalOpen; set => Set(ref _isRequirementsModalOpen, value); }
    public bool IsTimeSlotModalOpen { get => _isTimeSlotModalOpen; set => Set(ref _isTimeSlotModalOpen, value); }

    // Hub properties
    public bool HasBroadcasterDeals => BroadcasterExistingDealLabels.Count > 0;
    public bool HasNoBroadcasterDeals => !HasBroadcasterDeals;
    public string? HubExtendDealTarget { get => _hubExtendDealTarget; set => Set(ref _hubExtendDealTarget, value); }
    public string? HubNewDealTarget { get => _hubNewDealTarget; set => Set(ref _hubNewDealTarget, value); }
    public string? HubTimeSlotDealTarget { get => _hubTimeSlotDealTarget; set => Set(ref _hubTimeSlotDealTarget, value); }
    public string? HubPurposeDealTarget { get => _hubPurposeDealTarget; set => Set(ref _hubPurposeDealTarget, value); }
    public string? HubCancelDealTarget { get => _hubCancelDealTarget; set => Set(ref _hubCancelDealTarget, value); }

    // Negotiation modal properties
    public string NegotiationHeaderLine => _isExtendingDeal
        ? $"These are negotiations for an extension to the deal where {BroadcasterName} broadcast {(_negotiationTargetName == "Events" ? $"{CompanyInitials} events" : _negotiationTargetName)}."
        : $"These are negotiations for a new deal where {BroadcasterName} broadcast {(_negotiationTargetName == "Events" ? $"{CompanyInitials} events" : _negotiationTargetName)}.";

    public string DraftLengthLabel { get => _draftLengthLabel; set { if (Set(ref _draftLengthLabel, value)) RaiseNegotiationFeedback(); } }
    public string DraftEpisodesLabel { get => _draftEpisodesLabel; set { if (Set(ref _draftEpisodesLabel, value)) RaiseNegotiationFeedback(); } }
    public string DraftTimeSlot { get => _draftTimeSlot; set { if (Set(ref _draftTimeSlot, value)) RaiseNegotiationFeedback(); } }
    public string DraftPurpose { get => _draftPurpose; set { if (Set(ref _draftPurpose, value)) RaiseNegotiationFeedback(); } }
    public string DraftRevenueSplitLabel { get => _draftRevenueSplitLabel; set { if (Set(ref _draftRevenueSplitLabel, value)) RaiseNegotiationFeedback(); } }

    public int ExpectedMinQuality => ComputeExpectedQuality(DraftTimeSlot);
    public string ExpectedMinQualityText => ExpectedMinQuality.ToString();
    public Brush ExpectedMinQualityBrush => ExpectedMinQuality <= 45
        ? new SolidColorBrush(Color.FromRgb(0x4A, 0xDE, 0x80))
        : ExpectedMinQuality <= 70
            ? new SolidColorBrush(Color.FromRgb(0xFA, 0xCC, 0x15))
            : new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44));

    public string LiveTermsFeedbackText => BuildLiveTermsFeedback().Text;
    public Brush LiveTermsFeedbackBrush => BuildLiveTermsFeedback().Acceptable
        ? new SolidColorBrush(Color.FromRgb(0x4A, 0xDE, 0x80))
        : new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44));
    public bool CanSubmitNegotiation => BuildLiveTermsFeedback().Acceptable;

    public string HeadToHeadFeedbackText => string.Equals(_negotiationTargetName, "Events", StringComparison.OrdinalIgnoreCase)
        ? "Head-to-head analysis is only available when negotiating regarding a TV show."
        : $"No major direct wrestling competition detected in the {DraftTimeSlot} slot for {_negotiationTargetName}.";

    // Adjust Time Slot modal properties
    public string AdjustTimeSlotShowName => _adjustingDeal is null
        ? string.Empty
        : (_adjustingDeal.IsForEvents ? $"{CompanyInitials} Events." : $"{_adjustingDeal.ShowName}.");
    public string AdjustTimeSlotSelection
    {
        get => _adjustTimeSlotSelection;
        set
        {
            if (Set(ref _adjustTimeSlotSelection, value))
            {
                OnPropertyChanged(nameof(AdjustExpectedMinQualityText));
                OnPropertyChanged(nameof(AdjustExpectedMinQualityBrush));
            }
        }
    }
    public string AdjustExpectedMinQualityText => ComputeExpectedQuality(AdjustTimeSlotSelection).ToString();
    public Brush AdjustExpectedMinQualityBrush => ComputeExpectedQuality(AdjustTimeSlotSelection) <= 45
        ? new SolidColorBrush(Color.FromRgb(0x4A, 0xDE, 0x80))
        : new SolidColorBrush(Color.FromRgb(0xEF, 0x44, 0x44));

    // Commands
    public ICommand CloseCommand { get; }
    public ICommand HelpCommand { get; }
    public ICommand SearchBroadcastersCommand { get; }
    public ICommand RatingsCentreCommand { get; }
    public ICommand OtherTvShowsCommand { get; }
    public ICommand OpenCoverageCommand { get; }
    public ICommand OpenNegotiateCommand { get; }
    public ICommand OpenRequirementsCommand { get; }
    public ICommand CloseModalsCommand { get; }
    public ICommand HubExtendDealCommand { get; }
    public ICommand HubNewDealCommand { get; }
    public ICommand HubAdjustTimeSlotCommand { get; }
    public ICommand HubChangePurposeCommand { get; }
    public ICommand HubCancelDealCommand { get; }
    public ICommand ConfirmNegotiateCommand { get; }
    public ICommand ProposeTimeSlotChangeCommand { get; }

    public BroadcastersViewModel(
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
        HelpCommand = new RelayCommand(() => PwrMessageBox.ShowMessage(
            "Browse all broadcasters from tblBroadcaster, inspect their active deals and regional coverage, check requirements, or negotiate agreements.",
            "Broadcasters"));
        SearchBroadcastersCommand = new RelayCommand(RebuildList);
        RatingsCentreCommand = new RelayCommand(() => PwrMessageBox.ShowMessage("Ratings Centre will be connected next.", "Ratings Centre"));
        OtherTvShowsCommand = new RelayCommand(() => PwrMessageBox.ShowMessage("Other TV Shows will be connected next.", "Other TV Shows"));
        OpenCoverageCommand = new RelayCommand(() => _openCoverage?.Invoke());
        OpenNegotiateCommand = new RelayCommand(OpenNegotiateHub);
        OpenRequirementsCommand = new RelayCommand(OpenRequirementsModal);
        CloseModalsCommand = new RelayCommand(CloseAllModals);
        HubExtendDealCommand = new RelayCommand(() => OpenNegotiationModal(extending: true));
        HubNewDealCommand = new RelayCommand(() => OpenNegotiationModal(extending: false));
        HubAdjustTimeSlotCommand = new RelayCommand(OpenTimeSlotModal);
        HubChangePurposeCommand = new RelayCommand(() => OpenNegotiationModal(extending: true));
        HubCancelDealCommand = new RelayCommand(CancelHubSelectedDeal);
        ConfirmNegotiateCommand = new RelayCommand(ConfirmNegotiate);
        ProposeTimeSlotChangeCommand = new RelayCommand(ConfirmTimeSlotChange);

        _snapshot = OfficeBroadcastingService.LoadBroadcasting(_databasePath, _companyUid, _pictureFolder);
        PopulateShowTargets();
        RebuildList();
    }

    protected BroadcastersViewModel(BroadcastingSnapshot designSnapshot)
    {
        _snapshot = designSnapshot;
        CloseCommand = OfficeBindingCommands.Unavailable;
        HelpCommand = OfficeBindingCommands.Unavailable;
        SearchBroadcastersCommand = OfficeBindingCommands.Unavailable;
        RatingsCentreCommand = OfficeBindingCommands.Unavailable;
        OtherTvShowsCommand = OfficeBindingCommands.Unavailable;
        OpenCoverageCommand = OfficeBindingCommands.Unavailable;
        OpenNegotiateCommand = OfficeBindingCommands.Unavailable;
        OpenRequirementsCommand = OfficeBindingCommands.Unavailable;
        CloseModalsCommand = OfficeBindingCommands.Unavailable;
        HubExtendDealCommand = OfficeBindingCommands.Unavailable;
        HubNewDealCommand = OfficeBindingCommands.Unavailable;
        HubAdjustTimeSlotCommand = OfficeBindingCommands.Unavailable;
        HubChangePurposeCommand = OfficeBindingCommands.Unavailable;
        HubCancelDealCommand = OfficeBindingCommands.Unavailable;
        ConfirmNegotiateCommand = OfficeBindingCommands.Unavailable;
        ProposeTimeSlotChangeCommand = OfficeBindingCommands.Unavailable;
        PopulateShowTargets();
        RebuildList();
    }

    private void PopulateShowTargets()
    {
        NewDealTargetOptions.Clear();
        NewDealTargetOptions.Add("Events");
        foreach (var show in _snapshot.CompanyShows)
            NewDealTargetOptions.Add(show.Name);
        HubNewDealTarget = NewDealTargetOptions.FirstOrDefault();
    }

    private void RebuildList()
    {
        ListEntries.Clear();
        var q = (BroadcasterSearchText ?? string.Empty).Trim();
        foreach (var b in _snapshot.AllBroadcasters)
        {
            if (q.Length > 0 && !b.Name.Contains(q, StringComparison.OrdinalIgnoreCase))
                continue;
            var existing = _snapshot.CurrentDeals.FirstOrDefault(d => d.BroadcasterUid == b.BroadcasterUid);
            ListEntries.Add(new BroadcastListEntry(b.Name, false, existing, b));
        }

        SelectedEntry = ListEntries.FirstOrDefault();
        if (SelectedEntry is null)
            RefreshSelectedDetails();
    }

    private void RefreshSelectedDetails()
    {
        SelectedCoverageRows.Clear();
        BroadcasterExistingDealLabels.Clear();
        OtherMediaCurrentDeals.Clear();

        if (ActiveBroadcaster is not null)
        {
            foreach (var r in ActiveBroadcaster.RegionCoverage.Where(r => r.HasCoverage))
            {
                SelectedCoverageRows.Add(new BroadcasterCoverageDisplayRow(
                    r.RegionName,
                    r.SizeLabel,
                    CoverageBrushHelper.ForSizeCode(r.SizeCode)));
            }

            foreach (var d in _snapshot.CurrentDeals.Where(d => d.BroadcasterUid == ActiveBroadcaster.BroadcasterUid))
                BroadcasterExistingDealLabels.Add(d.IsForEvents ? "Events" : (string.IsNullOrWhiteSpace(d.ShowName) ? "TV Show" : d.ShowName));

            var pub = (_snapshot.AllPublicDeals ?? [])
                .Where(p => p.BroadcasterUid == ActiveBroadcaster.BroadcasterUid)
                .ToList();
            var pubEvents = pub.Where(p => p.IsForEvents).OrderBy(p => p.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
            var pubTv = pub.Where(p => !p.IsForEvents).OrderBy(p => p.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();

            if (pubEvents.Count > 0)
            {
                OtherMediaCurrentDeals.Add(new BroadcastListEntry("Events...", true, null, null));
                foreach (var e in pubEvents)
                    OtherMediaCurrentDeals.Add(new BroadcastListEntry(e.DisplayName, false, null, ActiveBroadcaster));
            }
            if (pubTv.Count > 0)
            {
                OtherMediaCurrentDeals.Add(new BroadcastListEntry("TV shows...", true, null, null));
                foreach (var t in pubTv)
                    OtherMediaCurrentDeals.Add(new BroadcastListEntry(t.DisplayName, false, null, ActiveBroadcaster));
            }
        }

        HubExtendDealTarget = BroadcasterExistingDealLabels.FirstOrDefault();
        HubTimeSlotDealTarget = BroadcasterExistingDealLabels.FirstOrDefault();
        HubPurposeDealTarget = BroadcasterExistingDealLabels.FirstOrDefault();
        HubCancelDealTarget = BroadcasterExistingDealLabels.FirstOrDefault();

        RebuildRequirementsAnalysis();

        foreach (var prop in new[]
        {
            nameof(ActiveBroadcaster), nameof(BroadcasterName), nameof(BroadcasterHeaderTitle),
            nameof(BroadcasterDescription), nameof(NegotiateHubTitle), nameof(BroadcasterLogo),
            nameof(BroadcasterFoundedText), nameof(BroadcasterStyleText), nameof(BroadcasterStanceText),
            nameof(BroadcasterRiskText), nameof(CanNegotiate), nameof(NegotiationSummaryText),
            nameof(NegotiationSummaryBrush), nameof(HasBroadcasterDeals), nameof(HasNoBroadcasterDeals)
        })
        {
            OnPropertyChanged(prop);
        }
    }

    private void CloseAllModals()
    {
        IsNegotiateHubOpen = false;
        IsNegotiationModalOpen = false;
        IsRequirementsModalOpen = false;
        IsTimeSlotModalOpen = false;
    }

    private void OpenNegotiateHub()
    {
        if (ActiveBroadcaster is null) return;
        CloseAllModals();
        if (!CanNegotiate)
        {
            RebuildRequirementsAnalysis();
            IsRequirementsModalOpen = true;
            return;
        }
        IsNegotiateHubOpen = true;
    }

    private void OpenRequirementsModal()
    {
        if (ActiveBroadcaster is null) return;
        CloseAllModals();
        RebuildRequirementsAnalysis();
        IsRequirementsModalOpen = true;
    }

    private void OpenNegotiationModal(bool extending)
    {
        if (ActiveBroadcaster is null) return;
        _isExtendingDeal = extending;
        _negotiationTargetName = extending
            ? (HubExtendDealTarget ?? HubPurposeDealTarget ?? "Events")
            : (HubNewDealTarget ?? "Events");

        DraftLengthLabel = "1 Year";
        DraftEpisodesLabel = "Unlimited";
        DraftTimeSlot = "Prime Time";
        DraftPurpose = "Default";
        DraftRevenueSplitLabel = $"{Math.Clamp((ActiveBroadcaster.DefaultRevenueShare / 5) * 5, 10, 90)}% To Company";

        CloseAllModals();
        OnPropertyChanged(nameof(NegotiationHeaderLine));
        RaiseNegotiationFeedback();
        IsNegotiationModalOpen = true;
    }

    private void OpenTimeSlotModal()
    {
        if (ActiveBroadcaster is null) return;
        var label = HubTimeSlotDealTarget ?? BroadcasterExistingDealLabels.FirstOrDefault();
        _adjustingDeal = _snapshot.CurrentDeals.FirstOrDefault(d =>
            d.BroadcasterUid == ActiveBroadcaster.BroadcasterUid &&
            (string.Equals(label, "Events", StringComparison.OrdinalIgnoreCase) ? d.IsForEvents : string.Equals(d.ShowName, label, StringComparison.OrdinalIgnoreCase)));
        if (_adjustingDeal is null) return;

        AdjustTimeSlotSelection = _adjustingDeal.TimeSlot;
        CloseAllModals();
        OnPropertyChanged(nameof(AdjustTimeSlotShowName));
        IsTimeSlotModalOpen = true;
    }

    private void CancelHubSelectedDeal()
    {
        if (ActiveBroadcaster is null || string.IsNullOrWhiteSpace(HubCancelDealTarget)) return;
        var deal = _snapshot.CurrentDeals.FirstOrDefault(d =>
            d.BroadcasterUid == ActiveBroadcaster.BroadcasterUid &&
            (string.Equals(HubCancelDealTarget, "Events", StringComparison.OrdinalIgnoreCase)
                ? d.IsForEvents
                : string.Equals(d.ShowName, HubCancelDealTarget, StringComparison.OrdinalIgnoreCase)));
        if (deal is null) return;

        if (!PwrMessageBox.Confirm($"Cancel the broadcasting agreement with {deal.BroadcasterName} for {(deal.IsForEvents ? "Events" : deal.ShowName)}?", "Cancel Deal"))
            return;

        OfficeBroadcastingService.CancelBroadcastDeal(_databasePath, _companyUid, deal.DealUid, deal.BroadcasterUid, deal.IsForEvents, deal.ShowUid);
        CloseAllModals();
        ReloadSnapshot(deal.BroadcasterUid);
        PwrMessageBox.ShowMessage($"Broadcasting agreement with {deal.BroadcasterName} cancelled.", "Broadcasters");
    }

    private void ConfirmNegotiate()
    {
        if (ActiveBroadcaster is null) return;
        var feedback = BuildLiveTermsFeedback();
        if (!feedback.Acceptable)
        {
            PwrMessageBox.ShowError(feedback.Text, "Negotiation");
            return;
        }

        var isEvents = string.Equals(_negotiationTargetName, "Events", StringComparison.OrdinalIgnoreCase);
        var show = isEvents ? null : _snapshot.CompanyShows.FirstOrDefault(s => s.Name.Equals(_negotiationTargetName, StringComparison.OrdinalIgnoreCase));
        var months = DraftLengthLabel switch
        {
            "3 Months" => 3,
            "6 Months" => 6,
            "18 Months" => 18,
            "2 Years" => 24,
            "3 Years" => 36,
            _ => 12
        };
        var epLimit = DraftEpisodesLabel.StartsWith("Unlimited", StringComparison.OrdinalIgnoreCase)
            ? 0
            : int.TryParse(DraftEpisodesLabel.Split(' ')[0], out var ep) ? ep : 0;
        var share = int.TryParse(DraftRevenueSplitLabel.Split('%')[0], out var s) ? s : 40;

        OfficeBroadcastingService.SaveBroadcastDeal(
            _databasePath,
            _companyUid,
            ActiveBroadcaster.BroadcasterUid,
            isEvents,
            show?.ShowUid ?? 0,
            isEvents ? string.Empty : _negotiationTargetName,
            DraftTimeSlot,
            _snapshot.GameDate.AddMonths(months),
            epLimit,
            ExpectedMinQuality,
            share,
            true,
            DraftPurpose);

        var bUid = ActiveBroadcaster.BroadcasterUid;
        CloseAllModals();
        ReloadSnapshot(bUid);
        PwrMessageBox.ShowMessage($"Agreement signed with {ActiveBroadcaster.Name} for {(isEvents ? "Events" : _negotiationTargetName)}.", "Negotiation");
    }

    private void ConfirmTimeSlotChange()
    {
        if (_adjustingDeal is null) return;
        OfficeBroadcastingService.SaveBroadcastDeal(
            _databasePath,
            _companyUid,
            _adjustingDeal.BroadcasterUid,
            _adjustingDeal.IsForEvents,
            _adjustingDeal.ShowUid,
            _adjustingDeal.ShowName,
            AdjustTimeSlotSelection,
            _snapshot.GameDate.AddMonths(12),
            0,
            ComputeExpectedQuality(AdjustTimeSlotSelection),
            _adjustingDeal.RevenueSharePercent,
            _adjustingDeal.RetainsOwnPlatformRights);

        var bUid = _adjustingDeal.BroadcasterUid;
        CloseAllModals();
        ReloadSnapshot(bUid);
        PwrMessageBox.ShowMessage($"Time slot updated to {AdjustTimeSlotSelection}.", "Adjust Time Slot");
    }

    private void ReloadSnapshot(int keepBroadcasterUid)
    {
        _snapshot = OfficeBroadcastingService.LoadBroadcasting(_databasePath, _companyUid, _pictureFolder);
        PopulateShowTargets();
        RebuildList();
        var match = ListEntries.FirstOrDefault(e => e.Broadcaster?.BroadcasterUid == keepBroadcasterUid);
        if (match is not null) SelectedEntry = match;
    }

    private bool PassesRequirements(BroadcasterInfo b)
    {
        if (b.MinPrestige > 0 && _snapshot.CompanyPrestige < b.MinPrestige) return false;
        if (b.MinSizeCode > 0 && _snapshot.CompanySizeCode < b.MinSizeCode) return false;
        if (b.MinPopularity > 0 && _snapshot.CompanyMaxPopularity < b.MinPopularity) return false;
        return true;
    }

    private string BuildNegotiationSummary()
    {
        if (ActiveBroadcaster is null)
            return "Select a broadcaster to view negotiation eligibility.";

        if (PassesRequirements(ActiveBroadcaster))
            return $"{ActiveBroadcaster.Name} are open to negotiations with {_snapshot.CompanyInitials} as you pass all of their requirements.";

        return $"{ActiveBroadcaster.Name} are not interested in negotiating with {_snapshot.CompanyInitials} as you do not pass all of their requirements. Please click here if you wish to view the terms you failed to meet.";
    }

    private void RebuildRequirementsAnalysis()
    {
        MinimumRequirementLines.Clear();
        AnalysisLines.Clear();
        if (ActiveBroadcaster is null) return;

        var b = ActiveBroadcaster;
        MinimumRequirementLines.Add($"Based In: {b.RequiredBasedIn}");
        if (b.MinPrestige > 0) MinimumRequirementLines.Add($"Minimum Prestige: {b.MinPrestige}");
        if (b.MinPopularity > 0) MinimumRequirementLines.Add($"Minimum Popularity: {b.MinPopularity} in at least {b.MinPopularityRegions} region(s)");
        MinimumRequirementLines.Add($"Minimum Production Values: {b.MinProductionValues}");
        MinimumRequirementLines.Add($"Minimum Broadcast Quality: {b.MinBroadcastQuality}");

        var prestigeOk = b.MinPrestige <= 0 || _snapshot.CompanyPrestige >= b.MinPrestige;
        AnalysisLines.Add(new RequirementAnalysisLine(
            prestigeOk
                ? $"PASS: {_snapshot.CompanyInitials} prestige ({_snapshot.CompanyPrestige}) meets the minimum requirement ({b.MinPrestige})."
                : $"FAIL: {_snapshot.CompanyInitials} prestige ({_snapshot.CompanyPrestige}) is below the minimum requirement ({b.MinPrestige}).",
            prestigeOk));

        var popOk = b.MinPopularity <= 0 || _snapshot.CompanyMaxPopularity >= b.MinPopularity;
        AnalysisLines.Add(new RequirementAnalysisLine(
            popOk
                ? $"PASS: {_snapshot.CompanyInitials} popularity ({_snapshot.CompanyMaxPopularity}) satisfies broadcaster reach requirements."
                : $"FAIL: {_snapshot.CompanyInitials} popularity ({_snapshot.CompanyMaxPopularity}) is below the required {b.MinPopularity}.",
            popOk));

        var sizeOk = b.MinSizeCode <= 0 || _snapshot.CompanySizeCode >= b.MinSizeCode;
        AnalysisLines.Add(new RequirementAnalysisLine(
            sizeOk
                ? $"PASS: {_snapshot.CompanyInitials} company size meets {b.Name}'s threshold."
                : $"FAIL: {_snapshot.CompanyInitials} company size is below {b.Name}'s required tier.",
            sizeOk));
    }

    private int ComputeExpectedQuality(string timeSlot)
    {
        var baseQ = ActiveBroadcaster?.MinQuality ?? 38;
        var slotMod = timeSlot switch
        {
            "Prime Time" => 15,
            "Evening" => 8,
            "Early Evening" => 4,
            "Late Evening" => 2,
            "Late Night" => -4,
            "Graveyard" => -8,
            _ => 0
        };
        return Math.Clamp(baseQ + slotMod, 15, 95);
    }

    private (bool Acceptable, string Text) BuildLiveTermsFeedback()
    {
        if (ActiveBroadcaster is null)
            return (false, "No broadcaster selected.");

        var issues = new List<string>();
        var share = int.TryParse(DraftRevenueSplitLabel.Split('%')[0], out var s) ? s : 40;
        if (share > ActiveBroadcaster.DefaultRevenueShare + 20)
            issues.Add($"{ActiveBroadcaster.Name} are not willing to give away {share}% of the revenue.");
        if (DraftLengthLabel == "3 Years" && _snapshot.CompanyPrestige < 60)
            issues.Add($"{ActiveBroadcaster.Name} think the deal is too long for a company of your current prestige.");

        if (issues.Count > 0)
            return (false, string.Join(" ", issues));

        return (true, $"{ActiveBroadcaster.Name} are happy with these terms and are ready to finalize the agreement.");
    }

    private void RaiseNegotiationFeedback()
    {
        OnPropertyChanged(nameof(ExpectedMinQuality));
        OnPropertyChanged(nameof(ExpectedMinQualityText));
        OnPropertyChanged(nameof(ExpectedMinQualityBrush));
        OnPropertyChanged(nameof(LiveTermsFeedbackText));
        OnPropertyChanged(nameof(LiveTermsFeedbackBrush));
        OnPropertyChanged(nameof(CanSubmitNegotiation));
        OnPropertyChanged(nameof(HeadToHeadFeedbackText));
    }
}

public sealed class BroadcastersDesignData : BroadcastersViewModel
{
    public BroadcastersDesignData() : base(new BroadcastingSnapshot(
        "Dynamic National Alliance",
        "DNA",
        65,
        4,
        new DateTime(2010, 1, 1),
        [],
        [
            new BroadcasterInfo(
                1,
                "1+1 (Ukraine)",
                "Public Terrestrial",
                "Public",
                "Terrestrial",
                "Mainstream",
                "Neutral",
                "Medium",
                "01 January 1997 - Present",
                string.Empty,
                SkinAssets.Placeholder,
                80,
                5,
                50,
                40,
                [new RegionCoverageEntry("Europe", "CoverageEasternCentralEurope", "Eastern-Central Europe", 4, "Medium")],
                "Europe",
                70,
                1,
                "Professional",
                "In House",
                "Major Ukrainian national television channel.")
        ],
        [],
        SkinAssets.Placeholder,
        "United States",
        55,
        "Professional",
        "In House",
        []))
    {
    }
}