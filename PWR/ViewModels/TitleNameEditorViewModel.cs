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
/// Solo Database Editor ViewModel for Title Belt Names (tblGenerateTitle).
/// </summary>
public sealed class TitleNameEditorViewModel : ViewModelBase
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
    private string? _originalTitleName;
    private string _titleName = "";
    private bool _postfix;
    private DateTime? _availableFrom;
    private DateTime? _availableUntil;
    private bool _singles = true;
    private bool _tagTeam;
    private bool _trios;
    private bool _primary = true;
    private bool _secondary = true;
    private bool _tertiary;
    private bool _integrated = true;
    private bool _maleOnly = true;
    private bool _femaleOnly = true;
    private bool _maleMain = true;
    private bool _femaleMain = true;
    private bool _maleDivision = true;
    private bool _femaleDivision = true;
    private bool _isDirty;
    private string _status = "";

    public IReadOnlyList<GenerateRegionItem> Regions { get; }

    public bool IsExistingRecord => !string.IsNullOrWhiteSpace(_originalTitleName);
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING TITLE NAME: {_originalTitleName}" : "NEW TITLE NAME";

    public string TitleName
    {
        get => _titleName;
        set { if (Set(ref _titleName, value ?? "")) MarkDirty(); }
    }

    public bool Postfix
    {
        get => _postfix;
        set { if (Set(ref _postfix, value)) MarkDirty(); }
    }

    public DateTime? AvailableFrom
    {
        get => _availableFrom;
        set { if (Set(ref _availableFrom, value)) MarkDirty(); }
    }

    public DateTime? AvailableUntil
    {
        get => _availableUntil;
        set { if (Set(ref _availableUntil, value)) MarkDirty(); }
    }

    public bool Singles { get => _singles; set { if (Set(ref _singles, value)) MarkDirty(); } }
    public bool TagTeam { get => _tagTeam; set { if (Set(ref _tagTeam, value)) MarkDirty(); } }
    public bool Trios { get => _trios; set { if (Set(ref _trios, value)) MarkDirty(); } }

    public bool Primary { get => _primary; set { if (Set(ref _primary, value)) MarkDirty(); } }
    public bool Secondary { get => _secondary; set { if (Set(ref _secondary, value)) MarkDirty(); } }
    public bool Tertiary { get => _tertiary; set { if (Set(ref _tertiary, value)) MarkDirty(); } }

    public bool Integrated { get => _integrated; set { if (Set(ref _integrated, value)) MarkDirty(); } }
    public bool MaleOnly { get => _maleOnly; set { if (Set(ref _maleOnly, value)) MarkDirty(); } }
    public bool FemaleOnly { get => _femaleOnly; set { if (Set(ref _femaleOnly, value)) MarkDirty(); } }
    public bool MaleMain { get => _maleMain; set { if (Set(ref _maleMain, value)) MarkDirty(); } }
    public bool FemaleMain { get => _femaleMain; set { if (Set(ref _femaleMain, value)) MarkDirty(); } }
    public bool MaleDivision { get => _maleDivision; set { if (Set(ref _maleDivision, value)) MarkDirty(); } }
    public bool FemaleDivision { get => _femaleDivision; set { if (Set(ref _femaleDivision, value)) MarkDirty(); } }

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

    public TitleNameEditorViewModel(string databasePath, object? recordKey, Action back)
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
            "[TitleName]", "[Postfix]", "[AvailableFrom]", "[AvailableUntil]",
            "[Singles]", "[TagTeam]", "[Trios]",
            "[Primary]", "[Secondary]", "[Tertiary]",
            "[Integrated]", "[MaleOnly]", "[FemaleOnly]",
            "[MaleMain]", "[FemaleMain]", "[MaleDivision]", "[FemaleDivision]"
        };
        columns.AddRange(Regions.Select(r => $"[{r.ColumnName}]"));

        using var connection = OpenConnection(readOnly: true);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"SELECT {string.Join(", ", columns)} FROM [tblGenerateTitle] WHERE [TitleName] = ?";
        cmd.Parameters.Add(new OleDbParameter("@pName", OleDbType.VarWChar) { Value = nameKey });

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
        {
            ResetForNewEntry();
            Status = $"Title Name '{nameKey}' was not found. Ready to create a new entry.";
            return;
        }

        _originalTitleName = reader.IsDBNull(0) ? nameKey : Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture) ?? nameKey;
        _titleName = _originalTitleName;
        _postfix = !reader.IsDBNull(1) && Convert.ToBoolean(reader.GetValue(1), CultureInfo.InvariantCulture);
        _availableFrom = reader.IsDBNull(2) ? null : Convert.ToDateTime(reader.GetValue(2), CultureInfo.InvariantCulture);
        _availableUntil = reader.IsDBNull(3) ? null : Convert.ToDateTime(reader.GetValue(3), CultureInfo.InvariantCulture);
        _singles = !reader.IsDBNull(4) && Convert.ToBoolean(reader.GetValue(4), CultureInfo.InvariantCulture);
        _tagTeam = !reader.IsDBNull(5) && Convert.ToBoolean(reader.GetValue(5), CultureInfo.InvariantCulture);
        _trios = !reader.IsDBNull(6) && Convert.ToBoolean(reader.GetValue(6), CultureInfo.InvariantCulture);
        _primary = !reader.IsDBNull(7) && Convert.ToBoolean(reader.GetValue(7), CultureInfo.InvariantCulture);
        _secondary = !reader.IsDBNull(8) && Convert.ToBoolean(reader.GetValue(8), CultureInfo.InvariantCulture);
        _tertiary = !reader.IsDBNull(9) && Convert.ToBoolean(reader.GetValue(9), CultureInfo.InvariantCulture);
        _integrated = !reader.IsDBNull(10) && Convert.ToBoolean(reader.GetValue(10), CultureInfo.InvariantCulture);
        _maleOnly = !reader.IsDBNull(11) && Convert.ToBoolean(reader.GetValue(11), CultureInfo.InvariantCulture);
        _femaleOnly = !reader.IsDBNull(12) && Convert.ToBoolean(reader.GetValue(12), CultureInfo.InvariantCulture);
        _maleMain = !reader.IsDBNull(13) && Convert.ToBoolean(reader.GetValue(13), CultureInfo.InvariantCulture);
        _femaleMain = !reader.IsDBNull(14) && Convert.ToBoolean(reader.GetValue(14), CultureInfo.InvariantCulture);
        _maleDivision = !reader.IsDBNull(15) && Convert.ToBoolean(reader.GetValue(15), CultureInfo.InvariantCulture);
        _femaleDivision = !reader.IsDBNull(16) && Convert.ToBoolean(reader.GetValue(16), CultureInfo.InvariantCulture);

        for (var i = 0; i < Regions.Count; i++)
        {
            var colIndex = 17 + i;
            var isSet = !reader.IsDBNull(colIndex) && Convert.ToBoolean(reader.GetValue(colIndex), CultureInfo.InvariantCulture);
            Regions[i].SetCheckedSilently(isSet);
        }

        _isDirty = false;
        NotifyAllFieldProperties();
        Status = $"Loaded '{_titleName}'.";
    }

    private void ResetForNewEntry()
    {
        _originalTitleName = null;
        _titleName = "";
        _postfix = false;
        _availableFrom = null;
        _availableUntil = null;
        _singles = true;
        _tagTeam = false;
        _trios = false;
        _primary = true;
        _secondary = true;
        _tertiary = false;
        _integrated = true;
        _maleOnly = true;
        _femaleOnly = true;
        _maleMain = true;
        _femaleMain = true;
        _maleDivision = true;
        _femaleDivision = true;

        foreach (var region in Regions)
            region.SetCheckedSilently(false);

        _isDirty = false;
        NotifyAllFieldProperties();
    }

    private void NotifyAllFieldProperties()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(TitleName));
        OnPropertyChanged(nameof(Postfix));
        OnPropertyChanged(nameof(AvailableFrom));
        OnPropertyChanged(nameof(AvailableUntil));
        OnPropertyChanged(nameof(Singles));
        OnPropertyChanged(nameof(TagTeam));
        OnPropertyChanged(nameof(Trios));
        OnPropertyChanged(nameof(Primary));
        OnPropertyChanged(nameof(Secondary));
        OnPropertyChanged(nameof(Tertiary));
        OnPropertyChanged(nameof(Integrated));
        OnPropertyChanged(nameof(MaleOnly));
        OnPropertyChanged(nameof(FemaleOnly));
        OnPropertyChanged(nameof(MaleMain));
        OnPropertyChanged(nameof(FemaleMain));
        OnPropertyChanged(nameof(MaleDivision));
        OnPropertyChanged(nameof(FemaleDivision));
        OnPropertyChanged(nameof(SelectedRegionSummary));
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var trimmedName = _titleName.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            PwrMessageBox.ShowMessage("Please enter a Title Name before saving.", "Title Names");
            return;
        }

        if (_availableFrom.HasValue && _availableUntil.HasValue && _availableFrom.Value.Date > _availableUntil.Value.Date)
        {
            PwrMessageBox.ShowMessage("Available From date cannot be later than Available Until date.", "Title Names");
            return;
        }

        _titleName = trimmedName;
        OnPropertyChanged(nameof(TitleName));

        try
        {
            using var connection = OpenConnection(readOnly: false);

            var isRename = IsExistingRecord && !string.Equals(_originalTitleName, trimmedName, StringComparison.OrdinalIgnoreCase);
            if (!IsExistingRecord || isRename)
            {
                using var dupCmd = connection.CreateCommand();
                dupCmd.CommandText = "SELECT COUNT(*) FROM [tblGenerateTitle] WHERE [TitleName] = ?";
                dupCmd.Parameters.Add(new OleDbParameter("@pCheck", OleDbType.VarWChar) { Value = trimmedName });
                var count = Convert.ToInt32(dupCmd.ExecuteScalar(), CultureInfo.InvariantCulture);
                if (count > 0)
                {
                    PwrMessageBox.ShowMessage($"A Title Name called '{trimmedName}' already exists.", "Title Names");
                    return;
                }
            }

            if (IsExistingRecord)
            {
                var setClauses = new List<string>
                {
                    "[TitleName] = ?",
                    "[Postfix] = ?",
                    "[AvailableFrom] = ?",
                    "[AvailableUntil] = ?",
                    "[Singles] = ?", "[TagTeam] = ?", "[Trios] = ?",
                    "[Primary] = ?", "[Secondary] = ?", "[Tertiary] = ?",
                    "[Integrated] = ?", "[MaleOnly] = ?", "[FemaleOnly] = ?",
                    "[MaleMain] = ?", "[FemaleMain] = ?", "[MaleDivision] = ?", "[FemaleDivision] = ?"
                };
                setClauses.AddRange(Regions.Select(r => $"[{r.ColumnName}] = ?"));

                using var cmd = connection.CreateCommand();
                cmd.CommandText = $"UPDATE [tblGenerateTitle] SET {string.Join(", ", setClauses)} WHERE [TitleName] = ?";
                AddValueParameters(cmd, trimmedName);
                cmd.Parameters.Add(new OleDbParameter("@pOrigName", OleDbType.VarWChar) { Value = _originalTitleName! });
                cmd.ExecuteNonQuery();

                _originalTitleName = trimmedName;
            }
            else
            {
                var colNames = new List<string>
                {
                    "[TitleName]", "[Postfix]", "[AvailableFrom]", "[AvailableUntil]",
                    "[Singles]", "[TagTeam]", "[Trios]",
                    "[Primary]", "[Secondary]", "[Tertiary]",
                    "[Integrated]", "[MaleOnly]", "[FemaleOnly]",
                    "[MaleMain]", "[FemaleMain]", "[MaleDivision]", "[FemaleDivision]"
                };
                colNames.AddRange(Regions.Select(r => $"[{r.ColumnName}]"));

                var placeholders = string.Join(", ", Enumerable.Repeat("?", colNames.Count));
                using var cmd = connection.CreateCommand();
                cmd.CommandText = $"INSERT INTO [tblGenerateTitle] ({string.Join(", ", colNames)}) VALUES ({placeholders})";
                AddValueParameters(cmd, trimmedName);
                cmd.ExecuteNonQuery();

                _originalTitleName = trimmedName;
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
                Status = $"Saved '{savedLabel}'. Ready for next Title Name.";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to save Title Name.\n\n" + ex.Message, "Title Names");
        }
    }

    private void AddValueParameters(OleDbCommand cmd, string titleName)
    {
        cmd.Parameters.Add(new OleDbParameter("@pName", OleDbType.VarWChar) { Value = titleName });
        cmd.Parameters.Add(new OleDbParameter("@pPostfix", OleDbType.Boolean) { Value = _postfix });
        cmd.Parameters.Add(new OleDbParameter("@pFrom", OleDbType.Date) { Value = _availableFrom.HasValue ? _availableFrom.Value.Date : DBNull.Value });
        cmd.Parameters.Add(new OleDbParameter("@pUntil", OleDbType.Date) { Value = _availableUntil.HasValue ? _availableUntil.Value.Date : DBNull.Value });
        cmd.Parameters.Add(new OleDbParameter("@pSingles", OleDbType.Boolean) { Value = _singles });
        cmd.Parameters.Add(new OleDbParameter("@pTagTeam", OleDbType.Boolean) { Value = _tagTeam });
        cmd.Parameters.Add(new OleDbParameter("@pTrios", OleDbType.Boolean) { Value = _trios });
        cmd.Parameters.Add(new OleDbParameter("@pPrimary", OleDbType.Boolean) { Value = _primary });
        cmd.Parameters.Add(new OleDbParameter("@pSecondary", OleDbType.Boolean) { Value = _secondary });
        cmd.Parameters.Add(new OleDbParameter("@pTertiary", OleDbType.Boolean) { Value = _tertiary });
        cmd.Parameters.Add(new OleDbParameter("@pIntegrated", OleDbType.Boolean) { Value = _integrated });
        cmd.Parameters.Add(new OleDbParameter("@pMaleOnly", OleDbType.Boolean) { Value = _maleOnly });
        cmd.Parameters.Add(new OleDbParameter("@pFemaleOnly", OleDbType.Boolean) { Value = _femaleOnly });
        cmd.Parameters.Add(new OleDbParameter("@pMaleMain", OleDbType.Boolean) { Value = _maleMain });
        cmd.Parameters.Add(new OleDbParameter("@pFemaleMain", OleDbType.Boolean) { Value = _femaleMain });
        cmd.Parameters.Add(new OleDbParameter("@pMaleDiv", OleDbType.Boolean) { Value = _maleDivision });
        cmd.Parameters.Add(new OleDbParameter("@pFemaleDiv", OleDbType.Boolean) { Value = _femaleDivision });

        for (var i = 0; i < Regions.Count; i++)
        {
            cmd.Parameters.Add(new OleDbParameter($"@r{i}", OleDbType.Boolean) { Value = Regions[i].IsChecked });
        }
    }

    private void DeleteRecord()
    {
        if (!IsExistingRecord) return;

        var confirmed = PwrMessageBox.Confirm(
            $"Delete Title Name '{_originalTitleName}' from the database?",
            "Delete Title Name");
        if (!confirmed) return;

        try
        {
            using var connection = OpenConnection(readOnly: false);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblGenerateTitle] WHERE [TitleName] = ?";
            cmd.Parameters.Add(new OleDbParameter("@pOrigName", OleDbType.VarWChar) { Value = _originalTitleName! });
            cmd.ExecuteNonQuery();

            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to delete Title Name.\n\n" + ex.Message, "Title Names");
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