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
/// Solo Database Editor ViewModel for Podcast Agreements (tblPodcastAgreement).
/// Columns: UID (PK), PodcastUID, FedUID, StartDate, ExpiryDate, MonthlyCompensation (MONEY).
/// </summary>
public sealed class PodcastAgreementEditorViewModel : ViewModelBase
{
    private readonly string _databasePath;
    private readonly Action _back;

    private int? _uid;
    private int _podcastUid;
    private int _companyUid;
    private DateTime? _startDate = DateTime.Today;
    private DateTime? _expiryDate = DateTime.Today.AddYears(1);
    private string _monthlyCompensation = "2500";
    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> Podcasts { get; }
    public IReadOnlyList<WorkerOption> Companies { get; }

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING PODCAST AGREEMENT #{_uid}" : "NEW PODCAST AGREEMENT";

    public int PodcastUid
    {
        get => _podcastUid;
        set { if (Set(ref _podcastUid, value)) { OnPropertyChanged(nameof(AgreementSummary)); MarkDirty(); } }
    }

    public int CompanyUid
    {
        get => _companyUid;
        set { if (Set(ref _companyUid, value)) { OnPropertyChanged(nameof(AgreementSummary)); MarkDirty(); } }
    }

    public DateTime? StartDate
    {
        get => _startDate;
        set { if (Set(ref _startDate, value)) { OnPropertyChanged(nameof(AgreementSummary)); MarkDirty(); } }
    }

    public DateTime? ExpiryDate
    {
        get => _expiryDate;
        set { if (Set(ref _expiryDate, value)) { OnPropertyChanged(nameof(AgreementSummary)); MarkDirty(); } }
    }

    public string MonthlyCompensation
    {
        get => _monthlyCompensation;
        set { if (Set(ref _monthlyCompensation, value ?? "")) { OnPropertyChanged(nameof(AgreementSummary)); MarkDirty(); } }
    }

    public string AgreementSummary
    {
        get
        {
            var pod = Podcasts.FirstOrDefault(x => x.Code == _podcastUid)?.Label ?? "(Podcast)";
            var comp = Companies.FirstOrDefault(x => x.Code == _companyUid)?.Label ?? "(Company)";
            var amount = ParseMoney(_monthlyCompensation);
            return $"{pod}  ×  {comp}  •  ${amount:N0}/mo";
        }
    }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public PodcastAgreementEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        Podcasts = LoadLookup("SELECT [UID], [Name] FROM [tblPodcast] ORDER BY [Name]", "None", "Podcast");
        Companies = LoadLookup("SELECT [FedUID], [Name] FROM [tblCompany] ORDER BY [Name]", "None", "Company");

        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(CloseWithPrompt);

        if (recordKey is not null && int.TryParse(Convert.ToString(recordKey, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var uid) && uid > 0)
            LoadRecord(uid);
        else
            Status = "Creating a new Podcast Agreement.";
    }

    private void LoadRecord(int uid)
    {
        _isLoading = true;
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT [UID], [PodcastUID], [FedUID], [StartDate], [ExpiryDate], [MonthlyCompensation] FROM [tblPodcastAgreement] WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("@p1", uid);
            using var r = cmd.ExecuteReader();
            if (r.Read())
            {
                _uid = uid;
                _podcastUid = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1), CultureInfo.InvariantCulture);
                _companyUid = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2), CultureInfo.InvariantCulture);
                _startDate = r.IsDBNull(3) ? null : Convert.ToDateTime(r.GetValue(3), CultureInfo.InvariantCulture);
                _expiryDate = r.IsDBNull(4) ? null : Convert.ToDateTime(r.GetValue(4), CultureInfo.InvariantCulture);
                var money = r.IsDBNull(5) ? 0m : Convert.ToDecimal(r.GetValue(5), CultureInfo.InvariantCulture);
                _monthlyCompensation = money.ToString("0.##", CultureInfo.InvariantCulture);
                NotifyAll();
                _isDirty = false;
                Status = $"Loaded Podcast Agreement #{uid}.";
            }
            else
            {
                Status = "Record not found — creating a new Podcast Agreement.";
            }
        }
        catch (Exception ex)
        {
            Status = "Load failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not load Podcast Agreement.\n\n" + ex.Message, "Podcast Agreement");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void SaveRecord(bool closeAfterSave)
    {
        if (_podcastUid <= 0)
        {
            PwrMessageBox.ShowWarning("Select a Podcast before saving.", "Podcast Agreement");
            return;
        }

        if (_companyUid <= 0)
        {
            PwrMessageBox.ShowWarning("Select a Company before saving.", "Podcast Agreement");
            return;
        }

        var compensation = ParseMoney(_monthlyCompensation);

        try
        {
            using var conn = OpenConnection(readOnly: false);

            if (IsExistingRecord)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"UPDATE [tblPodcastAgreement]
SET [PodcastUID] = ?, [FedUID] = ?, [StartDate] = ?, [ExpiryDate] = ?, [MonthlyCompensation] = ?
WHERE [UID] = ?";
                cmd.Parameters.AddWithValue("@p1", _podcastUid);
                cmd.Parameters.AddWithValue("@p2", _companyUid);
                cmd.Parameters.Add("@p3", OleDbType.Date).Value = _startDate.HasValue ? _startDate.Value : DBNull.Value;
                cmd.Parameters.Add("@p4", OleDbType.Date).Value = _expiryDate.HasValue ? _expiryDate.Value : DBNull.Value;
                cmd.Parameters.Add("@p5", OleDbType.Currency).Value = compensation;
                cmd.Parameters.AddWithValue("@p6", _uid!.Value);
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = NextUid(conn);
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"INSERT INTO [tblPodcastAgreement] ([UID], [PodcastUID], [FedUID], [StartDate], [ExpiryDate], [MonthlyCompensation])
VALUES (?, ?, ?, ?, ?, ?)";
                cmd.Parameters.AddWithValue("@p0", nextUid);
                cmd.Parameters.AddWithValue("@p1", _podcastUid);
                cmd.Parameters.AddWithValue("@p2", _companyUid);
                cmd.Parameters.Add("@p3", OleDbType.Date).Value = _startDate.HasValue ? _startDate.Value : DBNull.Value;
                cmd.Parameters.Add("@p4", OleDbType.Date).Value = _expiryDate.HasValue ? _expiryDate.Value : DBNull.Value;
                cmd.Parameters.Add("@p5", OleDbType.Currency).Value = compensation;
                cmd.ExecuteNonQuery();
                _uid = nextUid;
            }

            _isDirty = false;

            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                var savedId = _uid;
                ResetForNew();
                Status = $"Saved Podcast Agreement #{savedId}. Ready for a new entry.";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not save Podcast Agreement.\n\n" + ex.Message, "Podcast Agreement");
        }
    }

    private void DeleteRecord()
    {
        if (!IsExistingRecord) return;
        if (!PwrMessageBox.Confirm($"Delete Podcast Agreement #{_uid}?", "Delete Podcast Agreement"))
            return;

        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblPodcastAgreement] WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("@p1", _uid!.Value);
            cmd.ExecuteNonQuery();
            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not delete Podcast Agreement.\n\n" + ex.Message, "Podcast Agreement");
        }
    }

    private void CloseWithPrompt()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes to this Podcast Agreement?", "Unsaved Changes"))
            return;
        _back();
    }

    private void ResetForNew()
    {
        _isLoading = true;
        _uid = null;
        _podcastUid = 0;
        _companyUid = 0;
        _startDate = DateTime.Today;
        _expiryDate = DateTime.Today.AddYears(1);
        _monthlyCompensation = "2500";
        _isDirty = false;
        NotifyAll();
        _isLoading = false;
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(PodcastUid));
        OnPropertyChanged(nameof(CompanyUid));
        OnPropertyChanged(nameof(StartDate));
        OnPropertyChanged(nameof(ExpiryDate));
        OnPropertyChanged(nameof(MonthlyCompensation));
        OnPropertyChanged(nameof(AgreementSummary));
    }

    private void MarkDirty() { if (!_isLoading) _isDirty = true; }

    private static decimal ParseMoney(string raw)
    {
        var cleaned = (raw ?? "").Replace("$", "").Replace(",", "").Trim();
        return decimal.TryParse(cleaned, NumberStyles.Number, CultureInfo.InvariantCulture, out var val) && val >= 0m ? val : 0m;
    }

    private static int NextUid(OleDbConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT MAX([UID]) FROM [tblPodcastAgreement]";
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