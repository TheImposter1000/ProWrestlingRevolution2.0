using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using PWR.Database;
using PWR.Services;
using PWR.Views;

namespace PWR.ViewModels;

public sealed class GenerateRegionItem : ViewModelBase
{
    private readonly Action _onChanged;
    private bool _isChecked;

    public string ColumnName { get; }
    public string Label { get; }

    public bool IsChecked
    {
        get => _isChecked;
        set
        {
            if (Set(ref _isChecked, value))
                _onChanged();
        }
    }

    public GenerateRegionItem(string columnName, string label, Action onChanged)
    {
        ColumnName = columnName;
        Label = label;
        _onChanged = onChanged;
    }

    public void SetCheckedSilently(bool value)
    {
        if (_isChecked == value) return;
        _isChecked = value;
        OnPropertyChanged(nameof(IsChecked));
    }
}

/// <summary>
/// Solo Database Editor ViewModel for Show Names (tblGenerateShow — Events &amp; TV Shows).
/// </summary>
public sealed class ShowNameEditorViewModel : ViewModelBase
{
    private static readonly (string Column, string Label)[] RegionDefinitions =
    [
        ("USA", "USA"),
        ("Canada", "Canada"),
        ("Mexico", "Mexico"),
        ("BritishIsles", "British Isles"),
        ("Japan", "Japan"),
        ("Europe", "Europe"),
        ("Oceania", "Oceania"),
        ("India", "India"),
        ("SouthAmerica", "South America"),
        ("Africa", "Africa"),
        ("ContinentalAsia", "Continental Asia")
    ];

    private readonly string _databasePath;
    private readonly Action _back;
    private string? _originalName;
    private string _name = "";
    private bool _forEvent = true;
    private bool _forTV = true;
    private bool _eventNameMixed = true;
    private bool _eventNameMale;
    private bool _eventNameFemale;
    private bool _isDirty;
    private string _status = "";

    public IReadOnlyList<GenerateRegionItem> Regions { get; }

    public bool IsExistingRecord => !string.IsNullOrWhiteSpace(_originalName);
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING SHOW NAME: {_originalName}" : "NEW SHOW NAME";

    public string Name
    {
        get => _name;
        set { if (Set(ref _name, value ?? "")) MarkDirty(); }
    }

    public bool ForEvent
    {
        get => _forEvent;
        set { if (Set(ref _forEvent, value)) MarkDirty(); }
    }

    public bool ForTV
    {
        get => _forTV;
        set { if (Set(ref _forTV, value)) MarkDirty(); }
    }

    public bool EventNameMixed
    {
        get => _eventNameMixed;
        set { if (Set(ref _eventNameMixed, value)) MarkDirty(); }
    }

    public bool EventNameMale
    {
        get => _eventNameMale;
        set { if (Set(ref _eventNameMale, value)) MarkDirty(); }
    }

    public bool EventNameFemale
    {
        get => _eventNameFemale;
        set { if (Set(ref _eventNameFemale, value)) MarkDirty(); }
    }

    public string SelectedRegionSummary => $"{Regions.Count(r => r.IsChecked)} / {Regions.Count} SELECTED";

    public string Status
    {
        get => _status;
        private set => Set(ref _status, value);
    }

    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }
    public ICommand SelectAllRegionsCommand { get; }
    public ICommand ClearAllRegionsCommand { get; }

    public ShowNameEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        Regions = RegionDefinitions
            .Select(def => new GenerateRegionItem(def.Column, def.Label, OnRegionSelectionChanged))
            .ToArray();

        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(RequestBack);
        SelectAllRegionsCommand = new RelayCommand(() => SetAllRegions(true));
        ClearAllRegionsCommand = new RelayCommand(() => SetAllRegions(false));

        var keyText = recordKey is null ? null : Convert.ToString(recordKey, CultureInfo.InvariantCulture);
        if (!string.IsNullOrWhiteSpace(keyText))
            LoadRecord(keyText);
        else
            ResetForNewEntry();
    }

    private void MarkDirty() => _isDirty = true;

    private void OnRegionSelectionChanged()
    {
        MarkDirty();
        OnPropertyChanged(nameof(SelectedRegionSummary));
    }

    private void SetAllRegions(bool isChecked)
    {
        foreach (var region in Regions)
            region.SetCheckedSilently(isChecked);
        MarkDirty();
        OnPropertyChanged(nameof(SelectedRegionSummary));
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

    private void LoadRecord(string nameKey)
    {
        var columns = new List<string>
        {
            "[Name]", "[ForEvent]", "[ForTV]",
            "[EventNameMixed]", "[EventNameMale]", "[EventNameFemale]"
        };
        columns.AddRange(Regions.Select(r => $"[{r.ColumnName}]"));

        using var connection = OpenConnection(readOnly: true);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"SELECT {string.Join(", ", columns)} FROM [tblGenerateShow] WHERE [Name] = ?";
        cmd.Parameters.Add(new OleDbParameter("@pName", OleDbType.VarWChar) { Value = nameKey });

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
        {
            ResetForNewEntry();
            Status = $"Show Name '{nameKey}' was not found. Ready to create a new entry.";
            return;
        }

        _originalName = reader.IsDBNull(0) ? nameKey : Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture) ?? nameKey;
        _name = _originalName;
        _forEvent = !reader.IsDBNull(1) && Convert.ToBoolean(reader.GetValue(1), CultureInfo.InvariantCulture);
        _forTV = !reader.IsDBNull(2) && Convert.ToBoolean(reader.GetValue(2), CultureInfo.InvariantCulture);
        _eventNameMixed = !reader.IsDBNull(3) && Convert.ToBoolean(reader.GetValue(3), CultureInfo.InvariantCulture);
        _eventNameMale = !reader.IsDBNull(4) && Convert.ToBoolean(reader.GetValue(4), CultureInfo.InvariantCulture);
        _eventNameFemale = !reader.IsDBNull(5) && Convert.ToBoolean(reader.GetValue(5), CultureInfo.InvariantCulture);

        for (var i = 0; i < Regions.Count; i++)
        {
            var colIndex = 6 + i;
            var isSet = !reader.IsDBNull(colIndex) && Convert.ToBoolean(reader.GetValue(colIndex), CultureInfo.InvariantCulture);
            Regions[i].SetCheckedSilently(isSet);
        }

        _isDirty = false;
        NotifyAllFieldProperties();
        Status = $"Loaded '{_name}'.";
    }

    private void ResetForNewEntry()
    {
        _originalName = null;
        _name = "";
        _forEvent = true;
        _forTV = true;
        _eventNameMixed = true;
        _eventNameMale = false;
        _eventNameFemale = false;

        foreach (var region in Regions)
            region.SetCheckedSilently(false);

        _isDirty = false;
        NotifyAllFieldProperties();
    }

    private void NotifyAllFieldProperties()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(ForEvent));
        OnPropertyChanged(nameof(ForTV));
        OnPropertyChanged(nameof(EventNameMixed));
        OnPropertyChanged(nameof(EventNameMale));
        OnPropertyChanged(nameof(EventNameFemale));
        OnPropertyChanged(nameof(SelectedRegionSummary));
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var trimmedName = _name.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            PwrMessageBox.ShowMessage("Please enter a Show Name before saving.", "Show Names");
            return;
        }

        _name = trimmedName;
        OnPropertyChanged(nameof(Name));

        try
        {
            using var connection = OpenConnection(readOnly: false);

            var isRename = IsExistingRecord && !string.Equals(_originalName, trimmedName, StringComparison.OrdinalIgnoreCase);
            if (!IsExistingRecord || isRename)
            {
                using var dupCmd = connection.CreateCommand();
                dupCmd.CommandText = "SELECT COUNT(*) FROM [tblGenerateShow] WHERE [Name] = ?";
                dupCmd.Parameters.Add(new OleDbParameter("@pCheck", OleDbType.VarWChar) { Value = trimmedName });
                var count = Convert.ToInt32(dupCmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                if (count > 0)
                {
                    PwrMessageBox.ShowMessage($"A Show Name called '{trimmedName}' already exists.", "Show Names");
                    return;
                }
            }

            if (IsExistingRecord)
            {
                var setClauses = new List<string>
                {
                    "[Name] = ?",
                    "[ForEvent] = ?",
                    "[ForTV] = ?",
                    "[EventNameMixed] = ?",
                    "[EventNameMale] = ?",
                    "[EventNameFemale] = ?"
                };
                setClauses.AddRange(Regions.Select(r => $"[{r.ColumnName}] = ?"));

                using var cmd = connection.CreateCommand();
                cmd.CommandText = $"UPDATE [tblGenerateShow] SET {string.Join(", ", setClauses)} WHERE [Name] = ?";
                AddValueParameters(cmd, trimmedName);
                cmd.Parameters.Add(new OleDbParameter("@pOrigName", OleDbType.VarWChar) { Value = _originalName! });
                cmd.ExecuteNonQuery();

                _originalName = trimmedName;
            }
            else
            {
                var colNames = new List<string>
                {
                    "[Name]", "[ForEvent]", "[ForTV]",
                    "[EventNameMixed]", "[EventNameMale]", "[EventNameFemale]"
                };
                colNames.AddRange(Regions.Select(r => $"[{r.ColumnName}]"));

                var placeholders = string.Join(", ", Enumerable.Repeat("?", colNames.Count));
                using var cmd = connection.CreateCommand();
                cmd.CommandText = $"INSERT INTO [tblGenerateShow] ({string.Join(", ", colNames)}) VALUES ({placeholders})";
                AddValueParameters(cmd, trimmedName);
                cmd.ExecuteNonQuery();

                _originalName = trimmedName;
            }

            _isDirty = false;

            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                var savedLabel = trimmedName;
                ResetForNewEntry();
                Status = $"Saved '{savedLabel}'. Ready for next Show Name.";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to save Show Name.\n\n" + ex.Message, "Show Names");
        }
    }

    private void AddValueParameters(OleDbCommand cmd, string name)
    {
        cmd.Parameters.Add(new OleDbParameter("@pName", OleDbType.VarWChar) { Value = name });
        cmd.Parameters.Add(new OleDbParameter("@pForEvent", OleDbType.Boolean) { Value = _forEvent });
        cmd.Parameters.Add(new OleDbParameter("@pForTV", OleDbType.Boolean) { Value = _forTV });
        cmd.Parameters.Add(new OleDbParameter("@pMixed", OleDbType.Boolean) { Value = _eventNameMixed });
        cmd.Parameters.Add(new OleDbParameter("@pMale", OleDbType.Boolean) { Value = _eventNameMale });
        cmd.Parameters.Add(new OleDbParameter("@pFemale", OleDbType.Boolean) { Value = _eventNameFemale });

        for (var i = 0; i < Regions.Count; i++)
        {
            cmd.Parameters.Add(new OleDbParameter($"@r{i}", OleDbType.Boolean) { Value = Regions[i].IsChecked });
        }
    }

    private void DeleteRecord()
    {
        if (!IsExistingRecord) return;

        var confirmed = PwrMessageBox.Confirm(
            $"Delete Show Name '{_originalName}' from the database?",
            "Delete Show Name");
        if (!confirmed) return;

        try
        {
            using var connection = OpenConnection(readOnly: false);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblGenerateShow] WHERE [Name] = ?";
            cmd.Parameters.Add(new OleDbParameter("@pOrigName", OleDbType.VarWChar) { Value = _originalName! });
            cmd.ExecuteNonQuery();

            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to delete Show Name.\n\n" + ex.Message, "Show Names");
        }
    }

    private void RequestBack()
    {
        if (_isDirty)
        {
            var discard = PwrMessageBox.Confirm(
                "You have unsaved changes. Discard them and return to the Database Editor?",
                "Unsaved Changes");
            if (!discard) return;
        }

        _back();
    }
}