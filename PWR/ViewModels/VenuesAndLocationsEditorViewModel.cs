using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using PWR.Database;
using PWR.Editor;
using PWR.Services;
using PWR.Views;

namespace PWR.ViewModels;

/// <summary>
/// Solo Database Editor ViewModel for Venues &amp; Locations (tblVenuesAndLocations).
/// Maps all 16 columns onto VenuesAndLocations_Editor.png.
/// </summary>
public sealed class VenuesAndLocationsEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> DefaultRegionOptions = BuildRegionOptions();

    public static readonly IReadOnlyList<WorkerOption> DefaultVenueTypeOptions =
    [
        new(0, "Arena"),
        new(1, "Stadium"),
        new(2, "Convention Center"),
        new(3, "Ballroom / Hall"),
        new(4, "Auditorium / Theater"),
        new(5, "Civic Center / Gymnasium"),
        new(6, "Nightclub / Bar"),
        new(7, "Outdoor / Fairground"),
        new(8, "Studio / Soundstage"),
        new(9, "Pavilion / Amphitheater")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultImportanceOptions =
    [
        new(0, "Standard Venue"),
        new(1, "Notable Venue"),
        new(2, "Regional Landmark"),
        new(3, "Historic Venue"),
        new(4, "Iconic / Legendary Venue")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultClosureTypeOptions =
    [
        new(0, "Never Closes"),
        new(1, "Closes On Set Date"),
        new(2, "Demolished / Renovated"),
        new(3, "Closes If Owner Closes")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultManagementTypeOptions =
    [
        new(0, "Public / Independent"),
        new(1, "Private Ownership"),
        new(2, "Corporate / Sports Group"),
        new(3, "Company-Owned Exclusive"),
        new(4, "Municipal / Civic")
    ];

    private static IReadOnlyList<WorkerOption> BuildRegionOptions()
    {
        var list = new List<WorkerOption> { new(0, "Unspecified") };
        var regions = BroadcasterEditorViewModel.AllCoverageRegions;
        for (var i = 0; i < regions.Count; i++)
        {
            var reg = regions[i];
            list.Add(new WorkerOption(i + 1, $"{reg.AreaName} — {reg.DisplayName}"));
        }
        return list;
    }

    private readonly string _databasePath;
    private readonly Action _back;

    private int? _uid;
    private string _recordName = "";
    private string _inGameName = "";
    private string _description = "";
    private int _region = 1;
    private int _venueType;
    private string _capacity = "5000";
    private int _importance;
    private int _ownedBy;
    private bool _wrestlingHotbed;
    private bool _oneCompanyPerNight = true;
    private DateTime? _setToOpen = new DateTime(1990, 1, 1);
    private DateTime? _setToClose;
    private int _closureType;
    private int _managementType;
    private string _hireCost = "10000";

    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> Companies { get; }
    public IReadOnlyList<WorkerOption> RegionOptions => DefaultRegionOptions;
    public IReadOnlyList<WorkerOption> VenueTypeOptions => DefaultVenueTypeOptions;
    public IReadOnlyList<WorkerOption> ImportanceOptions => DefaultImportanceOptions;
    public IReadOnlyList<WorkerOption> ClosureTypeOptions => DefaultClosureTypeOptions;
    public IReadOnlyList<WorkerOption> ManagementTypeOptions => DefaultManagementTypeOptions;

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING VENUE #{_uid}" : "NEW VENUE / LOCATION";

    public string RecordName
    {
        get => _recordName;
        set { if (Set(ref _recordName, value ?? "")) MarkDirty(); }
    }

    public string InGameName
    {
        get => _inGameName;
        set { if (Set(ref _inGameName, value ?? "")) { OnPropertyChanged(nameof(VenueSummary)); MarkDirty(); } }
    }

    public string Description
    {
        get => _description;
        set { if (Set(ref _description, value ?? "")) MarkDirty(); }
    }

    public int Region
    {
        get => _region;
        set { if (Set(ref _region, value)) { OnPropertyChanged(nameof(VenueSummary)); MarkDirty(); } }
    }

    public int VenueType
    {
        get => _venueType;
        set { if (Set(ref _venueType, value)) { OnPropertyChanged(nameof(VenueSummary)); MarkDirty(); } }
    }

    public string Capacity
    {
        get => _capacity;
        set
        {
            if (Set(ref _capacity, value ?? ""))
            {
                OnPropertyChanged(nameof(VenueSummary));
                OnPropertyChanged(nameof(EconomicsSummary));
                MarkDirty();
            }
        }
    }

    public int Importance
    {
        get => _importance;
        set { if (Set(ref _importance, value)) { OnPropertyChanged(nameof(VenueSummary)); MarkDirty(); } }
    }

    public int OwnedBy
    {
        get => _ownedBy;
        set { if (Set(ref _ownedBy, value)) { OnPropertyChanged(nameof(EconomicsSummary)); MarkDirty(); } }
    }

    public bool WrestlingHotbed
    {
        get => _wrestlingHotbed;
        set { if (Set(ref _wrestlingHotbed, value)) { OnPropertyChanged(nameof(EconomicsSummary)); MarkDirty(); } }
    }

    public bool OneCompanyPerNight
    {
        get => _oneCompanyPerNight;
        set { if (Set(ref _oneCompanyPerNight, value)) MarkDirty(); }
    }

    public DateTime? SetToOpen
    {
        get => _setToOpen;
        set { if (Set(ref _setToOpen, value)) MarkDirty(); }
    }

    public DateTime? SetToClose
    {
        get => _setToClose;
        set { if (Set(ref _setToClose, value)) MarkDirty(); }
    }

    public int ClosureType
    {
        get => _closureType;
        set { if (Set(ref _closureType, value)) MarkDirty(); }
    }

    public int ManagementType
    {
        get => _managementType;
        set { if (Set(ref _managementType, value)) MarkDirty(); }
    }

    public string HireCost
    {
        get => _hireCost;
        set
        {
            if (Set(ref _hireCost, value ?? ""))
            {
                OnPropertyChanged(nameof(VenueSummary));
                OnPropertyChanged(nameof(EconomicsSummary));
                MarkDirty();
            }
        }
    }

    public string VenueSummary
    {
        get
        {
            var title = !string.IsNullOrWhiteSpace(_inGameName)
                ? _inGameName.Trim()
                : !string.IsNullOrWhiteSpace(_recordName) ? _recordName.Trim() : "(Unnamed Venue)";
            var typeLabel = VenueTypeOptions.FirstOrDefault(x => x.Code == _venueType)?.Label ?? "Arena";
            var regionLabel = RegionOptions.FirstOrDefault(x => x.Code == _region)?.Label ?? "Unspecified";
            var cap = Math.Max(0, ParseInt(_capacity, 0));
            return $"{title}  •  {typeLabel}  •  {regionLabel}  •  Cap: {cap:N0}";
        }
    }

    public string EconomicsSummary
    {
        get
        {
            var cap = Math.Max(0, ParseInt(_capacity, 0));
            var cost = Math.Max(0m, ParseDecimal(_hireCost, 0m));
            var perSeat = cap > 0 ? cost / cap : 0m;
            var owner = Companies.FirstOrDefault(x => x.Code == _ownedBy)?.Label ?? "Public / Independent";
            var hotbed = _wrestlingHotbed ? "Wrestling Hotbed" : "Standard Market";
            return $"Hire Cost: ${cost:N0} (${perSeat:N2}/seat)  •  Owner: {owner}  •  {hotbed}";
        }
    }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand AutoNameCommand { get; }
    public ICommand ClearOpenDateCommand { get; }
    public ICommand ClearCloseDateCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public VenuesAndLocationsEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        Companies = LoadCompanies();

        AutoNameCommand = new RelayCommand(AutoFillRecordName);
        ClearOpenDateCommand = new RelayCommand(() => SetToOpen = null);
        ClearCloseDateCommand = new RelayCommand(() => SetToClose = null);
        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(CloseWithPrompt);

        if (recordKey is not null && int.TryParse(Convert.ToString(recordKey, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var uid) && uid > 0)
            LoadRecord(uid);
        else
            Status = "Creating a new Venue / Location.";
    }

    private void AutoFillRecordName()
    {
        var baseName = _inGameName.Trim();
        if (string.IsNullOrWhiteSpace(baseName))
        {
            Status = "Enter an In-Game Name first to auto-fill Record Name.";
            return;
        }
        var regionLabel = RegionOptions.FirstOrDefault(x => x.Code == _region)?.Label ?? "";
        var shortRegion = regionLabel.Contains('—') ? regionLabel[(regionLabel.IndexOf('—') + 1)..].Trim() : regionLabel;
        RecordName = string.IsNullOrWhiteSpace(shortRegion) || shortRegion == "Unspecified"
            ? baseName
            : $"{baseName} ({shortRegion})";
    }

    private void LoadRecord(int uid)
    {
        _isLoading = true;
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT [UID], [RecordName], [InGameName], [Description], [Region], [VenueType],
                       [Capacity], [Importance], [OwnedBy], [WrestlingHotbed], [OneCompanyPerNight],
                       [SetToOpen], [SetToClose], [ClosureType], [ManagementType], [HireCost]
                FROM [tblVenuesAndLocations]
                WHERE [UID] = ?
                """;
            cmd.Parameters.AddWithValue("@p1", uid);

            using var r = cmd.ExecuteReader();
            if (!r.Read())
            {
                Status = $"Venue #{uid} was not found.";
                return;
            }

            _uid = uid;
            _recordName = r.IsDBNull(1) ? "" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? "";
            _inGameName = r.IsDBNull(2) ? "" : Convert.ToString(r.GetValue(2), CultureInfo.InvariantCulture) ?? "";
            _description = r.IsDBNull(3) ? "" : Convert.ToString(r.GetValue(3), CultureInfo.InvariantCulture) ?? "";
            _region = r.IsDBNull(4) ? 0 : Convert.ToInt32(r.GetValue(4), CultureInfo.InvariantCulture);
            _venueType = r.IsDBNull(5) ? 0 : Convert.ToInt32(r.GetValue(5), CultureInfo.InvariantCulture);
            _capacity = r.IsDBNull(6) ? "0" : Convert.ToInt32(r.GetValue(6), CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
            _importance = r.IsDBNull(7) ? 0 : Convert.ToInt32(r.GetValue(7), CultureInfo.InvariantCulture);
            _ownedBy = r.IsDBNull(8) ? 0 : Convert.ToInt32(r.GetValue(8), CultureInfo.InvariantCulture);
            _wrestlingHotbed = !r.IsDBNull(9) && Convert.ToBoolean(r.GetValue(9), CultureInfo.InvariantCulture);
            _oneCompanyPerNight = !r.IsDBNull(10) && Convert.ToBoolean(r.GetValue(10), CultureInfo.InvariantCulture);
            _setToOpen = r.IsDBNull(11) ? null : Convert.ToDateTime(r.GetValue(11), CultureInfo.InvariantCulture);
            _setToClose = r.IsDBNull(12) ? null : Convert.ToDateTime(r.GetValue(12), CultureInfo.InvariantCulture);
            _closureType = r.IsDBNull(13) ? 0 : Convert.ToInt32(r.GetValue(13), CultureInfo.InvariantCulture);
            _managementType = r.IsDBNull(14) ? 0 : Convert.ToInt32(r.GetValue(14), CultureInfo.InvariantCulture);
            _hireCost = r.IsDBNull(15) ? "0" : Math.Round(Convert.ToDecimal(r.GetValue(15), CultureInfo.InvariantCulture), 0).ToString(CultureInfo.InvariantCulture);

            _isDirty = false;
            NotifyAll();
            Status = $"Loaded Venue #{uid}.";
        }
        catch (Exception ex)
        {
            Status = "Failed to load Venue: " + ex.Message;
            PwrMessageBox.ShowError("Unable to load Venue.\n\n" + ex.Message, "Venues & Locations");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var inGame = _inGameName.Trim();
        var recName = string.IsNullOrWhiteSpace(_recordName) ? inGame : _recordName.Trim();
        if (string.IsNullOrWhiteSpace(inGame) && string.IsNullOrWhiteSpace(recName))
        {
            PwrMessageBox.ShowWarning("Enter a Record Name or In-Game Name before saving.", "Venues & Locations");
            return;
        }
        if (string.IsNullOrWhiteSpace(inGame)) inGame = recName;
        if (string.IsNullOrWhiteSpace(_recordName)) _recordName = recName;
        if (string.IsNullOrWhiteSpace(_inGameName)) _inGameName = inGame;

        var cap = Math.Clamp(ParseInt(_capacity, 5000), 0, 250000);
        var cost = Math.Clamp(ParseDecimal(_hireCost, 0m), 0m, 10000000m);

        try
        {
            using var conn = OpenConnection(readOnly: false);
            if (_uid.HasValue)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblVenuesAndLocations] SET
                        [RecordName] = ?, [InGameName] = ?, [Description] = ?, [Region] = ?, [VenueType] = ?,
                        [Capacity] = ?, [Importance] = ?, [OwnedBy] = ?, [WrestlingHotbed] = ?, [OneCompanyPerNight] = ?,
                        [SetToOpen] = ?, [SetToClose] = ?, [ClosureType] = ?, [ManagementType] = ?, [HireCost] = ?
                    WHERE [UID] = ?
                    """;
                AddPayloadParameters(cmd, recName, inGame, cap, cost);
                cmd.Parameters.AddWithValue("@uid", _uid.Value);
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = NextUid(conn);
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblVenuesAndLocations] (
                        [UID], [RecordName], [InGameName], [Description], [Region], [VenueType],
                        [Capacity], [Importance], [OwnedBy], [WrestlingHotbed], [OneCompanyPerNight],
                        [SetToOpen], [SetToClose], [ClosureType], [ManagementType], [HireCost]
                    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """;
                cmd.Parameters.AddWithValue("@uid", nextUid);
                AddPayloadParameters(cmd, recName, inGame, cap, cost);
                cmd.ExecuteNonQuery();
                _uid = nextUid;
            }

            _capacity = cap.ToString(CultureInfo.InvariantCulture);
            _hireCost = Math.Round(cost, 0).ToString(CultureInfo.InvariantCulture);
            _isDirty = false;
            NotifyAll();
            Status = $"Saved Venue #{_uid}.";

            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                ResetForNew();
                Status = "Saved. Ready to add another Venue / Location.";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to save Venue.\n\n" + ex.Message, "Venues & Locations");
        }
    }

    private void AddPayloadParameters(OleDbCommand cmd, string recName, string inGame, int cap, decimal cost)
    {
        cmd.Parameters.AddWithValue("@p1", recName);
        cmd.Parameters.AddWithValue("@p2", inGame);
        cmd.Parameters.AddWithValue("@p3", _description.Trim());
        cmd.Parameters.Add("@p4", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_region, 0, 255);
        cmd.Parameters.Add("@p5", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_venueType, 0, 255);
        cmd.Parameters.Add("@p6", OleDbType.Integer).Value = cap;
        cmd.Parameters.Add("@p7", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_importance, 0, 255);
        cmd.Parameters.Add("@p8", OleDbType.Integer).Value = _ownedBy;
        cmd.Parameters.Add("@p9", OleDbType.Boolean).Value = _wrestlingHotbed;
        cmd.Parameters.Add("@p10", OleDbType.Boolean).Value = _oneCompanyPerNight;
        cmd.Parameters.Add("@p11", OleDbType.Date).Value = _setToOpen.HasValue ? _setToOpen.Value : DBNull.Value;
        cmd.Parameters.Add("@p12", OleDbType.Date).Value = _setToClose.HasValue ? _setToClose.Value : DBNull.Value;
        cmd.Parameters.Add("@p13", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_closureType, 0, 255);
        cmd.Parameters.Add("@p14", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_managementType, 0, 255);
        cmd.Parameters.Add("@p15", OleDbType.Currency).Value = cost;
    }

    private void DeleteRecord()
    {
        if (!_uid.HasValue)
        {
            _back();
            return;
        }

        if (!PwrMessageBox.Confirm($"Delete Venue '{_inGameName}' (#{_uid})?", "Delete Venue"))
            return;

        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblVenuesAndLocations] WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("@p1", _uid.Value);
            cmd.ExecuteNonQuery();
            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to delete Venue.\n\n" + ex.Message, "Venues & Locations");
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
        _uid = null;
        _recordName = "";
        _inGameName = "";
        _description = "";
        _region = 1;
        _venueType = 0;
        _capacity = "5000";
        _importance = 0;
        _ownedBy = 0;
        _wrestlingHotbed = false;
        _oneCompanyPerNight = true;
        _setToOpen = new DateTime(1990, 1, 1);
        _setToClose = null;
        _closureType = 0;
        _managementType = 0;
        _hireCost = "10000";
        _isDirty = false;
        NotifyAll();
        _isLoading = false;
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(RecordName));
        OnPropertyChanged(nameof(InGameName));
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(Region));
        OnPropertyChanged(nameof(VenueType));
        OnPropertyChanged(nameof(Capacity));
        OnPropertyChanged(nameof(Importance));
        OnPropertyChanged(nameof(OwnedBy));
        OnPropertyChanged(nameof(WrestlingHotbed));
        OnPropertyChanged(nameof(OneCompanyPerNight));
        OnPropertyChanged(nameof(SetToOpen));
        OnPropertyChanged(nameof(SetToClose));
        OnPropertyChanged(nameof(ClosureType));
        OnPropertyChanged(nameof(ManagementType));
        OnPropertyChanged(nameof(HireCost));
        OnPropertyChanged(nameof(VenueSummary));
        OnPropertyChanged(nameof(EconomicsSummary));
    }

    private void MarkDirty() { if (!_isLoading) _isDirty = true; }

    private static int ParseInt(string raw, int fallback) =>
        int.TryParse((raw ?? "").Replace(",", "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : fallback;

    private static decimal ParseDecimal(string raw, decimal fallback) =>
        decimal.TryParse((raw ?? "").Replace("$", "").Replace(",", "").Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v : fallback;

    private static int NextUid(OleDbConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT MAX([UID]) FROM [tblVenuesAndLocations]";
        var val = cmd.ExecuteScalar();
        return val is null || val == DBNull.Value ? 1 : Convert.ToInt32(val, CultureInfo.InvariantCulture) + 1;
    }

    private IReadOnlyList<WorkerOption> LoadCompanies()
    {
        var list = new List<WorkerOption> { new(0, "None (Public / Independent)") };
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT [FedUID], [Name] FROM [tblCompany] ORDER BY [Name]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                if (r.IsDBNull(0)) continue;
                var uid = Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                var name = r.IsDBNull(1) ? $"Company #{uid}" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? $"Company #{uid}";
                list.Add(new WorkerOption(uid, name));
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