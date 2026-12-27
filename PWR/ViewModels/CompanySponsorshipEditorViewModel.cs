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
/// Solo Database Editor ViewModel for Company Sponsorships (tblCompanySponsorship).
/// Columns: UID (PK), FedUID, BrandUID, Significance, SponsorshipType, AnnualValue, StartDate, ExpiryDate,
/// VenueUID, OriginalVenueName, SponsoredVenueName.
/// </summary>
public sealed class CompanySponsorshipEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> DefaultSignificanceOptions = DatabaseClassificationCatalog.CommercialSignificance;

    public static readonly IReadOnlyList<WorkerOption> DefaultSponsorshipTypeOptions = DatabaseClassificationCatalog.SponsorshipType;

    private readonly string _databasePath;
    private readonly Action _back;

    private int? _uid;
    private int _companyUid;
    private int _brandUid;
    private int _significance = 1;
    private int _sponsorshipType = 0;
    private string _annualValue = "100000";
    private DateTime? _startDate = DateTime.Today;
    private DateTime? _expiryDate = DateTime.Today.AddYears(2);
    private int _venueUid;
    private string _originalVenueName = "";
    private string _sponsoredVenueName = "";

    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> Companies { get; }
    public IReadOnlyList<WorkerOption> CommercialBrands { get; }
    public IReadOnlyList<WorkerOption> Venues { get; }
    public IReadOnlyList<WorkerOption> SignificanceOptions => DefaultSignificanceOptions;
    public IReadOnlyList<WorkerOption> SponsorshipTypeOptions => DefaultSponsorshipTypeOptions;

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING SPONSORSHIP #{_uid}" : "NEW SPONSORSHIP";

    public int CompanyUid { get => _companyUid; set { if (Set(ref _companyUid, value)) { OnPropertyChanged(nameof(DealSummary)); MarkDirty(); } } }
    public int BrandUid { get => _brandUid; set { if (Set(ref _brandUid, value)) { OnPropertyChanged(nameof(DealSummary)); MarkDirty(); } } }
    public int Significance { get => _significance; set { if (Set(ref _significance, value)) { OnPropertyChanged(nameof(DealSummary)); MarkDirty(); } } }
    public int SponsorshipType { get => _sponsorshipType; set { if (Set(ref _sponsorshipType, value)) { OnPropertyChanged(nameof(DealSummary)); MarkDirty(); } } }
    public string AnnualValue { get => _annualValue; set { if (Set(ref _annualValue, value ?? "")) { OnPropertyChanged(nameof(DealSummary)); MarkDirty(); } } }
    public DateTime? StartDate { get => _startDate; set { if (Set(ref _startDate, value)) MarkDirty(); } }
    public DateTime? ExpiryDate { get => _expiryDate; set { if (Set(ref _expiryDate, value)) MarkDirty(); } }

    public int VenueUid
    {
        get => _venueUid;
        set
        {
            if (Set(ref _venueUid, value))
            {
                if (!_isLoading && value > 0 && string.IsNullOrWhiteSpace(_originalVenueName))
                {
                    var label = Venues.FirstOrDefault(v => v.Code == value)?.Label ?? "";
                    if (!string.IsNullOrWhiteSpace(label))
                    {
                        _originalVenueName = label;
                        OnPropertyChanged(nameof(OriginalVenueName));
                    }
                }
                MarkDirty();
            }
        }
    }

    public string OriginalVenueName { get => _originalVenueName; set { if (Set(ref _originalVenueName, value ?? "")) MarkDirty(); } }
    public string SponsoredVenueName { get => _sponsoredVenueName; set { if (Set(ref _sponsoredVenueName, value ?? "")) MarkDirty(); } }

    public string DealSummary
    {
        get
        {
            var comp = Companies.FirstOrDefault(x => x.Code == _companyUid)?.Label ?? "(Company)";
            var brand = CommercialBrands.FirstOrDefault(x => x.Code == _brandUid)?.Label ?? "(Brand)";
            var type = SponsorshipTypeOptions.FirstOrDefault(x => x.Code == _sponsorshipType)?.Label ?? "Sponsor";
            var val = ParseMoney(_annualValue);
            return $"{comp}  ×  {brand}  •  {type} (${val:N0}/yr)";
        }
    }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public CompanySponsorshipEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        Companies = LoadLookup("SELECT [FedUID], [Name] FROM [tblCompany] ORDER BY [Name]", "None", "Company");
        CommercialBrands = LoadLookup("SELECT [UID], [Name] FROM [tblCommercialBrand] ORDER BY [Name]", "None", "Brand");
        Venues = LoadLookup("SELECT [UID], [RecordName] FROM [tblVenuesAndLocations] ORDER BY [RecordName]", "None", "Venue");

        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(CloseWithPrompt);

        if (recordKey is not null && int.TryParse(Convert.ToString(recordKey, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var uid) && uid > 0)
            LoadRecord(uid);
        else
            Status = "Creating a new Company Sponsorship.";
    }

    private void LoadRecord(int uid)
    {
        _isLoading = true;
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"SELECT [UID], [FedUID], [BrandUID], [Significance], [SponsorshipType], [AnnualValue],
[StartDate], [ExpiryDate], [VenueUID], [OriginalVenueName], [SponsoredVenueName]
FROM [tblCompanySponsorship] WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("@p1", uid);
            using var r = cmd.ExecuteReader();
            if (r.Read())
            {
                _uid = uid;
                _companyUid = r.IsDBNull(1) ? 0 : Convert.ToInt32(r.GetValue(1), CultureInfo.InvariantCulture);
                _brandUid = r.IsDBNull(2) ? 0 : Convert.ToInt32(r.GetValue(2), CultureInfo.InvariantCulture);
                _significance = r.IsDBNull(3) ? 0 : Convert.ToInt32(r.GetValue(3), CultureInfo.InvariantCulture);
                _sponsorshipType = r.IsDBNull(4) ? 0 : Convert.ToInt32(r.GetValue(4), CultureInfo.InvariantCulture);
                var money = r.IsDBNull(5) ? 0m : Convert.ToDecimal(r.GetValue(5), CultureInfo.InvariantCulture);
                _annualValue = money.ToString("0.##", CultureInfo.InvariantCulture);
                _startDate = r.IsDBNull(6) ? null : Convert.ToDateTime(r.GetValue(6), CultureInfo.InvariantCulture);
                _expiryDate = r.IsDBNull(7) ? null : Convert.ToDateTime(r.GetValue(7), CultureInfo.InvariantCulture);
                _venueUid = r.IsDBNull(8) ? 0 : Convert.ToInt32(r.GetValue(8), CultureInfo.InvariantCulture);
                _originalVenueName = r.IsDBNull(9) ? "" : Convert.ToString(r.GetValue(9), CultureInfo.InvariantCulture) ?? "";
                _sponsoredVenueName = r.IsDBNull(10) ? "" : Convert.ToString(r.GetValue(10), CultureInfo.InvariantCulture) ?? "";
                NotifyAll();
                _isDirty = false;
                Status = $"Loaded Sponsorship #{uid}.";
            }
            else
            {
                Status = "Record not found — creating a new Sponsorship.";
            }
        }
        catch (Exception ex)
        {
            Status = "Load failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not load Sponsorship.\n\n" + ex.Message, "Sponsorship Editor");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var invalidClassification = DatabaseClassificationCatalog.InvalidSelection(
            ("Significance", DatabaseClassificationCatalog.CommercialSignificance, _significance),
            ("Sponsorship Type", DatabaseClassificationCatalog.SponsorshipType, _sponsorshipType));
        if (invalidClassification is not null)
        {
            PwrMessageBox.ShowWarning(invalidClassification, "Invalid Classification");
            return;
        }

        if (_companyUid <= 0)
        {
            PwrMessageBox.ShowWarning("Select a Company before saving.", "Sponsorship Editor");
            return;
        }

        if (_brandUid <= 0)
        {
            PwrMessageBox.ShowWarning("Select a Commercial Brand before saving.", "Sponsorship Editor");
            return;
        }

        var annual = ParseMoney(_annualValue);

        try
        {
            using var conn = OpenConnection(readOnly: false);

            if (IsExistingRecord)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"UPDATE [tblCompanySponsorship]
SET [FedUID] = ?, [BrandUID] = ?, [Significance] = ?, [SponsorshipType] = ?, [AnnualValue] = ?,
    [StartDate] = ?, [ExpiryDate] = ?, [VenueUID] = ?, [OriginalVenueName] = ?, [SponsoredVenueName] = ?
WHERE [UID] = ?";
                AddFields(cmd, annual);
                cmd.Parameters.AddWithValue("@uid", _uid!.Value);
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = NextUid(conn);
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"INSERT INTO [tblCompanySponsorship]
([UID], [FedUID], [BrandUID], [Significance], [SponsorshipType], [AnnualValue], [StartDate], [ExpiryDate], [VenueUID], [OriginalVenueName], [SponsoredVenueName])
VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)";
                cmd.Parameters.AddWithValue("@uid", nextUid);
                AddFields(cmd, annual);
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
                Status = $"Saved Sponsorship #{savedId}. Ready for a new entry.";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not save Sponsorship.\n\n" + ex.Message, "Sponsorship Editor");
        }
    }

    private void AddFields(OleDbCommand cmd, decimal annual)
    {
        cmd.Parameters.AddWithValue("@p1", _companyUid);
        cmd.Parameters.AddWithValue("@p2", _brandUid);
        cmd.Parameters.AddWithValue("@p3", (byte)Math.Clamp(_significance, 0, 255));
        cmd.Parameters.AddWithValue("@p4", (byte)Math.Clamp(_sponsorshipType, 0, 255));
        cmd.Parameters.Add("@p5", OleDbType.Currency).Value = annual;
        cmd.Parameters.Add("@p6", OleDbType.Date).Value = _startDate.HasValue ? _startDate.Value : DBNull.Value;
        cmd.Parameters.Add("@p7", OleDbType.Date).Value = _expiryDate.HasValue ? _expiryDate.Value : DBNull.Value;
        cmd.Parameters.AddWithValue("@p8", _venueUid);
        cmd.Parameters.AddWithValue("@p9", _originalVenueName.Trim());
        cmd.Parameters.AddWithValue("@p10", _sponsoredVenueName.Trim());
    }

    private void DeleteRecord()
    {
        if (!IsExistingRecord) return;
        if (!PwrMessageBox.Confirm($"Delete Sponsorship #{_uid}?", "Delete Sponsorship"))
            return;

        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblCompanySponsorship] WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("@p1", _uid!.Value);
            cmd.ExecuteNonQuery();
            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not delete Sponsorship.\n\n" + ex.Message, "Sponsorship Editor");
        }
    }

    private void CloseWithPrompt()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes to this Sponsorship?", "Unsaved Changes"))
            return;
        _back();
    }

    private void ResetForNew()
    {
        _isLoading = true;
        _uid = null;
        _companyUid = 0;
        _brandUid = 0;
        _significance = 1;
        _sponsorshipType = 0;
        _annualValue = "100000";
        _startDate = DateTime.Today;
        _expiryDate = DateTime.Today.AddYears(2);
        _venueUid = 0;
        _originalVenueName = "";
        _sponsoredVenueName = "";
        _isDirty = false;
        NotifyAll();
        _isLoading = false;
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(CompanyUid));
        OnPropertyChanged(nameof(BrandUid));
        OnPropertyChanged(nameof(Significance));
        OnPropertyChanged(nameof(SponsorshipType));
        OnPropertyChanged(nameof(AnnualValue));
        OnPropertyChanged(nameof(StartDate));
        OnPropertyChanged(nameof(ExpiryDate));
        OnPropertyChanged(nameof(VenueUid));
        OnPropertyChanged(nameof(OriginalVenueName));
        OnPropertyChanged(nameof(SponsoredVenueName));
        OnPropertyChanged(nameof(DealSummary));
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
        cmd.CommandText = "SELECT MAX([UID]) FROM [tblCompanySponsorship]";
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