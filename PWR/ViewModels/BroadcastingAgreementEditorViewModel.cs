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
/// Solo Database Editor ViewModel for Broadcasting Agreements (tblBroadcastingAgreement).
/// Maps all 27 columns of tblBroadcastingAgreement onto BroadcastingAgreement_Editor.png.
/// </summary>
public sealed class BroadcastingAgreementEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> DefaultPurposeOptions = DatabaseClassificationCatalog.BroadcastPurpose;

    public static readonly IReadOnlyList<WorkerOption> DefaultTimeSlotOptions = DatabaseClassificationCatalog.BroadcastTimeSlot;

    private readonly string _databasePath;
    private readonly Action _back;

    private int? _uid;
    private string _recordName = "";
    private int _selectedCompanyUid;
    private int _selectedBroadcasterUid;
    private int _selectedTVShowUid;

    private int _purpose = 1;
    private int _timeSlot = 7;
    private string _expires = "24";
    private string _showsLeft = "0";
    private string _companyPays = "0";
    private string _broadcasterPays = "0";
    private string _revenueSplit = "50";
    private string _minimumQuality = "50";
    private bool _tourHighlights;

    private bool _exclusiveAllCoverage;
    private bool _ownBroadcasterException;
    private bool _exclusiveUnitedStates;
    private bool _exclusiveCanada;
    private bool _exclusiveMexico;
    private bool _exclusiveBritishIsles;
    private bool _exclusiveEurope;
    private bool _exclusiveJapan;
    private bool _exclusiveIndia;
    private bool _exclusiveOceania;
    private bool _exclusiveSouthAmerica;
    private bool _exclusiveAfrica;
    private bool _exclusiveContinentalAsia;

    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> Companies { get; }
    public IReadOnlyList<WorkerOption> Broadcasters { get; }
    public IReadOnlyList<WorkerOption> TVShows { get; }
    public IReadOnlyList<WorkerOption> PurposeOptions => DefaultPurposeOptions;
    public IReadOnlyList<WorkerOption> TimeSlotOptions => DefaultTimeSlotOptions;

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING BROADCASTING AGREEMENT #{_uid}" : "NEW BROADCASTING AGREEMENT";

    public string RecordName { get => _recordName; set { if (Set(ref _recordName, value ?? "")) MarkDirty(); } }
    public int SelectedCompanyUid { get => _selectedCompanyUid; set { if (Set(ref _selectedCompanyUid, value)) MarkDirty(); } }
    public int SelectedBroadcasterUid { get => _selectedBroadcasterUid; set { if (Set(ref _selectedBroadcasterUid, value)) MarkDirty(); } }
    public int SelectedTVShowUid { get => _selectedTVShowUid; set { if (Set(ref _selectedTVShowUid, value)) MarkDirty(); } }

    public int Purpose { get => _purpose; set { if (Set(ref _purpose, value)) MarkDirty(); } }
    public int TimeSlot { get => _timeSlot; set { if (Set(ref _timeSlot, value)) MarkDirty(); } }
    public string Expires { get => _expires; set { if (Set(ref _expires, value ?? "")) MarkDirty(); } }
    public string ShowsLeft { get => _showsLeft; set { if (Set(ref _showsLeft, value ?? "")) MarkDirty(); } }
    public string CompanyPays { get => _companyPays; set { if (Set(ref _companyPays, value ?? "")) MarkDirty(); } }
    public string BroadcasterPays { get => _broadcasterPays; set { if (Set(ref _broadcasterPays, value ?? "")) MarkDirty(); } }
    public string RevenueSplit { get => _revenueSplit; set { if (Set(ref _revenueSplit, value ?? "")) MarkDirty(); } }
    public string MinimumQuality { get => _minimumQuality; set { if (Set(ref _minimumQuality, value ?? "")) MarkDirty(); } }
    public bool TourHighlights { get => _tourHighlights; set { if (Set(ref _tourHighlights, value)) MarkDirty(); } }

    public bool ExclusiveAllCoverage { get => _exclusiveAllCoverage; set { if (Set(ref _exclusiveAllCoverage, value)) MarkDirty(); } }
    public bool OwnBroadcasterException { get => _ownBroadcasterException; set { if (Set(ref _ownBroadcasterException, value)) MarkDirty(); } }
    public bool ExclusiveUnitedStates { get => _exclusiveUnitedStates; set { if (Set(ref _exclusiveUnitedStates, value)) MarkDirty(); } }
    public bool ExclusiveCanada { get => _exclusiveCanada; set { if (Set(ref _exclusiveCanada, value)) MarkDirty(); } }
    public bool ExclusiveMexico { get => _exclusiveMexico; set { if (Set(ref _exclusiveMexico, value)) MarkDirty(); } }
    public bool ExclusiveBritishIsles { get => _exclusiveBritishIsles; set { if (Set(ref _exclusiveBritishIsles, value)) MarkDirty(); } }
    public bool ExclusiveEurope { get => _exclusiveEurope; set { if (Set(ref _exclusiveEurope, value)) MarkDirty(); } }
    public bool ExclusiveJapan { get => _exclusiveJapan; set { if (Set(ref _exclusiveJapan, value)) MarkDirty(); } }
    public bool ExclusiveIndia { get => _exclusiveIndia; set { if (Set(ref _exclusiveIndia, value)) MarkDirty(); } }
    public bool ExclusiveOceania { get => _exclusiveOceania; set { if (Set(ref _exclusiveOceania, value)) MarkDirty(); } }
    public bool ExclusiveSouthAmerica { get => _exclusiveSouthAmerica; set { if (Set(ref _exclusiveSouthAmerica, value)) MarkDirty(); } }
    public bool ExclusiveAfrica { get => _exclusiveAfrica; set { if (Set(ref _exclusiveAfrica, value)) MarkDirty(); } }
    public bool ExclusiveContinentalAsia { get => _exclusiveContinentalAsia; set { if (Set(ref _exclusiveContinentalAsia, value)) MarkDirty(); } }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public BroadcastingAgreementEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        Companies = LoadLookup("SELECT [FedUID], [Name] FROM [tblCompany] ORDER BY [Name]", "(Select Company)", "Company");
        Broadcasters = LoadLookup("SELECT [UID], [Name] FROM [tblBroadcaster] ORDER BY [Name]", "(Select Broadcaster)", "Broadcaster");
        TVShows = LoadLookup("SELECT [UID], [Name] FROM [tblTVShow] ORDER BY [Name]", "None (Events / General)", "TV Show");

        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(RequestBack);

        if (recordKey is not null && int.TryParse(Convert.ToString(recordKey, CultureInfo.InvariantCulture), out var uid) && uid > 0)
        {
            LoadRecord(uid);
        }
        else
        {
            ResetForNewEntry();
        }
    }

    private void MarkDirty()
    {
        if (!_isLoading) _isDirty = true;
    }

    private OleDbConnection OpenConnection(bool readOnly)
    {
        var builder = new OleDbConnectionStringBuilder
        {
            Provider = "Microsoft.ACE.OLEDB.12.0",
            DataSource = _databasePath
        };
        if (readOnly) builder["Mode"] = "Read";
        var connection = new OleDbConnection(builder.ConnectionString);
        connection.Open();
        return connection;
    }

    private IReadOnlyList<WorkerOption> LoadLookup(string sql, string noneLabel, string fallbackPrefix)
    {
        var list = new List<WorkerOption> { new(0, noneLabel) };
        try
        {
            using var connection = OpenConnection(readOnly: true);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = sql;
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                if (reader.IsDBNull(0)) continue;
                var id = Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture);
                var label = reader.IsDBNull(1)
                    ? $"{fallbackPrefix} #{id}"
                    : Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture) ?? $"{fallbackPrefix} #{id}";
                list.Add(new WorkerOption(id, label));
            }
        }
        catch
        {
            // Keep default None option
        }
        return list.ToArray();
    }

    private string BuildDefaultRecordName()
    {
        var show = _selectedTVShowUid > 0 ? TVShows.FirstOrDefault(t => t.Code == _selectedTVShowUid)?.Label : null;
        var company = _selectedCompanyUid > 0 ? Companies.FirstOrDefault(c => c.Code == _selectedCompanyUid)?.Label : null;
        var broadcaster = _selectedBroadcasterUid > 0 ? Broadcasters.FirstOrDefault(b => b.Code == _selectedBroadcasterUid)?.Label : null;
        var subject = !string.IsNullOrWhiteSpace(show) ? show : company;

        if (!string.IsNullOrWhiteSpace(subject) && !string.IsNullOrWhiteSpace(broadcaster))
            return $"{subject} on {broadcaster}";
        return subject ?? broadcaster ?? "";
    }

    private void LoadRecord(int uid)
    {
        _isLoading = true;
        try
        {
            using var connection = OpenConnection(readOnly: true);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                SELECT [UID], [RecordName], [Broadcaster], [FedUID], [TVShow], [TourHighlights],
                       [TimeSlot], [Expires], [ShowsLeft], [CompanyPays], [BroadcasterPays],
                       [RevenueSplit], [MinimumQuality], [Purpose],
                       [ExclusiveAllCoverage], [ExclusiveUnitedStates], [ExclusiveCanada], [ExclusiveMexico],
                       [ExclusiveBritishIsles], [ExclusiveEurope], [ExclusiveJapan], [ExclusiveIndia],
                       [ExclusiveOceania], [ExclusiveSouthAmerica], [ExclusiveAfrica], [ExclusiveContinentalAsia],
                       [OwnBroadcasterException]
                FROM [tblBroadcastingAgreement]
                WHERE [UID] = ?
                """;
            cmd.Parameters.Add("?", OleDbType.Integer).Value = uid;

            using var r = cmd.ExecuteReader();
            if (!r.Read())
            {
                ResetForNewEntry();
                Status = "Selected Broadcasting Agreement was not found. Creating a new record.";
                return;
            }

            static string Str(OleDbDataReader rd, int idx) => rd.IsDBNull(idx) ? "" : Convert.ToString(rd.GetValue(idx), CultureInfo.InvariantCulture) ?? "";
            static int Int(OleDbDataReader rd, int idx) => rd.IsDBNull(idx) ? 0 : Convert.ToInt32(rd.GetValue(idx), CultureInfo.InvariantCulture);
            static string Num(OleDbDataReader rd, int idx) => (rd.IsDBNull(idx) ? 0 : Convert.ToInt32(rd.GetValue(idx), CultureInfo.InvariantCulture)).ToString(CultureInfo.InvariantCulture);
            static string Money(OleDbDataReader rd, int idx) => (rd.IsDBNull(idx) ? 0m : Math.Round(Convert.ToDecimal(rd.GetValue(idx), CultureInfo.InvariantCulture))).ToString("0", CultureInfo.InvariantCulture);
            static bool Bool(OleDbDataReader rd, int idx) => !rd.IsDBNull(idx) && Convert.ToBoolean(rd.GetValue(idx), CultureInfo.InvariantCulture);

            _uid = uid;
            _recordName = Str(r, 1);
            _selectedBroadcasterUid = Int(r, 2);
            _selectedCompanyUid = Int(r, 3);
            _selectedTVShowUid = Int(r, 4);
            _tourHighlights = Bool(r, 5);
            _timeSlot = Int(r, 6);
            _expires = Num(r, 7);
            _showsLeft = Num(r, 8);
            _companyPays = Money(r, 9);
            _broadcasterPays = Money(r, 10);
            _revenueSplit = Num(r, 11);
            _minimumQuality = Num(r, 12);
            _purpose = Int(r, 13);

            _exclusiveAllCoverage = Bool(r, 14);
            _exclusiveUnitedStates = Bool(r, 15);
            _exclusiveCanada = Bool(r, 16);
            _exclusiveMexico = Bool(r, 17);
            _exclusiveBritishIsles = Bool(r, 18);
            _exclusiveEurope = Bool(r, 19);
            _exclusiveJapan = Bool(r, 20);
            _exclusiveIndia = Bool(r, 21);
            _exclusiveOceania = Bool(r, 22);
            _exclusiveSouthAmerica = Bool(r, 23);
            _exclusiveAfrica = Bool(r, 24);
            _exclusiveContinentalAsia = Bool(r, 25);
            _ownBroadcasterException = Bool(r, 26);

            _isDirty = false;
            NotifyAll();
            Status = $"Loaded Broadcasting Agreement '{_recordName}'.";
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void ResetForNewEntry()
    {
        _isLoading = true;
        try
        {
            _uid = null;
            _recordName = "";
            _selectedCompanyUid = 0;
            _selectedBroadcasterUid = 0;
            _selectedTVShowUid = 0;

            _purpose = 1;
            _timeSlot = 7;
            _expires = "24";
            _showsLeft = "0";
            _companyPays = "0";
            _broadcasterPays = "0";
            _revenueSplit = "50";
            _minimumQuality = "50";
            _tourHighlights = false;

            _exclusiveAllCoverage = false;
            _ownBroadcasterException = false;
            _exclusiveUnitedStates = false;
            _exclusiveCanada = false;
            _exclusiveMexico = false;
            _exclusiveBritishIsles = false;
            _exclusiveEurope = false;
            _exclusiveJapan = false;
            _exclusiveIndia = false;
            _exclusiveOceania = false;
            _exclusiveSouthAmerica = false;
            _exclusiveAfrica = false;
            _exclusiveContinentalAsia = false;

            _isDirty = false;
            NotifyAll();
            Status = "Ready to create a new Broadcasting Agreement.";
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(RecordName));
        OnPropertyChanged(nameof(SelectedCompanyUid));
        OnPropertyChanged(nameof(SelectedBroadcasterUid));
        OnPropertyChanged(nameof(SelectedTVShowUid));
        OnPropertyChanged(nameof(Purpose));
        OnPropertyChanged(nameof(TimeSlot));
        OnPropertyChanged(nameof(Expires));
        OnPropertyChanged(nameof(ShowsLeft));
        OnPropertyChanged(nameof(CompanyPays));
        OnPropertyChanged(nameof(BroadcasterPays));
        OnPropertyChanged(nameof(RevenueSplit));
        OnPropertyChanged(nameof(MinimumQuality));
        OnPropertyChanged(nameof(TourHighlights));

        OnPropertyChanged(nameof(ExclusiveAllCoverage));
        OnPropertyChanged(nameof(OwnBroadcasterException));
        OnPropertyChanged(nameof(ExclusiveUnitedStates));
        OnPropertyChanged(nameof(ExclusiveCanada));
        OnPropertyChanged(nameof(ExclusiveMexico));
        OnPropertyChanged(nameof(ExclusiveBritishIsles));
        OnPropertyChanged(nameof(ExclusiveEurope));
        OnPropertyChanged(nameof(ExclusiveJapan));
        OnPropertyChanged(nameof(ExclusiveIndia));
        OnPropertyChanged(nameof(ExclusiveOceania));
        OnPropertyChanged(nameof(ExclusiveSouthAmerica));
        OnPropertyChanged(nameof(ExclusiveAfrica));
        OnPropertyChanged(nameof(ExclusiveContinentalAsia));
    }

    private static byte ParseByte(string text)
    {
        var clean = (text ?? "").Replace("%", "").Replace(",", "").Trim();
        if (!int.TryParse(clean, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
            return 0;
        return (byte)Math.Clamp(parsed, 0, 255);
    }

    private static decimal ParseMoney(string text)
    {
        var clean = (text ?? "").Replace("$", "").Replace(",", "").Trim();
        if (!decimal.TryParse(clean, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed))
            return 0m;
        return Math.Max(0m, parsed);
    }

    private static byte ClampByte(int value) => (byte)Math.Clamp(value, 0, 255);

    private void AddCommonParameters(OleDbCommand cmd, string recordName)
    {
        cmd.Parameters.Add("?", OleDbType.VarWChar, 255).Value = recordName;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _selectedBroadcasterUid;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _selectedCompanyUid;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _selectedTVShowUid;
        cmd.Parameters.Add("?", OleDbType.Boolean).Value = _tourHighlights;
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_timeSlot);
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ParseByte(_expires);
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ParseByte(_showsLeft);
        cmd.Parameters.Add("?", OleDbType.Currency).Value = ParseMoney(_companyPays);
        cmd.Parameters.Add("?", OleDbType.Currency).Value = ParseMoney(_broadcasterPays);
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ParseByte(_revenueSplit);
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ParseByte(_minimumQuality);
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_purpose);

        cmd.Parameters.Add("?", OleDbType.Boolean).Value = _exclusiveAllCoverage;
        cmd.Parameters.Add("?", OleDbType.Boolean).Value = _exclusiveUnitedStates;
        cmd.Parameters.Add("?", OleDbType.Boolean).Value = _exclusiveCanada;
        cmd.Parameters.Add("?", OleDbType.Boolean).Value = _exclusiveMexico;
        cmd.Parameters.Add("?", OleDbType.Boolean).Value = _exclusiveBritishIsles;
        cmd.Parameters.Add("?", OleDbType.Boolean).Value = _exclusiveEurope;
        cmd.Parameters.Add("?", OleDbType.Boolean).Value = _exclusiveJapan;
        cmd.Parameters.Add("?", OleDbType.Boolean).Value = _exclusiveIndia;
        cmd.Parameters.Add("?", OleDbType.Boolean).Value = _exclusiveOceania;
        cmd.Parameters.Add("?", OleDbType.Boolean).Value = _exclusiveSouthAmerica;
        cmd.Parameters.Add("?", OleDbType.Boolean).Value = _exclusiveAfrica;
        cmd.Parameters.Add("?", OleDbType.Boolean).Value = _exclusiveContinentalAsia;
        cmd.Parameters.Add("?", OleDbType.Boolean).Value = _ownBroadcasterException;
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var invalidClassification = DatabaseClassificationCatalog.InvalidSelection(
            ("Purpose", DatabaseClassificationCatalog.BroadcastPurpose, _purpose),
            ("Time Slot", DatabaseClassificationCatalog.BroadcastTimeSlot, _timeSlot));
        if (invalidClassification is not null)
        {
            PwrMessageBox.ShowWarning(invalidClassification, "Invalid Classification");
            return;
        }

        if (_selectedCompanyUid <= 0)
        {
            PwrMessageBox.ShowWarning("Select a Company before saving.", "Broadcasting Agreement");
            return;
        }

        if (_selectedBroadcasterUid <= 0)
        {
            PwrMessageBox.ShowWarning("Select a Broadcaster before saving.", "Broadcasting Agreement");
            return;
        }

        var recordName = (_recordName ?? "").Trim();
        if (string.IsNullOrWhiteSpace(recordName))
        {
            recordName = BuildDefaultRecordName();
            RecordName = recordName;
        }

        try
        {
            using var connection = OpenConnection(readOnly: false);

            if (_uid.HasValue)
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblBroadcastingAgreement]
                    SET [RecordName] = ?, [Broadcaster] = ?, [FedUID] = ?, [TVShow] = ?, [TourHighlights] = ?,
                        [TimeSlot] = ?, [Expires] = ?, [ShowsLeft] = ?, [CompanyPays] = ?, [BroadcasterPays] = ?,
                        [RevenueSplit] = ?, [MinimumQuality] = ?, [Purpose] = ?,
                        [ExclusiveAllCoverage] = ?, [ExclusiveUnitedStates] = ?, [ExclusiveCanada] = ?, [ExclusiveMexico] = ?,
                        [ExclusiveBritishIsles] = ?, [ExclusiveEurope] = ?, [ExclusiveJapan] = ?, [ExclusiveIndia] = ?,
                        [ExclusiveOceania] = ?, [ExclusiveSouthAmerica] = ?, [ExclusiveAfrica] = ?, [ExclusiveContinentalAsia] = ?,
                        [OwnBroadcasterException] = ?
                    WHERE [UID] = ?
                    """;
                AddCommonParameters(cmd, recordName);
                cmd.Parameters.Add("?", OleDbType.Integer).Value = _uid.Value;
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = 1;
                using (var maxCmd = connection.CreateCommand())
                {
                    maxCmd.CommandText = "SELECT MAX([UID]) FROM [tblBroadcastingAgreement]";
                    var scalar = maxCmd.ExecuteScalar();
                    if (scalar is not null && scalar != DBNull.Value)
                        nextUid = Convert.ToInt32(scalar, CultureInfo.InvariantCulture) + 1;
                }

                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblBroadcastingAgreement]
                    ([UID], [RecordName], [Broadcaster], [FedUID], [TVShow], [TourHighlights],
                     [TimeSlot], [Expires], [ShowsLeft], [CompanyPays], [BroadcasterPays],
                     [RevenueSplit], [MinimumQuality], [Purpose],
                     [ExclusiveAllCoverage], [ExclusiveUnitedStates], [ExclusiveCanada], [ExclusiveMexico],
                     [ExclusiveBritishIsles], [ExclusiveEurope], [ExclusiveJapan], [ExclusiveIndia],
                     [ExclusiveOceania], [ExclusiveSouthAmerica], [ExclusiveAfrica], [ExclusiveContinentalAsia],
                     [OwnBroadcasterException])
                    VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """;
                cmd.Parameters.Add("?", OleDbType.Integer).Value = nextUid;
                AddCommonParameters(cmd, recordName);
                cmd.ExecuteNonQuery();
                _uid = nextUid;
            }

            _isDirty = false;
            OnPropertyChanged(nameof(IsExistingRecord));
            OnPropertyChanged(nameof(ScreenSubtitle));

            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                ResetForNewEntry();
                Status = $"Saved agreement '{recordName}'. Ready for another entry.";
            }
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Unable to save Broadcasting Agreement.\n\n{ex.Message}", "Broadcasting Agreement");
        }
    }

    private void DeleteRecord()
    {
        if (!_uid.HasValue) return;

        if (!PwrMessageBox.Confirm($"Delete Broadcasting Agreement '{_recordName}'?", "Delete Agreement"))
            return;

        try
        {
            using var connection = OpenConnection(readOnly: false);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblBroadcastingAgreement] WHERE [UID] = ?";
            cmd.Parameters.Add("?", OleDbType.Integer).Value = _uid.Value;
            cmd.ExecuteNonQuery();

            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Unable to delete Broadcasting Agreement.\n\n{ex.Message}", "Broadcasting Agreement");
        }
    }

    private void RequestBack()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes to this Broadcasting Agreement?", "Unsaved Changes"))
            return;
        _back();
    }
}