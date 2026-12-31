using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using PWR.Database;
using PWR.Editor;
using PWR.Services;
using PWR.Validation;

namespace PWR.ViewModels;

public static class CompanyGeneralLayout
{
    public static IReadOnlyList<(string Column, string Label)> Identity { get; } =
    [
        ("Name", "Name"),
        ("Initals", "Initials"),
        ("Banner", "Banner"),
        ("URL", "URL")
    ];

    public static IReadOnlyList<(string Column, string Label)> DatesAndLocation { get; } =
    [
        ("CompanyOpens", "Opens"),
        ("CompanyClosed", "Closed"),
        ("CompanyNotBefore", "Not Before"),
        ("CompanyNotAfter", "Not After"),
        ("Based_In", "Location"),
        ("HomeArena", "Home Arena")
    ];

    public static IReadOnlyList<(string Column, string Label)> FinancesAndPolicies { get; } =
    [
        ("Money", "Money"),
        ("Prestige", "Prestige"),
        ("Momentum", "Momentum"),
        ("FanLoyalty", "Fan Loyalty"),
        ("LimitSize", "Limit Size"),
        ("DrugPolicy", "Drug Policy"),
        ("CompanyLoyalty", "Company Loyalty"),
        ("Mediagroup", "Media Group"),
        ("Alliance", "Alliance")
    ];

    public static IReadOnlyList<(string Column, string Label)> LeadershipAndCommentary { get; } =
    [
        ("TheFace", "Figurehead"),
        ("TheFaceLength", "Figurehead Length"),
        ("Heir", "Heir"),
        ("HeirLength", "Heir Length"),
        ("CommentaryTeam1", "Commentary 1"),
        ("CommentaryTeam2", "Commentary 2"),
        ("CommentaryTeam3", "Commentary 3")
    ];

    public static IReadOnlyList<(string Column, string Label)> ShowStructureAndSystems { get; } =
    [
        ("FixBelts", "Fix Belts"),
        ("TVFirst", "TV First"),
        ("TVAsc", "TV Ascending"),
        ("EventAsc", "Event Ascending"),
        ("YoungLion", "Young Lion System"),
        ("HQ", "Has HQ"),
        ("HOF", "Has Hall of Fame")
    ];
}

public sealed class CompanyGeneralViewModel : ViewModelBase
{
    private readonly CompanyGeneralDatabaseService _database;
    private readonly Action _back;
    private readonly Action _saved;
    private readonly Dictionary<string, WorkerGeneralField> _companyFields;
    private readonly Dictionary<string, WorkerGeneralField> _backstageFields;

    private object? _fedUid;
    private string _biography = "";
    private string _originalBiography = "";
    private string _biographyCount = $"0 / {DescriptiveTextRules.MaxCharacters:N0}";
    private string _logoName = "";
    private string _originalLogoName = "";
    private BitmapSource? _logoImage;
    private string _backdropName = "";
    private string _originalBackdropName = "";
    private BitmapSource? _backdropImage;
    private bool _logoColumnExists;
    private bool _backdropColumnExists;
    private string _error = "";
    private bool _isSaving;
    private bool _syncingBackstageConflict;

    public ICommand BackCommand { get; }
    public ICommand SaveCommand { get; }
    public Action<string>? NavigateSection { get; set; }
    public IReadOnlyList<WorkerEditorNavigationItem> Navigation { get; }

    public IReadOnlyList<WorkerGeneralField> Identity { get; }
    public IReadOnlyList<WorkerGeneralField> DatesAndLocation { get; }
    public IReadOnlyList<WorkerGeneralField> FinancesAndPolicies { get; }
    public IReadOnlyList<WorkerGeneralField> LeadershipAndCommentary { get; }
    public IReadOnlyList<WorkerGeneralField> ShowStructureAndSystems { get; }
    public IReadOnlyList<WorkerGeneralField> BackstageRules { get; }

    public bool IsExisting => _fedUid is not null;
    public object? CompanyUid => _fedUid;
    public bool LogoColumnExists => _logoColumnExists;
    public bool BackdropColumnExists => _backdropColumnExists;
    public string Caption => IsExisting ? "EDIT COMPANY" : "NEW COMPANY";

    public bool HasFigurehead => HasSelectedWorker("TheFace");
    public bool HasHeir => HasSelectedWorker("Heir");

    public string Error { get => _error; private set => Set(ref _error, value); }
    public bool IsSaving { get => _isSaving; private set => Set(ref _isSaving, value); }

    public string Biography
    {
        get => _biography;
        set
        {
            if (Set(ref _biography, value))
                Set(ref _biographyCount,
                    $"{DescriptiveTextRules.CharacterCount(value):N0} / {DescriptiveTextRules.MaxCharacters:N0}",
                    nameof(BiographyCount));
        }
    }

    public string BiographyCount => _biographyCount;

    public BitmapSource? LogoImage { get => _logoImage; private set => Set(ref _logoImage, value); }

    public string LogoName
    {
        get => _logoName;
        set
        {
            if (!Set(ref _logoName, value) && LogoImage is not null) return;
            LogoImage = LoadPicture("Logos", value);
        }
    }

    public BitmapSource? BackdropImage { get => _backdropImage; private set => Set(ref _backdropImage, value); }

    public string BackdropName
    {
        get => _backdropName;
        set
        {
            if (!Set(ref _backdropName, value) && BackdropImage is not null) return;
            BackdropImage = LoadPicture("Logo_Backdrops", value);
        }
    }

    public WorkerGeneralField BannerField => _companyFields["Banner"];

    private readonly PicturePack _pictures;
    public PicturePack Pictures => _pictures;

    public CompanyGeneralViewModel(string databasePath, object? companyUid, Action back, Action saved)
    {
        _pictures = PicturePack.ForDatabase(databasePath);
        _back = back;
        _saved = saved;
        BackCommand = new RelayCommand(() => _back());
        SaveCommand = new RelayCommand(() => { if (TrySave()) _saved(); });

        Navigation = CompanySectionCatalog.Sections
            .Select(section => new WorkerEditorNavigationItem(
                section.Key, section.Label,
                new RelayCommand(() =>
                {
                    if (IsExisting) NavigateSection?.Invoke(section.Key);
                })))
            .ToArray();

        _database = new CompanyGeneralDatabaseService(databasePath);
        _fedUid = companyUid;

        Identity = Create(CompanyGeneralLayout.Identity);
        DatesAndLocation = Create(CompanyGeneralLayout.DatesAndLocation);
        FinancesAndPolicies = Create(CompanyGeneralLayout.FinancesAndPolicies);
        LeadershipAndCommentary = Create(CompanyGeneralLayout.LeadershipAndCommentary);
        ShowStructureAndSystems = Create(CompanyGeneralLayout.ShowStructureAndSystems, checkboxes: true);
        BackstageRules = Create(DatabaseClassificationCatalog.CompanyGeneral.BackstageRules, checkboxes: true);

        _companyFields = new[]
            {
                Identity, DatesAndLocation, FinancesAndPolicies,
                LeadershipAndCommentary, ShowStructureAndSystems
            }
            .SelectMany(group => group)
            .ToDictionary(field => field.Column, StringComparer.OrdinalIgnoreCase);

        _backstageFields = BackstageRules
            .ToDictionary(field => field.Column, StringComparer.OrdinalIgnoreCase);

        HookBackstageMutualExclusion();
        HookLeadershipLengthVisibility();
        Load();
    }

    private static WorkerGeneralField[] Create(
        IReadOnlyList<(string Column, string Label)> definitions,
        bool checkboxes = false) =>
        definitions.Select(d => new WorkerGeneralField(d.Column, d.Label, checkboxes)).ToArray();

    private bool HasSelectedWorker(string column)
    {
        if (!_companyFields.TryGetValue(column, out var field) || !field.Available)
            return false;

        if (field.IsCodedSelection)
            return field.SelectedCode is int code && code > 0;

        return int.TryParse(field.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            && parsed > 0;
    }

    private void HookLeadershipLengthVisibility()
    {
        HookWorkerLengthPair("TheFace", "TheFaceLength", nameof(HasFigurehead));
        HookWorkerLengthPair("Heir", "HeirLength", nameof(HasHeir));
    }

    private void HookWorkerLengthPair(string workerColumn, string lengthColumn, string visibilityProperty)
    {
        if (!_companyFields.TryGetValue(workerColumn, out var workerField)) return;
        workerField.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is not (nameof(WorkerGeneralField.SelectedCode) or nameof(WorkerGeneralField.Text)))
                return;

            var hasWorker = HasSelectedWorker(workerColumn);
            if (!hasWorker && _companyFields.TryGetValue(lengthColumn, out var lengthField) && lengthField.Available)
            {
                if (lengthField.IsCodedSelection)
                    lengthField.SelectedCode = 0;
                else
                    lengthField.Text = "0";
            }

            OnPropertyChanged(visibilityProperty);
        };
    }

    private void HookBackstageMutualExclusion()
    {
        if (_backstageFields.TryGetValue("BackstageDrugs", out var noDrugs)
            && _backstageFields.TryGetValue("BackstageDirtyDoctors", out var dirtyDoctor))
        {
            noDrugs.PropertyChanged += (_, e) =>
            {
                if (_syncingBackstageConflict || e.PropertyName != nameof(WorkerGeneralField.Checked)) return;
                if (noDrugs.Checked && dirtyDoctor.Checked)
                {
                    _syncingBackstageConflict = true;
                    dirtyDoctor.Checked = false;
                    _syncingBackstageConflict = false;
                }
            };
            dirtyDoctor.PropertyChanged += (_, e) =>
            {
                if (_syncingBackstageConflict || e.PropertyName != nameof(WorkerGeneralField.Checked)) return;
                if (dirtyDoctor.Checked && noDrugs.Checked)
                {
                    _syncingBackstageConflict = true;
                    noDrugs.Checked = false;
                    _syncingBackstageConflict = false;
                }
            };
        }
    }

    private BitmapSource? LoadPicture(string subfolder, string? fileName) => _pictures.Load(fileName, subfolder);

    public void RefreshContractedWorkers()
    {
        var options = _database.ReadContractedWorkers(_fedUid);
        foreach (var column in new[] { "TheFace", "Heir", "CommentaryTeam1", "CommentaryTeam2", "CommentaryTeam3" })
            if (_companyFields.TryGetValue(column,out var field) && field.Available)
                field.UpdateCodeOptions(options,preserveCurrent:true);
    }

    private void Load()
    {
        var record = _database.Read(_fedUid);

        foreach (var field in _companyFields.Values)
        {
            if (!record.CompanyColumnTypes.TryGetValue(field.Column, out var type)) continue;

            object? value = record.Values.TryGetValue(field.Column, out var existing) ? existing : null;
            if (!IsExisting && value is null or DBNull)
            {
                value = field.Column switch
                {
                    "Based_In" => 9,
                    "LimitSize" => 0,
                    "DrugPolicy" => 0,
                    "CompanyLoyalty" => 0,
                    "Prestige" => 50,
                    "Momentum" => 50,
                    "FanLoyalty" => 50,
                    "Money" => 0m,
                    "TheFaceLength" => 0,
                    "HeirLength" => 0,
                    _ => null
                };
            }

            IReadOnlyList<WorkerOption>? codedOptions = null;
            if (DatabaseClassificationCatalog.CompanyGeneral.ByDatabaseField.TryGetValue(field.Column, out var lookup))
                codedOptions = lookup;
            else if (record.ReferenceOptions.TryGetValue(field.Column, out var refs))
                codedOptions = refs;

            field.Load(value, type, options: null, codedOptions: codedOptions, applyDefaults: false);
        }

        foreach (var field in BackstageRules)
        {
            if (!record.BackstageColumnTypes.TryGetValue(field.Column, out var btype)) continue;
            object? value = record.BackstageValues.TryGetValue(field.Column, out var existing) ? existing : false;
            field.Load(value, btype, applyDefaults: false);
        }

        _logoColumnExists = record.CompanyColumnTypes.ContainsKey("Logo");
        LogoName = record.Values.TryGetValue("Logo", out var logo) && logo is not DBNull
            ? Convert.ToString(logo, CultureInfo.InvariantCulture) ?? ""
            : "";
        _originalLogoName = LogoName;

        _backdropColumnExists = record.CompanyColumnTypes.ContainsKey("Backdrop");
        BackdropName = record.Values.TryGetValue("Backdrop", out var backdrop) && backdrop is not DBNull
            ? Convert.ToString(backdrop, CultureInfo.InvariantCulture) ?? ""
            : "";
        _originalBackdropName = BackdropName;

        Biography = record.Biography;
        _originalBiography = Biography;

        OnPropertyChanged(nameof(HasFigurehead));
        OnPropertyChanged(nameof(HasHeir));
    }

    private void ValidateByteRating(string column, int min, int max)
    {
        if (!_companyFields.TryGetValue(column, out var field) || !field.Available) return;
        if (string.IsNullOrWhiteSpace(field.Text)) return;
        if (!int.TryParse(field.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var num)
            || num < min || num > max)
            throw new ArgumentException($"{field.Label} must be a whole number between {min} and {max}.");
    }

    public bool TrySave()
    {
        if (IsSaving) return false;
        IsSaving = true;
        Error = "";
        try
        {
            if (string.IsNullOrWhiteSpace(_companyFields["Name"].Text))
                throw new ArgumentException("A company name is required.");

            ValidateByteRating("Prestige", 0, 100);
            ValidateByteRating("Momentum", 0, 100);
            ValidateByteRating("FanLoyalty", 0, 100);

            var writingBiography = !IsExisting || Biography != _originalBiography;
            if (writingBiography)
                DescriptiveTextRules.Validate(Biography, nameof(Biography));

            var values = _companyFields.Values
                .Where(f => f.Available && (f.IsDirty || (!IsExisting && (f.IsBoolean || !string.IsNullOrWhiteSpace(f.Text)))))
                .ToDictionary(
                    f => f.Column,
                    f => f.IsBoolean ? (object)f.Checked : f.Text,
                    StringComparer.OrdinalIgnoreCase);

            if (_logoColumnExists && (!IsExisting || LogoName != _originalLogoName))
                values["Logo"] = LogoName;
            if (_backdropColumnExists && (!IsExisting || BackdropName != _originalBackdropName))
                values["Backdrop"] = BackdropName;

            var backstageValues = BackstageRules
                .Where(f => f.Available && (!IsExisting || f.IsDirty))
                .ToDictionary(
                    f => f.Column,
                    f => (object)f.Checked,
                    StringComparer.OrdinalIgnoreCase);

            _fedUid = _database.Save(_fedUid, values, writingBiography ? Biography : null, backstageValues);
            return true;
        }
        catch (Exception ex)
        {
            Error = ex.Message;
            return false;
        }
        finally
        {
            IsSaving = false;
        }
    }
}