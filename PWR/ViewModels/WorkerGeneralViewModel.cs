using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Input;
using System.Globalization;
using System.IO;
using System.Windows.Media.Imaging;
using PWR.Services;
using PWR.Database;
using PWR.Validation;
using PWR.Editor;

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
    private IReadOnlyList<WorkerOption> _codeOptions = Array.Empty<WorkerOption>();
    private DateTime? _date;
    private IReadOnlyList<string> _options = Array.Empty<string>();
    private string _originalText = "";
    private bool _originalChecked;
    // Language proficiency codes and labels come from the original PWR worker catalog.
    public IReadOnlyList<WorkerOption> LanguageOptions => WorkerEditorLookups.LanguageProficiency;

    private static readonly HashSet<string> SelectionColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        "Sexuality", "Hair", "Race", "Gender", "Nationality", "Pronouns",
        "BasedIn", "Hometown", "CompetesAgainst", "Relationship", "BodyType",
        "Style", "Loyalty", "LoyaltyType", "Moveset", "Mask",
        "FaceGimmicks", "FaceGimmicks_Basis", "HeelGimmicks",
        "HeelGimmicks_Basis", "CareerGoals"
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
            if (Set(ref _selectedCode, value))
                Text = value?.ToString(CultureInfo.InvariantCulture) ?? "";
        }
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

    // Hometown options change when Based In changes. An unlisted hometown in an
    // existing record is preserved instead of being silently overwritten.
    public void UpdateOptions(IEnumerable<string> available, bool preserveCurrent = false)
    {
        var choices = available.Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (preserveCurrent && !string.IsNullOrWhiteSpace(Text)
            && !choices.Contains(Text, StringComparer.OrdinalIgnoreCase))
            choices.Add(Text);
        Options = choices.ToArray();
    }

    public bool IsDirty => IsBoolean ? Checked != _originalChecked : Text != _originalText;
    public WorkerGeneralField(string column, string label, bool boolean = false)
    {
        Column = column;
        Label = label;
        IsBoolean = boolean;
    }

    public void Load(object? value, Type columnType, IReadOnlyList<string>? options = null,
        IReadOnlyList<WorkerOption>? codedOptions = null)
    {
        Available = true;
        IsBoolean = IsBoolean || columnType == typeof(bool);
        IsDate = !IsBoolean && columnType == typeof(DateTime);
        IsCodedSelection = !IsBoolean && !IsDate && columnType != typeof(string)
            && (codedOptions is { Count: > 0 }
                || WorkerEditorLookups.ByDatabaseField.ContainsKey(Column));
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
            var approved = codedOptions ?? WorkerEditorLookups.GetOptions(Column);
            var storedCode = int.TryParse(Text, NumberStyles.Integer, CultureInfo.InvariantCulture,
                out var numericCode) ? numericCode : (int?)null;
            CodeOptions = approved.Any(option => option.Code == storedCode)
                ? approved
                : storedCode.HasValue
                    ? approved.Concat([new WorkerOption(storedCode, $"Existing value ({storedCode})")]).ToArray()
                    : approved;
            SelectedCode = storedCode;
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
    private readonly WorkerGeneralDatabaseService _database;
    private readonly Action _back;
    private readonly Action _saved;
    public ICommand BackCommand { get; }
    public ICommand SaveCommand { get; }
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
    private int? _lastBasedInCode;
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
    public IReadOnlyList<WorkerOption> FameOptions { get; } = WorkerEditorLookups.Famous;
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
            if (!Set(ref _pictureName, value)) return;
            Portrait = null;
            var path = Path.Combine(GamePaths.Pictures, "People", Path.GetFileName(value ?? ""));
            if (string.IsNullOrWhiteSpace(value) || !File.Exists(path)) return;
            try
            {
                using var stream = File.OpenRead(path);
                var bitmap = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                bitmap.Freeze();
                Portrait = bitmap;
            }
            catch { /* A missing or invalid portrait must not block worker editing. */ }
        }
    }
    public string Error { get => _error; private set => Set(ref _error, value); }
    public bool IsSaving { get => _isSaving; private set => Set(ref _isSaving, value); }
    public bool IsExisting => _workerUid is not null;
    public object? WorkerUid => _workerUid;
    public bool PictureColumnExists => _pictureColumnExists;
    public string Caption => IsExisting ? "EDIT WORKER" : "NEW WORKER";

    public WorkerGeneralViewModel(string databasePath, object? workerUid, Action back, Action saved)
    {
        _back = back;
        _saved = saved;
        BackCommand = new RelayCommand(() => _back());
        SaveCommand = new RelayCommand(() => { if (TrySave()) _saved(); });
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
        Roles = Create(WorkerGeneralLayout.Roles, checkboxes: true);
        Status = Create(WorkerGeneralLayout.Status, checkboxes: true);
        StatusStorage = WorkerGeneralLayout.StatusStorage
            .Select(d => new WorkerGeneralField(d.Column, d.Label,
                d.Column is not ("Famous" or "GameStatus" or "InRingStatus"))).ToArray();
        Locations = Create(WorkerGeneralLayout.Locations, checkboxes: true);
        Languages = Create(WorkerGeneralLayout.Languages);
        Other = Create(WorkerGeneralLayout.Other);
        _fields = new[] { Personal, Background, Physical, Roles, Status, StatusStorage, Locations, Languages, Other }
            .SelectMany(group => group).ToDictionary(field => field.Column, StringComparer.OrdinalIgnoreCase);
        Load();
    }

    private void Load()
    {
        var record = _database.Read(_workerUid);
        foreach (var field in _fields.Values)
        {
            if (record.WorkerColumnTypes.TryGetValue(field.Column, out var type))
                field.Load(record.Values.TryGetValue(field.Column, out var value) ? value : null, type,
                    record.Options.TryGetValue(field.Column, out var options) ? options : null,
                    record.ReferenceOptions.TryGetValue(field.Column, out var references) ? references : null);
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
                record.Options.TryGetValue(field.Column, out var options) ? options : null);
            _fields.Add(field.Column, field);
        }
        Other = Other.Concat(extra).ToArray();

        // Initialize the dependent hometown dropdown only after the full
        // record has loaded, then listen for changes to Based In.
        _lastBasedInCode = GetBasedInCode();
        RefreshHometownChoices(preserveExisting: true);
        _fields["BasedIn"].PropertyChanged += BasedIn_PropertyChanged;

        GameStatus = StoredStatus("GameStatus", WorkerEditorLookups.GameStatus)
            ?? (FieldFlag("Deceased") || FieldFlag("Dead") ? "Deceased"
                : FieldFlag("LeftTheBusiness") ? "Left the Business" : "Active");
        InRingStatus = StoredStatus("InRingStatus", WorkerEditorLookups.InRingStatus)
            ?? (FieldFlag("Retired") ? "Retired"
                : FieldFlag("NonWrestler") ? "Not a Wrestler" : "Active");
        FameAvailable = _fields["Famous"].Available;
        FameLevel = FameAvailable &&
            int.TryParse(_fields["Famous"].Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var fame)
                && WorkerEditorLookups.Famous.Any(option => option.Code == fame) ? fame : 1;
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

    private int? GetBasedInCode()
    {
        var field = _fields["BasedIn"];
        if (field.SelectedCode is int code) return code;
        if (int.TryParse(field.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out code))
            return code;
        return WorkerEditorLookups.BasedIn.FirstOrDefault(option =>
            option.Label.Equals(field.Text, StringComparison.OrdinalIgnoreCase))?.Code;
    }

    private void BasedIn_PropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is not (nameof(WorkerGeneralField.SelectedCode) or nameof(WorkerGeneralField.Text)))
            return;

        var code = GetBasedInCode();
        if (code == _lastBasedInCode) return;
        _lastBasedInCode = code;
        RefreshHometownChoices(preserveExisting: false);
    }

    private void RefreshHometownChoices(bool preserveExisting)
    {
        var hometown = _fields["Hometown"];
        if (!hometown.Available || !hometown.IsSelection) return;

        var choices = GetBasedInCode() is int region
            ? WorkerEditorLookups.GetHometownsForRegion(region)
            : [];
        // When changing regions, remove a hometown belonging only to the
        // former region. On initial load, keep legacy custom hometowns.
        if (!preserveExisting && !string.IsNullOrWhiteSpace(hometown.Text)
            && !choices.Contains(hometown.Text, StringComparer.OrdinalIgnoreCase))
            hometown.Text = "";
        hometown.UpdateOptions(choices, preserveExisting);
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

    public bool TrySave()
    {
        if (IsSaving) return false;
        IsSaving = true;
        Error = "";
        try
        {
            if (string.IsNullOrWhiteSpace(_fields["Name"].Text))
                throw new ArgumentException("A worker name is required.");
            var writingBiography = !IsExisting || Biography != _originalBiography;
            if (writingBiography) DescriptiveTextRules.Validate(Biography, nameof(Biography));
            var values = _fields.Values.Where(f => f.Available && f.IsDirty).ToDictionary(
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
                    values["GameStatus"] = WorkerEditorLookups.GameStatus
                        .First(option => option.Label == GameStatus).Code!.Value;
            }
            if (!IsExisting || InRingStatus != _originalInRingStatus)
            {
                SetStoredFlag(values, "Retired", InRingStatus == "Retired");
                SetStoredFlag(values, "NonWrestler", InRingStatus == "Not a Wrestler");
                if (_fields["InRingStatus"].Available)
                    values["InRingStatus"] = WorkerEditorLookups.InRingStatus
                        .First(option => option.Label == InRingStatus).Code!.Value;
            }
            if (FameAvailable && (!IsExisting || FameLevel != _originalFameLevel))
                values["Famous"] = FameLevel.ToString(CultureInfo.InvariantCulture);

            if (_pictureColumnExists && PictureName != _originalPictureName)
                values["Picture"] = PictureName;
            _workerUid = _database.Save(_workerUid, values, writingBiography ? Biography : null);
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
