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
/// Solo Database Editor ViewModel for Company Relationships (tblCompanyRelationship).
/// Maps all 21 columns of tblCompanyRelationship onto CompanyRelationship_Editor.png.
/// </summary>
public sealed class CompanyRelationshipEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> DefaultOpinionOptions = DatabaseClassificationCatalog.CompanyOpinion;

    private readonly string _databasePath;
    private readonly Action _back;

    private int? _uid;
    private string _recordName = "";
    private int _company1Uid;
    private int _company2Uid;
    private int _company1Opinion = 6;
    private int _company2Opinion = 6;

    // Company 1 Stance
    private bool _company1OwnsCompany2;
    private bool _company1Friendly;
    private bool _company1Hostile;
    private bool _company1DeclaredWar;
    private bool _company1AcceptExcursions;
    private bool _company1AcceptDevelopmentals;

    // Company 2 Stance
    private bool _company2OwnsCompany1;
    private bool _company2Friendly;
    private bool _company2Hostile;
    private bool _company2DeclaredWar;
    private bool _company2AcceptExcursions;
    private bool _company2AcceptDevelopmentals;

    // Mutual Agreements
    private bool _sisterCompanies;
    private bool _talentTrading;
    private bool _noStealing;

    private IReadOnlyList<WorkerOption> _opinionOptions = DefaultOpinionOptions;
    private bool _isDirty;
    private bool _isLoading;
    private string _status = "Mutual agreements apply equally to both companies regardless of individual opinion settings.";

    public IReadOnlyList<WorkerOption> Companies { get; }
    public IReadOnlyList<WorkerOption> OpinionOptions { get => _opinionOptions; private set => Set(ref _opinionOptions, value); }

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING RELATIONSHIP #{_uid}" : "NEW COMPANY RELATIONSHIP";

    public string RecordName { get => _recordName; set { if (Set(ref _recordName, value ?? "")) MarkDirty(); } }
    public int Company1Uid { get => _company1Uid; set { if (Set(ref _company1Uid, value)) MarkDirty(); } }
    public int Company2Uid { get => _company2Uid; set { if (Set(ref _company2Uid, value)) MarkDirty(); } }
    public int Company1Opinion { get => _company1Opinion; set { if (Set(ref _company1Opinion, value)) MarkDirty(); } }
    public int Company2Opinion { get => _company2Opinion; set { if (Set(ref _company2Opinion, value)) MarkDirty(); } }

    public bool Company1OwnsCompany2 { get => _company1OwnsCompany2; set { if (Set(ref _company1OwnsCompany2, value)) MarkDirty(); } }
    public bool Company1Friendly { get => _company1Friendly; set { if (Set(ref _company1Friendly, value)) MarkDirty(); } }
    public bool Company1Hostile { get => _company1Hostile; set { if (Set(ref _company1Hostile, value)) MarkDirty(); } }
    public bool Company1DeclaredWar { get => _company1DeclaredWar; set { if (Set(ref _company1DeclaredWar, value)) MarkDirty(); } }
    public bool Company1AcceptExcursions { get => _company1AcceptExcursions; set { if (Set(ref _company1AcceptExcursions, value)) MarkDirty(); } }
    public bool Company1AcceptDevelopmentals { get => _company1AcceptDevelopmentals; set { if (Set(ref _company1AcceptDevelopmentals, value)) MarkDirty(); } }

    public bool Company2OwnsCompany1 { get => _company2OwnsCompany1; set { if (Set(ref _company2OwnsCompany1, value)) MarkDirty(); } }
    public bool Company2Friendly { get => _company2Friendly; set { if (Set(ref _company2Friendly, value)) MarkDirty(); } }
    public bool Company2Hostile { get => _company2Hostile; set { if (Set(ref _company2Hostile, value)) MarkDirty(); } }
    public bool Company2DeclaredWar { get => _company2DeclaredWar; set { if (Set(ref _company2DeclaredWar, value)) MarkDirty(); } }
    public bool Company2AcceptExcursions { get => _company2AcceptExcursions; set { if (Set(ref _company2AcceptExcursions, value)) MarkDirty(); } }
    public bool Company2AcceptDevelopmentals { get => _company2AcceptDevelopmentals; set { if (Set(ref _company2AcceptDevelopmentals, value)) MarkDirty(); } }

    public bool SisterCompanies { get => _sisterCompanies; set { if (Set(ref _sisterCompanies, value)) MarkDirty(); } }
    public bool TalentTrading { get => _talentTrading; set { if (Set(ref _talentTrading, value)) MarkDirty(); } }
    public bool NoStealing { get => _noStealing; set { if (Set(ref _noStealing, value)) MarkDirty(); } }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand AutoNameCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public CompanyRelationshipEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        Companies = LoadCompanies();

        AutoNameCommand = new RelayCommand(GenerateAutoName);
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

    private IReadOnlyList<WorkerOption> LoadCompanies()
    {
        var list = new List<WorkerOption> { new(0, "(Select Company)") };
        using var connection = OpenConnection(readOnly: true);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT [FedUID], [Name] FROM [tblCompany] ORDER BY [Name]";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            if (reader.IsDBNull(0)) continue;
            var uid = Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture);
            var name = reader.IsDBNull(1)
                ? $"Company #{uid}"
                : Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture) ?? $"Company #{uid}";
            list.Add(new WorkerOption(uid, name));
        }
        return list.ToArray();
    }

    private void EnsureOpinionOptionsExist(params int[] codes)
    {
        var list = DefaultOpinionOptions.ToList();
        foreach (var code in codes.Distinct())
        {
            if (list.All(o => o.Code != code))
                list.Add(new WorkerOption(code, $"Opinion ({code})"));
        }
        OpinionOptions = list.ToArray();
    }

    private string BuildDefaultRecordName()
    {
        var c1 = Companies.FirstOrDefault(c => c.Code == _company1Uid)?.Label;
        var c2 = Companies.FirstOrDefault(c => c.Code == _company2Uid)?.Label;
        var has1 = _company1Uid > 0 && !string.IsNullOrWhiteSpace(c1);
        var has2 = _company2Uid > 0 && !string.IsNullOrWhiteSpace(c2);

        if (!has1 && !has2) return "";
        if (has1 && !has2) return c1!;
        if (!has1 && has2) return c2!;

        var tag = _company1OwnsCompany2 || _company2OwnsCompany1 ? "Parent / Child"
            : _company1DeclaredWar || _company2DeclaredWar ? "War"
            : _company1Hostile || _company2Hostile ? "Hostile"
            : _sisterCompanies ? "Sister Companies"
            : _company1AcceptDevelopmentals || _company2AcceptDevelopmentals ? "Developmental Partnership"
            : _talentTrading ? "Talent Trading Pact"
            : _company1Friendly || _company2Friendly ? "Friendly"
            : "Relationship";

        return $"{c1} & {c2} - {tag}";
    }

    private void GenerateAutoName()
    {
        var generated = BuildDefaultRecordName();
        if (string.IsNullOrWhiteSpace(generated))
        {
            PwrMessageBox.ShowWarning("Select Company #1 and Company #2 first to auto-generate the record name.", "Auto Name");
            return;
        }
        RecordName = generated;
        Status = $"Record name set to '{generated}'.";
    }

    private void LoadRecord(int uid)
    {
        _isLoading = true;
        try
        {
            using var connection = OpenConnection(readOnly: true);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                SELECT [UID], [RecordName], [FedUID1], [FedUID2],
                       [Company1Opinion], [Company2Opinion],
                       [Company1OwnsCompany2], [Company2OwnsCompany1], [SisterCompanies],
                       [Company1Friendly], [Company2Friendly],
                       [Company1DeclaredWar], [Company2DeclaredWar],
                       [Company1Hostile], [Company2Hostile],
                       [TalentTrading], [NoStealing],
                       [Company1AcceptExcursions], [Company2AcceptExcursions],
                       [Company1AcceptDevelopmentals], [Company2AcceptDevelopmentals]
                FROM [tblCompanyRelationship]
                WHERE [UID] = ?
                """;
            cmd.Parameters.AddWithValue("?", uid);

            using var r = cmd.ExecuteReader();
            if (!r.Read())
            {
                ResetForNewEntry();
                Status = "Selected Company Relationship was not found. Creating a new record.";
                return;
            }

            static string Str(OleDbDataReader rd, int idx) => rd.IsDBNull(idx) ? "" : Convert.ToString(rd.GetValue(idx), CultureInfo.InvariantCulture) ?? "";
            static int Int(OleDbDataReader rd, int idx) => rd.IsDBNull(idx) ? 0 : Convert.ToInt32(rd.GetValue(idx), CultureInfo.InvariantCulture);
            static bool Bool(OleDbDataReader rd, int idx) => !rd.IsDBNull(idx) && Convert.ToBoolean(rd.GetValue(idx), CultureInfo.InvariantCulture);

            _uid = uid;
            _recordName = Str(r, 1);
            _company1Uid = Int(r, 2);
            _company2Uid = Int(r, 3);
            _company1Opinion = Int(r, 4);
            _company2Opinion = Int(r, 5);
            EnsureOpinionOptionsExist(_company1Opinion, _company2Opinion);

            _company1OwnsCompany2 = Bool(r, 6);
            _company2OwnsCompany1 = Bool(r, 7);
            _sisterCompanies = Bool(r, 8);
            _company1Friendly = Bool(r, 9);
            _company2Friendly = Bool(r, 10);
            _company1DeclaredWar = Bool(r, 11);
            _company2DeclaredWar = Bool(r, 12);
            _company1Hostile = Bool(r, 13);
            _company2Hostile = Bool(r, 14);
            _talentTrading = Bool(r, 15);
            _noStealing = Bool(r, 16);
            _company1AcceptExcursions = Bool(r, 17);
            _company2AcceptExcursions = Bool(r, 18);
            _company1AcceptDevelopmentals = Bool(r, 19);
            _company2AcceptDevelopmentals = Bool(r, 20);

            NotifyAllFields();
            _isDirty = false;
            Status = "Mutual agreements apply equally to both companies regardless of individual opinion settings.";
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
            _company1Uid = 0;
            _company2Uid = 0;
            _company1Opinion = 6;
            _company2Opinion = 6;
            OpinionOptions = DefaultOpinionOptions;

            _company1OwnsCompany2 = false;
            _company1Friendly = false;
            _company1Hostile = false;
            _company1DeclaredWar = false;
            _company1AcceptExcursions = false;
            _company1AcceptDevelopmentals = false;

            _company2OwnsCompany1 = false;
            _company2Friendly = false;
            _company2Hostile = false;
            _company2DeclaredWar = false;
            _company2AcceptExcursions = false;
            _company2AcceptDevelopmentals = false;

            _sisterCompanies = false;
            _talentTrading = false;
            _noStealing = false;

            NotifyAllFields();
            _isDirty = false;
            Status = "Mutual agreements apply equally to both companies regardless of individual opinion settings.";
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void NotifyAllFields()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(RecordName));
        OnPropertyChanged(nameof(Company1Uid));
        OnPropertyChanged(nameof(Company2Uid));
        OnPropertyChanged(nameof(Company1Opinion));
        OnPropertyChanged(nameof(Company2Opinion));
        OnPropertyChanged(nameof(Company1OwnsCompany2));
        OnPropertyChanged(nameof(Company1Friendly));
        OnPropertyChanged(nameof(Company1Hostile));
        OnPropertyChanged(nameof(Company1DeclaredWar));
        OnPropertyChanged(nameof(Company1AcceptExcursions));
        OnPropertyChanged(nameof(Company1AcceptDevelopmentals));
        OnPropertyChanged(nameof(Company2OwnsCompany1));
        OnPropertyChanged(nameof(Company2Friendly));
        OnPropertyChanged(nameof(Company2Hostile));
        OnPropertyChanged(nameof(Company2DeclaredWar));
        OnPropertyChanged(nameof(Company2AcceptExcursions));
        OnPropertyChanged(nameof(Company2AcceptDevelopmentals));
        OnPropertyChanged(nameof(SisterCompanies));
        OnPropertyChanged(nameof(TalentTrading));
        OnPropertyChanged(nameof(NoStealing));
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var invalidClassification = DatabaseClassificationCatalog.InvalidSelection(
            ("Company 1 Opinion", DatabaseClassificationCatalog.CompanyOpinion, _company1Opinion),
            ("Company 2 Opinion", DatabaseClassificationCatalog.CompanyOpinion, _company2Opinion));
        if (invalidClassification is not null)
        {
            PwrMessageBox.ShowWarning(invalidClassification, "Invalid Classification");
            return;
        }

        if (_company1Uid <= 0 || _company2Uid <= 0)
        {
            PwrMessageBox.ShowWarning("Please select both Company #1 and Company #2 before saving.", "Missing Company");
            return;
        }

        if (_company1Uid == _company2Uid)
        {
            PwrMessageBox.ShowWarning("Company #1 and Company #2 cannot be the same company.", "Invalid Pairing");
            return;
        }

        var finalName = string.IsNullOrWhiteSpace(_recordName)
            ? BuildDefaultRecordName()
            : _recordName.Trim();

        try
        {
            using var connection = OpenConnection(readOnly: false);

            if (IsExistingRecord)
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblCompanyRelationship]
                    SET [RecordName] = ?,
                        [FedUID1] = ?,
                        [FedUID2] = ?,
                        [Company1Opinion] = ?,
                        [Company2Opinion] = ?,
                        [Company1OwnsCompany2] = ?,
                        [Company2OwnsCompany1] = ?,
                        [SisterCompanies] = ?,
                        [Company1Friendly] = ?,
                        [Company2Friendly] = ?,
                        [Company1DeclaredWar] = ?,
                        [Company2DeclaredWar] = ?,
                        [Company1Hostile] = ?,
                        [Company2Hostile] = ?,
                        [TalentTrading] = ?,
                        [NoStealing] = ?,
                        [Company1AcceptExcursions] = ?,
                        [Company2AcceptExcursions] = ?,
                        [Company1AcceptDevelopmentals] = ?,
                        [Company2AcceptDevelopmentals] = ?
                    WHERE [UID] = ?
                    """;
                AddParameters(cmd, finalName);
                cmd.Parameters.AddWithValue("?", _uid!.Value);
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = GetNextUid(connection);
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblCompanyRelationship]
                        ([UID], [RecordName], [FedUID1], [FedUID2],
                         [Company1Opinion], [Company2Opinion],
                         [Company1OwnsCompany2], [Company2OwnsCompany1], [SisterCompanies],
                         [Company1Friendly], [Company2Friendly],
                         [Company1DeclaredWar], [Company2DeclaredWar],
                         [Company1Hostile], [Company2Hostile],
                         [TalentTrading], [NoStealing],
                         [Company1AcceptExcursions], [Company2AcceptExcursions],
                         [Company1AcceptDevelopmentals], [Company2AcceptDevelopmentals])
                    VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """;
                cmd.Parameters.AddWithValue("?", nextUid);
                AddParameters(cmd, finalName);
                cmd.ExecuteNonQuery();
                _uid = nextUid;
            }

            _recordName = finalName;
            OnPropertyChanged(nameof(RecordName));
            OnPropertyChanged(nameof(IsExistingRecord));
            OnPropertyChanged(nameof(ScreenSubtitle));
            _isDirty = false;
            Status = $"Saved relationship '{finalName}'.";

            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                ResetForNewEntry();
                Status = $"Saved '{finalName}'. Ready for next entry.";
            }
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Failed to save Company Relationship:\n{ex.Message}", "Save Error");
        }
    }

    private void AddParameters(OleDbCommand cmd, string finalName)
    {
        cmd.Parameters.AddWithValue("?", finalName);
        cmd.Parameters.AddWithValue("?", _company1Uid);
        cmd.Parameters.AddWithValue("?", _company2Uid);
        cmd.Parameters.AddWithValue("?", (byte)Math.Clamp(_company1Opinion, 0, 255));
        cmd.Parameters.AddWithValue("?", (byte)Math.Clamp(_company2Opinion, 0, 255));
        cmd.Parameters.AddWithValue("?", _company1OwnsCompany2);
        cmd.Parameters.AddWithValue("?", _company2OwnsCompany1);
        cmd.Parameters.AddWithValue("?", _sisterCompanies);
        cmd.Parameters.AddWithValue("?", _company1Friendly);
        cmd.Parameters.AddWithValue("?", _company2Friendly);
        cmd.Parameters.AddWithValue("?", _company1DeclaredWar);
        cmd.Parameters.AddWithValue("?", _company2DeclaredWar);
        cmd.Parameters.AddWithValue("?", _company1Hostile);
        cmd.Parameters.AddWithValue("?", _company2Hostile);
        cmd.Parameters.AddWithValue("?", _talentTrading);
        cmd.Parameters.AddWithValue("?", _noStealing);
        cmd.Parameters.AddWithValue("?", _company1AcceptExcursions);
        cmd.Parameters.AddWithValue("?", _company2AcceptExcursions);
        cmd.Parameters.AddWithValue("?", _company1AcceptDevelopmentals);
        cmd.Parameters.AddWithValue("?", _company2AcceptDevelopmentals);
    }

    private static int GetNextUid(OleDbConnection connection)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT MAX([UID]) FROM [tblCompanyRelationship]";
        var result = cmd.ExecuteScalar();
        return result is null || result == DBNull.Value
            ? 1
            : Convert.ToInt32(result, CultureInfo.InvariantCulture) + 1;
    }

    private void DeleteRecord()
    {
        if (!IsExistingRecord) return;
        if (!PwrMessageBox.Confirm($"Delete Company Relationship '{_recordName}'?", "Delete Relationship"))
            return;

        try
        {
            using var connection = OpenConnection(readOnly: false);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblCompanyRelationship] WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("?", _uid!.Value);
            cmd.ExecuteNonQuery();

            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Failed to delete Company Relationship:\n{ex.Message}", "Delete Error");
        }
    }

    private void RequestBack()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes to this Company Relationship?", "Unsaved Changes"))
            return;
        _back();
    }
}