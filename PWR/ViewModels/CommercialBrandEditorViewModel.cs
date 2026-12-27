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
/// Solo Database Editor ViewModel for Commercial Brands (tblCommercialBrand).
/// Columns: UID (INT32), Name (TEXT), Significance (BYTE).
/// </summary>
public sealed class CommercialBrandEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> DefaultSignificanceOptions = DatabaseClassificationCatalog.CommercialSignificance;

    private readonly string _databasePath;
    private readonly Action _back;

    private int? _uid;
    private string _name = "";
    private int _significance = 2;
    private IReadOnlyList<WorkerOption> _significanceOptions = DefaultSignificanceOptions;
    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING BRAND #{_uid}" : "NEW COMMERCIAL BRAND";

    public IReadOnlyList<WorkerOption> SignificanceOptions
    {
        get => _significanceOptions;
        private set => Set(ref _significanceOptions, value);
    }

    public string Name
    {
        get => _name;
        set
        {
            if (Set(ref _name, value ?? ""))
            {
                OnPropertyChanged(nameof(SummaryHeadline));
                MarkDirty();
            }
        }
    }

    public int Significance
    {
        get => _significance;
        set
        {
            if (Set(ref _significance, value))
            {
                OnPropertyChanged(nameof(SummaryHeadline));
                OnPropertyChanged(nameof(SignificanceDescription));
                MarkDirty();
            }
        }
    }

    public string SummaryHeadline
    {
        get
        {
            var display = string.IsNullOrWhiteSpace(_name) ? "(Unnamed Commercial Brand)" : _name.Trim();
            var tier = SignificanceOptions.FirstOrDefault(o => o.Code == _significance)?.Label ?? $"Tier {_significance}";
            return $"{display}  •  {tier}";
        }
    }

    public string SignificanceDescription => _significance switch
    {
        1 => "Local market sponsor — ideal for small and local promotions.",
        2 => "Regional commercial brand — recognized across multiple territories.",
        3 => "National brand — strong mainstream visibility and mid-to-high sponsorship value.",
        4 => "International brand — major cross-border reach and premium deal potential.",
        5 => "Global powerhouse — top-tier worldwide recognition and maximum sponsorship prestige.",
        _ => $"Custom significance code ({_significance})."
    };

    public string Status
    {
        get => _status;
        private set => Set(ref _status, value);
    }

    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public CommercialBrandEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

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

    private void EnsureSignificanceOptionExists(int code)
    {
        if (DefaultSignificanceOptions.Any(o => o.Code == code))
        {
            SignificanceOptions = DefaultSignificanceOptions;
            return;
        }
        var extended = DefaultSignificanceOptions.ToList();
        extended.Add(new WorkerOption(code, $"Existing Value ({code})"));
        SignificanceOptions = extended.ToArray();
    }

    private void LoadRecord(int uid)
    {
        _isLoading = true;
        try
        {
            using var connection = OpenConnection(readOnly: true);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                SELECT [UID], [Name], [Significance]
                FROM [tblCommercialBrand]
                WHERE [UID] = ?
                """;
            cmd.Parameters.AddWithValue("?", uid);

            using var reader = cmd.ExecuteReader();
            if (!reader.Read())
            {
                ResetForNewEntry();
                Status = "Selected Commercial Brand was not found. Creating a new record.";
                return;
            }

            _uid = uid;
            _name = reader.IsDBNull(1) ? "" : Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture) ?? "";
            _significance = reader.IsDBNull(2) ? 3 : Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture);
            EnsureSignificanceOptionExists(_significance);

            NotifyAllFields();
            _isDirty = false;
            Status = $"Loaded commercial brand '{_name}'.";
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
            _name = "";
            _significance = 2;
            SignificanceOptions = DefaultSignificanceOptions;

            NotifyAllFields();
            _isDirty = false;
            Status = "Enter a Commercial Brand name and select its market significance.";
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
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Significance));
        OnPropertyChanged(nameof(SummaryHeadline));
        OnPropertyChanged(nameof(SignificanceDescription));
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var invalidClassification = DatabaseClassificationCatalog.InvalidSelection(
            ("Significance", DatabaseClassificationCatalog.CommercialSignificance, _significance));
        if (invalidClassification is not null)
        {
            PwrMessageBox.ShowWarning(invalidClassification, "Invalid Classification");
            return;
        }

        var trimmedName = _name.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            PwrMessageBox.ShowWarning("Please enter a Commercial Brand name before saving.", "Missing Name");
            return;
        }

        try
        {
            using var connection = OpenConnection(readOnly: false);

            if (IsExistingRecord)
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblCommercialBrand]
                    SET [Name] = ?,
                        [Significance] = ?
                    WHERE [UID] = ?
                    """;
                cmd.Parameters.AddWithValue("?", trimmedName);
                cmd.Parameters.AddWithValue("?", (byte)Math.Clamp(_significance, 0, 255));
                cmd.Parameters.AddWithValue("?", _uid!.Value);
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = GetNextUid(connection);
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblCommercialBrand] ([UID], [Name], [Significance])
                    VALUES (?, ?, ?)
                    """;
                cmd.Parameters.AddWithValue("?", nextUid);
                cmd.Parameters.AddWithValue("?", trimmedName);
                cmd.Parameters.AddWithValue("?", (byte)Math.Clamp(_significance, 0, 255));
                cmd.ExecuteNonQuery();
                _uid = nextUid;
            }

            _name = trimmedName;
            OnPropertyChanged(nameof(Name));
            OnPropertyChanged(nameof(IsExistingRecord));
            OnPropertyChanged(nameof(ScreenSubtitle));
            OnPropertyChanged(nameof(SummaryHeadline));
            _isDirty = false;
            Status = $"Saved commercial brand '{trimmedName}'.";

            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                ResetForNewEntry();
                Status = $"Saved '{trimmedName}'. Ready for next entry.";
            }
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Failed to save Commercial Brand:\n{ex.Message}", "Save Error");
        }
    }

    private static int GetNextUid(OleDbConnection connection)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT MAX([UID]) FROM [tblCommercialBrand]";
        var result = cmd.ExecuteScalar();
        return result is null || result == DBNull.Value
            ? 1
            : Convert.ToInt32(result, CultureInfo.InvariantCulture) + 1;
    }

    private void DeleteRecord()
    {
        if (!IsExistingRecord) return;
        if (!PwrMessageBox.Confirm($"Delete commercial brand '{_name}'?", "Delete Commercial Brand"))
            return;

        try
        {
            using var connection = OpenConnection(readOnly: false);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblCommercialBrand] WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("?", _uid!.Value);
            cmd.ExecuteNonQuery();

            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Failed to delete Commercial Brand:\n{ex.Message}", "Delete Error");
        }
    }

    private void RequestBack()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes to this Commercial Brand?", "Unsaved Changes"))
            return;
        _back();
    }
}