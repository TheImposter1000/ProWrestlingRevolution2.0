using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Globalization;
using System.Windows.Input;
using PWR.Database;
using PWR.Editor;
using PWR.Services;
using PWR.Views;

namespace PWR.ViewModels;

/// <summary>
/// Solo Database Editor ViewModel for Media Groups (tblMediaGroup).
/// Columns: UID (PK), Name (TEXT 510).
/// </summary>
public sealed class MediaGroupEditorViewModel : ViewModelBase
{
    private readonly string _databasePath;
    private readonly Action _back;

    private int? _uid;
    private string _name = "";
    private IReadOnlyList<string> _memberBroadcasters = Array.Empty<string>();
    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING MEDIA GROUP #{_uid}" : "NEW MEDIA GROUP";

    public string Name
    {
        get => _name;
        set { if (Set(ref _name, value ?? "")) MarkDirty(); }
    }

    public IReadOnlyList<string> MemberBroadcasters
    {
        get => _memberBroadcasters;
        private set
        {
            if (Set(ref _memberBroadcasters, value))
                OnPropertyChanged(nameof(MembersSummary));
        }
    }

    public string MembersSummary => _memberBroadcasters.Count == 0
        ? "No broadcasters are currently assigned to this Media Group."
        : $"{_memberBroadcasters.Count} assigned broadcaster(s): {string.Join(", ", _memberBroadcasters)}";

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public MediaGroupEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(CloseWithPrompt);

        if (recordKey is not null && int.TryParse(Convert.ToString(recordKey, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var uid) && uid > 0)
            LoadRecord(uid);
        else
            Status = "Creating a new Media Group.";
    }

    private void LoadRecord(int uid)
    {
        _isLoading = true;
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT [UID], [Name] FROM [tblMediaGroup] WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("@p1", uid);
            using var r = cmd.ExecuteReader();
            if (r.Read())
            {
                _uid = uid;
                _name = r.IsDBNull(1) ? "" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? "";
                LoadMemberBroadcasters(conn, uid);
                NotifyAll();
                _isDirty = false;
                Status = $"Loaded '{_name}'.";
            }
            else
            {
                Status = "Record not found — creating a new Media Group.";
            }
        }
        catch (Exception ex)
        {
            Status = "Load failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not load Media Group.\n\n" + ex.Message, "Media Group Editor");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void LoadMemberBroadcasters(OleDbConnection conn, int mediaGroupUid)
    {
        var members = new List<string>();
        try
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT [Name] FROM [tblBroadcaster] WHERE [MediaGroup] = ? ORDER BY [Name]";
            cmd.Parameters.AddWithValue("@p1", mediaGroupUid);
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                if (!r.IsDBNull(0))
                {
                    var bName = Convert.ToString(r.GetValue(0), CultureInfo.InvariantCulture);
                    if (!string.IsNullOrWhiteSpace(bName))
                        members.Add(bName);
                }
            }
        }
        catch { }
        MemberBroadcasters = members;
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var trimmed = _name.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            PwrMessageBox.ShowWarning("Enter a Media Group Name before saving.", "Media Group Editor");
            return;
        }

        try
        {
            using var conn = OpenConnection(readOnly: false);

            if (IsExistingRecord)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "UPDATE [tblMediaGroup] SET [Name] = ? WHERE [UID] = ?";
                cmd.Parameters.AddWithValue("@p1", trimmed);
                cmd.Parameters.AddWithValue("@p2", _uid!.Value);
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = NextUid(conn);
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "INSERT INTO [tblMediaGroup] ([UID], [Name]) VALUES (?, ?)";
                cmd.Parameters.AddWithValue("@p0", nextUid);
                cmd.Parameters.AddWithValue("@p1", trimmed);
                cmd.ExecuteNonQuery();
                _uid = nextUid;
            }

            _name = trimmed;
            _isDirty = false;

            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                ResetForNew();
                Status = $"Saved '{trimmed}'. Ready for a new Media Group.";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not save Media Group.\n\n" + ex.Message, "Media Group Editor");
        }
    }

    private void DeleteRecord()
    {
        if (!IsExistingRecord) return;
        if (!PwrMessageBox.Confirm($"Delete Media Group '{_name}'?", "Delete Media Group"))
            return;

        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblMediaGroup] WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("@p1", _uid!.Value);
            cmd.ExecuteNonQuery();
            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Could not delete Media Group.\n\n" + ex.Message, "Media Group Editor");
        }
    }

    private void CloseWithPrompt()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes to this Media Group?", "Unsaved Changes"))
            return;
        _back();
    }

    private void ResetForNew()
    {
        _isLoading = true;
        _uid = null;
        _name = "";
        MemberBroadcasters = Array.Empty<string>();
        _isDirty = false;
        NotifyAll();
        _isLoading = false;
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(MembersSummary));
    }

    private void MarkDirty() { if (!_isLoading) _isDirty = true; }

    private static int NextUid(OleDbConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT MAX([UID]) FROM [tblMediaGroup]";
        var val = cmd.ExecuteScalar();
        return val is null || val == DBNull.Value ? 1 : Convert.ToInt32(val, CultureInfo.InvariantCulture) + 1;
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