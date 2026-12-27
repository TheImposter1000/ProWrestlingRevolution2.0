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
/// Solo Database Editor ViewModel for Excursions (tblExcursion).
/// Columns: UID (PK), [Record Name], Worker, SentBy, SentTo, ReturnsTo, Ends, EndDate, + 11 Active* Game Areas.
/// </summary>
public sealed class ExcursionEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> DefaultEndsOptions = DatabaseClassificationCatalog.ExcursionEnds;

    private readonly string _databasePath;
    private readonly Action _back;

    private int? _uid;
    private string _recordName = "";
    private int _workerUid;
    private int _sentByUid;
    private int _sentToUid;
    private int _returnsToUid;
    private int _ends;
    private DateTime? _endDate = DateTime.Today.AddMonths(6);

    private bool _activeUnitedStates;
    private bool _activeCanada;
    private bool _activeMexico;
    private bool _activeBritishIsles;
    private bool _activeJapan;
    private bool _activeEurope;
    private bool _activeOceania;
    private bool _activeIndia;
    private bool _activeSouthAmerica;
    private bool _activeAfrica;
    private bool _activeContinentalAsia;

    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> Workers { get; }
    public IReadOnlyList<WorkerOption> Companies { get; }
    public IReadOnlyList<WorkerOption> EndsOptions => DefaultEndsOptions;

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING EXCURSION #{_uid}" : "NEW EXCURSION";

    public string RecordName { get => _recordName; set { if (Set(ref _recordName, value ?? "")) MarkDirty(); } }
    public int WorkerUid { get => _workerUid; set { if (Set(ref _workerUid, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }
    public int SentByUid { get => _sentByUid; set { if (Set(ref _sentByUid, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }
    public int SentToUid { get => _sentToUid; set { if (Set(ref _sentToUid, value)) { OnPropertyChanged(nameof(SummaryText)); MarkDirty(); } } }
    public int ReturnsToUid { get => _returnsToUid; set { if (Set(ref _returnsToUid, value)) MarkDirty(); } }
    public int Ends { get => _ends; set { if (Set(ref _ends, value)) MarkDirty(); } }
    public DateTime? EndDate { get => _endDate; set { if (Set(ref _endDate, value)) MarkDirty(); } }

    public bool ActiveUnitedStates { get => _activeUnitedStates; set { if (Set(ref _activeUnitedStates, value)) { OnPropertyChanged(nameof(ActiveAreasCountText)); MarkDirty(); } } }
    public bool ActiveCanada { get => _activeCanada; set { if (Set(ref _activeCanada, value)) { OnPropertyChanged(nameof(ActiveAreasCountText)); MarkDirty(); } } }
    public bool ActiveMexico { get => _activeMexico; set { if (Set(ref _activeMexico, value)) { OnPropertyChanged(nameof(ActiveAreasCountText)); MarkDirty(); } } }
    public bool ActiveBritishIsles { get => _activeBritishIsles; set { if (Set(ref _activeBritishIsles, value)) { OnPropertyChanged(nameof(ActiveAreasCountText)); MarkDirty(); } } }
    public bool ActiveJapan { get => _activeJapan; set { if (Set(ref _activeJapan, value)) { OnPropertyChanged(nameof(ActiveAreasCountText)); MarkDirty(); } } }
    public bool ActiveEurope { get => _activeEurope; set { if (Set(ref _activeEurope, value)) { OnPropertyChanged(nameof(ActiveAreasCountText)); MarkDirty(); } } }
    public bool ActiveOceania { get => _activeOceania; set { if (Set(ref _activeOceania, value)) { OnPropertyChanged(nameof(ActiveAreasCountText)); MarkDirty(); } } }
    public bool ActiveIndia { get => _activeIndia; set { if (Set(ref _activeIndia, value)) { OnPropertyChanged(nameof(ActiveAreasCountText)); MarkDirty(); } } }
    public bool ActiveSouthAmerica { get => _activeSouthAmerica; set { if (Set(ref _activeSouthAmerica, value)) { OnPropertyChanged(nameof(ActiveAreasCountText)); MarkDirty(); } } }
    public bool ActiveAfrica { get => _activeAfrica; set { if (Set(ref _activeAfrica, value)) { OnPropertyChanged(nameof(ActiveAreasCountText)); MarkDirty(); } } }
    public bool ActiveContinentalAsia { get => _activeContinentalAsia; set { if (Set(ref _activeContinentalAsia, value)) { OnPropertyChanged(nameof(ActiveAreasCountText)); MarkDirty(); } } }

    public string ActiveAreasCountText
    {
        get
        {
            var count = (_activeUnitedStates ? 1 : 0) + (_activeCanada ? 1 : 0) + (_activeMexico ? 1 : 0)
                + (_activeBritishIsles ? 1 : 0) + (_activeJapan ? 1 : 0) + (_activeEurope ? 1 : 0)
                + (_activeOceania ? 1 : 0) + (_activeIndia ? 1 : 0) + (_activeSouthAmerica ? 1 : 0)
                + (_activeAfrica ? 1 : 0) + (_activeContinentalAsia ? 1 : 0);
            return $"Active in {count} of 11 Game Areas";
        }
    }

    public string SummaryText
    {
        get
        {
            var w = Workers.FirstOrDefault(x => x.Code == _workerUid)?.Label ?? "(Worker)";
            var from = Companies.FirstOrDefault(x => x.Code == _sentByUid && x.Code > 0)?.Label;
            var to = Companies.FirstOrDefault(x => x.Code == _sentToUid && x.Code > 0)?.Label;
            if (!string.IsNullOrWhiteSpace(from) && !string.IsNullOrWhiteSpace(to))
                return $"{w}: {from} → {to}";
            if (!string.IsNullOrWhiteSpace(to))
                return $"{w} → {to}";
            return w;
        }
    }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand AutoNameCommand { get; }
    public ICommand SelectAllAreasCommand { get; }
    public ICommand ClearAllAreasCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public ExcursionEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        Workers = LoadLookup("SELECT [WorkerUID], [Name] FROM [tblWorker] ORDER BY [Name]", "None", "Worker");
        Companies = LoadLookup("SELECT [FedUID], [Name] FROM [tblCompany] ORDER BY [Name]", "None", "Company");

        AutoNameCommand = new RelayCommand(ApplyAutoName);
        SelectAllAreasCommand = new RelayCommand(() => SetAllAreas(true));
        ClearAllAreasCommand = new RelayCommand(() => SetAllAreas(false));
        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(CloseWithPrompt);

        if (recordKey is not null && int.TryParse(Convert.ToString(recordKey, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var uid) && uid > 0)
            LoadRecord(uid);
        else
            Status = "Creating a new Excursion record.";
    }

    private void ApplyAutoName()
    {
        var w = Workers.FirstOrDefault(x => x.Code == _workerUid && x.Code > 0)?.Label;
        if (string.IsNullOrWhiteSpace(w))
        {
            Status = "Select a Worker before auto-naming.";
            return;
        }
        var to = Companies.FirstOrDefault(x => x.Code == _sentToUid && x.Code > 0)?.Label;
        RecordName = string.IsNullOrWhiteSpace(to) ? $"{w} Excursion" : $"{w} ({to})";
        Status = "Record name generated.";
    }

    private void SetAllAreas(bool state)
    {
        _activeUnitedStates = state;
        _activeCanada = state;
        _activeMexico = state;
        _activeBritishIsles = state;
        _activeJapan = state;
        _activeEurope = state;
        _activeOceania = state;
        _activeIndia = state;
        _activeSouthAmerica = state;
        _activeAfrica = state;
        _activeContinentalAsia = state;
        NotifyAreas();
        MarkDirty();
    }

    private void LoadRecord(int uid)
    {
        _isLoading = true;
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"SELECT [UID], [Record Name], [Worker], [SentBy], [SentTo], [ReturnsTo], [Ends], [EndDate],
[ActiveUnitedStates], [ActiveCanada], [ActiveMexico], [ActiveBritishIsles], [ActiveJapan], [ActiveEurope],
[ActiveOceania], [ActiveIndia], [ActiveSouthAmerica], [ActiveAfrica], [ActiveContinentalAsia]
FROM [tblExcursion] WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("@p1", uid);
            using var r = cmd.ExecuteReader();
            if (r.Read())
            {
                _uid = uid;
                _recordName = r.IsDBNull(1) ? "" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? "";
                _workerUid = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2), CultureInfo.InvariantCulture);
                _sentByUid = r.IsDBNull(3) ? 0 : Convert.ToInt32(r.GetValue(3), CultureInfo.InvariantCulture);
                _sentToUid = r.IsDBNull(4) ? 0 : Convert.ToInt32(r.GetValue(4), CultureInfo.InvariantCulture);
                _returnsToUid = r.IsDBNull(5) ? 0 : Convert.ToInt32(r.GetValue(5), CultureInfo.InvariantCulture);
                _ends = r.IsDBNull(6) ? 0 : Convert.ToInt32(r.GetValue(6), CultureInfo.InvariantCulture);
                _endDate = r.IsDBNull(7) ? null : Convert.ToDateTime(r.GetValue(7), CultureInfo.InvariantCulture);

                _activeUnitedStates = !r.IsDBNull(8) && Convert.ToBoolean(r.GetValue(8), CultureInfo.InvariantCulture);
                _activeCanada = !r.IsDBNull(9) && Convert.ToBoolean(r.GetValue(9), CultureInfo.InvariantCulture);
                _activeMexico = !r.IsDBNull(10) && Convert.ToBoolean(r.GetValue(10), CultureInfo.InvariantCulture);
                _activeBritishIsles = !r.IsDBNull(11) && Convert.ToBoolean(r.GetValue(11), CultureInfo.InvariantCulture);
                _activeJapan = !r.IsDBNull(12) && Convert.ToBoolean(r.GetValue(12), CultureInfo.InvariantCulture);
                _activeEurope = !r.IsDBNull(13) && Convert.ToBoolean(r.GetValue(13), CultureInfo.InvariantCulture);
                _activeOceania = !r.IsDBNull(14) && Convert.ToBoolean(r.GetValue(14), CultureInfo.InvariantCulture);
                _activeIndia = !r.IsDBNull(15) && Convert.ToBoolean(r.GetValue(15), CultureInfo.InvariantCulture);
                _activeSouthAmerica = !r.IsDBNull(16) && Convert.ToBoolean(r.GetValue(16), CultureInfo.InvariantCulture);
                _activeAfrica = !r.IsDBNull(17) && Convert.ToBoolean(r.GetValue(17), CultureInfo.InvariantCulture);
                _activeContinentalAsia = !r.IsDBNull(18) && Convert.ToBoolean(r.GetValue(18), CultureInfo.InvariantCulture);

                NotifyAll();
                _isDirty = false;
                Status = $"Loaded '{_recordName}'.";
            }
            else
            {
                Status = "Record not found — creating a new Excursion.";
            }
        }
        catch (Exception ex)
        {
            Status = "Load failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not load Excursion record.\n\n" + ex.Message, "Excursion Editor");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void SaveRecord(bool closeAfterSave)
    {
        if (_workerUid <= 0)
        {
            PwrMessageBox.ShowWarning("Select a Worker before saving.", "Excursion Editor");
            return;
        }

        var invalidClassification = DatabaseClassificationCatalog.InvalidSelection(
            ("Excursion End", DefaultEndsOptions, _ends));
        if (invalidClassification is not null)
        {
            PwrMessageBox.ShowWarning(invalidClassification, "Invalid Classification");
            return;
        }

        if (string.IsNullOrWhiteSpace(_recordName))
            ApplyAutoName();

        var trimmedName = _recordName.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            PwrMessageBox.ShowWarning("Enter a Record Name before saving.", "Excursion Editor");
            return;
        }

        try
        {
            using var conn = OpenConnection(readOnly: false);

            if (IsExistingRecord)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"UPDATE [tblExcursion]
SET [Record Name] = ?, [Worker] = ?, [SentBy] = ?, [SentTo] = ?, [ReturnsTo] = ?, [Ends] = ?, [EndDate] = ?,
    [ActiveUnitedStates] = ?, [ActiveCanada] = ?, [ActiveMexico] = ?, [ActiveBritishIsles] = ?, [ActiveJapan] = ?, [ActiveEurope] = ?,
    [ActiveOceania] = ?, [ActiveIndia] = ?, [ActiveSouthAmerica] = ?, [ActiveAfrica] = ?, [ActiveContinentalAsia] = ?
WHERE [UID] = ?";
                AddFields(cmd, trimmedName);
                cmd.Parameters.AddWithValue("@uid", _uid!.Value);
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = NextUid(conn);
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"INSERT INTO [tblExcursion]
([UID], [Record Name], [Worker], [SentBy], [SentTo], [ReturnsTo], [Ends], [EndDate],
 [ActiveUnitedStates], [ActiveCanada], [ActiveMexico], [ActiveBritishIsles], [ActiveJapan], [ActiveEurope],
 [ActiveOceania], [ActiveIndia], [ActiveSouthAmerica], [ActiveAfrica], [ActiveContinentalAsia])
VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)";
                cmd.Parameters.AddWithValue("@uid", nextUid);
                AddFields(cmd, trimmedName);
                cmd.ExecuteNonQuery();
                _uid = nextUid;
            }

            _recordName = trimmedName;
            _isDirty = false;

            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                ResetForNew();
                Status = $"Saved '{trimmedName}'. Ready for a new Excursion.";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not save Excursion record.\n\n" + ex.Message, "Excursion Editor");
        }
    }

    private void AddFields(OleDbCommand cmd, string trimmedName)
    {
        cmd.Parameters.AddWithValue("@p1", trimmedName);
        cmd.Parameters.AddWithValue("@p2", _workerUid);
        cmd.Parameters.AddWithValue("@p3", _sentByUid);
        cmd.Parameters.AddWithValue("@p4", _sentToUid);
        cmd.Parameters.AddWithValue("@p5", _returnsToUid);
        cmd.Parameters.AddWithValue("@p6", (byte)_ends);
        cmd.Parameters.Add("@p7", OleDbType.Date).Value = _endDate.HasValue ? _endDate.Value : DBNull.Value;
        cmd.Parameters.AddWithValue("@p8", _activeUnitedStates);
        cmd.Parameters.AddWithValue("@p9", _activeCanada);
        cmd.Parameters.AddWithValue("@p10", _activeMexico);
        cmd.Parameters.AddWithValue("@p11", _activeBritishIsles);
        cmd.Parameters.AddWithValue("@p12", _activeJapan);
        cmd.Parameters.AddWithValue("@p13", _activeEurope);
        cmd.Parameters.AddWithValue("@p14", _activeOceania);
        cmd.Parameters.AddWithValue("@p15", _activeIndia);
        cmd.Parameters.AddWithValue("@p16", _activeSouthAmerica);
        cmd.Parameters.AddWithValue("@p17", _activeAfrica);
        cmd.Parameters.AddWithValue("@p18", _activeContinentalAsia);
    }

    private void DeleteRecord()
    {
        if (!IsExistingRecord) return;
        if (!PwrMessageBox.Confirm($"Delete Excursion '{_recordName}'?", "Delete Excursion"))
            return;

        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblExcursion] WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("@p1", _uid!.Value);
            cmd.ExecuteNonQuery();
            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not delete Excursion record.\n\n" + ex.Message, "Excursion Editor");
        }
    }

    private void CloseWithPrompt()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes to this Excursion?", "Unsaved Changes"))
            return;
        _back();
    }

    private void ResetForNew()
    {
        _isLoading = true;
        _uid = null;
        _recordName = "";
        _workerUid = 0;
        _sentByUid = 0;
        _sentToUid = 0;
        _returnsToUid = 0;
        _ends = 0;
        _endDate = DateTime.Today.AddMonths(6);
        SetAllAreas(false);
        _isDirty = false;
        NotifyAll();
        _isLoading = false;
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(RecordName));
        OnPropertyChanged(nameof(WorkerUid));
        OnPropertyChanged(nameof(SentByUid));
        OnPropertyChanged(nameof(SentToUid));
        OnPropertyChanged(nameof(ReturnsToUid));
        OnPropertyChanged(nameof(Ends));
        OnPropertyChanged(nameof(EndDate));
        OnPropertyChanged(nameof(SummaryText));
        NotifyAreas();
    }

    private void NotifyAreas()
    {
        OnPropertyChanged(nameof(ActiveUnitedStates));
        OnPropertyChanged(nameof(ActiveCanada));
        OnPropertyChanged(nameof(ActiveMexico));
        OnPropertyChanged(nameof(ActiveBritishIsles));
        OnPropertyChanged(nameof(ActiveJapan));
        OnPropertyChanged(nameof(ActiveEurope));
        OnPropertyChanged(nameof(ActiveOceania));
        OnPropertyChanged(nameof(ActiveIndia));
        OnPropertyChanged(nameof(ActiveSouthAmerica));
        OnPropertyChanged(nameof(ActiveAfrica));
        OnPropertyChanged(nameof(ActiveContinentalAsia));
        OnPropertyChanged(nameof(ActiveAreasCountText));
    }

    private void MarkDirty() { if (!_isLoading) _isDirty = true; }

    private static int NextUid(OleDbConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT MAX([UID]) FROM [tblExcursion]";
        var val = cmd.ExecuteScalar();
        return val is null || val == DBNull.Value ? 1 : Convert.ToInt32(val, CultureInfo.InvariantCulture) + 1;
    }

    private IReadOnlyList<WorkerOption> LoadLookup(string sql, string zeroLabel, string fallbackPrefix)
    {
        var list = new List<WorkerOption> { new(0, zeroLabel) };
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                if (r.IsDBNull(0)) continue;
                var uid = Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                var name = r.IsDBNull(1) ? $"{fallbackPrefix} #{uid}" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? $"{fallbackPrefix} #{uid}";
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