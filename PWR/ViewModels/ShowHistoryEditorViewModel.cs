using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using PWR.Database;
using PWR.Editor;
using PWR.Services;
using PWR.Views;

namespace PWR.ViewModels;

public sealed record ShowHistoryBroadcastRow(
    int Uid,
    int BroadcasterUid,
    string BroadcasterName,
    DateTime? BroadcastDate,
    int Viewers,
    int PpvBuys)
{
    public string AirDateText => BroadcastDate.HasValue ? BroadcastDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "—";
    public string ViewersText => Viewers > 0 ? Viewers.ToString("N0", CultureInfo.InvariantCulture) : "—";
    public string PpvBuysText => PpvBuys > 0 ? PpvBuys.ToString("N0", CultureInfo.InvariantCulture) : "—";
    public string DisplayLine =>
        $"{BroadcasterName}  •  {AirDateText}  •  Viewers: {ViewersText}  •  Buys: {PpvBuysText}";
}

public sealed record ShowCardSegmentRow(
    int Order,
    string SlotLabel,
    bool IsMatch,
    string Summary,
    int Duration,
    int Rating,
    ShowHistoryMatchRow? MatchRow,
    ShowHistoryAngleRow? AngleRow)
{
    public string TypeLabel => IsMatch ? "Match" : "Angle";
    public string TimeText => $"{Duration:D2}m";
}

public sealed record ShowHistoryMatchRow(
    int Uid,
    string RecordName,
    int MatchOrder,
    int MatchPlacement,
    int MatchTypeUid,
    string MatchTypeName,
    int MatchDuration,
    int MatchRating,
    int MatchResult,
    int WinningSide,
    int VictorUid,
    int DefeatedUid,
    int Title1Uid,
    bool Title1ChangedHands,
    int Title2Uid,
    bool Title2ChangedHands,
    int Title3Uid,
    bool Title3ChangedHands,
    string MatchNotes)
{
    public string DisplayLine =>
        $"#{MatchOrder}  {(string.IsNullOrWhiteSpace(RecordName) ? MatchTypeName : RecordName)}  •  Rating: {MatchRating}  •  {MatchDuration}m";
}

public sealed record MatchCompetitorDraft(
    int WorkerUid,
    string WorkerName,
    int CompetitorOrder,
    int Side,
    int IndividualRating)
{
    public string NumberedName => $"{CompetitorOrder}. {WorkerName}";
    public string SideLabel => $"Team {Side}";
    public string RatingText => IndividualRating.ToString(CultureInfo.InvariantCulture);
    public string DisplayLine => $"{CompetitorOrder}. {WorkerName}  •  Team {Side}  •  {IndividualRating}";
}

public sealed record ShowHistoryAngleRow(
    int Uid,
    string RecordName,
    int AngleOrder,
    int AnglePlacement,
    int AngleDuration,
    int AngleRating,
    string AngleOutput)
{
    public string DisplayLine =>
        $"#{AngleOrder}  {(string.IsNullOrWhiteSpace(RecordName) ? "Angle Segment" : RecordName)}  •  Rating: {AngleRating}  •  {AngleDuration}m";
}

public sealed record AngleParticipantDraft(
    int WorkerUid,
    string WorkerName,
    int ParticipantOrder,
    int IndividualRating)
{
    public string NumberedName => $"{ParticipantOrder}. {WorkerName}";
    public string OrderLabel => $"Order: {ParticipantOrder}";
    public string RatingLabel => $"Rating: {IndividualRating}";
    public string DisplayLine => $"{ParticipantOrder}. {WorkerName}  •  Order: {ParticipantOrder}  •  Rating: {IndividualRating}";
}

/// <summary>
/// Solo Database Editor ViewModel for Show History (tblShowHistory)
/// with full Add / Edit / Delete popups for Broadcast History, Match History (+ Competitors),
/// and Angle History (+ Participants).
/// </summary>
public sealed class ShowHistoryEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> DefaultShowTypeOptions = DatabaseClassificationCatalog.ShowHistoryType;

    public static readonly IReadOnlyList<WorkerOption> DefaultPlacementOptions = DatabaseClassificationCatalog.ShowPlacement;

    public static readonly IReadOnlyList<WorkerOption> DefaultMatchResultOptions = DatabaseClassificationCatalog.ShowHistoryResult;

    public static readonly IReadOnlyList<WorkerOption> DefaultWinningSideOptions = DatabaseClassificationCatalog.ShowHistory.DefaultWinningSideOptions;

    public static readonly IReadOnlyList<WorkerOption> DefaultSideOptions = DatabaseClassificationCatalog.ShowHistory.DefaultSideOptions;

    private readonly string _databasePath;
    private readonly Action _back;

    private int? _uid;
    private string _recordName = "";
    private string _showName = "";
    private int _fedUid;
    private int _showType = 1;
    private int _showUid;
    private int _brand;
    private DateTime? _showDate = new DateTime(2025, 1, 1);
    private DateTime? _broadcastDate = new DateTime(2025, 1, 1);
    private int _region = 1;
    private int _venue;
    private string _attendance = "5000";
    private string _overallRating = "75";
    private bool _sellOut;
    private string _showDuration = "120";
    private string _showDescription = "";

    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    // Child selections
    private ShowHistoryMatchRow? _selectedMatch;
    private ShowHistoryAngleRow? _selectedAngle;
    private ShowHistoryBroadcastRow? _selectedBroadcast;
    private ShowCardSegmentRow? _selectedCardSegment;

    // Popup visibility
    private bool _isBroadcastPopupOpen;
    private bool _isMatchPopupOpen;
    private bool _isAnglePopupOpen;
    private bool _isCompetitorEditorOpen;
    private int _editingCompetitorIndex = -1;
    private bool _isParticipantEditorOpen;
    private int _editingParticipantIndex = -1;

    // Broadcast Popup Draft (760x520)
    private int? _editingBroadcastUid;
    private int _bcBroadcasterUid;
    private DateTime? _bcBroadcastDate = new DateTime(2025, 1, 1);
    private string _bcViewers = "0";
    private string _bcPpvBuys = "0";

    // Match Popup Draft (900x680)
    private int? _editingMatchUid;
    private string _mRecordName = "";
    private string _mOrder = "1";
    private int _mPlacement = 2;
    private int _mMatchTypeUid;
    private string _mDuration = "12";
    private string _mRating = "75";
    private int _mResult = 0;
    private int _mWinningSide = 1;
    private int _mVictorUid;
    private int _mDefeatedUid;
    private int? _mVictorOrder = 0;
    private int? _mDefeatedOrder = 0;
    private bool _refreshingResultOptions;
    private IReadOnlyList<WorkerOption> _competitorResultOptions = [new(0, "None")];
    private string _originalMatchNotes = "";
    private int _mTitle1Uid;
    private bool _mTitle1Changed;
    private int _mTitle2Uid;
    private bool _mTitle2Changed;
    private int _mTitle3Uid;
    private bool _mTitle3Changed;
    private string _mNotes = "";
    private int _mCompWorkerUid;
    private string _mCompCustomName = "";
    private int _mCompSide = 1;
    private string _mCompRating = "75";
    private MatchCompetitorDraft? _selectedMatchCompetitor;

    // Angle Popup Draft (900x680)
    private int? _editingAngleUid;
    private string _aRecordName = "";
    private string _aOrder = "1";
    private int _aPlacement = 2;
    private string _aDuration = "6";
    private string _aRating = "75";
    private string _aOutput = "";
    private int _aPartWorkerUid;
    private string _aPartCustomName = "";
    private string _aPartOrder = "1";
    private string _aPartRating = "75";
    private AngleParticipantDraft? _selectedAngleParticipant;

    public IReadOnlyList<WorkerOption> Companies { get; }
    public IReadOnlyList<WorkerOption> ShowTypeOptions => DefaultShowTypeOptions;
    public IReadOnlyList<WorkerOption> PlacementOptions => DefaultPlacementOptions;
    public IReadOnlyList<WorkerOption> MatchResultOptions => DefaultMatchResultOptions;
    public IReadOnlyList<WorkerOption> WinningSideOptions => DefaultWinningSideOptions;
    public IReadOnlyList<WorkerOption> SideOptions => DefaultSideOptions;
    private IReadOnlyList<HistoricalShowDefinition> _eventLinks = [];
    private IReadOnlyList<HistoricalShowDefinition> _televisionLinks = [];
    private IReadOnlyList<WorkerOption> _linkedShows = [];
    public IReadOnlyList<WorkerOption> LinkedShows { get => _linkedShows; private set => Set(ref _linkedShows, value); }
    public IReadOnlyList<WorkerOption> Brands { get; }
    public IReadOnlyList<WorkerOption> RegionOptions => VenuesAndLocationsEditorViewModel.DefaultRegionOptions;
    public IReadOnlyList<WorkerOption> Venues { get; }
    public IReadOnlyList<WorkerOption> Broadcasters { get; }
    public IReadOnlyList<WorkerOption> MatchTypes { get; }
    public IReadOnlyList<WorkerOption> Workers { get; }
    public IReadOnlyList<WorkerOption> Titles { get; }

    public ObservableCollection<ShowHistoryMatchRow> MatchHistoryItems { get; } = [];
    public ObservableCollection<ShowHistoryAngleRow> AngleHistoryItems { get; } = [];
    public ObservableCollection<ShowHistoryBroadcastRow> BroadcastHistoryItems { get; } = [];
    public ObservableCollection<ShowCardSegmentRow> CardSegments { get; } = [];
    public ObservableCollection<MatchCompetitorDraft> MatchCompetitors { get; } = [];
    public ObservableCollection<AngleParticipantDraft> AngleParticipants { get; } = [];

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING SHOW HISTORY #{_uid}" : "NEW SHOW HISTORY";

    public string RecordName { get => _recordName; set { if (Set(ref _recordName, value ?? "")) MarkDirty(); } }
    public string ShowName { get => _showName; set { if (Set(ref _showName, value ?? "")) { OnPropertyChanged(nameof(ShowSnapshot)); MarkDirty(); } } }
    public int FedUid
    {
        get => _fedUid;
        set { if (Set(ref _fedUid, value)) { RefreshLinkedShows(true); OnPropertyChanged(nameof(ShowSnapshot)); MarkDirty(); } }
    }
    public int ShowType
    {
        get => _showType;
        set { if (Set(ref _showType, value)) { RefreshLinkedShows(true); OnPropertyChanged(nameof(ShowSnapshot)); MarkDirty(); } }
    }
    public int ShowUid { get => _showUid; set { if (Set(ref _showUid, value)) MarkDirty(); } }
    public int Brand { get => _brand; set { if (Set(ref _brand, value)) MarkDirty(); } }
    public DateTime? ShowDate { get => _showDate; set { if (Set(ref _showDate, value)) { OnPropertyChanged(nameof(ShowSnapshot)); MarkDirty(); } } }
    public DateTime? BroadcastDate { get => _broadcastDate; set { if (Set(ref _broadcastDate, value)) MarkDirty(); } }
    public int Region { get => _region; set { if (Set(ref _region, value)) MarkDirty(); } }
    public int Venue { get => _venue; set { if (Set(ref _venue, value)) { OnPropertyChanged(nameof(ShowSnapshot)); MarkDirty(); } } }
    public string Attendance { get => _attendance; set { if (Set(ref _attendance, value ?? "")) { OnPropertyChanged(nameof(ShowSnapshot)); MarkDirty(); } } }
    public string OverallRating { get => _overallRating; set { if (Set(ref _overallRating, value ?? "")) { OnPropertyChanged(nameof(ShowSnapshot)); MarkDirty(); } } }
    public bool SellOut { get => _sellOut; set { if (Set(ref _sellOut, value)) { OnPropertyChanged(nameof(ShowSnapshot)); MarkDirty(); } } }
    public string ShowDuration { get => _showDuration; set { if (Set(ref _showDuration, value ?? "")) { OnPropertyChanged(nameof(ShowSnapshot)); MarkDirty(); } } }
    public string ShowDescription { get => _showDescription; set { if (Set(ref _showDescription, value ?? "")) MarkDirty(); } }

    public ShowHistoryMatchRow? SelectedMatch { get => _selectedMatch; set => Set(ref _selectedMatch, value); }
    public ShowHistoryAngleRow? SelectedAngle { get => _selectedAngle; set => Set(ref _selectedAngle, value); }
    public ShowHistoryBroadcastRow? SelectedBroadcast { get => _selectedBroadcast; set => Set(ref _selectedBroadcast, value); }
    public ShowCardSegmentRow? SelectedCardSegment { get => _selectedCardSegment; set => Set(ref _selectedCardSegment, value); }

    public bool IsBroadcastPopupOpen { get => _isBroadcastPopupOpen; private set => Set(ref _isBroadcastPopupOpen, value); }
    public bool IsMatchPopupOpen { get => _isMatchPopupOpen; private set => Set(ref _isMatchPopupOpen, value); }
    public bool IsAnglePopupOpen { get => _isAnglePopupOpen; private set => Set(ref _isAnglePopupOpen, value); }
    public bool IsCompetitorEditorOpen { get => _isCompetitorEditorOpen; private set => Set(ref _isCompetitorEditorOpen, value); }
    public string CompetitorEditorTitle => _editingCompetitorIndex >= 0 ? "EDIT COMPETITOR" : "ADD COMPETITOR";
    public bool IsParticipantEditorOpen { get => _isParticipantEditorOpen; private set => Set(ref _isParticipantEditorOpen, value); }
    public string ParticipantEditorTitle => _editingParticipantIndex >= 0 ? "EDIT PARTICIPANT" : "ADD PARTICIPANT";

    // Broadcast Popup Properties
    public string BroadcastPopupTitle => "ADD / EDIT BROADCAST HISTORY";
    public int BcBroadcasterUid { get => _bcBroadcasterUid; set => Set(ref _bcBroadcasterUid, value); }
    public DateTime? BcBroadcastDate { get => _bcBroadcastDate; set => Set(ref _bcBroadcastDate, value); }
    public string BcViewers { get => _bcViewers; set => Set(ref _bcViewers, value ?? ""); }
    public string BcPpvBuys { get => _bcPpvBuys; set => Set(ref _bcPpvBuys, value ?? ""); }

    // Match Popup Properties
    public string MatchPopupTitle => "ADD / EDIT MATCH HISTORY";
    public string MRecordName { get => _mRecordName; set => Set(ref _mRecordName, value ?? ""); }
    public string MOrder { get => _mOrder; set => Set(ref _mOrder, value ?? ""); }
    public int MPlacement { get => _mPlacement; set => Set(ref _mPlacement, value); }
    public int MMatchTypeUid { get => _mMatchTypeUid; set => Set(ref _mMatchTypeUid, value); }
    public string MDuration { get => _mDuration; set => Set(ref _mDuration, value ?? ""); }
    public string MRating { get => _mRating; set => Set(ref _mRating, value ?? ""); }
    public int MResult { get => _mResult; set => Set(ref _mResult, value); }
    public int MWinningSide { get => _mWinningSide; set => Set(ref _mWinningSide, value); }
    public IReadOnlyList<WorkerOption> CompetitorResultOptions => _competitorResultOptions;
    public int? MVictorOrder
    {
        get => _mVictorOrder;
        set { if (!_refreshingResultOptions) Set(ref _mVictorOrder, value ?? 0); }
    }
    public int? MDefeatedOrder
    {
        get => _mDefeatedOrder;
        set { if (!_refreshingResultOptions) Set(ref _mDefeatedOrder, value ?? 0); }
    }
    public int MTitle1Uid { get => _mTitle1Uid; set => Set(ref _mTitle1Uid, value); }
    public bool MTitle1Changed { get => _mTitle1Changed; set => Set(ref _mTitle1Changed, value); }
    public int MTitle2Uid { get => _mTitle2Uid; set => Set(ref _mTitle2Uid, value); }
    public bool MTitle2Changed { get => _mTitle2Changed; set => Set(ref _mTitle2Changed, value); }
    public int MTitle3Uid { get => _mTitle3Uid; set => Set(ref _mTitle3Uid, value); }
    public bool MTitle3Changed { get => _mTitle3Changed; set => Set(ref _mTitle3Changed, value); }
    public string MNotes { get => _mNotes; set => Set(ref _mNotes, value ?? ""); }
    public int MCompWorkerUid
    {
        get => _mCompWorkerUid;
        set { if (Set(ref _mCompWorkerUid, value)) OnPropertyChanged(nameof(IsMatchCustomWorker)); }
    }
    public bool IsMatchCustomWorker => MCompWorkerUid == 0;
    public string MCompCustomName { get => _mCompCustomName; set => Set(ref _mCompCustomName, value ?? ""); }
    public int MCompSide { get => _mCompSide; set => Set(ref _mCompSide, value); }
    public string MCompRating { get => _mCompRating; set => Set(ref _mCompRating, value ?? ""); }
    public MatchCompetitorDraft? SelectedMatchCompetitor { get => _selectedMatchCompetitor; set => Set(ref _selectedMatchCompetitor, value); }

    // Angle Popup Properties
    public string AnglePopupTitle => "ADD / EDIT ANGLE HISTORY";
    public string ARecordName { get => _aRecordName; set => Set(ref _aRecordName, value ?? ""); }
    public string AOrder { get => _aOrder; set => Set(ref _aOrder, value ?? ""); }
    public int APlacement { get => _aPlacement; set => Set(ref _aPlacement, value); }
    public string ADuration { get => _aDuration; set => Set(ref _aDuration, value ?? ""); }
    public string ARating { get => _aRating; set => Set(ref _aRating, value ?? ""); }
    public string AOutput { get => _aOutput; set => Set(ref _aOutput, value ?? ""); }
    public int APartWorkerUid
    {
        get => _aPartWorkerUid;
        set { if (Set(ref _aPartWorkerUid, value)) OnPropertyChanged(nameof(IsAngleCustomWorker)); }
    }
    public bool IsAngleCustomWorker => APartWorkerUid == 0;
    public string APartCustomName { get => _aPartCustomName; set => Set(ref _aPartCustomName, value ?? ""); }
    public string APartOrder { get => _aPartOrder; set => Set(ref _aPartOrder, value ?? ""); }
    public string APartRating { get => _aPartRating; set => Set(ref _aPartRating, value ?? ""); }
    public AngleParticipantDraft? SelectedAngleParticipant { get => _selectedAngleParticipant; set => Set(ref _selectedAngleParticipant, value); }

    public string CardSummaryText =>
        $"Matches: {MatchHistoryItems.Count}  •  Angles: {AngleHistoryItems.Count}  •  Broadcasts: {BroadcastHistoryItems.Count}";

    public string ShowSnapshot
    {
        get
        {
            var title = !string.IsNullOrWhiteSpace(_showName) ? _showName.Trim() : "(Unnamed Show)";
            var comp = Companies.FirstOrDefault(x => x.Code == _fedUid)?.Label ?? "Independent";
            var venue = Venues.FirstOrDefault(x => x.Code == _venue)?.Label ?? "Unspecified Venue";
            var dateStr = _showDate.HasValue ? _showDate.Value.ToString("MMM dd, yyyy", CultureInfo.InvariantCulture) : "No Date";
            var att = Math.Max(0, ParseInt(_attendance, 0));
            var rating = Math.Clamp(ParseInt(_overallRating, 0), 0, 100);
            var dur = Math.Max(0, ParseInt(_showDuration, 0));
            var sell = _sellOut ? " (SOLD OUT)" : "";
            return $"{title}\n{comp}  •  {dateStr}\nVenue: {venue}\nAttendance: {att:N0}{sell}  •  Rating: {rating}/100  •  {dur} min";
        }
    }

    public string Status { get => _status; private set => Set(ref _status, value); }

    // Main Commands
    public ICommand AutoNameCommand { get; }
    public ICommand ClearBroadcastDateCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    // Child CRUD Commands
    public ICommand AddBroadcastCommand { get; }
    public ICommand EditBroadcastCommand { get; }
    public ICommand DeleteBroadcastCommand { get; }
    public ICommand SaveBroadcastPopupCommand { get; }

    public ICommand AddMatchCommand { get; }
    public ICommand EditMatchCommand { get; }
    public ICommand DeleteMatchCommand { get; }
    public ICommand AddMatchCompetitorCommand { get; }
    public ICommand RemoveMatchCompetitorCommand { get; }
    public ICommand OpenAddCompetitorCommand { get; }
    public ICommand OpenEditCompetitorCommand { get; }
    public ICommand SaveCompetitorEditorCommand { get; }
    public ICommand CancelCompetitorEditorCommand { get; }
    public ICommand SaveMatchPopupCommand { get; }

    public ICommand AddAngleCommand { get; }
    public ICommand EditAngleCommand { get; }
    public ICommand DeleteAngleCommand { get; }
    public ICommand AddAngleParticipantCommand { get; }
    public ICommand RemoveAngleParticipantCommand { get; }
    public ICommand OpenAddParticipantCommand { get; }
    public ICommand OpenEditParticipantCommand { get; }
    public ICommand SaveParticipantEditorCommand { get; }
    public ICommand CancelParticipantEditorCommand { get; }
    public ICommand SaveAnglePopupCommand { get; }

    public ICommand EditSelectedSegmentCommand { get; }
    public ICommand RemoveSelectedSegmentCommand { get; }
    public ICommand MoveSegmentUpCommand { get; }
    public ICommand MoveSegmentDownCommand { get; }
    public ICommand ClosePopupCommand { get; }

    public ShowHistoryEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        Companies = LoadLookup("tblCompany", "FedUID", "Name", "None / Independent");
        _eventLinks = LoadLinkedShows("tblEvent");
        _televisionLinks = LoadLinkedShows("tblTVShow");
        RefreshLinkedShows(false);
        Brands = LoadLookup("tblBrand", "UID", "Name", "None / All Brands");
        Venues = LoadLookup("tblVenuesAndLocations", "UID", "InGameName", "Unspecified Venue");
        Broadcasters = LoadLookup("tblBroadcaster", "UID", "Name", "None");
        MatchTypes = LoadLookup("tblMatchType", "UID", "MatchName", "Standard Match");
        Workers = LoadLookup("tblWorker", "WorkerUID", "Name", "")
            .Where(w => w.Code is >= 0).ToArray();
        Titles = LoadLookup("tblTitleBelt", "UID", "TitleName", "None");

        AutoNameCommand = new RelayCommand(AutoFillRecordName);
        ClearBroadcastDateCommand = new RelayCommand(() => BroadcastDate = null);
        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(CloseWithPrompt);

        AddBroadcastCommand = new RelayCommand(() => OpenBroadcastPopup(null));
        EditBroadcastCommand = new RelayCommand(() => { if (SelectedBroadcast is not null) OpenBroadcastPopup(SelectedBroadcast); });
        DeleteBroadcastCommand = new RelayCommand(DeleteSelectedBroadcast);
        SaveBroadcastPopupCommand = new RelayCommand(SaveBroadcastPopup);

        AddMatchCommand = new RelayCommand(() => OpenMatchPopup(null));
        EditMatchCommand = new RelayCommand(() => { if (SelectedMatch is not null) OpenMatchPopup(SelectedMatch); });
        DeleteMatchCommand = new RelayCommand(DeleteSelectedMatch);
        AddMatchCompetitorCommand = new RelayCommand(AddMatchCompetitor);
        RemoveMatchCompetitorCommand = new RelayCommand(RemoveMatchCompetitor);
        OpenAddCompetitorCommand = new RelayCommand(OpenAddCompetitor);
        OpenEditCompetitorCommand = new RelayCommand(OpenEditCompetitor);
        SaveCompetitorEditorCommand = new RelayCommand(SaveCompetitorEditor);
        CancelCompetitorEditorCommand = new RelayCommand(() => IsCompetitorEditorOpen = false);
        SaveMatchPopupCommand = new RelayCommand(SaveMatchPopup);

        AddAngleCommand = new RelayCommand(() => OpenAnglePopup(null));
        EditAngleCommand = new RelayCommand(() => { if (SelectedAngle is not null) OpenAnglePopup(SelectedAngle); });
        DeleteAngleCommand = new RelayCommand(DeleteSelectedAngle);
        AddAngleParticipantCommand = new RelayCommand(AddAngleParticipant);
        RemoveAngleParticipantCommand = new RelayCommand(RemoveAngleParticipant);
        OpenAddParticipantCommand = new RelayCommand(OpenAddParticipant);
        OpenEditParticipantCommand = new RelayCommand(OpenEditParticipant);
        SaveParticipantEditorCommand = new RelayCommand(SaveParticipantEditor);
        CancelParticipantEditorCommand = new RelayCommand(() => IsParticipantEditorOpen = false);
        SaveAnglePopupCommand = new RelayCommand(SaveAnglePopup);

        EditSelectedSegmentCommand = new RelayCommand(EditSelectedSegment);
        RemoveSelectedSegmentCommand = new RelayCommand(RemoveSelectedSegment);
        MoveSegmentUpCommand = new RelayCommand(() => MoveSelectedSegment(-1));
        MoveSegmentDownCommand = new RelayCommand(() => MoveSelectedSegment(1));
        ClosePopupCommand = new RelayCommand(CloseAllPopups);

        if (recordKey is not null && int.TryParse(Convert.ToString(recordKey, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var uid) && uid > 0)
            LoadRecord(uid);
        else
            Status = "Creating a new Show History record.";
    }

    private void EditSelectedSegment()
    {
        if (SelectedCardSegment is null) return;
        if (SelectedCardSegment.MatchRow is not null)
            OpenMatchPopup(SelectedCardSegment.MatchRow);
        else if (SelectedCardSegment.AngleRow is not null)
            OpenAnglePopup(SelectedCardSegment.AngleRow);
    }

    private void RemoveSelectedSegment()
    {
        if (SelectedCardSegment is null) return;
        if (SelectedCardSegment.MatchRow is not null)
        {
            SelectedMatch = SelectedCardSegment.MatchRow;
            DeleteSelectedMatch();
        }
        else if (SelectedCardSegment.AngleRow is not null)
        {
            SelectedAngle = SelectedCardSegment.AngleRow;
            DeleteSelectedAngle();
        }
    }

    private void MoveSelectedSegment(int delta)
    {
        if (!_uid.HasValue || SelectedCardSegment is null) return;
        var idx = CardSegments.IndexOf(SelectedCardSegment);
        var targetIdx = idx + delta;
        if (idx < 0 || targetIdx < 0 || targetIdx >= CardSegments.Count) return;

        var current = CardSegments[idx];
        var other = CardSegments[targetIdx];
        var newOrderA = other.Order;
        var newOrderB = current.Order;
        if (newOrderA == newOrderB)
            newOrderA = Math.Max(1, newOrderB + delta);

        try
        {
            using var conn = OpenConnection(readOnly: false);
            UpdateSegmentOrder(conn, current, newOrderA);
            UpdateSegmentOrder(conn, other, newOrderB);
            LoadChildHistories(conn, _uid.Value);
            SelectedCardSegment = CardSegments.FirstOrDefault(s =>
                s.IsMatch == current.IsMatch &&
                (s.IsMatch ? s.MatchRow?.Uid == current.MatchRow?.Uid : s.AngleRow?.Uid == current.AngleRow?.Uid));
            Status = "Updated show card order.";
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError("Unable to reorder segment.\n\n" + ex.Message, "Show Card");
        }
    }

    private static void UpdateSegmentOrder(OleDbConnection conn, ShowCardSegmentRow seg, int order)
    {
        using var cmd = conn.CreateCommand();
        if (seg.IsMatch && seg.MatchRow is not null)
        {
            cmd.CommandText = "UPDATE [tblMatchHistory] SET [MatchOrder] = ? WHERE [UID] = ?";
            cmd.Parameters.Add("@p1", OleDbType.SmallInt).Value = (short)Math.Clamp(order, 1, 999);
            cmd.Parameters.Add("@p2", OleDbType.Integer).Value = seg.MatchRow.Uid;
            cmd.ExecuteNonQuery();
        }
        else if (seg.AngleRow is not null)
        {
            cmd.CommandText = "UPDATE [tblAngleHistory] SET [AngleOrder] = ? WHERE [UID] = ?";
            cmd.Parameters.Add("@p1", OleDbType.SmallInt).Value = (short)Math.Clamp(order, 1, 999);
            cmd.Parameters.Add("@p2", OleDbType.Integer).Value = seg.AngleRow.Uid;
            cmd.ExecuteNonQuery();
        }
    }

    private void RebuildCardSegments()
    {
        CardSegments.Clear();
        static string ShortSlot(int p) => p switch
        {
            1 => "Pre",
            2 => "Main",
            3 => "Post",
            _ => $"Unknown ({p})"
        };

        var combined = new List<ShowCardSegmentRow>();
        foreach (var m in MatchHistoryItems)
        {
            var summary = !string.IsNullOrWhiteSpace(m.RecordName) ? m.RecordName : m.MatchTypeName;
            combined.Add(new ShowCardSegmentRow(m.MatchOrder, ShortSlot(m.MatchPlacement), true, summary, m.MatchDuration, m.MatchRating, m, null));
        }
        foreach (var a in AngleHistoryItems)
        {
            var summary = !string.IsNullOrWhiteSpace(a.RecordName) ? a.RecordName : "Angle Segment";
            combined.Add(new ShowCardSegmentRow(a.AngleOrder, ShortSlot(a.AnglePlacement), false, summary, a.AngleDuration, a.AngleRating, null, a));
        }

        foreach (var seg in combined.OrderBy(s => s.Order).ThenBy(s => s.IsMatch ? 0 : 1))
            CardSegments.Add(seg);
    }

    private void CloseAllPopups()
    {
        IsBroadcastPopupOpen = false;
        IsMatchPopupOpen = false;
        IsAnglePopupOpen = false;
        IsCompetitorEditorOpen = false;
        IsParticipantEditorOpen = false;
    }

    private bool EnsureShowSavedBeforeChildEdit()
    {
        if (_uid.HasValue) return true;
        if (string.IsNullOrWhiteSpace(_showName) && string.IsNullOrWhiteSpace(_recordName))
        {
            PwrMessageBox.ShowWarning("Enter a Show Name and save this Show History record before adding segments or broadcasts.", "Show History");
            return false;
        }
        return SaveHeaderOnly();
    }

    // =========================================================================
    // BROADCAST HISTORY POPUP (760x520)
    // =========================================================================
    private void OpenBroadcastPopup(ShowHistoryBroadcastRow? row)
    {
        if (!EnsureShowSavedBeforeChildEdit()) return;
        CloseAllPopups();
        if (row is null)
        {
            _editingBroadcastUid = null;
            BcBroadcasterUid = Broadcasters.Count > 1 ? (Broadcasters[1].Code ?? 0) : 0;
            BcBroadcastDate = _broadcastDate ?? _showDate ?? DateTime.Today;
            BcViewers = "0";
            BcPpvBuys = "0";
        }
        else
        {
            _editingBroadcastUid = row.Uid;
            BcBroadcasterUid = row.BroadcasterUid;
            BcBroadcastDate = row.BroadcastDate;
            BcViewers = row.Viewers.ToString(CultureInfo.InvariantCulture);
            BcPpvBuys = row.PpvBuys.ToString(CultureInfo.InvariantCulture);
        }
        OnPropertyChanged(nameof(BroadcastPopupTitle));
        IsBroadcastPopupOpen = true;
    }

    private void SaveBroadcastPopup()
    {
        if (!_uid.HasValue) return;
        var viewers = Math.Clamp(ParseInt(_bcViewers, 0), 0, 100000000);
        var buys = Math.Clamp(ParseInt(_bcPpvBuys, 0), 0, 20000000);

        try
        {
            using var conn = OpenConnection(readOnly: false);
            if (_editingBroadcastUid.HasValue)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblBroadcastHistory] SET
                        [Broadcaster] = ?, [BroadcastDate] = ?, [Viewers] = ?, [PPVBuys] = ?
                    WHERE [UID] = ?
                    """;
                cmd.Parameters.Add("@p1", OleDbType.Integer).Value = _bcBroadcasterUid;
                cmd.Parameters.Add("@p2", OleDbType.Date).Value = _bcBroadcastDate.HasValue ? _bcBroadcastDate.Value : DBNull.Value;
                cmd.Parameters.Add("@p3", OleDbType.Integer).Value = viewers;
                cmd.Parameters.Add("@p4", OleDbType.Integer).Value = buys;
                cmd.Parameters.Add("@uid", OleDbType.Integer).Value = _editingBroadcastUid.Value;
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = NextTableUid(conn, "tblBroadcastHistory");
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblBroadcastHistory] ([UID], [ShowHistory], [Broadcaster], [BroadcastDate], [Viewers], [PPVBuys])
                    VALUES (?, ?, ?, ?, ?, ?)
                    """;
                cmd.Parameters.Add("@p1", OleDbType.Integer).Value = nextUid;
                cmd.Parameters.Add("@p2", OleDbType.Integer).Value = _uid.Value;
                cmd.Parameters.Add("@p3", OleDbType.Integer).Value = _bcBroadcasterUid;
                cmd.Parameters.Add("@p4", OleDbType.Date).Value = _bcBroadcastDate.HasValue ? _bcBroadcastDate.Value : DBNull.Value;
                cmd.Parameters.Add("@p5", OleDbType.Integer).Value = viewers;
                cmd.Parameters.Add("@p6", OleDbType.Integer).Value = buys;
                cmd.ExecuteNonQuery();
            }

            LoadChildHistories(conn, _uid.Value);
            IsBroadcastPopupOpen = false;
            Status = "Saved Broadcast History entry.";
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError("Unable to save Broadcast History.\n\n" + ex.Message, "Broadcast History");
        }
    }

    private void DeleteSelectedBroadcast()
    {
        if (!_uid.HasValue || SelectedBroadcast is null) return;
        if (!PwrMessageBox.Confirm($"Delete broadcast '{SelectedBroadcast.BroadcasterName}'?", "Delete Broadcast")) return;
        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblBroadcastHistory] WHERE [UID] = ?";
            cmd.Parameters.Add("@p1", OleDbType.Integer).Value = SelectedBroadcast.Uid;
            cmd.ExecuteNonQuery();
            LoadChildHistories(conn, _uid.Value);
            Status = "Deleted Broadcast History entry.";
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError("Unable to delete Broadcast History.\n\n" + ex.Message, "Broadcast History");
        }
    }

    // =========================================================================
    // MATCH HISTORY POPUP (900x680) + COMPETITORS
    // =========================================================================
    private void OpenMatchPopup(ShowHistoryMatchRow? row)
    {
        if (!EnsureShowSavedBeforeChildEdit()) return;
        CloseAllPopups();
        MatchCompetitors.Clear();

        if (row is null)
        {
            _editingMatchUid = null;
            MRecordName = "";
            MOrder = (CardSegments.Count + 1).ToString(CultureInfo.InvariantCulture);
            MPlacement = 2;
            MMatchTypeUid = MatchTypes.Count > 1 ? (MatchTypes[1].Code ?? 0) : 0;
            MDuration = "12";
            MRating = "75";
            MResult = 0;
            MWinningSide = 1;
            _mVictorUid = 0;
            _mDefeatedUid = 0;
            MTitle1Uid = 0; MTitle1Changed = false;
            MTitle2Uid = 0; MTitle2Changed = false;
            MTitle3Uid = 0; MTitle3Changed = false;
            MNotes = "";
            _originalMatchNotes = "";
        }
        else
        {
            _editingMatchUid = row.Uid;
            MRecordName = row.RecordName;
            MOrder = row.MatchOrder.ToString(CultureInfo.InvariantCulture);
            MPlacement = row.MatchPlacement;
            MMatchTypeUid = row.MatchTypeUid;
            MDuration = row.MatchDuration.ToString(CultureInfo.InvariantCulture);
            MRating = row.MatchRating.ToString(CultureInfo.InvariantCulture);
            MResult = row.MatchResult;
            MWinningSide = row.WinningSide;
            _mVictorUid = row.VictorUid;
            _mDefeatedUid = row.DefeatedUid;
            MTitle1Uid = row.Title1Uid; MTitle1Changed = row.Title1ChangedHands;
            MTitle2Uid = row.Title2Uid; MTitle2Changed = row.Title2ChangedHands;
            MTitle3Uid = row.Title3Uid; MTitle3Changed = row.Title3ChangedHands;
            _originalMatchNotes = row.MatchNotes;
            MNotes = HistoricalWorkerReference.UserNotes(row.MatchNotes);
            LoadMatchCompetitors(row.Uid);
            for (int i = 0; i < MatchCompetitors.Count; i++)
                if (MatchCompetitors[i].CompetitorOrder != i + 1)
                    MatchCompetitors[i] = MatchCompetitors[i] with { CompetitorOrder = i + 1 };
        }

        RefreshCompetitorResults(
            HistoricalWorkerReference.RestoreResultOrder(_mVictorUid, _originalMatchNotes, "victor", MatchCompetitors, MWinningSide),
            HistoricalWorkerReference.RestoreResultOrder(_mDefeatedUid, _originalMatchNotes, "defeated", MatchCompetitors, MWinningSide));
        MCompWorkerUid = 0;
        MCompCustomName = "";
        MCompSide = 1;
        MCompRating = "75";
        OnPropertyChanged(nameof(MatchPopupTitle));
        IsMatchPopupOpen = true;
    }

    private void LoadMatchCompetitors(int matchHistoryUid)
    {
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT [Worker], [WorkerName], [CompetitorOrder], [Side], [IndividualRating]
                FROM [tblMatchHistoryCompetitors]
                WHERE [MatchHistory] = ?
                ORDER BY [CompetitorOrder], [UID]
                """;
            cmd.Parameters.Add("@p1", OleDbType.Integer).Value = matchHistoryUid;
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var wUid = r.IsDBNull(0) ? 0 : Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                var wName = r.IsDBNull(1) ? "" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? "";
                if (string.IsNullOrWhiteSpace(wName))
                    wName = wUid == HistoricalWorkerReference.CustomUid ? "" :
                        Workers.FirstOrDefault(x => x.Code == wUid)?.Label ?? $"Worker #{wUid}";
                var order = r.IsDBNull(2) ? MatchCompetitors.Count + 1 : Convert.ToInt32(r.GetValue(2), CultureInfo.InvariantCulture);
                var side = r.IsDBNull(3) ? 1 : Convert.ToInt32(r.GetValue(3), CultureInfo.InvariantCulture);
                var rating = r.IsDBNull(4) ? 0 : Convert.ToInt32(r.GetValue(4), CultureInfo.InvariantCulture);
                MatchCompetitors.Add(new MatchCompetitorDraft(wUid, wName, order, side, rating));
            }
        }
        catch { }
    }

    private void RefreshCompetitorResults(int? victor, int? defeated)
    {
        _refreshingResultOptions = true;
        try
        {
            var duplicateNames = MatchCompetitors.GroupBy(c => c.WorkerName, StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            _competitorResultOptions = new[] { new WorkerOption(0, "None") }
                .Concat(MatchCompetitors.Select(c => new WorkerOption(c.CompetitorOrder,
                    duplicateNames.Contains(c.WorkerName) ? $"{c.WorkerName} (Team {c.Side}, #{c.CompetitorOrder})" : c.WorkerName)))
                .ToArray();
            _mVictorOrder = victor;
            _mDefeatedOrder = defeated;
            OnPropertyChanged(nameof(CompetitorResultOptions));
            OnPropertyChanged(nameof(MVictorOrder));
            OnPropertyChanged(nameof(MDefeatedOrder));
        }
        finally { _refreshingResultOptions = false; }
    }

    private bool TryAppearanceName(int uid, string typedName, out int storedUid, out string name)
    {
        if (HistoricalWorkerReference.TryAppearance(uid, typedName, Workers, out storedUid, out name)) return true;
        PwrMessageBox.ShowWarning(uid == 0
            ? "Enter a name in Custom or select a worker."
            : "Select a worker or enter a custom name.", "Show History");
        return false;
    }

    private void OpenAddCompetitor()
    {
        _editingCompetitorIndex = -1;
        MCompWorkerUid = 0;
        MCompCustomName = "";
        MCompSide = MatchCompetitors.Count % 2 == 0 ? 1 : 2;
        MCompRating = "75";
        OnPropertyChanged(nameof(CompetitorEditorTitle));
        IsCompetitorEditorOpen = true;
    }

    private void OpenEditCompetitor()
    {
        if (SelectedMatchCompetitor is null) return;
        _editingCompetitorIndex = MatchCompetitors.IndexOf(SelectedMatchCompetitor);
        if (_editingCompetitorIndex < 0) return;
        MCompWorkerUid = SelectedMatchCompetitor.WorkerUid == HistoricalWorkerReference.CustomUid ? 0 : SelectedMatchCompetitor.WorkerUid;
        MCompCustomName = IsMatchCustomWorker ? SelectedMatchCompetitor.WorkerName : "";
        MCompSide = Math.Clamp(SelectedMatchCompetitor.Side, 1, 4);
        MCompRating = SelectedMatchCompetitor.IndividualRating.ToString(CultureInfo.InvariantCulture);
        OnPropertyChanged(nameof(CompetitorEditorTitle));
        IsCompetitorEditorOpen = true;
    }

    private void SaveCompetitorEditor()
    {
        if (!TryAppearanceName(_mCompWorkerUid, _mCompCustomName, out int storedUid, out var wName)) return;
        var side = Math.Clamp(_mCompSide, 1, 4);
        var rating = Math.Clamp(ParseInt(_mCompRating, 75), 0, 100);
        if (_editingCompetitorIndex >= 0 && _editingCompetitorIndex < MatchCompetitors.Count)
        {
            var previous = MatchCompetitors[_editingCompetitorIndex];
            if (storedUid > 0 && previous.WorkerUid == storedUid && !string.IsNullOrWhiteSpace(previous.WorkerName))
                wName = previous.WorkerName;
            var updated = new MatchCompetitorDraft(storedUid, wName, _editingCompetitorIndex + 1, side, rating);
            MatchCompetitors[_editingCompetitorIndex] = updated;
            SelectedMatchCompetitor = updated;
        }
        else
        {
            var added = new MatchCompetitorDraft(storedUid, wName, MatchCompetitors.Count + 1, side, rating);
            MatchCompetitors.Add(added);
            SelectedMatchCompetitor = added;
        }
        RefreshCompetitorResults(MVictorOrder, MDefeatedOrder);
        IsCompetitorEditorOpen = false;
    }

    private void AddMatchCompetitor()
    {
        if (!TryAppearanceName(_mCompWorkerUid, _mCompCustomName, out int storedUid, out var wName)) return;
        var rating = Math.Clamp(ParseInt(_mCompRating, 75), 0, 100);
        MatchCompetitors.Add(new MatchCompetitorDraft(storedUid, wName, MatchCompetitors.Count + 1, Math.Clamp(_mCompSide, 1, 4), rating));
        RefreshCompetitorResults(MVictorOrder, MDefeatedOrder);
    }

    private void RemoveMatchCompetitor()
    {
        if (SelectedMatchCompetitor is null) return;
        int removedOrder = SelectedMatchCompetitor.CompetitorOrder;
        int? Adjust(int? order) => order == removedOrder ? 0 : order > removedOrder ? order - 1 : order;
        var victor = Adjust(MVictorOrder);
        var defeated = Adjust(MDefeatedOrder);
        MatchCompetitors.Remove(SelectedMatchCompetitor);
        for (var i = 0; i < MatchCompetitors.Count; i++)
            MatchCompetitors[i] = MatchCompetitors[i] with { CompetitorOrder = i + 1 };
        RefreshCompetitorResults(victor, defeated);
    }

    private void SaveMatchPopup()
    {
        var invalidClassification = DatabaseClassificationCatalog.InvalidSelection(
            ("Match Placement", DatabaseClassificationCatalog.ShowPlacement, _mPlacement),
            ("Result", DatabaseClassificationCatalog.ShowHistoryResult, _mResult));
        if (invalidClassification is not null)
        {
            PwrMessageBox.ShowWarning(invalidClassification, "Invalid Classification");
            return;
        }

        if (!_uid.HasValue) return;
        if (IsCompetitorEditorOpen)
        {
            PwrMessageBox.ShowWarning("Apply or cancel the competitor edit first.", "Match History");
            return;
        }
        var victor = MatchCompetitors.FirstOrDefault(c => c.CompetitorOrder == MVictorOrder);
        var defeated = MatchCompetitors.FirstOrDefault(c => c.CompetitorOrder == MDefeatedOrder);
        // Do not silently replace an ambiguous old -1 result. Ask the user to select
        // an actual competitor (or None) to resolve it before saving the edited match.
        if (MVictorOrder is null || MDefeatedOrder is null)
        {
            PwrMessageBox.ShowWarning("Choose Victor and Defeated from the competitors (or None) before saving.", "Match History");
            return;
        }
        _mVictorUid = victor?.WorkerUid ?? 0;
        _mDefeatedUid = defeated?.WorkerUid ?? 0;
        var resultNotes = HistoricalWorkerReference.SaveResultNotes(MNotes, victor, defeated);
        var recName = string.IsNullOrWhiteSpace(_mRecordName)
            ? (MatchTypes.FirstOrDefault(x => x.Code == _mMatchTypeUid)?.Label ?? "Match")
            : _mRecordName.Trim();
        var order = (short)Math.Clamp(ParseInt(_mOrder, 1), 1, 99);
        var duration = Math.Clamp(ParseInt(_mDuration, 12), 0, 240);
        var rating = (byte)Math.Clamp(ParseInt(_mRating, 75), 0, 100);

        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var tx = conn.BeginTransaction();
            int matchUid;
            if (_editingMatchUid.HasValue)
            {
                matchUid = _editingMatchUid.Value;
                using var cmd = conn.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = """
                    UPDATE [tblMatchHistory] SET
                        [RecordName] = ?, [MatchOrder] = ?, [MatchType] = ?, [MatchRating] = ?, [MatchDuration] = ?,
                        [MatchResult] = ?, [WinningSide] = ?, [Victor] = ?, [Defeated] = ?,
                        [Title1] = ?, [Title1ChangedHands] = ?, [Title2] = ?, [Title2ChangedHands] = ?,
                        [Title3] = ?, [Title3ChangedHands] = ?, [MatchNotes] = ?, [MatchPlacement] = ?
                    WHERE [UID] = ?
                    """;
                AddMatchParameters(cmd, recName, order, rating, duration, resultNotes);
                cmd.Parameters.Add("@uid", OleDbType.Integer).Value = matchUid;
                cmd.ExecuteNonQuery();
            }
            else
            {
                matchUid = NextTableUid(conn, "tblMatchHistory", tx);
                using var cmd = conn.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = """
                    INSERT INTO [tblMatchHistory] (
                        [UID], [ShowHistory], [RecordName], [MatchOrder], [MatchType], [MatchRating], [MatchDuration],
                        [MatchResult], [WinningSide], [Victor], [Defeated],
                        [Title1], [Title1ChangedHands], [Title2], [Title2ChangedHands],
                        [Title3], [Title3ChangedHands], [MatchNotes], [MatchPlacement]
                    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """;
                cmd.Parameters.Add("@uid", OleDbType.Integer).Value = matchUid;
                cmd.Parameters.Add("@sh", OleDbType.Integer).Value = _uid.Value;
                AddMatchParameters(cmd, recName, order, rating, duration, resultNotes);
                cmd.ExecuteNonQuery();
            }

            // Replace competitors cleanly
            using (var del = conn.CreateCommand())
            {
                del.Transaction = tx;
                del.CommandText = "DELETE FROM [tblMatchHistoryCompetitors] WHERE [MatchHistory] = ?";
                del.Parameters.Add("@p1", OleDbType.Integer).Value = matchUid;
                del.ExecuteNonQuery();
            }
            var compNextUid = NextTableUid(conn, "tblMatchHistoryCompetitors", tx);
            for (var i = 0; i < MatchCompetitors.Count; i++)
            {
                var c = MatchCompetitors[i];
                using var ins = conn.CreateCommand();
                ins.Transaction = tx;
                ins.CommandText = """
                    INSERT INTO [tblMatchHistoryCompetitors]
                        ([UID], [MatchHistory], [Worker], [WorkerName], [CompetitorOrder], [Side], [IndividualRating])
                    VALUES (?, ?, ?, ?, ?, ?, ?)
                    """;
                ins.Parameters.Add("@p1", OleDbType.Integer).Value = compNextUid++;
                ins.Parameters.Add("@p2", OleDbType.Integer).Value = matchUid;
                ins.Parameters.Add("@p3", OleDbType.Integer).Value = c.WorkerUid;
                ins.Parameters.AddWithValue("@p4", c.WorkerName);
                ins.Parameters.Add("@p5", OleDbType.UnsignedTinyInt).Value = (byte)(i + 1);
                ins.Parameters.Add("@p6", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(c.Side, 1, 4);
                ins.Parameters.Add("@p7", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(c.IndividualRating, 0, 100);
                ins.ExecuteNonQuery();
            }

            tx.Commit();
            LoadChildHistories(conn, _uid.Value);
            IsMatchPopupOpen = false;
            Status = $"Saved Match History '{recName}'.";
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError("Unable to save Match History.\n\n" + ex.Message, "Match History");
        }
    }

    private void AddMatchParameters(OleDbCommand cmd, string recName, short order, byte rating, int duration, string resultNotes)
    {
        cmd.Parameters.AddWithValue("@p1", recName);
        cmd.Parameters.Add("@p2", OleDbType.SmallInt).Value = order;
        cmd.Parameters.Add("@p3", OleDbType.Integer).Value = _mMatchTypeUid;
        cmd.Parameters.Add("@p4", OleDbType.UnsignedTinyInt).Value = rating;
        cmd.Parameters.Add("@p5", OleDbType.Integer).Value = duration;
        cmd.Parameters.Add("@p6", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_mResult, 0, 255);
        cmd.Parameters.Add("@p7", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_mWinningSide, 0, 255);
        cmd.Parameters.Add("@p8", OleDbType.Integer).Value = _mVictorUid;
        cmd.Parameters.Add("@p9", OleDbType.Integer).Value = _mDefeatedUid;
        cmd.Parameters.Add("@p10", OleDbType.Integer).Value = _mTitle1Uid;
        cmd.Parameters.Add("@p11", OleDbType.Boolean).Value = _mTitle1Changed;
        cmd.Parameters.Add("@p12", OleDbType.Integer).Value = _mTitle2Uid;
        cmd.Parameters.Add("@p13", OleDbType.Boolean).Value = _mTitle2Changed;
        cmd.Parameters.Add("@p14", OleDbType.Integer).Value = _mTitle3Uid;
        cmd.Parameters.Add("@p15", OleDbType.Boolean).Value = _mTitle3Changed;
        cmd.Parameters.AddWithValue("@p16", resultNotes);
        cmd.Parameters.Add("@p17", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_mPlacement, 0, 255);
    }

    private void DeleteSelectedMatch()
    {
        if (!_uid.HasValue || SelectedMatch is null) return;
        if (!PwrMessageBox.Confirm($"Delete match '{SelectedMatch.RecordName}'?", "Delete Match")) return;
        try
        {
            using var conn = OpenConnection(readOnly: false);
            using (var delC = conn.CreateCommand())
            {
                delC.CommandText = "DELETE FROM [tblMatchHistoryCompetitors] WHERE [MatchHistory] = ?";
                delC.Parameters.Add("@p1", OleDbType.Integer).Value = SelectedMatch.Uid;
                delC.ExecuteNonQuery();
            }
            using (var delM = conn.CreateCommand())
            {
                delM.CommandText = "DELETE FROM [tblMatchHistory] WHERE [UID] = ?";
                delM.Parameters.Add("@p1", OleDbType.Integer).Value = SelectedMatch.Uid;
                delM.ExecuteNonQuery();
            }
            LoadChildHistories(conn, _uid.Value);
            Status = "Deleted Match History entry.";
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError("Unable to delete Match History.\n\n" + ex.Message, "Match History");
        }
    }

    // =========================================================================
    // ANGLE HISTORY POPUP (900x680) + PARTICIPANTS
    // =========================================================================
    private void OpenAnglePopup(ShowHistoryAngleRow? row)
    {
        if (!EnsureShowSavedBeforeChildEdit()) return;
        CloseAllPopups();
        AngleParticipants.Clear();

        if (row is null)
        {
            _editingAngleUid = null;
            ARecordName = "";
            AOrder = (CardSegments.Count + 1).ToString(CultureInfo.InvariantCulture);
            APlacement = 2;
            ADuration = "6";
            ARating = "75";
            AOutput = "";
        }
        else
        {
            _editingAngleUid = row.Uid;
            ARecordName = row.RecordName;
            AOrder = row.AngleOrder.ToString(CultureInfo.InvariantCulture);
            APlacement = row.AnglePlacement;
            ADuration = row.AngleDuration.ToString(CultureInfo.InvariantCulture);
            ARating = row.AngleRating.ToString(CultureInfo.InvariantCulture);
            AOutput = row.AngleOutput;
            LoadAngleParticipants(row.Uid);
        }

        APartWorkerUid = 0;
        APartCustomName = "";
        APartOrder = (AngleParticipants.Count + 1).ToString(CultureInfo.InvariantCulture);
        APartRating = "75";
        OnPropertyChanged(nameof(AnglePopupTitle));
        IsAnglePopupOpen = true;
    }

    private void LoadAngleParticipants(int angleHistoryUid)
    {
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT [Worker], [WorkerName], [ParticipantOrder], [IndividualRating]
                FROM [tblAngleHistoryParticipants]
                WHERE [AngleHistory] = ?
                ORDER BY [ParticipantOrder]
                """;
            cmd.Parameters.Add("@p1", OleDbType.Integer).Value = angleHistoryUid;
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var wUid = r.IsDBNull(0) ? 0 : Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                var wName = r.IsDBNull(1) ? "" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? "";
                if (string.IsNullOrWhiteSpace(wName))
                    wName = wUid == HistoricalWorkerReference.CustomUid ? "" :
                        Workers.FirstOrDefault(x => x.Code == wUid)?.Label ?? $"Worker #{wUid}";
                var order = r.IsDBNull(2) ? AngleParticipants.Count + 1 : Convert.ToInt32(r.GetValue(2), CultureInfo.InvariantCulture);
                var rating = r.IsDBNull(3) ? 0 : Convert.ToInt32(r.GetValue(3), CultureInfo.InvariantCulture);
                AngleParticipants.Add(new AngleParticipantDraft(wUid, wName, order, rating));
            }
        }
        catch { }
    }

    private void OpenAddParticipant()
    {
        _editingParticipantIndex = -1;
        APartWorkerUid = 0;
        APartCustomName = "";
        APartOrder = (AngleParticipants.Count + 1).ToString(CultureInfo.InvariantCulture);
        APartRating = "75";
        OnPropertyChanged(nameof(ParticipantEditorTitle));
        IsParticipantEditorOpen = true;
    }

    private void OpenEditParticipant()
    {
        if (SelectedAngleParticipant is null) return;
        _editingParticipantIndex = AngleParticipants.IndexOf(SelectedAngleParticipant);
        if (_editingParticipantIndex < 0) return;
        APartWorkerUid = SelectedAngleParticipant.WorkerUid == HistoricalWorkerReference.CustomUid ? 0 : SelectedAngleParticipant.WorkerUid;
        APartCustomName = IsAngleCustomWorker ? SelectedAngleParticipant.WorkerName : "";
        APartOrder = SelectedAngleParticipant.ParticipantOrder.ToString(CultureInfo.InvariantCulture);
        APartRating = SelectedAngleParticipant.IndividualRating.ToString(CultureInfo.InvariantCulture);
        OnPropertyChanged(nameof(ParticipantEditorTitle));
        IsParticipantEditorOpen = true;
    }

    private void SaveParticipantEditor()
    {
        if (!TryAppearanceName(_aPartWorkerUid, _aPartCustomName, out int storedUid, out var wName)) return;
        var order = Math.Clamp(ParseInt(_aPartOrder, AngleParticipants.Count + 1), 1, 99);
        var rating = Math.Clamp(ParseInt(_aPartRating, 75), 0, 100);
        if (_editingParticipantIndex >= 0 && _editingParticipantIndex < AngleParticipants.Count)
        {
            var previous = AngleParticipants[_editingParticipantIndex];
            if (storedUid > 0 && previous.WorkerUid == storedUid && !string.IsNullOrWhiteSpace(previous.WorkerName))
                wName = previous.WorkerName;
            var updated = new AngleParticipantDraft(storedUid, wName, order, rating);
            AngleParticipants[_editingParticipantIndex] = updated;
            SelectedAngleParticipant = updated;
        }
        else
        {
            var added = new AngleParticipantDraft(storedUid, wName, order, rating);
            AngleParticipants.Add(added);
            SelectedAngleParticipant = added;
        }
        IsParticipantEditorOpen = false;
    }

    private void AddAngleParticipant()
    {
        if (!TryAppearanceName(_aPartWorkerUid, _aPartCustomName, out int storedUid, out var wName)) return;
        var order = Math.Clamp(ParseInt(_aPartOrder, AngleParticipants.Count + 1), 1, 99);
        var rating = Math.Clamp(ParseInt(_aPartRating, 75), 0, 100);
        AngleParticipants.Add(new AngleParticipantDraft(storedUid, wName, order, rating));
        APartOrder = (AngleParticipants.Count + 1).ToString(CultureInfo.InvariantCulture);
    }

    private void RemoveAngleParticipant()
    {
        if (SelectedAngleParticipant is null) return;
        AngleParticipants.Remove(SelectedAngleParticipant);
    }

    private void SaveAnglePopup()
    {
        var invalidClassification = DatabaseClassificationCatalog.InvalidSelection(
            ("Angle Placement", DatabaseClassificationCatalog.ShowPlacement, _aPlacement));
        if (invalidClassification is not null)
        {
            PwrMessageBox.ShowWarning(invalidClassification, "Invalid Classification");
            return;
        }

        if (!_uid.HasValue) return;
        if (IsParticipantEditorOpen)
        {
            PwrMessageBox.ShowWarning("Apply or cancel the participant edit first.", "Angle History");
            return;
        }
        var recName = string.IsNullOrWhiteSpace(_aRecordName) ? "Angle Segment" : _aRecordName.Trim();
        var order = (short)Math.Clamp(ParseInt(_aOrder, 1), 1, 99);
        var duration = Math.Clamp(ParseInt(_aDuration, 6), 1, 120);
        var rating = (byte)Math.Clamp(ParseInt(_aRating, 75), 0, 100);

        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var tx = conn.BeginTransaction();
            int angleUid;
            if (_editingAngleUid.HasValue)
            {
                angleUid = _editingAngleUid.Value;
                using var cmd = conn.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = """
                    UPDATE [tblAngleHistory] SET
                        [RecordName] = ?, [AngleOrder] = ?, [AngleRating] = ?, [AngleDuration] = ?,
                        [AnglePlacement] = ?, [AngleOutput] = ?
                    WHERE [UID] = ?
                    """;
                cmd.Parameters.AddWithValue("@p1", recName);
                cmd.Parameters.Add("@p2", OleDbType.SmallInt).Value = order;
                cmd.Parameters.Add("@p3", OleDbType.UnsignedTinyInt).Value = rating;
                cmd.Parameters.Add("@p4", OleDbType.Integer).Value = duration;
                cmd.Parameters.Add("@p5", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_aPlacement, 0, 255);
                cmd.Parameters.AddWithValue("@p6", _aOutput.Trim());
                cmd.Parameters.Add("@uid", OleDbType.Integer).Value = angleUid;
                cmd.ExecuteNonQuery();
            }
            else
            {
                angleUid = NextTableUid(conn, "tblAngleHistory", tx);
                using var cmd = conn.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = """
                    INSERT INTO [tblAngleHistory]
                        ([UID], [ShowHistory], [RecordName], [AngleOrder], [AngleRating], [AngleDuration], [AnglePlacement], [AngleOutput])
                    VALUES (?, ?, ?, ?, ?, ?, ?, ?)
                    """;
                cmd.Parameters.Add("@p1", OleDbType.Integer).Value = angleUid;
                cmd.Parameters.Add("@p2", OleDbType.Integer).Value = _uid.Value;
                cmd.Parameters.AddWithValue("@p3", recName);
                cmd.Parameters.Add("@p4", OleDbType.SmallInt).Value = order;
                cmd.Parameters.Add("@p5", OleDbType.UnsignedTinyInt).Value = rating;
                cmd.Parameters.Add("@p6", OleDbType.Integer).Value = duration;
                cmd.Parameters.Add("@p7", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_aPlacement, 0, 255);
                cmd.Parameters.AddWithValue("@p8", _aOutput.Trim());
                cmd.ExecuteNonQuery();
            }

            // Replace participants cleanly
            using (var del = conn.CreateCommand())
            {
                del.Transaction = tx;
                del.CommandText = "DELETE FROM [tblAngleHistoryParticipants] WHERE [AngleHistory] = ?";
                del.Parameters.Add("@p1", OleDbType.Integer).Value = angleUid;
                del.ExecuteNonQuery();
            }
            foreach (var p in AngleParticipants)
            {
                using var ins = conn.CreateCommand();
                ins.Transaction = tx;
                ins.CommandText = """
                    INSERT INTO [tblAngleHistoryParticipants]
                        ([AngleHistory], [Worker], [WorkerName], [ParticipantOrder], [IndividualRating])
                    VALUES (?, ?, ?, ?, ?)
                    """;
                ins.Parameters.Add("@p1", OleDbType.Integer).Value = angleUid;
                ins.Parameters.Add("@p2", OleDbType.Integer).Value = p.WorkerUid;
                ins.Parameters.AddWithValue("@p3", p.WorkerName);
                ins.Parameters.Add("@p4", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(p.ParticipantOrder, 1, 255);
                ins.Parameters.Add("@p5", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(p.IndividualRating, 0, 100);
                ins.ExecuteNonQuery();
            }

            tx.Commit();
            LoadChildHistories(conn, _uid.Value);
            IsAnglePopupOpen = false;
            Status = $"Saved Angle History '{recName}'.";
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError("Unable to save Angle History.\n\n" + ex.Message, "Angle History");
        }
    }

    private void DeleteSelectedAngle()
    {
        if (!_uid.HasValue || SelectedAngle is null) return;
        if (!PwrMessageBox.Confirm($"Delete angle '{SelectedAngle.RecordName}'?", "Delete Angle")) return;
        try
        {
            using var conn = OpenConnection(readOnly: false);
            using (var delP = conn.CreateCommand())
            {
                delP.CommandText = "DELETE FROM [tblAngleHistoryParticipants] WHERE [AngleHistory] = ?";
                delP.Parameters.Add("@p1", OleDbType.Integer).Value = SelectedAngle.Uid;
                delP.ExecuteNonQuery();
            }
            using (var delA = conn.CreateCommand())
            {
                delA.CommandText = "DELETE FROM [tblAngleHistory] WHERE [UID] = ?";
                delA.Parameters.Add("@p1", OleDbType.Integer).Value = SelectedAngle.Uid;
                delA.ExecuteNonQuery();
            }
            LoadChildHistories(conn, _uid.Value);
            Status = "Deleted Angle History entry.";
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError("Unable to delete Angle History.\n\n" + ex.Message, "Angle History");
        }
    }

    // =========================================================================
    // MAIN SHOW HISTORY LOAD / SAVE / DELETE
    // =========================================================================
    private void AutoFillRecordName()
    {
        var name = _showName.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            Status = "Enter a Show Name first to auto-fill Record Name.";
            return;
        }
        var dateTag = _showDate.HasValue ? _showDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "";
        RecordName = string.IsNullOrWhiteSpace(dateTag) ? name : $"{name} ({dateTag})";
    }

    private void LoadRecord(int uid)
    {
        _isLoading = true;
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT [UID], [RecordName], [ShowName], [FedUID], [ShowType], [ShowUID], [Brand],
                       [ShowDate], [BroadcastDate], [Region], [Venue], [Attendance], [OverallRating],
                       [SellOut], [ShowDuration], [ShowDescription]
                FROM [tblShowHistory]
                WHERE [UID] = ?
                """;
            cmd.Parameters.AddWithValue("@p1", uid);

            using var r = cmd.ExecuteReader();
            if (!r.Read())
            {
                Status = $"Show History #{uid} was not found.";
                return;
            }

            static int ReadInt(OleDbDataReader rd, int idx) => rd.IsDBNull(idx) ? 0 : Convert.ToInt32(rd.GetValue(idx), CultureInfo.InvariantCulture);

            _uid = uid;
            _recordName = r.IsDBNull(1) ? "" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? "";
            _showName = r.IsDBNull(2) ? "" : Convert.ToString(r.GetValue(2), CultureInfo.InvariantCulture) ?? "";
            _fedUid = ReadInt(r, 3);
            _showType = ReadInt(r, 4);
            _showUid = ReadInt(r, 5);
            _brand = ReadInt(r, 6);
            _showDate = r.IsDBNull(7) ? null : Convert.ToDateTime(r.GetValue(7), CultureInfo.InvariantCulture);
            _broadcastDate = r.IsDBNull(8) ? null : Convert.ToDateTime(r.GetValue(8), CultureInfo.InvariantCulture);
            _region = ReadInt(r, 9);
            _venue = ReadInt(r, 10);
            _attendance = ReadInt(r, 11).ToString(CultureInfo.InvariantCulture);
            _overallRating = ReadInt(r, 12).ToString(CultureInfo.InvariantCulture);
            _sellOut = !r.IsDBNull(13) && Convert.ToBoolean(r.GetValue(13), CultureInfo.InvariantCulture);
            _showDuration = ReadInt(r, 14).ToString(CultureInfo.InvariantCulture);
            _showDescription = r.IsDBNull(15) ? "" : Convert.ToString(r.GetValue(15), CultureInfo.InvariantCulture) ?? "";

            LoadChildHistories(conn, uid);

            _isDirty = false;
            NotifyAll();
            Status = $"Loaded Show History #{uid}.";
        }
        catch (Exception ex)
        {
            Status = "Failed to load Show History: " + ex.Message;
            PwrMessageBox.ShowError("Unable to load Show History.\n\n" + ex.Message, "Show History");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void LoadChildHistories(OleDbConnection conn, int showHistoryUid)
    {
        MatchHistoryItems.Clear();
        AngleHistoryItems.Clear();
        BroadcastHistoryItems.Clear();
        CardSegments.Clear();

        static int ReadInt(OleDbDataReader rd, int idx) => rd.IsDBNull(idx) ? 0 : Convert.ToInt32(rd.GetValue(idx), CultureInfo.InvariantCulture);
        static bool ReadBool(OleDbDataReader rd, int idx) => !rd.IsDBNull(idx) && Convert.ToBoolean(rd.GetValue(idx), CultureInfo.InvariantCulture);
        static string ReadStr(OleDbDataReader rd, int idx) => rd.IsDBNull(idx) ? "" : Convert.ToString(rd.GetValue(idx), CultureInfo.InvariantCulture) ?? "";

        try
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT [UID], [RecordName], [MatchOrder], [MatchPlacement], [MatchType], [MatchDuration],
                       [MatchRating], [MatchResult], [WinningSide], [Victor], [Defeated],
                       [Title1], [Title1ChangedHands], [Title2], [Title2ChangedHands], [Title3], [Title3ChangedHands], [MatchNotes]
                FROM [tblMatchHistory]
                WHERE [ShowHistory] = ?
                ORDER BY [MatchOrder], [UID]
                """;
            cmd.Parameters.Add("@p1", OleDbType.Integer).Value = showHistoryUid;
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var mtUid = ReadInt(r, 4);
                var mtName = MatchTypes.FirstOrDefault(x => x.Code == mtUid)?.Label ?? "Match";
                MatchHistoryItems.Add(new ShowHistoryMatchRow(
                    ReadInt(r, 0), ReadStr(r, 1), ReadInt(r, 2), ReadInt(r, 3), mtUid, mtName,
                    ReadInt(r, 5), ReadInt(r, 6), ReadInt(r, 7), ReadInt(r, 8), ReadInt(r, 9), ReadInt(r, 10),
                    ReadInt(r, 11), ReadBool(r, 12), ReadInt(r, 13), ReadBool(r, 14), ReadInt(r, 15), ReadBool(r, 16), ReadStr(r, 17)));
            }
        }
        catch { }

        try
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT [UID], [RecordName], [AngleOrder], [AnglePlacement], [AngleDuration], [AngleRating], [AngleOutput]
                FROM [tblAngleHistory]
                WHERE [ShowHistory] = ?
                ORDER BY [AngleOrder], [UID]
                """;
            cmd.Parameters.Add("@p1", OleDbType.Integer).Value = showHistoryUid;
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                AngleHistoryItems.Add(new ShowHistoryAngleRow(
                    ReadInt(r, 0), ReadStr(r, 1), ReadInt(r, 2), ReadInt(r, 3), ReadInt(r, 4), ReadInt(r, 5), ReadStr(r, 6)));
            }
        }
        catch { }

        try
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT [UID], [Broadcaster], [BroadcastDate], [Viewers], [PPVBuys]
                FROM [tblBroadcastHistory]
                WHERE [ShowHistory] = ?
                ORDER BY [BroadcastDate], [UID]
                """;
            cmd.Parameters.Add("@p1", OleDbType.Integer).Value = showHistoryUid;
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var bcUid = ReadInt(r, 1);
                var bcName = Broadcasters.FirstOrDefault(x => x.Code == bcUid)?.Label ?? $"Broadcaster #{bcUid}";
                var dt = r.IsDBNull(2) ? (DateTime?)null : Convert.ToDateTime(r.GetValue(2), CultureInfo.InvariantCulture);
                BroadcastHistoryItems.Add(new ShowHistoryBroadcastRow(ReadInt(r, 0), bcUid, bcName, dt, ReadInt(r, 3), ReadInt(r, 4)));
            }
        }
        catch { }

        RebuildCardSegments();
        OnPropertyChanged(nameof(CardSummaryText));
    }

    private bool SaveHeaderOnly()
    {
        var invalidClassification = DatabaseClassificationCatalog.InvalidSelection(
            ("Show Type", DatabaseClassificationCatalog.ShowHistoryType, _showType));
        if (invalidClassification is not null)
        {
            PwrMessageBox.ShowWarning(invalidClassification, "Invalid Classification");
            return false;
        }

        var show = _showName.Trim();
        var rec = string.IsNullOrWhiteSpace(_recordName) ? show : _recordName.Trim();
        if (string.IsNullOrWhiteSpace(show) && string.IsNullOrWhiteSpace(rec))
        {
            PwrMessageBox.ShowWarning("Enter a Record Name or Show Name before saving.", "Show History");
            return false;
        }
        if (string.IsNullOrWhiteSpace(show)) show = rec;
        if (string.IsNullOrWhiteSpace(_recordName)) _recordName = rec;
        if (string.IsNullOrWhiteSpace(_showName)) _showName = show;

        var att = Math.Clamp(ParseInt(_attendance, 0), 0, 250000);
        var rating = (byte)Math.Clamp(ParseInt(_overallRating, 50), 0, 100);
        var dur = (short)Math.Clamp(ParseInt(_showDuration, 120), 15, 480);

        try
        {
            using var conn = OpenConnection(readOnly: false);
            if (_uid.HasValue)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblShowHistory] SET
                        [RecordName] = ?, [ShowName] = ?, [FedUID] = ?, [ShowType] = ?, [ShowUID] = ?, [Brand] = ?,
                        [ShowDate] = ?, [BroadcastDate] = ?, [Region] = ?, [Venue] = ?, [Attendance] = ?, [OverallRating] = ?,
                        [SellOut] = ?, [ShowDuration] = ?, [ShowDescription] = ?
                    WHERE [UID] = ?
                    """;
                AddPayloadParameters(cmd, rec, show, att, rating, dur);
                cmd.Parameters.AddWithValue("@uid", _uid.Value);
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = NextTableUid(conn, "tblShowHistory");
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblShowHistory] (
                        [UID], [RecordName], [ShowName], [FedUID], [ShowType], [ShowUID], [Brand],
                        [ShowDate], [BroadcastDate], [Region], [Venue], [Attendance], [OverallRating],
                        [SellOut], [ShowDuration], [ShowDescription]
                    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """;
                cmd.Parameters.AddWithValue("@uid", nextUid);
                AddPayloadParameters(cmd, rec, show, att, rating, dur);
                cmd.ExecuteNonQuery();
                _uid = nextUid;
            }

            _attendance = att.ToString(CultureInfo.InvariantCulture);
            _overallRating = rating.ToString(CultureInfo.InvariantCulture);
            _showDuration = dur.ToString(CultureInfo.InvariantCulture);
            _isDirty = false;
            NotifyAll();
            Status = $"Saved Show History #{_uid}.";
            return true;
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to save Show History.\n\n" + ex.Message, "Show History");
            return false;
        }
    }

    private void SaveRecord(bool closeAfterSave)
    {
        if (!SaveHeaderOnly()) return;

        if (closeAfterSave)
        {
            _back();
        }
        else
        {
            ResetForNew();
            Status = "Saved. Ready to add another Show History record.";
        }
    }

    private void AddPayloadParameters(OleDbCommand cmd, string rec, string show, int att, byte rating, short dur)
    {
        cmd.Parameters.AddWithValue("@p1", rec);
        cmd.Parameters.AddWithValue("@p2", show);
        cmd.Parameters.Add("@p3", OleDbType.Integer).Value = _fedUid;
        cmd.Parameters.Add("@p4", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_showType, 0, 255);
        cmd.Parameters.Add("@p5", OleDbType.Integer).Value = _showUid;
        cmd.Parameters.Add("@p6", OleDbType.Integer).Value = _brand;
        cmd.Parameters.Add("@p7", OleDbType.Date).Value = _showDate.HasValue ? _showDate.Value : DBNull.Value;
        cmd.Parameters.Add("@p8", OleDbType.Date).Value = _broadcastDate.HasValue ? _broadcastDate.Value : DBNull.Value;
        cmd.Parameters.Add("@p9", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_region, 0, 255);
        cmd.Parameters.Add("@p10", OleDbType.Integer).Value = _venue;
        cmd.Parameters.Add("@p11", OleDbType.Integer).Value = att;
        cmd.Parameters.Add("@p12", OleDbType.UnsignedTinyInt).Value = rating;
        cmd.Parameters.Add("@p13", OleDbType.Boolean).Value = _sellOut;
        cmd.Parameters.Add("@p14", OleDbType.SmallInt).Value = dur;
        cmd.Parameters.AddWithValue("@p15", _showDescription.Trim());
    }

    private void DeleteRecord()
    {
        if (!_uid.HasValue)
        {
            _back();
            return;
        }

        if (!PwrMessageBox.Confirm($"Delete Show History '{_showName}' (#{_uid})?", "Delete Show History"))
            return;

        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblShowHistory] WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("@p1", _uid.Value);
            cmd.ExecuteNonQuery();
            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to delete Show History.\n\n" + ex.Message, "Show History");
        }
    }

    private void CloseWithPrompt()
    {
        if (_isDirty && !PwrMessageBox.Confirm("You have unsaved changes. Leave without saving?", "Unsaved Changes"))
            return;
        _back();
    }

    private void ResetForNew()
    {
        _isLoading = true;
        CloseAllPopups();
        _uid = null;
        _recordName = "";
        _showName = "";
        _fedUid = 0;
        _showType = 1;
        _showUid = 0;
        _brand = 0;
        _showDate = new DateTime(2025, 1, 1);
        _broadcastDate = new DateTime(2025, 1, 1);
        _region = 1;
        _venue = 0;
        _attendance = "5000";
        _overallRating = "75";
        _sellOut = false;
        _showDuration = "120";
        _showDescription = "";
        MatchHistoryItems.Clear();
        AngleHistoryItems.Clear();
        BroadcastHistoryItems.Clear();
        CardSegments.Clear();
        _isDirty = false;
        NotifyAll();
        _isLoading = false;
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(RecordName));
        OnPropertyChanged(nameof(ShowName));
        OnPropertyChanged(nameof(FedUid));
        OnPropertyChanged(nameof(ShowType));
        RefreshLinkedShows(false);
        OnPropertyChanged(nameof(ShowUid));
        OnPropertyChanged(nameof(Brand));
        OnPropertyChanged(nameof(ShowDate));
        OnPropertyChanged(nameof(BroadcastDate));
        OnPropertyChanged(nameof(Region));
        OnPropertyChanged(nameof(Venue));
        OnPropertyChanged(nameof(Attendance));
        OnPropertyChanged(nameof(OverallRating));
        OnPropertyChanged(nameof(SellOut));
        OnPropertyChanged(nameof(ShowDuration));
        OnPropertyChanged(nameof(ShowDescription));
        OnPropertyChanged(nameof(CardSummaryText));
        OnPropertyChanged(nameof(ShowSnapshot));
    }

    private void MarkDirty() { if (!_isLoading) _isDirty = true; }

    private static int ParseInt(string raw, int fallback) =>
        int.TryParse((raw ?? "").Replace(",", "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : fallback;

    private static int NextTableUid(OleDbConnection conn, string tableName, OleDbTransaction? transaction = null)
    {
        using var cmd = conn.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = $"SELECT MAX([UID]) FROM [{tableName}]";
        var val = cmd.ExecuteScalar();
        return val is null || val == DBNull.Value ? 1 : Convert.ToInt32(val, CultureInfo.InvariantCulture) + 1;
    }

    private IReadOnlyList<WorkerOption> LoadLookup(string tableName, string idCol, string nameCol, string zeroLabel)
    {
        var list = new List<WorkerOption> { new(0, zeroLabel) };
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"SELECT [{idCol}], [{nameCol}] FROM [{tableName}] ORDER BY [{nameCol}]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                if (r.IsDBNull(0)) continue;
                var id = Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                var name = r.IsDBNull(1) ? $"#{id}" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? $"#{id}";
                list.Add(new WorkerOption(id, name));
            }
        }
        catch { }
        return list;
    }

    private void RefreshLinkedShows(bool clearSelection)
    {
        int selected = clearSelection ? 0 : _showUid;
        LinkedShows = HistoricalShowLinks.Options(_showType, _fedUid, _eventLinks, _televisionLinks);
        _showUid = selected;
        OnPropertyChanged(nameof(ShowUid));
    }

    private IReadOnlyList<HistoricalShowDefinition> LoadLinkedShows(string tableName)
    {
        var list = new List<HistoricalShowDefinition>();
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"SELECT [UID], [FedUID], [Name] FROM [{tableName}] ORDER BY [Name]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                if (r.IsDBNull(0) || r.IsDBNull(2)) continue;
                var id = Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                var companyUid = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1), CultureInfo.InvariantCulture);
                var name = Convert.ToString(r.GetValue(2), CultureInfo.InvariantCulture)?.Trim() ?? "";
                if (id > 0 && name.Length > 0) list.Add(new(id, companyUid, name));
            }
        }
        catch { }
        return list;
    }

    private OleDbConnection OpenConnection(bool readOnly)
    {
        var builder = new OleDbConnectionStringBuilder
        {
            Provider = "Microsoft.ACE.OLEDB.12.0",
            DataSource = _databasePath
        };
        if (readOnly) builder["Mode"] = "Read";
        var conn = new OleDbConnection(builder.ConnectionString);
        conn.Open();
        return conn;
    }
}