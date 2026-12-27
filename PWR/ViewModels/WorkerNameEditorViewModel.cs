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

public sealed record WorkerNameTypeOption(byte Code, string Label)
{
    public override string ToString() => Label;
}

public sealed class WorkerNameGroupItem : ViewModelBase
{
    private readonly Action _onChanged;
    private readonly Action<WorkerNameGroupItem> _onInspect;
    private bool _isChecked;

    public string ColumnName { get; }
    public string Label { get; }
    public string NationalitiesInfo { get; }
    public ICommand InspectCommand { get; }

    public bool IsChecked
    {
        get => _isChecked;
        set
        {
            if (Set(ref _isChecked, value))
                _onChanged();
        }
    }

    public WorkerNameGroupItem(
        string columnName,
        string label,
        string nationalitiesInfo,
        Action onChanged,
        Action<WorkerNameGroupItem> onInspect)
    {
        ColumnName = columnName;
        Label = label;
        NationalitiesInfo = nationalitiesInfo;
        _onChanged = onChanged;
        _onInspect = onInspect;
        InspectCommand = new RelayCommand(() => _onInspect(this));
    }

    public void SetCheckedSilently(bool value)
    {
        if (_isChecked == value) return;
        _isChecked = value;
        OnPropertyChanged(nameof(IsChecked));
    }
}

/// <summary>
/// Solo Database Editor ViewModel for Worker Names (tblGenerateName).
/// </summary>
public sealed class WorkerNameEditorViewModel : ViewModelBase
{
    private static readonly (string Column, string Label, string Nationalities)[] GroupDefinitions =
    [
        ("AmericanCanadian", "American & Canadian", "American, Canadian"),
        ("Japanese", "Japanese", "Japanese"),
        ("Mexican", "Mexican", "Mexican"),
        ("English", "English", "English"),
        ("Scottish", "Scottish", "Scottish"),
        ("Welsh", "Welsh", "Welsh"),
        ("Irish", "Irish", "Irish, Northern Irish"),
        ("Oceanic", "Oceanic", "Australian, New Zealander"),
        ("Polynesian", "Polynesian", "Samoan, Tongan, Hawaiian, Tahitian, Cook Islander, Niuean"),
        ("Brazilian", "Brazilian", "Brazilian"),
        ("SouthAmerican", "South American", "Argentine, Chilean, Colombian, Peruvian, Venezuelan, Uruguayan, Ecuadorian, Bolivian, Paraguayan"),
        ("Caribbean", "Caribbean", "Puerto Rican, Jamaican, Cuban, Dominican, Bahamian, Trinidadian, Barbadian, Haitian"),
        ("French", "French", "French, French-Canadian, Monegasque"),
        ("Italian", "Italian", "Italian, San Marinese"),
        ("Dutch", "Dutch", "Dutch"),
        ("German", "German", "German, Austrian, Swiss (German), Liechtensteiner"),
        ("Spanish", "Spanish", "Spanish, Andorran"),
        ("Balkan", "Balkan", "Croatian, Serbian, Bosnian, Slovenian, Montenegrin, Macedonian, Albanian, Bulgarian"),
        ("Turkish", "Turkish", "Turkish, Cypriot (Turkish)"),
        ("Greek", "Greek", "Greek, Cypriot (Greek)"),
        ("Swedish", "Swedish", "Swedish"),
        ("Polish", "Polish", "Polish"),
        ("Norwegian", "Norwegian", "Norwegian"),
        ("Finnish", "Finnish", "Finnish"),
        ("Danish", "Danish", "Danish, Faroese, Greenlandic"),
        ("Czech", "Czech", "Czech, Slovak"),
        ("SouthEastAsian", "South East Asian", "Filipino, Thai, Vietnamese, Indonesian, Malaysian, Singaporean, Cambodian, Laotian, Burmese, Bruneian"),
        ("Hungarian", "Hungarian", "Hungarian"),
        ("Indian", "Indian", "Indian"),
        ("MiddleEastern", "Middle Eastern", "Saudi, Emirati, Lebanese, Jordanian, Syrian, Iraqi, Kuwaiti, Qatari, Omani, Bahraini, Yemeni, Palestinian"),
        ("Romanian", "Romanian", "Romanian, Moldovan"),
        ("Belgian", "Belgian", "Belgian, Luxembourgish"),
        ("Icelandic", "Icelandic", "Icelandic"),
        ("Baltic", "Baltic", "Estonian, Latvian, Lithuanian"),
        ("Portuguese", "Portuguese", "Portuguese"),
        ("Chinese", "Chinese", "Chinese, Hong Kong, Taiwanese, Macanese"),
        ("EastAsian", "East Asian", "Mongolian, Tibetan, Okinawan"),
        ("CentralAmerican", "Central American", "Costa Rican, Guatemalan, Honduran, Nicaraguan, Panamanian, Salvadoran, Belizean"),
        ("EnglishAfrican", "English African", "Nigerian, Ghanaian, Sierra Leonean, Liberian, Gambian"),
        ("FrenchAfrican", "French African", "Senegalese, Ivorian, Cameroonian, Congolese, Malian, Gabonese, Beninese, Togolese, Burkinabe"),
        ("Eurasian", "Eurasian", "Mixed European & Asian heritage"),
        ("Korean", "Korean", "South Korean, North Korean"),
        ("Iranian", "Iranian", "Iranian (Persian)"),
        ("Russian", "Russian", "Russian"),
        ("EasternSlavic", "Eastern Slavic", "Ukrainian, Belarusian"),
        ("CentralAsian", "Central Asian", "Kazakh, Uzbek, Kyrgyz, Tajik, Turkmen, Afghan"),
        ("Caucasian", "Caucasian", "Georgian, Armenian, Azerbaijani"),
        ("Pakistani", "Pakistani", "Pakistani"),
        ("Bangladeshi", "Bangladeshi", "Bangladeshi"),
        ("SriLankan", "Sri Lankan", "Sri Lankan"),
        ("Nepalese", "Nepalese", "Nepalese"),
        ("NorthAfrican", "North African", "Egyptian, Moroccan, Algerian, Tunisian, Libyan, Sudanese"),
        ("EastAfrican", "East African", "Kenyan, Ethiopian, Tanzanian, Ugandan, Rwandan, Somali, Eritrean"),
        ("SouthernAfrican", "Southern African", "South African, Zimbabwean, Namibian, Botswanan, Zambian, Mozambican, Malawian"),
        ("Melanesian", "Melanesian", "Fijian, Papua New Guinean, Solomon Islander, Ni-Vanuatu, New Caledonian"),
        ("Bhutanese", "Bhutanese", "Bhutanese"),
        ("Israeli", "Israeli", "Israeli"),
        ("Maldivian", "Maldivian", "Maldivian"),
        ("Maltese", "Maltese", "Maltese")
    ];

    private readonly string _databasePath;
    private readonly Action _back;
    private int? _uid;
    private byte _nameType = 1;
    private string _recordName = "";
    private string _name = "";
    private bool _maleFirstName;
    private bool _femaleFirstName;
    private bool _maleSurname;
    private bool _femaleSurname;
    private bool _suitableForCelebrities;
    private bool _isDirty;
    private string _status = "";
    private string _selectedGroupTitle = "GROUP NATIONALITIES";
    private string _selectedGroupDescription = "Please click a group name to view the nationalities contained within it.";

    public IReadOnlyList<WorkerNameTypeOption> NameTypeOptions { get; } =
    [
        new(1, "Regular Name"),
        new(2, "Single Name"),
        new(3, "Masked / Lucha Name"),
        new(4, "Ring Name / Alias")
    ];

    public IReadOnlyList<WorkerNameGroupItem> Groups { get; }

    public int? Uid
    {
        get => _uid;
        private set
        {
            if (Set(ref _uid, value))
            {
                OnPropertyChanged(nameof(IsExistingRecord));
                OnPropertyChanged(nameof(ScreenSubtitle));
            }
        }
    }

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => _uid.HasValue ? $"EDITING WORKER NAME #{_uid.Value}" : "NEW WORKER NAME";

    public byte NameType
    {
        get => _nameType;
        set { if (Set(ref _nameType, value)) MarkDirty(); }
    }

    public string RecordName
    {
        get => _recordName;
        set { if (Set(ref _recordName, value ?? "")) MarkDirty(); }
    }

    public string Name
    {
        get => _name;
        set { if (Set(ref _name, value ?? "")) MarkDirty(); }
    }

    public bool MaleFirstName
    {
        get => _maleFirstName;
        set { if (Set(ref _maleFirstName, value)) MarkDirty(); }
    }

    public bool FemaleFirstName
    {
        get => _femaleFirstName;
        set { if (Set(ref _femaleFirstName, value)) MarkDirty(); }
    }

    public bool MaleSurname
    {
        get => _maleSurname;
        set { if (Set(ref _maleSurname, value)) MarkDirty(); }
    }

    public bool FemaleSurname
    {
        get => _femaleSurname;
        set { if (Set(ref _femaleSurname, value)) MarkDirty(); }
    }

    public bool SuitableForCelebrities
    {
        get => _suitableForCelebrities;
        set { if (Set(ref _suitableForCelebrities, value)) MarkDirty(); }
    }

    public string SelectedGroupTitle
    {
        get => _selectedGroupTitle;
        private set => Set(ref _selectedGroupTitle, value);
    }

    public string SelectedGroupDescription
    {
        get => _selectedGroupDescription;
        private set => Set(ref _selectedGroupDescription, value);
    }

    public string SelectedGroupSummary => $"{Groups.Count(g => g.IsChecked)} / {Groups.Count} SELECTED";

    public string Status
    {
        get => _status;
        private set => Set(ref _status, value);
    }

    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }
    public ICommand SelectAllGroupsCommand { get; }
    public ICommand ClearAllGroupsCommand { get; }

    public WorkerNameEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        Groups = GroupDefinitions
            .Select(def => new WorkerNameGroupItem(def.Column, def.Label, def.Nationalities, OnGroupSelectionChanged, InspectGroup))
            .ToArray();

        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(RequestBack);
        SelectAllGroupsCommand = new RelayCommand(() => SetAllGroups(true));
        ClearAllGroupsCommand = new RelayCommand(() => SetAllGroups(false));

        if (recordKey is not null && int.TryParse(Convert.ToString(recordKey, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedUid) && parsedUid > 0)
        {
            LoadRecord(parsedUid);
        }
        else
        {
            ResetForNewEntry(preserveNameType: false);
        }
    }

    private void MarkDirty() => _isDirty = true;

    private void OnGroupSelectionChanged()
    {
        MarkDirty();
        OnPropertyChanged(nameof(SelectedGroupSummary));
    }

    private void InspectGroup(WorkerNameGroupItem item)
    {
        SelectedGroupTitle = item.Label.ToUpperInvariant();
        SelectedGroupDescription = item.NationalitiesInfo;
    }

    private void SetAllGroups(bool isChecked)
    {
        foreach (var group in Groups)
            group.SetCheckedSilently(isChecked);
        MarkDirty();
        OnPropertyChanged(nameof(SelectedGroupSummary));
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

    private void LoadRecord(int uid)
    {
        var columns = new List<string>
        {
            "[UID]", "[RecordName]", "[Name]", "[NameType]",
            "[MaleFirstName]", "[FemaleFirstName]", "[MaleSurname]", "[FemaleSurname]", "[SuitableForCelebrities]"
        };
        columns.AddRange(Groups.Select(g => $"[{g.ColumnName}]"));

        using var connection = OpenConnection(readOnly: true);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"SELECT {string.Join(", ", columns)} FROM [tblGenerateName] WHERE [UID] = ?";
        cmd.Parameters.AddWithValue("@p1", uid);

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
        {
            ResetForNewEntry(preserveNameType: false);
            Status = $"Worker Name #{uid} was not found. Ready to create a new entry.";
            return;
        }

        Uid = uid;
        _recordName = reader.IsDBNull(1) ? "" : Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture) ?? "";
        _name = reader.IsDBNull(2) ? "" : Convert.ToString(reader.GetValue(2), CultureInfo.InvariantCulture) ?? "";
        _nameType = reader.IsDBNull(3) ? (byte)1 : Convert.ToByte(reader.GetValue(3), CultureInfo.InvariantCulture);
        _maleFirstName = !reader.IsDBNull(4) && Convert.ToBoolean(reader.GetValue(4), CultureInfo.InvariantCulture);
        _femaleFirstName = !reader.IsDBNull(5) && Convert.ToBoolean(reader.GetValue(5), CultureInfo.InvariantCulture);
        _maleSurname = !reader.IsDBNull(6) && Convert.ToBoolean(reader.GetValue(6), CultureInfo.InvariantCulture);
        _femaleSurname = !reader.IsDBNull(7) && Convert.ToBoolean(reader.GetValue(7), CultureInfo.InvariantCulture);
        _suitableForCelebrities = !reader.IsDBNull(8) && Convert.ToBoolean(reader.GetValue(8), CultureInfo.InvariantCulture);

        for (var i = 0; i < Groups.Count; i++)
        {
            var colIndex = 9 + i;
            var isSet = !reader.IsDBNull(colIndex) && Convert.ToBoolean(reader.GetValue(colIndex), CultureInfo.InvariantCulture);
            Groups[i].SetCheckedSilently(isSet);
        }

        _isDirty = false;
        NotifyAllFieldProperties();
        Status = $"Loaded '{(string.IsNullOrWhiteSpace(_recordName) ? _name : _recordName)}'.";
    }

    private void ResetForNewEntry(bool preserveNameType)
    {
        Uid = null;
        if (!preserveNameType) _nameType = 1;
        _recordName = "";
        _name = "";
        _maleFirstName = false;
        _femaleFirstName = false;
        _maleSurname = false;
        _femaleSurname = false;
        _suitableForCelebrities = false;

        foreach (var group in Groups)
            group.SetCheckedSilently(false);

        _isDirty = false;
        NotifyAllFieldProperties();
    }

    private void NotifyAllFieldProperties()
    {
        OnPropertyChanged(nameof(NameType));
        OnPropertyChanged(nameof(RecordName));
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(MaleFirstName));
        OnPropertyChanged(nameof(FemaleFirstName));
        OnPropertyChanged(nameof(MaleSurname));
        OnPropertyChanged(nameof(FemaleSurname));
        OnPropertyChanged(nameof(SuitableForCelebrities));
        OnPropertyChanged(nameof(SelectedGroupSummary));
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var trimmedName = _name.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            PwrMessageBox.ShowMessage("Please enter a Name before saving.", "Worker Names");
            return;
        }

        var trimmedRecordName = string.IsNullOrWhiteSpace(_recordName) ? trimmedName : _recordName.Trim();
        _name = trimmedName;
        _recordName = trimmedRecordName;
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(RecordName));

        try
        {
            using var connection = OpenConnection(readOnly: false);

            if (_uid.HasValue)
            {
                var setClauses = new List<string>
                {
                    "[RecordName] = ?",
                    "[Name] = ?",
                    "[NameType] = ?",
                    "[MaleFirstName] = ?",
                    "[FemaleFirstName] = ?",
                    "[MaleSurname] = ?",
                    "[FemaleSurname] = ?",
                    "[SuitableForCelebrities] = ?"
                };
                setClauses.AddRange(Groups.Select(g => $"[{g.ColumnName}] = ?"));

                using var cmd = connection.CreateCommand();
                cmd.CommandText = $"UPDATE [tblGenerateName] SET {string.Join(", ", setClauses)} WHERE [UID] = ?";
                AddValueParameters(cmd, trimmedRecordName, trimmedName);
                cmd.Parameters.Add(new OleDbParameter("@uid", OleDbType.Integer) { Value = _uid.Value });
                cmd.ExecuteNonQuery();
            }
            else
            {
                int nextUid;
                using (var maxCmd = connection.CreateCommand())
                {
                    maxCmd.CommandText = "SELECT MAX([UID]) FROM [tblGenerateName]";
                    var scalar = maxCmd.ExecuteScalar();
                    nextUid = scalar is null || scalar == DBNull.Value
                        ? 1
                        : Convert.ToInt32(scalar, CultureInfo.InvariantCulture) + 1;
                }

                var colNames = new List<string>
                {
                    "[UID]", "[RecordName]", "[Name]", "[NameType]",
                    "[MaleFirstName]", "[FemaleFirstName]", "[MaleSurname]", "[FemaleSurname]", "[SuitableForCelebrities]"
                };
                colNames.AddRange(Groups.Select(g => $"[{g.ColumnName}]"));

                var placeholders = string.Join(", ", Enumerable.Repeat("?", colNames.Count));
                using var cmd = connection.CreateCommand();
                cmd.CommandText = $"INSERT INTO [tblGenerateName] ({string.Join(", ", colNames)}) VALUES ({placeholders})";
                cmd.Parameters.Add(new OleDbParameter("@uid", OleDbType.Integer) { Value = nextUid });
                AddValueParameters(cmd, trimmedRecordName, trimmedName);
                cmd.ExecuteNonQuery();

                Uid = nextUid;
            }

            _isDirty = false;

            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                var savedLabel = trimmedRecordName;
                ResetForNewEntry(preserveNameType: true);
                Status = $"Saved '{savedLabel}'. Ready for next Worker Name.";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to save Worker Name.\n\n" + ex.Message, "Worker Names");
        }
    }

    private void AddValueParameters(OleDbCommand cmd, string recordName, string name)
    {
        cmd.Parameters.Add(new OleDbParameter("@pRecordName", OleDbType.VarWChar) { Value = recordName });
        cmd.Parameters.Add(new OleDbParameter("@pName", OleDbType.VarWChar) { Value = name });
        cmd.Parameters.Add(new OleDbParameter("@pNameType", OleDbType.UnsignedTinyInt) { Value = _nameType });
        cmd.Parameters.Add(new OleDbParameter("@pMaleFirst", OleDbType.Boolean) { Value = _maleFirstName });
        cmd.Parameters.Add(new OleDbParameter("@pFemaleFirst", OleDbType.Boolean) { Value = _femaleFirstName });
        cmd.Parameters.Add(new OleDbParameter("@pMaleSurname", OleDbType.Boolean) { Value = _maleSurname });
        cmd.Parameters.Add(new OleDbParameter("@pFemaleSurname", OleDbType.Boolean) { Value = _femaleSurname });
        cmd.Parameters.Add(new OleDbParameter("@pCelebrity", OleDbType.Boolean) { Value = _suitableForCelebrities });

        for (var i = 0; i < Groups.Count; i++)
        {
            cmd.Parameters.Add(new OleDbParameter($"@g{i}", OleDbType.Boolean) { Value = Groups[i].IsChecked });
        }
    }

    private void DeleteRecord()
    {
        if (!_uid.HasValue) return;

        var label = string.IsNullOrWhiteSpace(_recordName) ? _name : _recordName;
        var confirmed = PwrMessageBox.Confirm(
            $"Delete Worker Name '{label}' from the database?",
            "Delete Worker Name");
        if (!confirmed) return;

        try
        {
            using var connection = OpenConnection(readOnly: false);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblGenerateName] WHERE [UID] = ?";
            cmd.Parameters.Add(new OleDbParameter("@uid", OleDbType.Integer) { Value = _uid.Value });
            cmd.ExecuteNonQuery();

            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to delete Worker Name.\n\n" + ex.Message, "Worker Names");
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