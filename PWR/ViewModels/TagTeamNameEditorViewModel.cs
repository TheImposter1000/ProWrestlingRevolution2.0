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
/// Solo Database Editor ViewModel for Tag Team Names (tblGenerateTeam).
/// </summary>
public sealed class TagTeamNameEditorViewModel : ViewModelBase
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
    private bool _teamNameMixed = true;
    private bool _teamNameMale = true;
    private bool _teamNameFemale = true;
    private string _minAgeText = "0";
    private string _maxAgeText = "99";
    private bool _isDirty;
    private string _status = "";

    public IReadOnlyList<GenerateRegionItem> Regions { get; }

    public bool IsExistingRecord => !string.IsNullOrWhiteSpace(_originalName);
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING TAG TEAM NAME: {_originalName}" : "NEW TAG TEAM NAME";

    public string Name
    {
        get => _name;
        set { if (Set(ref _name, value ?? "")) MarkDirty(); }
    }

    public bool TeamNameMixed
    {
        get => _teamNameMixed;
        set { if (Set(ref _teamNameMixed, value)) MarkDirty(); }
    }

    public bool TeamNameMale
    {
        get => _teamNameMale;
        set { if (Set(ref _teamNameMale, value)) MarkDirty(); }
    }

    public bool TeamNameFemale
    {
        get => _teamNameFemale;
        set { if (Set(ref _teamNameFemale, value)) MarkDirty(); }
    }

    public string MinAgeText
    {
        get => _minAgeText;
        set { if (Set(ref _minAgeText, value ?? "")) MarkDirty(); }
    }

    public string MaxAgeText
    {
        get => _maxAgeText;
        set { if (Set(ref _maxAgeText, value ?? "")) MarkDirty(); }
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

    public TagTeamNameEditorViewModel(string databasePath, object? recordKey, Action back)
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
            "[Name]", "[TeamNameMixed]", "[TeamNameMale]", "[TeamNameFemale]",
            "[MinAge]", "[MaxAge]"
        };
        columns.AddRange(Regions.Select(r => $"[{r.ColumnName}]"));

        using var connection = OpenConnection(readOnly: true);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"SELECT {string.Join(", ", columns)} FROM [tblGenerateTeam] WHERE [Name] = ?";
        cmd.Parameters.Add(new OleDbParameter("@pName", OleDbType.VarWChar) { Value = nameKey });

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
        {
            ResetForNewEntry();
            Status = $"Tag Team Name '{nameKey}' was not found. Ready to create a new entry.";
            return;
        }

        _originalName = reader.IsDBNull(0) ? nameKey : Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture) ?? nameKey;
        _name = _originalName;
        _teamNameMixed = !reader.IsDBNull(1) && Convert.ToBoolean(reader.GetValue(1), CultureInfo.InvariantCulture);
        _teamNameMale = !reader.IsDBNull(2) && Convert.ToBoolean(reader.GetValue(2), CultureInfo.InvariantCulture);
        _teamNameFemale = !reader.IsDBNull(3) && Convert.ToBoolean(reader.GetValue(3), CultureInfo.InvariantCulture);
        var minAge = reader.IsDBNull(4) ? (byte)0 : Convert.ToByte(reader.GetValue(4), CultureInfo.InvariantCulture);
        var maxAge = reader.IsDBNull(5) ? (byte)99 : Convert.ToByte(reader.GetValue(5), CultureInfo.InvariantCulture);
        _minAgeText = minAge.ToString(CultureInfo.InvariantCulture);
        _maxAgeText = maxAge.ToString(CultureInfo.InvariantCulture);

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
        _teamNameMixed = true;
        _teamNameMale = true;
        _teamNameFemale = true;
        _minAgeText = "0";
        _maxAgeText = "99";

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
        OnPropertyChanged(nameof(TeamNameMixed));
        OnPropertyChanged(nameof(TeamNameMale));
        OnPropertyChanged(nameof(TeamNameFemale));
        OnPropertyChanged(nameof(MinAgeText));
        OnPropertyChanged(nameof(MaxAgeText));
        OnPropertyChanged(nameof(SelectedRegionSummary));
    }

    private static bool TryParseAge(string text, out byte age)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            age = 0;
            return true;
        }
        if (int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            && parsed >= 0 && parsed <= 99)
        {
            age = (byte)parsed;
            return true;
        }
        age = 0;
        return false;
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var trimmedName = _name.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            PwrMessageBox.ShowMessage("Please enter a Tag Team Name before saving.", "Tag Team Names");
            return;
        }

        if (!TryParseAge(_minAgeText, out var minAge) || !TryParseAge(_maxAgeText, out var maxAge))
        {
            PwrMessageBox.ShowMessage("Minimum Age and Maximum Age must be whole numbers between 0 and 99.", "Tag Team Names");
            return;
        }

        if (maxAge > 0 && minAge > maxAge)
        {
            PwrMessageBox.ShowMessage("Minimum Age cannot be greater than Maximum Age.", "Tag Team Names");
            return;
        }

        _name = trimmedName;
        _minAgeText = minAge.ToString(CultureInfo.InvariantCulture);
        _maxAgeText = maxAge.ToString(CultureInfo.InvariantCulture);
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(MinAgeText));
        OnPropertyChanged(nameof(MaxAgeText));

        try
        {
            using var connection = OpenConnection(readOnly: false);

            var isRename = IsExistingRecord && !string.Equals(_originalName, trimmedName, StringComparison.OrdinalIgnoreCase);
            if (!IsExistingRecord || isRename)
            {
                using var dupCmd = connection.CreateCommand();
                dupCmd.CommandText = "SELECT COUNT(*) FROM [tblGenerateTeam] WHERE [Name] = ?";
                dupCmd.Parameters.Add(new OleDbParameter("@pCheck", OleDbType.VarWChar) { Value = trimmedName });
                var count = Convert.ToInt32(dupCmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                if (count > 0)
                {
                    PwrMessageBox.ShowMessage($"A Tag Team Name called '{trimmedName}' already exists.", "Tag Team Names");
                    return;
                }
            }

            if (IsExistingRecord)
            {
                var setClauses = new List<string>
                {
                    "[Name] = ?",
                    "[TeamNameMixed] = ?", "[TeamNameMale] = ?", "[TeamNameFemale] = ?",
                    "[MinAge] = ?", "[MaxAge] = ?"
                };
                setClauses.AddRange(Regions.Select(r => $"[{r.ColumnName}] = ?"));

                using var cmd = connection.CreateCommand();
                cmd.CommandText = $"UPDATE [tblGenerateTeam] SET {string.Join(", ", setClauses)} WHERE [Name] = ?";
                AddValueParameters(cmd, trimmedName, minAge, maxAge);
                cmd.Parameters.Add(new OleDbParameter("@pOrigName", OleDbType.VarWChar) { Value = _originalName! });
                cmd.ExecuteNonQuery();

                _originalName = trimmedName;
            }
            else
            {
                var colNames = new List<string>
                {
                    "[Name]",
                    "[TeamNameMixed]", "[TeamNameMale]", "[TeamNameFemale]",
                    "[MinAge]", "[MaxAge]"
                };
                colNames.AddRange(Regions.Select(r => $"[{r.ColumnName}]"));

                var placeholders = string.Join(", ", Enumerable.Repeat("?", colNames.Count));
                using var cmd = connection.CreateCommand();
                cmd.CommandText = $"INSERT INTO [tblGenerateTeam] ({string.Join(", ", colNames)}) VALUES ({placeholders})";
                AddValueParameters(cmd, trimmedName, minAge, maxAge);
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
                Status = $"Saved '{savedLabel}'. Ready for next Tag Team Name.";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to save Tag Team Name.\n\n" + ex.Message, "Tag Team Names");
        }
    }

    private void AddValueParameters(OleDbCommand cmd, string name, byte minAge, byte maxAge)
    {
        cmd.Parameters.Add(new OleDbParameter("@pName", OleDbType.VarWChar) { Value = name });
        cmd.Parameters.Add(new OleDbParameter("@pMixed", OleDbType.Boolean) { Value = _teamNameMixed });
        cmd.Parameters.Add(new OleDbParameter("@pMale", OleDbType.Boolean) { Value = _teamNameMale });
        cmd.Parameters.Add(new OleDbParameter("@pFemale", OleDbType.Boolean) { Value = _teamNameFemale });
        cmd.Parameters.Add(new OleDbParameter("@pMinAge", OleDbType.UnsignedTinyInt) { Value = minAge });
        cmd.Parameters.Add(new OleDbParameter("@pMaxAge", OleDbType.UnsignedTinyInt) { Value = maxAge });

        for (var i = 0; i < Regions.Count; i++)
        {
            cmd.Parameters.Add(new OleDbParameter($"@r{i}", OleDbType.Boolean) { Value = Regions[i].IsChecked });
        }
    }

    private void DeleteRecord()
    {
        if (!IsExistingRecord) return;

        var confirmed = PwrMessageBox.Confirm(
            $"Delete Tag Team Name '{_originalName}' from the database?",
            "Delete Tag Team Name");
        if (!confirmed) return;

        try
        {
            using var connection = OpenConnection(readOnly: false);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblGenerateTeam] WHERE [Name] = ?";
            cmd.Parameters.Add(new OleDbParameter("@pOrigName", OleDbType.VarWChar) { Value = _originalName! });
            cmd.ExecuteNonQuery();

            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to delete Tag Team Name.\n\n" + ex.Message, "Tag Team Names");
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