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
/// Solo Database Editor ViewModel for Alliance Memberships (tblAllianceMembership).
/// Columns: UID, RecordName, AllianceUID, FedUID, PermanentMember, CurrentMember, Joined, Departed.
/// </summary>
public sealed class AllianceMembershipEditorViewModel : ViewModelBase
{
    private readonly string _databasePath;
    private readonly Action _back;

    private int? _uid;
    private string _recordName = "";
    private int _selectedAllianceUid;
    private int _selectedCompanyUid;
    private bool _currentMember = true;
    private bool _permanentMember;
    private DateTime? _joined;
    private DateTime? _departed;
    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> Alliances { get; }
    public IReadOnlyList<WorkerOption> Companies { get; }

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING MEMBERSHIP #{_uid}" : "NEW ALLIANCE MEMBERSHIP";

    public string RecordName
    {
        get => _recordName;
        set { if (Set(ref _recordName, value ?? "")) MarkDirty(); }
    }

    public int SelectedAllianceUid
    {
        get => _selectedAllianceUid;
        set { if (Set(ref _selectedAllianceUid, value)) MarkDirty(); }
    }

    public int SelectedCompanyUid
    {
        get => _selectedCompanyUid;
        set { if (Set(ref _selectedCompanyUid, value)) MarkDirty(); }
    }

    public bool CurrentMember
    {
        get => _currentMember;
        set { if (Set(ref _currentMember, value)) MarkDirty(); }
    }

    public bool PermanentMember
    {
        get => _permanentMember;
        set { if (Set(ref _permanentMember, value)) MarkDirty(); }
    }

    public DateTime? Joined
    {
        get => _joined;
        set { if (Set(ref _joined, value)) MarkDirty(); }
    }

    public DateTime? Departed
    {
        get => _departed;
        set { if (Set(ref _departed, value)) MarkDirty(); }
    }

    public string Status
    {
        get => _status;
        private set => Set(ref _status, value);
    }

    public ICommand AutoNameCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public AllianceMembershipEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        Alliances = LoadAlliances();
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

    private IReadOnlyList<WorkerOption> LoadAlliances()
    {
        var list = new List<WorkerOption> { new(0, "(Select Alliance)") };
        using var connection = OpenConnection(readOnly: true);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT [UID], [Name] FROM [tblAlliance] ORDER BY [Name]";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            if (reader.IsDBNull(0)) continue;
            var uid = Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture);
            var name = reader.IsDBNull(1)
                ? $"Alliance #{uid}"
                : Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture) ?? $"Alliance #{uid}";
            list.Add(new WorkerOption(uid, name));
        }
        return list.ToArray();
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

    private string BuildDefaultRecordName()
    {
        var alliance = Alliances.FirstOrDefault(a => a.Code == _selectedAllianceUid)?.Label;
        var company = Companies.FirstOrDefault(c => c.Code == _selectedCompanyUid)?.Label;

        var hasAlliance = _selectedAllianceUid > 0 && !string.IsNullOrWhiteSpace(alliance);
        var hasCompany = _selectedCompanyUid > 0 && !string.IsNullOrWhiteSpace(company);

        if (hasAlliance && hasCompany) return $"{alliance} - {company}";
        if (hasAlliance) return alliance!;
        if (hasCompany) return company!;
        return "";
    }

    private void GenerateAutoName()
    {
        var generated = BuildDefaultRecordName();
        if (string.IsNullOrWhiteSpace(generated))
        {
            PwrMessageBox.ShowWarning("Select an Alliance and Company first to auto-generate the record name.", "Auto Name");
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
                SELECT [UID], [RecordName], [AllianceUID], [FedUID],
                       [PermanentMember], [CurrentMember], [Joined], [Departed]
                FROM [tblAllianceMembership]
                WHERE [UID] = ?
                """;
            cmd.Parameters.AddWithValue("?", uid);

            using var reader = cmd.ExecuteReader();
            if (!reader.Read())
            {
                ResetForNewEntry();
                Status = "Selected Alliance Membership was not found. Creating a new record.";
                return;
            }

            _uid = uid;
            _recordName = reader.IsDBNull(1) ? "" : Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture) ?? "";
            _selectedAllianceUid = reader.IsDBNull(2) ? 0 : Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture);
            _selectedCompanyUid = reader.IsDBNull(3) ? 0 : Convert.ToInt32(reader.GetValue(3), CultureInfo.InvariantCulture);
            _permanentMember = !reader.IsDBNull(4) && Convert.ToBoolean(reader.GetValue(4), CultureInfo.InvariantCulture);
            _currentMember = !reader.IsDBNull(5) && Convert.ToBoolean(reader.GetValue(5), CultureInfo.InvariantCulture);
            _joined = reader.IsDBNull(6) ? null : Convert.ToDateTime(reader.GetValue(6), CultureInfo.InvariantCulture);
            _departed = reader.IsDBNull(7) ? null : Convert.ToDateTime(reader.GetValue(7), CultureInfo.InvariantCulture);

            NotifyAllFields();
            _isDirty = false;
            Status = $"Loaded membership '{_recordName}'.";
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
            _selectedAllianceUid = 0;
            _selectedCompanyUid = 0;
            _currentMember = true;
            _permanentMember = false;
            _joined = null;
            _departed = null;

            NotifyAllFields();
            _isDirty = false;
            Status = "Select an Alliance and Company to link a membership.";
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
        OnPropertyChanged(nameof(SelectedAllianceUid));
        OnPropertyChanged(nameof(SelectedCompanyUid));
        OnPropertyChanged(nameof(CurrentMember));
        OnPropertyChanged(nameof(PermanentMember));
        OnPropertyChanged(nameof(Joined));
        OnPropertyChanged(nameof(Departed));
    }

    private void SaveRecord(bool closeAfterSave)
    {
        if (_selectedAllianceUid <= 0)
        {
            PwrMessageBox.ShowWarning("Please select an Alliance before saving.", "Missing Alliance");
            return;
        }

        if (_selectedCompanyUid <= 0)
        {
            PwrMessageBox.ShowWarning("Please select a Company before saving.", "Missing Company");
            return;
        }

        var finalRecordName = string.IsNullOrWhiteSpace(_recordName)
            ? BuildDefaultRecordName()
            : _recordName.Trim();

        try
        {
            using var connection = OpenConnection(readOnly: false);

            if (IsExistingRecord)
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblAllianceMembership]
                    SET [RecordName] = ?,
                        [AllianceUID] = ?,
                        [FedUID] = ?,
                        [PermanentMember] = ?,
                        [CurrentMember] = ?,
                        [Joined] = ?,
                        [Departed] = ?
                    WHERE [UID] = ?
                    """;
                AddParameters(cmd, finalRecordName);
                cmd.Parameters.AddWithValue("?", _uid!.Value);
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = GetNextUid(connection);
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblAllianceMembership]
                        ([UID], [RecordName], [AllianceUID], [FedUID],
                         [PermanentMember], [CurrentMember], [Joined], [Departed])
                    VALUES (?, ?, ?, ?, ?, ?, ?, ?)
                    """;
                cmd.Parameters.AddWithValue("?", nextUid);
                AddParameters(cmd, finalRecordName);
                cmd.ExecuteNonQuery();
                _uid = nextUid;
            }

            _recordName = finalRecordName;
            OnPropertyChanged(nameof(RecordName));
            OnPropertyChanged(nameof(IsExistingRecord));
            OnPropertyChanged(nameof(ScreenSubtitle));
            _isDirty = false;
            Status = $"Saved membership '{finalRecordName}'.";

            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                ResetForNewEntry();
                Status = $"Saved '{finalRecordName}'. Ready for next entry.";
            }
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Failed to save Alliance Membership:\n{ex.Message}", "Save Error");
        }
    }

    private void AddParameters(OleDbCommand cmd, string finalRecordName)
    {
        cmd.Parameters.AddWithValue("?", finalRecordName);
        cmd.Parameters.AddWithValue("?", _selectedAllianceUid);
        cmd.Parameters.AddWithValue("?", _selectedCompanyUid);
        cmd.Parameters.AddWithValue("?", _permanentMember);
        cmd.Parameters.AddWithValue("?", _currentMember);
        cmd.Parameters.AddWithValue("?", _joined.HasValue ? _joined.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("?", _departed.HasValue ? _departed.Value : DBNull.Value);
    }

    private static int GetNextUid(OleDbConnection connection)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT MAX([UID]) FROM [tblAllianceMembership]";
        var result = cmd.ExecuteScalar();
        return result is null || result == DBNull.Value
            ? 1
            : Convert.ToInt32(result, CultureInfo.InvariantCulture) + 1;
    }

    private void DeleteRecord()
    {
        if (!IsExistingRecord) return;
        if (!PwrMessageBox.Confirm($"Delete Alliance Membership '{_recordName}'?", "Delete Membership"))
            return;

        try
        {
            using var connection = OpenConnection(readOnly: false);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblAllianceMembership] WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("?", _uid!.Value);
            cmd.ExecuteNonQuery();

            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Failed to delete Alliance Membership:\n{ex.Message}", "Delete Error");
        }
    }

    private void RequestBack()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes to this Alliance Membership?", "Unsaved Changes"))
            return;
        _back();
    }
}