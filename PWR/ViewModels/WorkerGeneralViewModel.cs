using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data.OleDb;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using PWR.Services;
using PWR.Database;
using PWR.Validation;
using PWR.Editor;
using PWR.Views;

namespace PWR.ViewModels;

public sealed class WorkerGeneralField : ViewModelBase
{
    private string _text = "";
    private bool _checked;
    private bool _available;
    private bool _isBoolean;
    private bool _isDate;
    private bool _isNumber;
    private bool _isSelection;
    private bool _isCodedSelection;
    private int? _selectedCode;
    private bool _refreshingCodes;
    private IReadOnlyList<WorkerOption> _codeOptions = Array.Empty<WorkerOption>();
    private DateTime? _date;
    private IReadOnlyList<string> _options = Array.Empty<string>();
    private string _originalText = "";
    private bool _originalChecked;
    // Language proficiency codes and labels come from the original PWR worker catalog.
    public IReadOnlyList<WorkerOption> LanguageOptions => DatabaseClassificationCatalog.WorkerProfile.LanguageProficiency;

    private static readonly HashSet<string> SelectionColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        "Sexuality", "Hair", "Race", "Gender", "Nationality", "Pronouns",
        "BasedIn", "Hometown", "CompetesAgainst", "Relationship", "BodyType",
        "Style", "Loyalty", "LoyaltyType", "Moveset", "Mask",
        // Gimmick names are free-text fields. Only the basis fields have preset choices.
        "FaceGimmicks_Basis", "HeelGimmicks_Basis", "CareerGoals"
    };
    public string Column { get; }
    public string Label { get; }
    public string Text { get => _text; set => Set(ref _text, value); }
    public bool Checked { get => _checked; set => Set(ref _checked, value); }
    public bool Available { get => _available; set => Set(ref _available, value); }
    public bool IsBoolean { get => _isBoolean; set => Set(ref _isBoolean, value); }
    public bool IsDate { get => _isDate; private set => Set(ref _isDate, value); }
    public bool IsNumber { get => _isNumber; private set => Set(ref _isNumber, value); }
    public bool IsSelection { get => _isSelection; private set => Set(ref _isSelection, value); }
    public bool IsCodedSelection { get => _isCodedSelection; private set => Set(ref _isCodedSelection, value); }
    public IReadOnlyList<WorkerOption> CodeOptions { get => _codeOptions; private set => Set(ref _codeOptions, value); }
    public int? SelectedCode
    {
        get => _selectedCode;
        set
        {
            // WPF clears SelectedValue when it cannot match a stored code to an item.
            // That is not a deliberate edit; keep the original raw value off the dropdown.
            if (_refreshingCodes || (value is null && _selectedCode is int prior
                && CodeOptions.All(o => o.Code != prior) && CodeOptions.All(o => o.Code is not null)))
                return;
            SetSelectedCode(value);
        }
    }

    internal void SetSelectedCode(int? value)
    {
        Set(ref _selectedCode, value, nameof(SelectedCode));
        Text = value?.ToString(CultureInfo.InvariantCulture) ?? "";
    }

    public bool IsPlainText => !IsBoolean && !IsDate && !IsNumber && !IsSelection && !IsCodedSelection;
    public DateTime? Date
    {
        get => _date;
        set
        {
            if (Set(ref _date, value))
                Text = value?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";
        }
    }
    public IReadOnlyList<string> Options { get => _options; private set => Set(ref _options, value); }

    // Existing custom or legacy hometown text is preserved when options are populated.
    public void UpdateOptions(IEnumerable<string> available, bool preserveCurrent = false)
    {
        var choices = available.Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (preserveCurrent && !string.IsNullOrWhiteSpace(Text)
            && !choices.Contains(Text, StringComparer.OrdinalIgnoreCase))
            choices.Add(Text);
        Options = choices.ToArray();
    }

    // Only actual database references / approved classifications appear as choices.
    // A missing stored code remains in Text until the user explicitly selects a valid option.
    public void UpdateCodeOptions(IEnumerable<WorkerOption> available, bool preserveCurrent = false)
    {
        _refreshingCodes = true;
        try { CodeOptions = available.ToArray(); }
        finally { _refreshingCodes = false; }
        if (preserveCurrent) OnPropertyChanged(nameof(SelectedCode));
    }

    public bool IsDirty => IsBoolean ? Checked != _originalChecked : Text != _originalText;
    public WorkerGeneralField(string column, string label, bool boolean = false)
    {
        Column = column;
        Label = label;
        IsBoolean = boolean;
    }

    public void Load(object? value, Type columnType, IReadOnlyList<string>? options = null,
        IReadOnlyList<WorkerOption>? codedOptions = null, bool applyDefaults = false)
    {
        if (applyDefaults && (value is null or DBNull))
        {
            // Every numeric dropdown starts at code 1 for a new record, except optional
            // company references such as Loyalty which default to 0 (None).
            var isDropdown = !IsBoolean && columnType != typeof(DateTime)
                && columnType != typeof(string)
                && (codedOptions is { Count: > 0 }
                    || Column.Equals("Hometown", StringComparison.OrdinalIgnoreCase)
                    || DatabaseClassificationCatalog.WorkerProfile.ByDatabaseField.ContainsKey(Column));
            value = Column.Equals("USA", StringComparison.OrdinalIgnoreCase) ? true
                : Column.Equals("Speak_English", StringComparison.OrdinalIgnoreCase) ? 5
                : Column.Equals("WorkerHeight", StringComparison.OrdinalIgnoreCase) ? 70
                : Column.Equals("Loyalty", StringComparison.OrdinalIgnoreCase) ? 0
                : isDropdown ? 1 : (Column.Equals("WorkerWeight", StringComparison.OrdinalIgnoreCase)
                    || Column.Equals("WorkerMinWeight", StringComparison.OrdinalIgnoreCase)
                    || Column.Equals("WorkerMaxWeight", StringComparison.OrdinalIgnoreCase)) ? 60
                : WorkerEditorDefaults.Resolve(Column, columnType, codedOptions);
        }
        Available = true;
        IsBoolean = IsBoolean || columnType == typeof(bool);
        IsDate = !IsBoolean && columnType == typeof(DateTime);
        IsCodedSelection = !IsBoolean && !IsDate && columnType != typeof(string)
            && (codedOptions is { Count: > 0 }
                || Column.Equals("Hometown", StringComparison.OrdinalIgnoreCase)
                || DatabaseClassificationCatalog.WorkerProfile.ByDatabaseField.ContainsKey(Column));
        IsSelection = !IsBoolean && !IsDate && !IsCodedSelection && SelectionColumns.Contains(Column);
        IsNumber = !IsBoolean && !IsDate && !IsSelection && !IsCodedSelection && columnType != typeof(string);
        Options = options ?? Array.Empty<string>();
        if (IsBoolean)
            Checked = value is not null && value is not DBNull && Convert.ToBoolean(value, CultureInfo.InvariantCulture);
        else
            Text = value is null or DBNull ? "" :
                value is DateTime d ? d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) :
                Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        if (IsDate) Date = value is DateTime date ? date : null;
        if (IsCodedSelection)
        {
            // Hometown options are populated with the full independent list by
            // WorkerHometownBinding after all worker fields have loaded.
            var approved = codedOptions ??
                (Column.Equals("Hometown", StringComparison.OrdinalIgnoreCase)
                    ? Array.Empty<WorkerOption>() : DatabaseClassificationCatalog.WorkerProfile.GetOptions(Column));
            var storedCode = int.TryParse(Text, NumberStyles.Integer, CultureInfo.InvariantCulture,
                out var numericCode) ? numericCode : (int?)null;
            _refreshingCodes = true;
            try { CodeOptions = approved; }
            finally { _refreshingCodes = false; }
            // A genuine optional reference can be unset in the MDB as either NULL or 0.
            if (storedCode is null && approved.Any(o => o.Code == 0 && o.Label == "None"))
                storedCode = 0;
            SetSelectedCode(storedCode);
        }
        else CodeOptions = Array.Empty<WorkerOption>();
        _originalText = Text;
        _originalChecked = Checked;
    }
}

public static class WorkerGeneralLayout
{
    public static IReadOnlyList<(string Column, string Label)> Personal { get; } =
    [
        ("Name", "Name"), ("Short Name", "Short Name"), ("Born", "Born"),
        ("Debut", "Debut"), ("Death", "Death"), ("Sexuality", "Sexuality"),
        ("OrganicBio", "Organic Bio"), ("Hair", "Hair")
    ];
    public static IReadOnlyList<(string Column, string Label)> Background { get; } =
    [
        ("Race", "Race"), ("Gender", "Gender"), ("Nationality", "Nationality"),
        ("Pronouns", "Pronouns"), ("BasedIn", "Based In"), ("Hometown", "Hometown")
    ];
    public static IReadOnlyList<(string Column, string Label)> Physical { get; } =
    [
        ("CompetesAgainst", "Competes Against"), ("Relationship", "Relationship"),
        ("BodyType", "Body Type"), ("WorkerHeight", "Height"),
        ("WorkerWeight", "Weight"), ("WorkerMinWeight", "Minimum Weight"),
        ("WorkerMaxWeight", "Maximum Weight")
    ];
    public static IReadOnlyList<(string Column, string Label)> Condition { get; } =
    [
        ("HeadCondition", "Head Condition"),
        ("BodyCondition", "Body Condition"),
        ("ArmsCondition", "Arms Condition"),
        ("LegsCondition", "Legs Condition")
    ];
    public static IReadOnlyList<(string Column, string Label)> Roles { get; } =
    [
        ("Wrestler", "Wrestler"), ("Part_Time", "Part Time"), ("Manager", "Manager"),
        ("Personality", "Personality"), ("PlayByPlay", "Play by Play"),
        ("Color", "Color"), ("Referee", "Referee"), ("Producer", "Producer")
    ];
    // Only these two are independently editable status checkboxes.
    public static IReadOnlyList<(string Column, string Label)> Status { get; } =
    [
        ("User", "User"), ("Regen", "Regen")
    ];
    // Stored database columns behind the two exclusive status selectors and Fame.
    // Keep them registered so they do not get added to Other Information.
    public static IReadOnlyList<(string Column, string Label)> StatusStorage { get; } =
    [
        ("Active", "Active"), ("LeftTheBusiness", "Left the Business"),
        ("Deceased", "Deceased"), ("Dead", "Dead"),
        ("Retired", "Retired"), ("NonWrestler", "Not a Wrestler"),
        ("Famous", "Fame"), ("GameStatus", "Game Status"),
        ("InRingStatus", "In-Ring Status")
    ];
    public static IReadOnlyList<(string Column, string Label)> Locations { get; } =
    [
        ("USA", "USA"), ("Canada", "Canada"), ("Mexico", "Mexico"),
        ("SouthAmerica", "South America"), ("Japan", "Japan"),
        ("UK", "UK"), ("Europe", "Europe"), ("OZ", "Oceania"), ("India", "India"),
        ("ContinentalAsia", "Continental Asia"), ("Africa", "Africa")
    ];
    public static IReadOnlyList<(string Column, string Label)> Languages { get; } =
    [
        ("Speak_English", "English"), ("Speak_Japanese", "Japanese"),
        ("Speak_French", "French"), ("Speak_Spanish", "Spanish"),
        ("Speak_Mediterranean", "Mediterranean"), ("Speak_Germanic", "Germanic"),
        ("Speak_Slavic", "Slavic"), ("Speaks_Hindi", "Hindi")
    ];
    public static IReadOnlyList<(string Column, string Label)> Other { get; } =
    [
        ("Style", "Style"), ("Loyalty", "Loyalty"), ("LoyalStrength", "Loyalty Strength"),
        ("LoyaltyType", "Loyalty Type"), ("Moveset", "Moveset"), ("Mask", "Mask"),
        ("Age_Matures", "Age Matures"), ("Age_Declines", "Age Declines"),
        ("Age_Relevant", "Age Relevant"), ("Age_Retirement", "Age Retirement"),
        ("FaceGimmicks", "Face Gimmicks"), ("FaceGimmicks_Basis", "Face Basis"),
        ("HeelGimmicks", "Heel Gimmicks"), ("HeelGimmicks_Basis", "Heel Basis"),
        ("CareerGoals", "Career Goals")
    ];
}

public sealed class WorkerGeneralViewModel : ViewModelBase
{
    private readonly string _databasePath;
    private readonly WorkerGeneralDatabaseService _database;
    private readonly Action _back;
    private readonly Action _saved;
    public ICommand BackCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand SuggestNameCommand { get; }
    public Action<string>? NavigateSection { get; set; }
    public IReadOnlyList<WorkerEditorNavigationItem> Navigation { get; }
    private readonly Dictionary<string, WorkerGeneralField> _fields;
    private object? _workerUid;
    private string _biography = "";
    private string _pictureName = "";
    private string _error = "";
    private bool _isSaving;
    private bool _pictureColumnExists;
    private string _originalPictureName = "";
    private string _originalBiography = "";
    private WorkerHometownBinding? _hometownBinding;
    private string _gameStatus = "Active";
    private string _inRingStatus = "Active";
    private int _fameLevel = 1;
    private bool _fameAvailable;
    private string _originalGameStatus = "Active";
    private string _originalInRingStatus = "Active";
    private int _originalFameLevel;

    public IReadOnlyList<string> GameStatusOptions { get; } = ["Active", "Left the Business", "Deceased"];
    public IReadOnlyList<string> InRingStatusOptions { get; } = ["Active", "Retired", "Not a Wrestler"];
    // Fame is a byte field. No descriptive labels are assumed without an approved scale.
    public IReadOnlyList<WorkerOption> FameOptions { get; } = DatabaseClassificationCatalog.WorkerProfile.Famous;
    public string GameStatus { get => _gameStatus; set => Set(ref _gameStatus, value); }
    public string InRingStatus { get => _inRingStatus; set => Set(ref _inRingStatus, value); }
    public int FameLevel
    {
        get => _fameLevel;
        set
        {
            if (value is >= 1 and <= 5) Set(ref _fameLevel, value);
        }
    }
    public bool FameAvailable { get => _fameAvailable; private set => Set(ref _fameAvailable, value); }

    private static WorkerGeneralField[] Create(IReadOnlyList<(string Column, string Label)> definitions, bool checkboxes = false) =>
        definitions.Select(d => new WorkerGeneralField(d.Column, d.Label, checkboxes)).ToArray();

    public IReadOnlyList<WorkerGeneralField> Personal { get; }
    public IReadOnlyList<WorkerGeneralField> Background { get; }
    public IReadOnlyList<WorkerGeneralField> Physical { get; }
    public IReadOnlyList<WorkerGeneralField> Health { get; }
    public IReadOnlyList<WorkerGeneralField> Roles { get; }
    public IReadOnlyList<WorkerGeneralField> Status { get; }
    public IReadOnlyList<WorkerGeneralField> StatusStorage { get; }
    public IReadOnlyList<WorkerGeneralField> Locations { get; }
    public IReadOnlyList<WorkerGeneralField> Languages { get; }
    public IReadOnlyList<WorkerGeneralField> Other { get; private set; }
    public string Biography
    {
        get => _biography;
        set
        {
            if (Set(ref _biography, value))
                Set(ref _biographyCount, $"{DescriptiveTextRules.CharacterCount(value):N0} / {DescriptiveTextRules.MaxCharacters:N0}", nameof(BiographyCount));
        }
    }
    private string _biographyCount = $"0 / {DescriptiveTextRules.MaxCharacters:N0}";
    public string BiographyCount => _biographyCount;
    private BitmapSource? _portrait;
    public BitmapSource? Portrait { get => _portrait; private set => Set(ref _portrait, value); }
    public string PictureName
    {
        get => _pictureName;
        set
        {
            // Re-read a selected file even when the database already contains
            // that filename but its picture was missing when the editor opened.
            if (!Set(ref _pictureName, value) && Portrait is not null) return;
            Portrait = _pictures.Load(value, "People");
        }
    }
    public string Error { get => _error; private set => Set(ref _error, value); }
    public bool IsSaving { get => _isSaving; private set => Set(ref _isSaving, value); }
    public bool IsExisting => _workerUid is not null;
    public object? WorkerUid => _workerUid;
    public bool PictureColumnExists => _pictureColumnExists;
    public string Caption => IsExisting ? "EDIT WORKER" : "NEW WORKER";

    private readonly PicturePack _pictures;
    public PicturePack Pictures => _pictures;

    public WorkerGeneralViewModel(string databasePath, object? workerUid, Action back, Action saved)
    {
        _pictures = PicturePack.ForDatabase(databasePath);
        _databasePath = databasePath;
        _back = back;
        _saved = saved;
        BackCommand = new RelayCommand(() => _back());
        SaveCommand = new RelayCommand(() => { if (TrySave()) _saved(); });
        SuggestNameCommand = new RelayCommand(SuggestName);
        Navigation = WorkerSectionCatalog.Sections
            .Select(section => new WorkerEditorNavigationItem(
                section.Key, section.Label,
                new RelayCommand(() =>
                {
                    if (IsExisting) NavigateSection?.Invoke(section.Key);
                })))
            .ToArray();
        _database = new WorkerGeneralDatabaseService(databasePath);
        _workerUid = workerUid;
        Personal = Create(WorkerGeneralLayout.Personal);
        Background = Create(WorkerGeneralLayout.Background);
        Physical = Create(WorkerGeneralLayout.Physical);
        Health = Create(WorkerGeneralLayout.Condition);
        Roles = Create(WorkerGeneralLayout.Roles, checkboxes: true);
        Status = Create(WorkerGeneralLayout.Status, checkboxes: true);
        StatusStorage = WorkerGeneralLayout.StatusStorage
            .Select(d => new WorkerGeneralField(d.Column, d.Label,
                d.Column is not ("Famous" or "GameStatus" or "InRingStatus"))).ToArray();
        Locations = Create(WorkerGeneralLayout.Locations, checkboxes: true);
        Languages = Create(WorkerGeneralLayout.Languages);
        Other = Create(WorkerGeneralLayout.Other);
        _fields = new[] { Personal, Background, Physical, Health, Roles, Status, StatusStorage, Locations, Languages, Other }
            .SelectMany(group => group).ToDictionary(field => field.Column, StringComparer.OrdinalIgnoreCase);
        Load();
    }

    private void SuggestName()
    {
        try
        {
            var isFemale = false;
            if (_fields.TryGetValue("Gender", out var genderField))
            {
                var label = genderField.CodeOptions.FirstOrDefault(o => o.Code == genderField.SelectedCode)?.Label ?? genderField.Text;
                isFemale = label.Contains("Female", StringComparison.OrdinalIgnoreCase)
                    || genderField.SelectedCode == 2;
            }

            string? nationalityLabel = null;
            if (_fields.TryGetValue("Nationality", out var natField))
            {
                nationalityLabel = natField.CodeOptions.FirstOrDefault(o => o.Code == natField.SelectedCode)?.Label ?? natField.Text;
            }

            var current = _fields.TryGetValue("Name", out var nameField) ? nameField.Text : null;
            var suggested = NameSuggestionService.SuggestWorkerName(_databasePath, isFemale, nationalityLabel, current);
            if (string.IsNullOrWhiteSpace(suggested))
            {
                PwrMessageBox.ShowMessage("No Worker Names are stored in this database yet. Add entries in the Worker Names section first.", "Suggest Name");
                return;
            }

            if (nameField is not null) nameField.Text = suggested;
            if (_fields.TryGetValue("Short Name", out var shortField) && string.IsNullOrWhiteSpace(shortField.Text))
                shortField.Text = suggested;
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError("Unable to suggest a worker name.\n\n" + ex.Message, "Suggest Name");
        }
    }

    private static IReadOnlyList<WorkerOption> LoadCompanyOptions(string databasePath)
    {
        var options = new List<WorkerOption> { new(0, "None") };
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            return options;

        try
        {
            var builder = new OleDbConnectionStringBuilder
            {
                Provider = "Microsoft.ACE.OLEDB.12.0",
                DataSource = AccessDatabaseService.ValidateMdbPath(databasePath)
            };
            builder["Mode"] = "Read";
            using var connection = new OleDbConnection(builder.ConnectionString);
            connection.Open();

            var schema = connection.GetSchema("Tables");
            string? companyTable = null;
            foreach (System.Data.DataRow row in schema.Rows)
            {
                var tableType = Convert.ToString(row["TABLE_TYPE"], CultureInfo.InvariantCulture);
                if (!string.Equals(tableType, "TABLE", StringComparison.OrdinalIgnoreCase)) continue;
                var tableName = Convert.ToString(row["TABLE_NAME"], CultureInfo.InvariantCulture) ?? "";
                if (tableName.Equals("tblCompany", StringComparison.OrdinalIgnoreCase)
                    || tableName.Equals("tblFed", StringComparison.OrdinalIgnoreCase)
                    || tableName.Equals("tblCompanies", StringComparison.OrdinalIgnoreCase)
                    || tableName.Equals("tblPromotion", StringComparison.OrdinalIgnoreCase))
                {
                    companyTable = tableName;
                    if (tableName.Equals("tblCompany", StringComparison.OrdinalIgnoreCase)) break;
                }
            }
            if (companyTable is null) return options;

            using var cmd = connection.CreateCommand();
            cmd.CommandText = $"SELECT * FROM [{companyTable}]";
            using var reader = cmd.ExecuteReader();
            if (reader is null) return options;

            int idOrd = -1;
            int nameOrd = -1;
            for (var i = 0; i < reader.FieldCount; i++)
            {
                var col = reader.GetName(i);
                if (idOrd < 0 && (col.Equals("FedUID", StringComparison.OrdinalIgnoreCase)
                    || col.Equals("UID", StringComparison.OrdinalIgnoreCase)
                    || col.Equals("CompanyUID", StringComparison.OrdinalIgnoreCase)
                    || col.Equals("ID", StringComparison.OrdinalIgnoreCase)))
                    idOrd = i;
                if (nameOrd < 0 && (col.Equals("Name", StringComparison.OrdinalIgnoreCase)
                    || col.Equals("FedName", StringComparison.OrdinalIgnoreCase)
                    || col.Equals("CompanyName", StringComparison.OrdinalIgnoreCase)))
                    nameOrd = i;
            }
            if (idOrd < 0 || nameOrd < 0) return options;

            var companies = new Dictionary<int, string>();
            while (reader.Read())
            {
                if (reader.IsDBNull(idOrd) || reader.IsDBNull(nameOrd)) continue;
                var uid = Convert.ToInt32(reader.GetValue(idOrd), CultureInfo.InvariantCulture);
                var name = Convert.ToString(reader.GetValue(nameOrd), CultureInfo.InvariantCulture)?.Trim() ?? "";
                if (uid > 0 && !string.IsNullOrWhiteSpace(name) && !companies.ContainsKey(uid))
                    companies[uid] = name;
            }

            foreach (var kvp in companies.OrderBy(k => k.Value, StringComparer.OrdinalIgnoreCase))
                options.Add(new WorkerOption(kvp.Key, kvp.Value));
        }
        catch
        {
            // Keep None fallback if the company table is unavailable.
        }

        return options;
    }

    private void Load()
    {
        var record = _database.Read(_workerUid);
        var companyOptions = LoadCompanyOptions(_databasePath);
        foreach (var field in _fields.Values)
        {
            if (record.WorkerColumnTypes.TryGetValue(field.Column, out var type))
            {
                IReadOnlyList<WorkerOption>? references =
                    field.Column.Equals("Loyalty", StringComparison.OrdinalIgnoreCase)
                        ? companyOptions
                        : record.ReferenceOptions.TryGetValue(field.Column, out var refs) ? refs : null;

                field.Load(record.Values.TryGetValue(field.Column, out var value) ? value : null, type,
                    record.Options.TryGetValue(field.Column, out var options) ? options : null,
                    references,
                    applyDefaults: !IsExisting);
            }
        }
        // Condition ratings belong to tblWorkerHealth, not tblWorker.
        // Load them from the linked worker health record.
        foreach (var field in Health)
        {
            if (record.HealthColumnTypes.TryGetValue(field.Column, out var healthType))
                field.Load(record.HealthValues.TryGetValue(field.Column, out var value) ? value : null,
                    healthType, applyDefaults: false);
            if (!IsExisting && field.Available)
                field.Text = "100";
        }
        // Real columns added to tblWorker are never silently discarded.
        var assigned = new HashSet<string>(_fields.Keys, StringComparer.OrdinalIgnoreCase)
            { "WorkerUID", "Picture" };
        var extra = record.WorkerColumnTypes.Keys.Where(column => !assigned.Contains(column))
            .Select(column => new WorkerGeneralField(column, column)).ToArray();
        foreach (var field in extra)
        {
            field.Load(record.Values.TryGetValue(field.Column, out var value) ? value : null,
                record.WorkerColumnTypes[field.Column],
                record.Options.TryGetValue(field.Column, out var options) ? options : null,
                applyDefaults: !IsExisting);
            _fields.Add(field.Column, field);
        }
        Other = Other.Concat(extra).ToArray();

        // Populate Hometown with all available hometown choices independently of Based In.
        _hometownBinding?.Dispose();
        _hometownBinding = new WorkerHometownBinding(_fields["BasedIn"], _fields["Hometown"]);

        GameStatus = StoredStatus("GameStatus", DatabaseClassificationCatalog.WorkerProfile.GameStatus)
            ?? (FieldFlag("Deceased") || FieldFlag("Dead") ? "Deceased"
                : FieldFlag("LeftTheBusiness") ? "Left the Business" : "Active");
        InRingStatus = StoredStatus("InRingStatus", DatabaseClassificationCatalog.WorkerProfile.InRingStatus)
            ?? (FieldFlag("Retired") ? "Retired"
                : FieldFlag("NonWrestler") ? "Not a Wrestler" : "Active");
        FameAvailable = _fields["Famous"].Available;
        FameLevel = FameAvailable &&
            int.TryParse(_fields["Famous"].Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var fame)
                && DatabaseClassificationCatalog.WorkerProfile.Famous.Any(option => option.Code == fame) ? fame : 1;
        _originalGameStatus = GameStatus;
        _originalInRingStatus = InRingStatus;
        _originalFameLevel = FameLevel;

        _pictureColumnExists = record.WorkerColumnTypes.ContainsKey("Picture");
        PictureName = record.Values.TryGetValue("Picture", out var picture) && picture is not DBNull
            ? Convert.ToString(picture, CultureInfo.InvariantCulture) ?? "" : "";
        Biography = record.Biography;
        _originalBiography = Biography;
        _originalPictureName = PictureName;
    }

    private string? StoredStatus(string column, IReadOnlyList<WorkerOption> options)
    {
        if (!_fields.TryGetValue(column, out var field) || !field.Available
            || !int.TryParse(field.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var code))
            return null;
        return options.FirstOrDefault(option => option.Code == code)?.Label;
    }

    private bool FieldFlag(string column) =>
        _fields.TryGetValue(column, out var field) && field.Available && field.Checked;

    private void SetStoredFlag(IDictionary<string, object> values, string column, bool value)
    {
        if (_fields.TryGetValue(column, out var field) && field.Available)
            values[column] = value;
    }

    private static bool IsWeightColumn(string column) =>
        column.Equals("WorkerWeight", StringComparison.OrdinalIgnoreCase)
        || column.Equals("WorkerMinWeight", StringComparison.OrdinalIgnoreCase)
        || column.Equals("WorkerMaxWeight", StringComparison.OrdinalIgnoreCase);

    private int? ReadWeight(string column)
    {
        if (!_fields.TryGetValue(column, out var field) || !field.Available)
            return null;
        if (!int.TryParse(field.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var weight)
            || weight < 60 || weight > 850)
            throw new ArgumentException($"{field.Label} must be a whole number between 60 and 850 pounds.");
        return weight;
    }

    private void ValidateWeights()
    {
        var current = ReadWeight("WorkerWeight");
        var minimum = ReadWeight("WorkerMinWeight");
        var maximum = ReadWeight("WorkerMaxWeight");
        if (minimum.HasValue && maximum.HasValue && minimum > maximum)
            throw new ArgumentException("Minimum Weight cannot exceed Maximum Weight.");
        if (current.HasValue && minimum.HasValue && current < minimum)
            throw new ArgumentException("Current Weight cannot be below Minimum Weight.");
        if (current.HasValue && maximum.HasValue && current > maximum)
            throw new ArgumentException("Current Weight cannot exceed Maximum Weight.");
    }

    public bool TrySave()
    {
        if (IsSaving) return false;
        IsSaving = true;
        Error = "";
        try
        {
            if (string.IsNullOrWhiteSpace(_fields["Name"].Text))
                throw new ArgumentException("A worker name is required.");
            ValidateWeights();
            var writingBiography = !IsExisting || Biography != _originalBiography;
            if (writingBiography) DescriptiveTextRules.Validate(Biography, nameof(Biography));
            var values = _fields.Values.Where(f => f.Available && (f.IsDirty || (!IsExisting &&
                (f.IsBoolean || !string.IsNullOrWhiteSpace(f.Text))))).ToDictionary(
                f => f.Column, f => f.IsBoolean ? (object)f.Checked : f.Text,
                StringComparer.OrdinalIgnoreCase);

            // A single chosen game status replaces contradictory stored flags.
            // Dead mirrors Deceased for databases that use either legacy field.
            if (!IsExisting || GameStatus != _originalGameStatus)
            {
                SetStoredFlag(values, "Active", GameStatus == "Active");
                SetStoredFlag(values, "LeftTheBusiness", GameStatus == "Left the Business");
                SetStoredFlag(values, "Deceased", GameStatus == "Deceased");
                SetStoredFlag(values, "Dead", GameStatus == "Deceased");
                if (_fields["GameStatus"].Available)
                    values["GameStatus"] = DatabaseClassificationCatalog.WorkerProfile.GameStatus
                        .First(option => option.Label == GameStatus).Code!.Value;
            }
            if (!IsExisting || InRingStatus != _originalInRingStatus)
            {
                SetStoredFlag(values, "Retired", InRingStatus == "Retired");
                SetStoredFlag(values, "NonWrestler", InRingStatus == "Not a Wrestler");
                if (_fields["InRingStatus"].Available)
                    values["InRingStatus"] = DatabaseClassificationCatalog.WorkerProfile.InRingStatus
                        .First(option => option.Label == InRingStatus).Code!.Value;
            }
            if (FameAvailable && (!IsExisting || FameLevel != _originalFameLevel))
                values["Famous"] = FameLevel.ToString(CultureInfo.InvariantCulture);

            if (_pictureColumnExists && PictureName != _originalPictureName)
                values["Picture"] = PictureName;
            foreach (var field in Health.Where(field => field.Available))
            {
                if (!int.TryParse(field.Text, NumberStyles.Integer, CultureInfo.InvariantCulture,
                        out var condition) || condition < 0 || condition > 100)
                    throw new ArgumentException($"{field.Label} must be a whole number between 0 and 100.");
            }
            var healthValues = Health.Where(field => field.Available &&
                (field.IsDirty || (!IsExisting && !string.IsNullOrWhiteSpace(field.Text))))
                .ToDictionary(field => field.Column, field => (object)field.Text,
                    StringComparer.OrdinalIgnoreCase);
            // Health values are persisted in tblWorkerHealth within the same transaction.
            _workerUid = _database.Save(_workerUid, values, writingBiography ? Biography : null,
                healthValues);
            return true;
        }
        catch (Exception ex)
        {
            Error = ex.Message;
            return false;
        }
        finally { IsSaving = false; }
    }
}