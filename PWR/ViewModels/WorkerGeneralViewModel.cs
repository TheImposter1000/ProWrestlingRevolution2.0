using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Globalization;
using System.IO;
using System.Windows.Media.Imaging;
using PWR.Services;
using PWR.Database;
using PWR.Validation;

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
    private DateTime? _date;
    private IReadOnlyList<string> _options = Array.Empty<string>();
    private string _originalText = "";
    private bool _originalChecked;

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
    public bool IsPlainText => !IsBoolean && !IsDate && !IsNumber && !IsSelection;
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
    public bool IsDirty => IsBoolean ? Checked != _originalChecked : Text != _originalText;
    public WorkerGeneralField(string column, string label, bool boolean = false)
    {
        Column = column;
        Label = label;
        IsBoolean = boolean;
    }

    public void Load(object? value, Type columnType, IReadOnlyList<string>? options = null)
    {
        Available = true;
        IsBoolean = IsBoolean || columnType == typeof(bool);
        IsDate = !IsBoolean && columnType == typeof(DateTime);
        IsSelection = !IsBoolean && !IsDate && SelectionColumns.Contains(Column);
        IsNumber = !IsBoolean && !IsDate && !IsSelection && columnType != typeof(string);
        Options = options ?? Array.Empty<string>();
        if (IsBoolean)
            Checked = value is not null && value is not DBNull && Convert.ToBoolean(value, CultureInfo.InvariantCulture);
        else
            Text = value is null or DBNull ? "" :
                value is DateTime d ? d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) :
                Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        if (IsDate) Date = value is DateTime date ? date : null;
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
    public static IReadOnlyList<(string Column, string Label)> Status { get; } =
    [
        ("User", "User"), ("Regen", "Regen"), ("Active", "Active"),
        ("Dead", "Dead"), ("LeftTheBusiness", "Left Business"),
        ("Deceased", "Deceased"), ("Retired", "Retired"),
        ("NonWrestler", "Nonwrestler"), ("Famous", "Famous")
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
    private readonly Dictionary<string, WorkerGeneralField> _fields;
    private object? _workerUid;
    private string _biography = "";
    private string _pictureName = "";
    private string _error = "";
    private bool _isSaving;
    private bool _pictureColumnExists;
    private string _originalPictureName = "";
    private string _originalBiography = "";

    private static WorkerGeneralField[] Create(IReadOnlyList<(string Column, string Label)> definitions, bool checkboxes = false) =>
        definitions.Select(d => new WorkerGeneralField(d.Column, d.Label, checkboxes)).ToArray();

    public IReadOnlyList<WorkerGeneralField> Personal { get; }
    public IReadOnlyList<WorkerGeneralField> Background { get; }
    public IReadOnlyList<WorkerGeneralField> Physical { get; }
    public IReadOnlyList<WorkerGeneralField> Roles { get; }
    public IReadOnlyList<WorkerGeneralField> Status { get; }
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
        _database = new WorkerGeneralDatabaseService(databasePath);
        _workerUid = workerUid;
        Personal = Create(WorkerGeneralLayout.Personal);
        Background = Create(WorkerGeneralLayout.Background);
        Physical = Create(WorkerGeneralLayout.Physical);
        Roles = Create(WorkerGeneralLayout.Roles, checkboxes: true);
        Status = Create(WorkerGeneralLayout.Status, checkboxes: true);
        Locations = Create(WorkerGeneralLayout.Locations, checkboxes: true);
        Languages = Create(WorkerGeneralLayout.Languages);
        Other = Create(WorkerGeneralLayout.Other);
        _fields = new[] { Personal, Background, Physical, Roles, Status, Locations, Languages, Other }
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
                    record.Options.TryGetValue(field.Column, out var options) ? options : null);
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
        _pictureColumnExists = record.WorkerColumnTypes.ContainsKey("Picture");
        PictureName = record.Values.TryGetValue("Picture", out var picture) && picture is not DBNull
            ? Convert.ToString(picture, CultureInfo.InvariantCulture) ?? "" : "";
        Biography = record.Biography;
        _originalBiography = Biography;
        _originalPictureName = PictureName;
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
