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

/// <summary>
/// Solo Database Editor ViewModel for Stable Names (tblGenerateStable).
/// </summary>
public sealed class StableNameEditorViewModel : ViewModelBase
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
    private bool _mixed = true;
    private bool _stableMale = true;
    private bool _stableFemale = true;
    private bool _face = true;
    private bool _heel = true;
    private bool _size3 = true;
    private bool _size4 = true;
    private bool _size5 = true;
    private bool _size6 = true;
    private bool _size7 = true;
    private bool _size8 = true;
    private bool _size9 = true;
    private bool _size10 = true;
    private bool _isDirty;
    private string _status = "";

    public IReadOnlyList<GenerateRegionItem> Regions { get; }

    public bool IsExistingRecord => !string.IsNullOrWhiteSpace(_originalName);
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING STABLE NAME: {_originalName}" : "NEW STABLE NAME";

    public string Name
    {
        get => _name;
        set { if (Set(ref _name, value ?? "")) MarkDirty(); }
    }

    public bool Mixed
    {
        get => _mixed;
        set { if (Set(ref _mixed, value)) MarkDirty(); }
    }

    public bool StableMale
    {
        get => _stableMale;
        set { if (Set(ref _stableMale, value)) MarkDirty(); }
    }

    public bool StableFemale
    {
        get => _stableFemale;
        set { if (Set(ref _stableFemale, value)) MarkDirty(); }
    }

    public bool Face
    {
        get => _face;
        set { if (Set(ref _face, value)) MarkDirty(); }
    }

    public bool Heel
    {
        get => _heel;
        set { if (Set(ref _heel, value)) MarkDirty(); }
    }

    public bool Size3 { get => _size3; set { if (Set(ref _size3, value)) MarkDirty(); } }
    public bool Size4 { get => _size4; set { if (Set(ref _size4, value)) MarkDirty(); } }
    public bool Size5 { get => _size5; set { if (Set(ref _size5, value)) MarkDirty(); } }
    public bool Size6 { get => _size6; set { if (Set(ref _size6, value)) MarkDirty(); } }
    public bool Size7 { get => _size7; set { if (Set(ref _size7, value)) MarkDirty(); } }
    public bool Size8 { get => _size8; set { if (Set(ref _size8, value)) MarkDirty(); } }
    public bool Size9 { get => _size9; set { if (Set(ref _size9, value)) MarkDirty(); } }
    public bool Size10 { get => _size10; set { if (Set(ref _size10, value)) MarkDirty(); } }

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

    public StableNameEditorViewModel(string databasePath, object? recordKey, Action back)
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
            "[Name]", "[Mixed]", "[StableMale]", "[StableFemale]",
            "[Face]", "[Heel]",
            "[Size3]", "[Size4]", "[Size5]", "[Size6]", "[Size7]", "[Size8]", "[Size9]", "[Size10]"
        };
        columns.AddRange(Regions.Select(r => $"[{r.ColumnName}]"));

        using var connection = OpenConnection(readOnly: true);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"SELECT {string.Join(", ", columns)} FROM [tblGenerateStable] WHERE [Name] = ?";
        cmd.Parameters.Add(new OleDbParameter("@pName", OleDbType.VarWChar) { Value = nameKey });

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
        {
            ResetForNewEntry();
            Status = $"Stable Name '{nameKey}' was not found. Ready to create a new entry.";
            return;
        }

        _originalName = reader.IsDBNull(0) ? nameKey : Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture) ?? nameKey;
        _name = _originalName;
        _mixed = !reader.IsDBNull(1) && Convert.ToBoolean(reader.GetValue(1), CultureInfo.InvariantCulture);
        _stableMale = !reader.IsDBNull(2) && Convert.ToBoolean(reader.GetValue(2), CultureInfo.InvariantCulture);
        _stableFemale = !reader.IsDBNull(3) && Convert.ToBoolean(reader.GetValue(3), CultureInfo.InvariantCulture);
        _face = !reader.IsDBNull(4) && Convert.ToBoolean(reader.GetValue(4), CultureInfo.InvariantCulture);
        _heel = !reader.IsDBNull(5) && Convert.ToBoolean(reader.GetValue(5), CultureInfo.InvariantCulture);
        _size3 = !reader.IsDBNull(6) && Convert.ToBoolean(reader.GetValue(6), CultureInfo.InvariantCulture);
        _size4 = !reader.IsDBNull(7) && Convert.ToBoolean(reader.GetValue(7), CultureInfo.InvariantCulture);
        _size5 = !reader.IsDBNull(8) && Convert.ToBoolean(reader.GetValue(8), CultureInfo.InvariantCulture);
        _size6 = !reader.IsDBNull(9) && Convert.ToBoolean(reader.GetValue(9), CultureInfo.InvariantCulture);
        _size7 = !reader.IsDBNull(10) && Convert.ToBoolean(reader.GetValue(10), CultureInfo.InvariantCulture);
        _size8 = !reader.IsDBNull(11) && Convert.ToBoolean(reader.GetValue(11), CultureInfo.InvariantCulture);
        _size9 = !reader.IsDBNull(12) && Convert.ToBoolean(reader.GetValue(12), CultureInfo.InvariantCulture);
        _size10 = !reader.IsDBNull(13) && Convert.ToBoolean(reader.GetValue(13), CultureInfo.InvariantCulture);

        for (var i = 0; i < Regions.Count; i++)
        {
            var colIndex = 14 + i;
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
        _mixed = true;
        _stableMale = true;
        _stableFemale = true;
        _face = true;
        _heel = true;
        _size3 = true;
        _size4 = true;
        _size5 = true;
        _size6 = true;
        _size7 = true;
        _size8 = true;
        _size9 = true;
        _size10 = true;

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
        OnPropertyChanged(nameof(Mixed));
        OnPropertyChanged(nameof(StableMale));
        OnPropertyChanged(nameof(StableFemale));
        OnPropertyChanged(nameof(Face));
        OnPropertyChanged(nameof(Heel));
        OnPropertyChanged(nameof(Size3));
        OnPropertyChanged(nameof(Size4));
        OnPropertyChanged(nameof(Size5));
        OnPropertyChanged(nameof(Size6));
        OnPropertyChanged(nameof(Size7));
        OnPropertyChanged(nameof(Size8));
        OnPropertyChanged(nameof(Size9));
        OnPropertyChanged(nameof(Size10));
        OnPropertyChanged(nameof(SelectedRegionSummary));
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var trimmedName = _name.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            PwrMessageBox.ShowMessage("Please enter a Stable Name before saving.", "Stable Names");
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
                dupCmd.CommandText = "SELECT COUNT(*) FROM [tblGenerateStable] WHERE [Name] = ?";
                dupCmd.Parameters.Add(new OleDbParameter("@pCheck", OleDbType.VarWChar) { Value = trimmedName });
                var count = Convert.ToInt32(dupCmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                if (count > 0)
                {
                    PwrMessageBox.ShowMessage($"A Stable Name called '{trimmedName}' already exists.", "Stable Names");
                    return;
                }
            }

            if (IsExistingRecord)
            {
                var setClauses = new List<string>
                {
                    "[Name] = ?",
                    "[Mixed] = ?", "[StableMale] = ?", "[StableFemale] = ?",
                    "[Face] = ?", "[Heel] = ?",
                    "[Size3] = ?", "[Size4] = ?", "[Size5] = ?", "[Size6] = ?",
                    "[Size7] = ?", "[Size8] = ?", "[Size9] = ?", "[Size10] = ?"
                };
                setClauses.AddRange(Regions.Select(r => $"[{r.ColumnName}] = ?"));

                using var cmd = connection.CreateCommand();
                cmd.CommandText = $"UPDATE [tblGenerateStable] SET {string.Join(", ", setClauses)} WHERE [Name] = ?";
                AddValueParameters(cmd, trimmedName);
                cmd.Parameters.Add(new OleDbParameter("@pOrigName", OleDbType.VarWChar) { Value = _originalName! });
                cmd.ExecuteNonQuery();

                _originalName = trimmedName;
            }
            else
            {
                var colNames = new List<string>
                {
                    "[Name]",
                    "[Mixed]", "[StableMale]", "[StableFemale]",
                    "[Face]", "[Heel]",
                    "[Size3]", "[Size4]", "[Size5]", "[Size6]",
                    "[Size7]", "[Size8]", "[Size9]", "[Size10]"
                };
                colNames.AddRange(Regions.Select(r => $"[{r.ColumnName}]"));

                var placeholders = string.Join(", ", Enumerable.Repeat("?", colNames.Count));
                using var cmd = connection.CreateCommand();
                cmd.CommandText = $"INSERT INTO [tblGenerateStable] ({string.Join(", ", colNames)}) VALUES ({placeholders})";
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
                Status = $"Saved '{savedLabel}'. Ready for next Stable Name.";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to save Stable Name.\n\n" + ex.Message, "Stable Names");
        }
    }

    private void AddValueParameters(OleDbCommand cmd, string name)
    {
        cmd.Parameters.Add(new OleDbParameter("@pName", OleDbType.VarWChar) { Value = name });
        cmd.Parameters.Add(new OleDbParameter("@pMixed", OleDbType.Boolean) { Value = _mixed });
        cmd.Parameters.Add(new OleDbParameter("@pMale", OleDbType.Boolean) { Value = _stableMale });
        cmd.Parameters.Add(new OleDbParameter("@pFemale", OleDbType.Boolean) { Value = _stableFemale });
        cmd.Parameters.Add(new OleDbParameter("@pFace", OleDbType.Boolean) { Value = _face });
        cmd.Parameters.Add(new OleDbParameter("@pHeel", OleDbType.Boolean) { Value = _heel });
        cmd.Parameters.Add(new OleDbParameter("@pS3", OleDbType.Boolean) { Value = _size3 });
        cmd.Parameters.Add(new OleDbParameter("@pS4", OleDbType.Boolean) { Value = _size4 });
        cmd.Parameters.Add(new OleDbParameter("@pS5", OleDbType.Boolean) { Value = _size5 });
        cmd.Parameters.Add(new OleDbParameter("@pS6", OleDbType.Boolean) { Value = _size6 });
        cmd.Parameters.Add(new OleDbParameter("@pS7", OleDbType.Boolean) { Value = _size7 });
        cmd.Parameters.Add(new OleDbParameter("@pS8", OleDbType.Boolean) { Value = _size8 });
        cmd.Parameters.Add(new OleDbParameter("@pS9", OleDbType.Boolean) { Value = _size9 });
        cmd.Parameters.Add(new OleDbParameter("@pS10", OleDbType.Boolean) { Value = _size10 });

        for (var i = 0; i < Regions.Count; i++)
        {
            cmd.Parameters.Add(new OleDbParameter($"@r{i}", OleDbType.Boolean) { Value = Regions[i].IsChecked });
        }
    }

    private void DeleteRecord()
    {
        if (!IsExistingRecord) return;

        var confirmed = PwrMessageBox.Confirm(
            $"Delete Stable Name '{_originalName}' from the database?",
            "Delete Stable Name");
        if (!confirmed) return;

        try
        {
            using var connection = OpenConnection(readOnly: false);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblGenerateStable] WHERE [Name] = ?";
            cmd.Parameters.Add(new OleDbParameter("@pOrigName", OleDbType.VarWChar) { Value = _originalName! });
            cmd.ExecuteNonQuery();

            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to delete Stable Name.\n\n" + ex.Message, "Stable Names");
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