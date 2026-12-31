using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Globalization;
using System.ComponentModel;
using System.IO;
using System.Windows.Media.Imaging;
using PWR.Services;
using PWR.Views;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using PWR.Database;
using PWR.Editor;
using PWR.Gameplay.Attributes;

namespace PWR.ViewModels;

public sealed record WorkerEditorNavigationItem(string Key, string Label, ICommand Command);

/// <summary>
/// An editable worker subpage. Fields are backed by the exact available Access
/// columns and the original PWR coded worker choices. No database migration
/// or fabricated record is performed when the selected MDB lacks a table.
/// </summary>
public sealed class WorkerSectionViewModel : ViewModelBase
{
    private readonly WorkerSectionDatabaseService _database;
    private readonly string _databasePath;
    private readonly object _workerUid;
    private readonly bool _companyMode;
    private readonly Action _back;
    private WorkerSectionData _schema;
    private IReadOnlyList<WorkerSectionRow> _records = [];
    private WorkerSectionRow? _selectedRecord;
    private IReadOnlyList<WorkerGeneralField> _fields = [];
    private string _status = "";
    private bool _available;
    private bool _reloading;
    private bool _contractEditorOpen;
    private bool _soloContractMode;
    private bool _historyEditorOpen;
    public bool HistoryEditorOpen
    {
        get => _historyEditorOpen;
        private set => Set(ref _historyEditorOpen, value);
    }
    public ICommand HistoryOpenCommand { get; }
    public ICommand HistoryNewCommand { get; }
    public ICommand HistorySelectionCommand { get; }
    private bool _alterEgoEditorOpen;
    private bool _soloAlterEgoMode;
    public bool AlterEgoEditorOpen
    {
        get => _alterEgoEditorOpen;
        private set => Set(ref _alterEgoEditorOpen, value);
    }
    public ICommand AlterEgoOpenCommand { get; }
    public ICommand AlterEgoNewCommand { get; }
    public ICommand AlterEgoSelectionCommand { get; }
    public ICommand AutoNameHistoryCommand { get; }
    private WorkerContractListItem? _selectedContract;
    private WorkerGeneralField? _employerField;
    private WorkerGeneralField? _divisionField;
    private WorkerGeneralField? _brandField;
    private string _contractCompanyName = "No company selected";
    private BitmapSource? _contractCompanyLogo;
    private BitmapSource? _contractWorkerPortrait;
    private WorkerGeneralRecord? _contractWorkerGeneral;
    private WorkerGeneralField? _contractPictureField;
    public bool CanPickContractPicture => _contractPictureField is { Available: true, IsPlainText: true };
    public BitmapSource? ContractWorkerPortrait
    {
        get => _contractWorkerPortrait;
        private set => Set(ref _contractWorkerPortrait, value);
    }

    private IReadOnlyList<WorkerOption> _employeeOptions = [];
    private int? _selectedEmployeeUid;
    private int? _initialEmployeeUid;
    public bool IsCompanyMode => _companyMode;
    public bool ShowCompanySizeActions =>
        _companyMode && Section.Key.Equals("popularity", StringComparison.OrdinalIgnoreCase);
    public ICommand ViewSizeCriteriaCommand { get; }
    public ICommand CalculateSizeCommand { get; }
    public bool CanChangeEmployee => _companyMode && SelectedRecord is null;
    public bool CanChangeEmployer => (!_companyMode || _soloContractMode) && SelectedRecord is null;
    public string ContractSelectionColumnHeader => _companyMode ? "WORKER" : "COMPANY";
    public string NavigationButtonLabel => _companyMode ? "COMPANY SECTIONS" : "WORKER SECTIONS";
    public IReadOnlyList<WorkerOption> EmployeeOptions
    {
        get => _employeeOptions;
        private set => Set(ref _employeeOptions, value);
    }
    public int? SelectedEmployeeUid
    {
        get => _selectedEmployeeUid;
        set
        {
            if (!Set(ref _selectedEmployeeUid, value)) return;
            if (!_reloading && _companyMode
                && Section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase))
            {
                LoadContractWorkerIdentity(value);
                if (SelectedRecord is null)
                    ApplySelectedWorkerSharedFields();
                RefreshContractWorkerPortrait();
                OnPropertyChanged(nameof(IsDirty));
            }
        }
    }

    public WorkerSectionDefinition Section { get; }
    public object WorkerUid => _workerUid;
    public string Header => Section.Label.ToUpperInvariant();
    public string Description => Section.Description;
    public bool MultipleRecords => Section.MultipleRecords;
    public bool IsBusinessSkills => Section.Key == "business";
    public bool IsHistorySection => Section.Key is "jobhistory" or "businesshistory";
    public bool IsAlterEgos => Section.Key == "alteregos";
    private string EditorTitle => _companyMode ? "Company Editor" : "Worker Editor";
    private static bool IsBookerColumn(string name) =>
        name.Contains("Booker", StringComparison.OrdinalIgnoreCase)
        || name.Contains("Booking", StringComparison.OrdinalIgnoreCase)
        || name.Equals("HiringPreference", StringComparison.OrdinalIgnoreCase)
        || name.Equals("FiringPreference", StringComparison.OrdinalIgnoreCase)
        || name.Equals("TitleReigns", StringComparison.OrdinalIgnoreCase);

    // Always display every editable Access column, even when an installed
    // database has columns that are not part of the approved dropdown catalog.
    public IReadOnlyList<WorkerGeneralField> BusinessOwnerFields =>
        Fields.Where(item => !IsBookerColumn(item.Column)).ToArray();
    public IReadOnlyList<WorkerGeneralField> BusinessBookerFields =>
        Fields.Where(item => IsBookerColumn(item.Column)).ToArray();

    private static bool IsAlterEgoIdentityColumn(string name) =>
        name.Equals("RecordName", StringComparison.OrdinalIgnoreCase)
        || name.Equals("Name", StringComparison.OrdinalIgnoreCase)
        || name.Equals("AltName", StringComparison.OrdinalIgnoreCase)
        || name.Equals("ShortName", StringComparison.OrdinalIgnoreCase)
        || name.Equals("Picture", StringComparison.OrdinalIgnoreCase);

    // Named, stable slots preserve the editor's existing design-time bindings
    // without assuming that Access columns arrive in a particular order.
    // An absent database column is a disabled visual placeholder, never saved.
    private WorkerGeneralField AlterEgoField(string column, string? alternative = null) =>
        Fields.FirstOrDefault(item =>
            item.Column.Equals(column, StringComparison.OrdinalIgnoreCase)
            || (alternative is not null
                && item.Column.Equals(alternative, StringComparison.OrdinalIgnoreCase)))
        ?? new WorkerGeneralField(column, Label(column));

    public IReadOnlyList<WorkerGeneralField> AlterEgoIdentityFields =>
    [
        AlterEgoField("RecordName"),
        AlterEgoField("Name", "AltName"),
        AlterEgoField("ShortName")
    ];
    public IReadOnlyList<WorkerGeneralField> AlterEgoSettingsFields =>
    [
        AlterEgoField("CompanyRestriction"),
        AlterEgoField("Company"),
        AlterEgoField("Usage"),
        AlterEgoField("Moveset", "MoveSet"),
        AlterEgoField("Gimmick"),
        AlterEgoField("GimmickBasis"),
        AlterEgoField("Mask"),
        AlterEgoField("MinAgeToUse"),
        AlterEgoField("MaxAgeToUse"),
        AlterEgoField("Biography")
    ];

    public WorkerGeneralField AlterEgoCompanyField =>
        Fields.FirstOrDefault(item =>
            !item.Column.Equals("CompanyRestriction", StringComparison.OrdinalIgnoreCase)
            && (item.Column.Equals("Company", StringComparison.OrdinalIgnoreCase)
                || item.Column.Equals("CompanyUID", StringComparison.OrdinalIgnoreCase)
                || item.Column.Equals("Employer", StringComparison.OrdinalIgnoreCase)
                || item.Column.Equals("EmployerUID", StringComparison.OrdinalIgnoreCase)
                || item.Column.Equals("Promotion", StringComparison.OrdinalIgnoreCase)
                || item.Column.Equals("PromotionUID", StringComparison.OrdinalIgnoreCase)
                || item.Column.Equals("Fed", StringComparison.OrdinalIgnoreCase)
                || item.Column.Equals("FedUID", StringComparison.OrdinalIgnoreCase)
                || item.Column.Contains("Company", StringComparison.OrdinalIgnoreCase)
                || item.Column.Contains("Employer", StringComparison.OrdinalIgnoreCase)
                || item.Column.Contains("Promotion", StringComparison.OrdinalIgnoreCase)))
        ?? new WorkerGeneralField("Company", "Company");
    private WorkerGeneralField? _alterEgoPictureField;
    private BitmapSource? _alterEgoPortrait;
    public BitmapSource? AlterEgoPortrait
    {
        get => _alterEgoPortrait;
        private set => Set(ref _alterEgoPortrait, value);
    }

    private void ChooseAlterEgoPortrait()
    {
        if (Section.Key != "alteregos") return;
        if (!Available)
        {
            MessageBox.Show(Status, "Alter Ego Portrait",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (_alterEgoPictureField is null)
        {
            Status = "The selected tblAlternative database has no editable Picture field. "
                + "A portrait cannot be saved until the actual database schema supports it.";
            MessageBox.Show(Status, "Alter Ego Portrait",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            var (confirmed, fileName) = PwrPicturePickerWindow.ShowPicker(
                "People", _alterEgoPictureField.Text, _pictures.Name);
            if (!confirmed) return;
            _alterEgoPictureField.Text = fileName ?? string.Empty;
            // Refresh immediately, even before Save. A saved record is still required
            // to persist the portrait filename in the selected Access database.
            LoadAlterEgoPortrait();
            Status = string.IsNullOrEmpty(_alterEgoPictureField.Text)
                ? "Alter ego portrait cleared. Save to store the change."
                : "Alter ego portrait selected. Save to store the filename in the selected database.";
        }
        catch (Exception ex)
        {
            Status = "Portrait selection failed: " + ex.Message;
            MessageBox.Show(Status, "Alter Ego Portrait",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void AlterEgoPictureChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(WorkerGeneralField.Text))
            LoadAlterEgoPortrait();
    }

    private void LoadAlterEgoPortrait()
    {
        AlterEgoPortrait = null;
        if (Section.Key != "alteregos" || _alterEgoPictureField is null
            || string.IsNullOrWhiteSpace(_alterEgoPictureField.Text))
            return;
        var name = Path.GetFileName(_alterEgoPictureField.Text);
        if (string.IsNullOrWhiteSpace(name)) return;
        var path = _pictures.Resolve(name, "People");
        if (!File.Exists(path)) return;
        try
        {
            using var input = File.OpenRead(path);
            var image = BitmapFrame.Create(input,
                BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            image.Freeze();
            AlterEgoPortrait = image;
        }
        catch (Exception) { /* A missing/invalid portrait never blocks editing. */ }
    }

    public bool Available { get => _available; private set => Set(ref _available, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }
    public IReadOnlyList<WorkerSectionRow> Records
    {
        get => _records;
        private set
        {
            if (Set(ref _records, value))
                OnPropertyChanged(nameof(ContractOptions));
        }
    }
    public IReadOnlyList<WorkerContractListItem> ContractOptions =>
        WorkerContractPresentation.Selection(
            Records,
            _schema.ReferenceOptions.TryGetValue("Employer", out var employers) ? employers : null,
            companyMode: _companyMode,
            employees: _schema.ReferenceOptions.TryGetValue("Employee", out var employees) ? employees : null);
    public string ContractCompanyName
    {
        get => _contractCompanyName;
        private set => Set(ref _contractCompanyName, value);
    }
    public BitmapSource? ContractCompanyLogo
    {
        get => _contractCompanyLogo;
        private set => Set(ref _contractCompanyLogo, value);
    }
    public IReadOnlyList<WorkerGeneralField> ContractUnmappedFields =>
        WorkerContractPresentation.UnmappedColumns(Fields)
            .Select(column => Fields.First(entry =>
                entry.Column.Equals(column, StringComparison.OrdinalIgnoreCase)))
            .ToArray();
    public bool HasUnmappedContractFields => ContractUnmappedFields.Count > 0;
    public string ContractSchemaNotice => HasUnmappedContractFields
        ? "Additional database columns: " +
            string.Join(", ", ContractUnmappedFields.Select(entry => entry.Column))
        : "";
    public WorkerContractListItem? SelectedContract
    {
        get => _selectedContract;
        set => Set(ref _selectedContract, value);
    }
    public bool ContractEditorOpen
    {
        get => _contractEditorOpen;
        private set => Set(ref _contractEditorOpen, value);
    }
    public IReadOnlyList<WorkerContractPanel> ContractPanels =>
        WorkerContractPresentation.Panels(Fields);
    public WorkerSectionRow? SelectedRecord
    {
        get => _selectedRecord;
        set
        {
            if (!_reloading && !Equals(_selectedRecord, value)
                && Section.Key != "attributes" && Fields.Any(item => item.IsDirty) && !AllowDiscardCurrentRecord())
            {
                OnPropertyChanged(nameof(SelectedRecord));
                return;
            }
            if (!_reloading && Section.Key == "attributes") CaptureAttributeFlags();
            if (Set(ref _selectedRecord, value))
            {
                if (!_reloading && StagesRecordDeletes && value is not null)
                    _creatingNewRecord = false;
                Populate(value);
                OnPropertyChanged(nameof(CurrentAttributeDescription));
            }
        }
    }
    public IReadOnlyList<WorkerGeneralField> Fields
    {
        get => _fields;
        private set
        {
            if (!Set(ref _fields, value)) return;
            if (_employerField is not null)
                _employerField.PropertyChanged -= EmployerChanged;
            _employerField = value.FirstOrDefault(entry =>
                entry.Column.Equals("Employer", StringComparison.OrdinalIgnoreCase));
            _divisionField = value.FirstOrDefault(entry =>
                entry.Column.Equals("Division", StringComparison.OrdinalIgnoreCase));
            _brandField = value.FirstOrDefault(entry =>
                entry.Column.Equals("Brand", StringComparison.OrdinalIgnoreCase));
            if (_employerField is not null)
                _employerField.PropertyChanged += EmployerChanged;
            UpdateContractCompany();
            if (_alterEgoPictureField is not null)
                _alterEgoPictureField.PropertyChanged -= AlterEgoPictureChanged;
            _alterEgoPictureField = Section.Key == "alteregos"
                ? value.FirstOrDefault(item =>
                    item.Column.Equals("Picture", StringComparison.OrdinalIgnoreCase))
                : null;
            if (_alterEgoPictureField is not null)
                _alterEgoPictureField.PropertyChanged += AlterEgoPictureChanged;
            LoadAlterEgoPortrait();
            if (_contractPictureField is not null)
                _contractPictureField.PropertyChanged -= ContractPictureChanged;
            _contractPictureField = Section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase)
                ? value.FirstOrDefault(item => item.Column.Equals("Picture", StringComparison.OrdinalIgnoreCase))
                : null;
            if (_contractPictureField is not null)
                _contractPictureField.PropertyChanged += ContractPictureChanged;
            OnPropertyChanged(nameof(CanPickContractPicture));
            if (Section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase))
                RefreshContractWorkerPortrait();
            OnPropertyChanged(nameof(BusinessOwnerFields));
            OnPropertyChanged(nameof(BusinessBookerFields));
            OnPropertyChanged(nameof(AlterEgoIdentityFields));
            OnPropertyChanged(nameof(AlterEgoSettingsFields));
            OnPropertyChanged(nameof(FieldMap));
            OnPropertyChanged(nameof(AlterEgoCompanyField));
            OnPropertyChanged(nameof(ContractPanels));
            OnPropertyChanged(nameof(ContractUnmappedFields));
            OnPropertyChanged(nameof(HasUnmappedContractFields));
            OnPropertyChanged(nameof(ContractSchemaNotice));
        }
    }
    private void EmployerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(WorkerGeneralField.SelectedCode)
            or nameof(WorkerGeneralField.Text))
        {
            UpdateContractCompany();
            UpdateContractDivisions();
            UpdateContractBrands();
        }
    }

    private IReadOnlyList<WorkerOption> DivisionsForEmployer(int? employerCode) =>
        employerCode is int id
        && _schema.EmployerDivisions.TryGetValue(id, out var divisions)
        && divisions.Count > 0
            ? divisions
            : WorkerContractPresentation.DefaultDivisionOptions;

    private IReadOnlyList<WorkerOption> BrandsForEmployer(int? employerCode) =>
        employerCode is int id
        && _schema.EmployerBrands.TryGetValue(id, out var brands)
        && brands.Count > 0
            ? brands
            : WorkerContractPresentation.DefaultBrandOptions;

    private void UpdateContractDivisions()
    {
        if (!Section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase)
            || _divisionField is null) return;
        var employerCode = _employerField?.SelectedCode;
        if (employerCode is null && _employerField is not null
            && int.TryParse(_employerField.Text, NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var parsedEmployer))
            employerCode = parsedEmployer;
        var divisions = DivisionsForEmployer(employerCode);
        var currentCode = _divisionField.SelectedCode;
        if (currentCode is null && int.TryParse(_divisionField.Text,
                NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedDivision))
            currentCode = parsedDivision;
        var columnType = _schema.Columns
            .FirstOrDefault(c => c.Name.Equals("Division", StringComparison.OrdinalIgnoreCase))?.Type
            ?? typeof(byte);
        var validCode = currentCode is int code && divisions.Any(option => option.Code == code)
            ? code : 0;
        _divisionField.Load(currentCode ?? 0, columnType, codedOptions: divisions, applyDefaults: false);
        if (validCode != (currentCode ?? 0))
            _divisionField.SelectedCode = validCode;
    }

    private void UpdateContractBrands()
    {
        if (!Section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase)
            || _brandField is null) return;
        var employerCode = _employerField?.SelectedCode;
        if (employerCode is null && _employerField is not null
            && int.TryParse(_employerField.Text, NumberStyles.Integer,
                CultureInfo.InvariantCulture, out var parsedEmployer))
            employerCode = parsedEmployer;
        var brands = BrandsForEmployer(employerCode);
        var currentCode = _brandField.SelectedCode;
        if (currentCode is null && int.TryParse(_brandField.Text,
                NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedBrand))
            currentCode = parsedBrand;
        var columnType = _schema.Columns
            .FirstOrDefault(c => c.Name.Equals("Brand", StringComparison.OrdinalIgnoreCase))?.Type
            ?? typeof(int);
        var validCode = currentCode is int code && brands.Any(option => option.Code == code)
            ? code : 0;
        _brandField.Load(currentCode ?? 0, columnType, codedOptions: brands, applyDefaults: false);
        if (validCode != (currentCode ?? 0))
            _brandField.SelectedCode = validCode;
    }

    private int? ActiveCompanyCode =>
        int.TryParse(Convert.ToString(_workerUid, CultureInfo.InvariantCulture),
            NumberStyles.Integer, CultureInfo.InvariantCulture, out var id)
            ? id : null;

    private static int? ParseContractEmployeeUid(WorkerSectionRow? record)
    {
        if (record is null) return null;
        foreach (var name in new[] { "Employee", "WorkerUID", "WorkerID", "WorkerId" })
        {
            if (record.Values.TryGetValue(name, out var raw) && raw is not null
                && int.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture),
                    NumberStyles.Integer, CultureInfo.InvariantCulture, out var uid))
                return uid;
        }
        return null;
    }

    private void LoadContractWorkerIdentity(int? employeeUid)
    {
        _contractWorkerGeneral = null;
        if (employeeUid is int uid)
        {
            try
            {
                _contractWorkerGeneral = new WorkerGeneralDatabaseService(_databasePath).Read(uid);
            }
            catch (Exception) { /* Missing worker record must not block contract editing. */ }
        }
        RefreshContractWorkerPortrait();
    }

    private void ContractPictureChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WorkerGeneralField.Text))
            RefreshContractWorkerPortrait();
    }

    private void RefreshContractWorkerPortrait()
    {
        // Use the contract-specific picture whenever its schema supports one.
        // A cleared picture remains empty; older schemas without Picture are read-only.
        var filename = _contractPictureField?.Text;
        if (_contractPictureField is null &&
            _contractWorkerGeneral?.Values.TryGetValue("Picture", out var rawPicture) == true)
            filename = Convert.ToString(rawPicture, CultureInfo.CurrentCulture);
        ContractWorkerPortrait = _pictures.Load(filename, "People");
    }

    public void ChooseContractPicture()
    {
        if (!Available || !CanPickContractPicture || _contractPictureField is not { } field)
            return;

        var (confirmed, fileName) = PwrPicturePickerWindow.ShowPicker("People", field.Text, _pictures.Name);
        if (!confirmed) return;
        field.Text = fileName ?? string.Empty;
        RefreshContractWorkerPortrait();
        Status = string.IsNullOrEmpty(field.Text)
            ? "Contract picture cleared. Save to store the change."
            : "Contract picture selected. Save to store the change.";
    }

    private void ApplySelectedWorkerSharedFields()
    {
        if (!_companyMode || !Section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase)
            || SelectedRecord is not null)
            return;
        var columnLookup = _schema.Columns.ToDictionary(c => c.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var field in Fields)
        {
            if (field.IsDirty) continue;
            if (!SharedContractColumns.ContainsKey(field.Column)
                && !field.Column.Equals("Biography", StringComparison.OrdinalIgnoreCase)
                && !field.Column.Equals("Gimmick", StringComparison.OrdinalIgnoreCase)
                && !field.Column.Equals("GimmickBasis", StringComparison.OrdinalIgnoreCase))
                continue;
            if (!columnLookup.TryGetValue(field.Column, out var column)) continue;
            var shared = SharedContractValue(field.Column);
            var coded = _schema.ReferenceOptions.TryGetValue(column.Name, out var references)
                ? references : ApprovedOptions(Section.Table, column.Name);
            object? value = shared;
            if (value is null or DBNull)
            {
                if (column.Name.Equals("Wrestler", StringComparison.OrdinalIgnoreCase))
                    value = true;
                else if (column.Name.Equals("Moveset", StringComparison.OrdinalIgnoreCase))
                    value = 0;
                else if (WorkerContractPresentation.CodedOptions.ContainsKey(column.Name)
                    && coded is { Count: > 0 })
                    value = coded[0].Code;
                else if (column.Type != typeof(string)
                    && column.Type != typeof(DateTime)
                    && column.Type != typeof(bool)
                    && !_schema.ReferenceOptions.ContainsKey(column.Name))
                    value = 0;
            }
            field.Load(value, column.Type, codedOptions: coded, applyDefaults: false);
        }
    }

    private void LoadContractEmployee()
    {
        if (!Section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase))
            return;

        if (_companyMode)
        {
            EmployeeOptions = _schema.ReferenceOptions.TryGetValue("Employee", out var workers)
                ? workers : [];
            return;
        }

        // Shared identity is read from Worker General, not from a contract
        // employer, company logo, or a potentially empty tblContract record.
        var uid = Convert.ToInt32(_workerUid, CultureInfo.InvariantCulture);
        LoadContractWorkerIdentity(uid);
        var name = _contractWorkerGeneral is not null
            && _contractWorkerGeneral.Values.TryGetValue("Name", out var rawName)
            ? Convert.ToString(rawName, CultureInfo.CurrentCulture) : null;
        EmployeeOptions = [new WorkerOption(uid, string.IsNullOrWhiteSpace(name)
            ? "Worker #" + uid.ToString(CultureInfo.InvariantCulture) : name)];
        _initialEmployeeUid = uid;
        SelectedEmployeeUid = uid;
    }

    private static readonly IReadOnlyDictionary<string, string> SharedContractColumns =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Name"] = "Name",
            ["ShortName"] = "Short Name",
            ["Picture"] = "Picture",
            ["Wrestler"] = "Wrestler",
            ["PartTime"] = "Part_Time",
            ["RoleManager"] = "Manager",
            ["Personality"] = "Personality",
            ["PlayByPlay"] = "PlayByPlay",
            ["ColourCommentator"] = "Color",
            ["Referee"] = "Referee",
            ["Producer"] = "Producer",
            ["Mask"] = "Mask",
            ["Moveset"] = "Moveset"
        };

    private object? SharedContractValue(string column)
    {
        if (_contractWorkerGeneral is null) return null;
        if (column.Equals("Biography", StringComparison.OrdinalIgnoreCase))
            return _contractWorkerGeneral.Biography;
        // General stores two gimmick identities. Use the contract's existing
        // alignment where possible, otherwise prefer a populated face gimmick.
        if (column.Equals("Gimmick", StringComparison.OrdinalIgnoreCase)
            || column.Equals("GimmickBasis", StringComparison.OrdinalIgnoreCase))
        {
            var alignment = _selectedRecord?.Values.TryGetValue("Alignment", out var rawAlignment) == true
                ? Convert.ToString(rawAlignment, CultureInfo.InvariantCulture) : null;
            var heel = alignment == "2";
            var suffix = column.Equals("GimmickBasis", StringComparison.OrdinalIgnoreCase)
                ? "_Basis" : "";
            var first = (heel ? "HeelGimmicks" : "FaceGimmicks") + suffix;
            var second = (heel ? "FaceGimmicks" : "HeelGimmicks") + suffix;
            if (_contractWorkerGeneral.Values.TryGetValue(first, out var primary)
                && primary is not null && !string.IsNullOrWhiteSpace(Convert.ToString(primary)))
                return primary;
            if (_contractWorkerGeneral.Values.TryGetValue(second, out var secondary))
                return secondary;
            return null;
        }
        return SharedContractColumns.TryGetValue(column, out var source)
            && _contractWorkerGeneral.Values.TryGetValue(source, out var value)
                ? value : null;
    }

    private void UpdateContractCompany()
    {
        ContractCompanyName = "No company selected";
        ContractCompanyLogo = null;
        if (!Section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase)
            || _employerField is null) return;
        var code = _employerField.SelectedCode;
        if (code is null && int.TryParse(_employerField.Text,
                NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
            code = number;
        if (code is null && _companyMode)
            code = ActiveCompanyCode;
        if (code is null) return;
        ContractCompanyName = _schema.ReferenceOptions.TryGetValue("Employer", out var names)
            ? names.FirstOrDefault(option => option.Code == code)?.Label
                ?? "Company #" + code.Value.ToString(CultureInfo.InvariantCulture)
            : "Company #" + code.Value.ToString(CultureInfo.InvariantCulture);
        if (!_schema.EmployerLogos.TryGetValue(code.Value, out var storedFile)
            || string.IsNullOrWhiteSpace(storedFile)) return;
        var safeFile = Path.GetFileName(storedFile);
        var path = _pictures.Resolve(safeFile, "Logos");
        if (!File.Exists(path)) return;
        try
        {
            using var stream = File.OpenRead(path);
            var image = BitmapFrame.Create(stream,
                BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            image.Freeze();
            ContractCompanyLogo = image;
        }
        catch (Exception) { /* A missing logo must not prevent contract editing. */ }
    }

    // Dedicated Skills and Popularity screens bind by actual MDB field name.
    // Missing fields show as disabled placeholders and can never be saved.
    public IReadOnlyDictionary<string, WorkerGeneralField> FieldMap
    {
        get
        {
            var map = Fields.ToDictionary(entry => entry.Column, StringComparer.OrdinalIgnoreCase);
            var required = Section.Key switch
            {
                "skills" => WorkerSpecializedLayouts.SkillColumns,
                "popularity" => WorkerSpecializedLayouts.PopularityColumns,
                _ => Array.Empty<string>()
            };
            foreach (var column in required)
                if (!map.ContainsKey(column))
                    map[column] = new WorkerGeneralField(column, column);
            return map;
        }
    }
    private sealed class AttributeDraft
    {
        public object? Key { get; init; }
        public int Code { get; init; }
        public bool Hidden { get; set; }
        public bool Permanent { get; set; }
    }
    private readonly List<object> _pendingRecordDeletions = [];
    private bool _creatingNewRecord;
    private bool StagesRecordDeletes => Section.Key is "jobhistory" or "businesshistory" or "alteregos";
    private readonly List<AttributeDraft> _attributeDraft = [];
    private bool _attributeDraftDirty;
    private void CaptureAttributeFlags()
    {
        if (Section.Key != "attributes" || _selectedRecord is null) return;
        var item = _attributeDraft.FirstOrDefault(d => Equals(d.Key, _selectedRecord.Key));
        if (item is null) return;
        var hidden = Fields.FirstOrDefault(f => f.Column.Equals("Hidden", StringComparison.OrdinalIgnoreCase));
        var permanent = Fields.FirstOrDefault(f => f.Column.Equals("Permanent", StringComparison.OrdinalIgnoreCase));
        if (hidden is not null && item.Hidden != hidden.Checked)
        { item.Hidden = hidden.Checked; _attributeDraftDirty = true; }
        if (permanent is not null && item.Permanent != permanent.Checked)
        { item.Permanent = permanent.Checked; _attributeDraftDirty = true; }
    }
    private void ShowAttributeDraft(object? selectedKey = null)
    {
        Records = _attributeDraft.Select(d =>
        {
            var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
            {
                ["Attribute"] = d.Code,
                ["Hidden"] = d.Hidden,
                ["Permanent"] = d.Permanent
            };
            return new WorkerSectionRow(d.Key, values,
                WorkerAttributeRegistry.Definitions.TryGetValue(d.Code, out var definition)
                    ? definition.Name : d.Code.ToString(CultureInfo.InvariantCulture));
        }).ToArray();
        _reloading = true;
        try
        {
            _selectedRecord = null;
            OnPropertyChanged(nameof(SelectedRecord));
            SelectedRecord = Records.FirstOrDefault(r => selectedKey is not null
                && Equals(r.Key, selectedKey)) ?? Records.FirstOrDefault();
            if (SelectedRecord is null) Populate(null);
        }
        finally { _reloading = false; }
        OnPropertyChanged(nameof(CanDelete));
    }
    // Available attribute selector is independent of the selected saved assignment.
    private AttributeCategory _attributeCategory = AttributeCategory.Performance;
    private int? _availableAttributeCode;
    private bool _newAttributeHidden;
    private bool _newAttributePermanent;
    public IReadOnlyList<WorkerOption> AvailableAttributes =>
        WorkerAttributeRegistry.Search(_attributeCategory).OrderBy(definition => definition.AttributeUID)
            .Select(definition => new WorkerOption(definition.AttributeUID,
                definition.Name)).ToArray();
    public int? AvailableAttributeCode
    {
        get => _availableAttributeCode;
        set
        {
            if (Set(ref _availableAttributeCode, value))
                OnPropertyChanged(nameof(AvailableAttributeDescription));
        }
    }
    public string AvailableAttributeDescription =>
        AvailableAttributeCode is int code
        && WorkerAttributeRegistry.Definitions.TryGetValue(code, out var definition)
            ? definition.Description : "";
    public string CurrentAttributeDescription
    {
        get
        {
            if (SelectedRecord?.Values.TryGetValue("Attribute", out var raw) != true
                || !int.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture), out var code)
                || !WorkerAttributeRegistry.Definitions.TryGetValue(code, out var definition))
                return "";
            return definition.Description;
        }
    }
    public bool NewAttributeHidden
    {
        get => _newAttributeHidden;
        set => Set(ref _newAttributeHidden, value);
    }
    public bool NewAttributePermanent
    {
        get => _newAttributePermanent;
        set => Set(ref _newAttributePermanent, value);
    }
    public ICommand AttributePerformanceCommand { get; private set; } = null!;
    public ICommand AttributePersonalityCommand { get; private set; } = null!;
    public ICommand AttributeAddictionsCommand { get; private set; } = null!;
    public ICommand AttributeMiscCommand { get; private set; } = null!;
    private void SelectAttributeCategory(AttributeCategory category)
    {
        _attributeCategory = category;
        OnPropertyChanged(nameof(AvailableAttributes));
        AvailableAttributeCode = AvailableAttributes.FirstOrDefault()?.Code;
    }
    private void BeginSelectedAttribute()
    {
        if (!Section.Key.Equals("attributes", StringComparison.OrdinalIgnoreCase)
            || AvailableAttributeCode is not int code || !Available) return;
        if (!WorkerAttributeRegistry.Definitions.TryGetValue(code, out var incoming))
        {
            Status = "Select a recognized worker attribute.";
            return;
        }
        CaptureAttributeFlags();
        if (_attributeDraft.Any(d => d.Code == code))
        {
            Status = incoming.Name + " is already assigned.";
            return;
        }
        _attributeDraft.RemoveAll(d => WorkerAttributeRegistry.Incompatible(d.Code, code));
        var key = "pending:" + code.ToString(CultureInfo.InvariantCulture);
        _attributeDraft.Add(new AttributeDraft
        {
            Key = key,
            Code = code,
            Hidden = NewAttributeHidden,
            Permanent = NewAttributePermanent
        });
        _attributeDraftDirty = true;
        ShowAttributeDraft(key);
        Status = "Attribute change pending. Select Save to commit.";
    }
    public bool CanDelete => MultipleRecords && SelectedRecord?.Key is not null && Available;
    public bool IsDirty => _attributeDraftDirty
        || _pendingRecordDeletions.Count != 0
        || Fields.Any(entry => entry.IsDirty)
        || (_companyMode && Section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase)
            && SelectedRecord is not null && SelectedEmployeeUid != _initialEmployeeUid);
    public ICommand SelectPortraitCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand AddCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand ContractOpenCommand { get; }
    public ICommand ContractNewCommand { get; }
    public ICommand ContractSelectionCommand { get; }
    public ICommand ContractDeleteCommand { get; }
    public IReadOnlyList<WorkerEditorNavigationItem> Navigation { get; }
    public Action<string>? NavigateSection { get; set; }

    private readonly PicturePack _pictures;

    public WorkerSectionViewModel(
        string databasePath, object workerUid, string sectionKey, Action back,
        bool companyMode = false)
    {
        _pictures = PicturePack.ForDatabase(databasePath);
        _databasePath = databasePath;
        _database = new WorkerSectionDatabaseService(databasePath);
        _workerUid = workerUid ?? throw new ArgumentNullException(nameof(workerUid));
        _companyMode = companyMode;
        var resolvedSection = WorkerSectionCatalog.Find(sectionKey);
        Section = companyMode && resolvedSection.Key.Equals("popularity", StringComparison.OrdinalIgnoreCase)
            ? resolvedSection with { Table = "tblCompanyPopularity" }
            : resolvedSection;
        _back = back;
        _schema = new WorkerSectionData(Section, "", "", [], [],
            "This section has not been loaded.");
        SelectPortraitCommand = new RelayCommand(ChooseAlterEgoPortrait);
        SaveCommand = new RelayCommand(Save);
        ViewSizeCriteriaCommand = new RelayCommand(ViewSizeCriteria);
        CalculateSizeCommand = new RelayCommand(CalculateCompanySize);
        ContractOpenCommand = new RelayCommand(OpenSelectedContract);
        ContractNewCommand = new RelayCommand(BeginContract);
        ContractSelectionCommand = new RelayCommand(ReturnToContractSelection);
        ContractDeleteCommand = new RelayCommand(DeleteSelectedContract);
        HistoryOpenCommand = new RelayCommand(() => { if (Available && SelectedRecord is not null) HistoryEditorOpen = true; });
        HistoryNewCommand = new RelayCommand(() => { if (Available && AllowDiscard()) { AddRecord(); HistoryEditorOpen = true; } });
        HistorySelectionCommand = new RelayCommand(() => { if (AllowDiscard()) { var key = SelectedRecord?.Key; HistoryEditorOpen = false; Reload(key); } });
        AutoNameHistoryCommand = new RelayCommand(AutoNameHistory);
        AlterEgoOpenCommand = new RelayCommand(() => { if (Available && SelectedRecord is not null) AlterEgoEditorOpen = true; });
        AlterEgoNewCommand = new RelayCommand(() =>
        {
            if (Section.Key == "alteregos" && AddRecord())
                AlterEgoEditorOpen = true;
        });
        AlterEgoSelectionCommand = new RelayCommand(() => { if (!AllowDiscard()) return; if (_soloAlterEgoMode) { _back(); return; } var key = SelectedRecord?.Key; AlterEgoEditorOpen = false; Reload(key); });
        AttributePerformanceCommand = new RelayCommand(() => SelectAttributeCategory(AttributeCategory.Performance));
        AttributePersonalityCommand = new RelayCommand(() => SelectAttributeCategory(AttributeCategory.Personality));
        AttributeAddictionsCommand = new RelayCommand(() => SelectAttributeCategory(AttributeCategory.Addictions));
        AttributeMiscCommand = new RelayCommand(() => SelectAttributeCategory(AttributeCategory.Other));
        SelectAttributeCategory(AttributeCategory.Performance);
        AddCommand = new RelayCommand(() =>
        {
            if (Section.Key.Equals("attributes", StringComparison.OrdinalIgnoreCase))
                BeginSelectedAttribute();
            else AddRecord();
        });
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(() =>
        {
            if (AllowDiscard()) _back();
        });
        RefreshCommand = new RelayCommand(() =>
        {
            if (AllowDiscard()) Reload();
        });
        Navigation = _companyMode
            ? [new WorkerEditorNavigationItem(Section.Key, Section.Label, new RelayCommand(() => { }))]
            : WorkerSectionCatalog.Sections
                .Select(section => new WorkerEditorNavigationItem(
                    section.Key, section.Label,
                    new RelayCommand(() =>
                    {
                        if (string.Equals(Section.Key, section.Key, StringComparison.OrdinalIgnoreCase))
                            return;
                        if (AllowDiscard()) NavigateSection?.Invoke(section.Key);
                    })))
                .ToArray();
        Reload();
    }

    private void AutoNameHistory()
    {
        if (!Available || !IsHistorySection) return;

        var recordName = Fields.FirstOrDefault(f =>
            f.Column.Equals("RecordName", StringComparison.OrdinalIgnoreCase)
            || f.Column.Equals("Name", StringComparison.OrdinalIgnoreCase)
            || f.Label.Contains("Record Name", StringComparison.OrdinalIgnoreCase));

        if (recordName is null)
        {
            Status = "No Record Name field found to auto-name.";
            return;
        }

        string company = "";

        // Prefer initials (e.g. ROH, WWE, AEW) if filled in.
        var initialsField = Fields.FirstOrDefault(f =>
            f.Column.Equals("EmployerInitials", StringComparison.OrdinalIgnoreCase)
            || f.Column.Equals("CompanyInitials", StringComparison.OrdinalIgnoreCase)
            || f.Label.Contains("Initials", StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(initialsField?.Text))
        {
            company = initialsField.Text.Trim();
        }
        else
        {
            var employerField = Fields.FirstOrDefault(f =>
                f.Column.Equals("Employer", StringComparison.OrdinalIgnoreCase)
                || f.Column.Equals("Company", StringComparison.OrdinalIgnoreCase)
                || f.Label.Contains("Employer", StringComparison.OrdinalIgnoreCase)
                || f.Label.Contains("Company", StringComparison.OrdinalIgnoreCase));

            if (employerField is not null)
            {
                var code = employerField.SelectedCode;
                if (code is null && int.TryParse(employerField.Text,
                        NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedCode))
                    code = parsedCode;

                if (code is not null
                    && _schema.ReferenceOptions.TryGetValue(employerField.Column, out var options))
                {
                    company = options.FirstOrDefault(o => o.Code == code)?.Label?.Trim() ?? "";
                }

                if (string.IsNullOrWhiteSpace(company))
                    company = employerField.Text.Trim();
            }
        }

        if (string.IsNullOrWhiteSpace(company))
        {
            Status = "Enter a company or employer first before using Auto Name.";
            return;
        }

        var startField = Fields.FirstOrDefault(f =>
            f.Column.Equals("StartDate", StringComparison.OrdinalIgnoreCase)
            || f.Column.Equals("EmployedFrom", StringComparison.OrdinalIgnoreCase)
            || f.Label.Contains("Start Date", StringComparison.OrdinalIgnoreCase)
            || f.Label.Contains("Employed From", StringComparison.OrdinalIgnoreCase));

        var endField = Fields.FirstOrDefault(f =>
            f.Column.Equals("EndDate", StringComparison.OrdinalIgnoreCase)
            || f.Column.Equals("EmployedUntil", StringComparison.OrdinalIgnoreCase)
            || f.Label.Contains("End Date", StringComparison.OrdinalIgnoreCase)
            || f.Label.Contains("Employed Until", StringComparison.OrdinalIgnoreCase));

        string generated = (startField?.Date, endField?.Date) switch
        {
            (DateTime from, DateTime to) => $"{company} ({from.Year} - {to.Year})",
            (DateTime from, null) => $"{company} ({from.Year} - Present)",
            (null, DateTime to) => $"{company} (- {to.Year})",
            _ => company
        };

        recordName.Text = generated;
        Status = $"Record Name set to \"{generated}\". Select Save to keep it.";
    }

    private static IReadOnlyList<WorkerOption>? ApprovedOptions(string table, string field)
    {
        if (table.Equals("tblContract", StringComparison.OrdinalIgnoreCase)
            && WorkerContractPresentation.CodedOptions.TryGetValue(field, out var contractOptions))
            return contractOptions;
        if (table.Equals("tblAttribute", StringComparison.OrdinalIgnoreCase)
            && field.Equals("Attribute", StringComparison.OrdinalIgnoreCase))
            return WorkerAttributeRegistry.Definitions.Values
                .OrderBy(definition => definition.Category)
                 .ThenBy(definition => definition.AttributeUID)
                .Select(definition => new WorkerOption(definition.AttributeUID,
                    definition.Name))
                .ToArray();

        if (table.Equals("tblAlternative", StringComparison.OrdinalIgnoreCase))
        {
            if (field.Equals("CompanyRestriction", StringComparison.OrdinalIgnoreCase))
                return DatabaseClassificationCatalog.AlterEgo.CompanyRestriction;
            if (field.Equals("GimmickBasis", StringComparison.OrdinalIgnoreCase))
                return DatabaseClassificationCatalog.WorkerProfile.GimmickBasis;
            if (field.Equals("Mask", StringComparison.OrdinalIgnoreCase))
                return DatabaseClassificationCatalog.WorkerProfile.Mask;
        }
        IReadOnlyDictionary<string, WorkerDropdownDefinition>? definitions =
            table.Equals("tblWorkerSkills", StringComparison.OrdinalIgnoreCase)
                ? DatabaseClassificationCatalog.WorkerDevelopment.Skills
                : table.Equals("tblWorkerBusinessSkills", StringComparison.OrdinalIgnoreCase)
                    ? DatabaseClassificationCatalog.WorkerDevelopment.Business : null;
        var match = definitions?.Values.FirstOrDefault(option =>
            option.Column.Equals(field, StringComparison.OrdinalIgnoreCase));
        if (match is not null)
            return match.Options.Select(option => new WorkerOption(option.Code, option.Label)).ToArray();
        if (field.Equals("EmploymentType", StringComparison.OrdinalIgnoreCase))
        {
            WorkerDropdownDefinition? history =
                table.Equals("tblJobHistory", StringComparison.OrdinalIgnoreCase)
                    ? DatabaseClassificationCatalog.WorkerDevelopment.JobHistory
                    : table.Equals("tblBusinessHistory", StringComparison.OrdinalIgnoreCase)
                        ? DatabaseClassificationCatalog.WorkerDevelopment.BusinessHistory : null;
            if (history is not null)
                return history.Options.Select(option => new WorkerOption(option.Code, option.Label)).ToArray();
        }
        return null;
    }

    private static string Label(string column)
    {
        if (column.Equals("FedUID", StringComparison.OrdinalIgnoreCase))
            return "Company";
        var chars = new List<char>(column.Length + 8);
        for (int i = 0; i < column.Length; i++)
        {
            var c = column[i];
            if (c == '_') { if (chars.Count > 0 && chars[^1] != ' ') chars.Add(' '); continue; }
            if (i > 0 && char.IsUpper(c) && chars.Count > 0
                && chars[^1] != ' ' && (char.IsLower(column[i - 1])
                    || (i + 1 < column.Length && char.IsLower(column[i + 1]))))
                chars.Add(' ');
            chars.Add(c);
        }
        return new string(chars.ToArray());
    }

    private void Populate(WorkerSectionRow? record)
    {
        if (!Available) { Fields = []; return; }

        if (_companyMode && Section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase))
        {
            var recordEmployeeUid = ParseContractEmployeeUid(record);
            _initialEmployeeUid = recordEmployeeUid;
            _selectedEmployeeUid = recordEmployeeUid;
            OnPropertyChanged(nameof(SelectedEmployeeUid));
            LoadContractWorkerIdentity(recordEmployeeUid);
        }

        int? recordEmployerId = record is not null
            && record.Values.TryGetValue("Employer", out var rawRecordEmployer)
            && int.TryParse(Convert.ToString(rawRecordEmployer, CultureInfo.InvariantCulture),
                NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedRecordEmployer)
            ? parsedRecordEmployer
            : (_companyMode ? ActiveCompanyCode : null);

        Fields = _schema.Columns
            .Where(c => !c.AutoIncrement && !c.IsKey
                && !c.Name.Equals(_schema.KeyColumn, StringComparison.OrdinalIgnoreCase)
                && !c.Name.Equals(_schema.WorkerColumn, StringComparison.OrdinalIgnoreCase)
                && c.Type != typeof(byte[]))
            .Select(column =>
            {
                var displayLabel = Section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase)
                    && WorkerContractPresentation.Labels.TryGetValue(column.Name, out var contractLabel)
                        ? contractLabel
                        : Label(column.Name);
                var field = new WorkerGeneralField(column.Name, displayLabel);
                object? value = null;
                if (record is not null) record.Values.TryGetValue(column.Name, out value);
                // Only inherit missing shared fields. Never replace a contract's
                // existing values or its independent employment terms.
                // Picture and Mask may legitimately be empty/null (No Mask) on saved contracts.
                if (Section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase)
                    && (value is null || value is string text && text.Length == 0)
                    && (record is null
                        || (!column.Name.Equals("Picture", StringComparison.OrdinalIgnoreCase)
                            && !column.Name.Equals("Mask", StringComparison.OrdinalIgnoreCase))))
                    value = SharedContractValue(column.Name);
                var coded = _schema.ReferenceOptions.TryGetValue(column.Name, out var references)
                    ? references : ApprovedOptions(Section.Table, column.Name);
                if (Section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase)
                    && column.Name.Equals("Employer", StringComparison.OrdinalIgnoreCase)
                    && (_companyMode || record is not null)
                    && recordEmployerId is int lockedEmployerId)
                {
                    var matchingCompany = coded?.FirstOrDefault(option => option.Code == lockedEmployerId);
                    coded = [matchingCompany ?? new WorkerOption(lockedEmployerId,
                        "Company #" + lockedEmployerId.ToString(CultureInfo.InvariantCulture))];
                }
                if (Section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase)
                    && column.Name.Equals("Division", StringComparison.OrdinalIgnoreCase))
                {
                    coded = DivisionsForEmployer(recordEmployerId);
                }
                if (Section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase)
                    && column.Name.Equals("Brand", StringComparison.OrdinalIgnoreCase))
                {
                    coded = BrandsForEmployer(recordEmployerId);
                }
                if (record is null && Section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase))
                {
                    // New contracts default None/Random/Automatic/Unlimited Appearances fields to 0,
                    // and ContractBegins to the 1st of the database's GameStartMonth / GameStartYear.
                    // Employer defaults to the active company in Company Mode, or stays unset in Worker Mode.
                    // Financial amounts (Wage, Downside, BonusAmount) stay blank unless entered.
                    if (column.Name.Equals("Employer", StringComparison.OrdinalIgnoreCase))
                        value = _companyMode ? (ActiveCompanyCode ?? _workerUid) : null;
                    else if (column.Name.Equals("ContractBegins", StringComparison.OrdinalIgnoreCase))
                        value = _schema.DefaultContractStartDate;
                    else if (column.Name.Equals("Wage", StringComparison.OrdinalIgnoreCase)
                        || column.Name.Equals("Downside", StringComparison.OrdinalIgnoreCase)
                        || column.Name.Equals("BonusAmount", StringComparison.OrdinalIgnoreCase))
                        value = null;
                    else if (column.Name.Equals("Brand", StringComparison.OrdinalIgnoreCase)
                        || column.Name.Equals("Division", StringComparison.OrdinalIgnoreCase)
                        || column.Name.Equals("Manager", StringComparison.OrdinalIgnoreCase))
                        value = 0;
                    else if (column.Name.Equals("Moveset", StringComparison.OrdinalIgnoreCase))
                        value = value is not null && value is not DBNull ? value : 0;
                    else if (column.Name.Equals("Wrestler", StringComparison.OrdinalIgnoreCase))
                        value = value is not null && value is not DBNull ? value : true;
                    else if (value is null or DBNull
                        && WorkerContractPresentation.CodedOptions.ContainsKey(column.Name)
                        && coded is { Count: > 0 })
                        value = coded[0].Code;
                    else if (value is null or DBNull
                        && column.Type != typeof(string)
                        && column.Type != typeof(DateTime)
                        && column.Type != typeof(bool))
                        value = 0;
                }
                if (record is null && (Section.Key.Equals("skills", StringComparison.OrdinalIgnoreCase)
                    || Section.Key.Equals("popularity", StringComparison.OrdinalIgnoreCase))
                    && column.Type != typeof(string) && column.Type != typeof(DateTime)
                    && column.Type != typeof(bool))
                    value = 0;
                field.Load(value, column.Type, codedOptions: coded,
                    applyDefaults: record is null
                        && !Section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase)
                        && !Section.Key.Equals("skills", StringComparison.OrdinalIgnoreCase)
                        && !Section.Key.Equals("popularity", StringComparison.OrdinalIgnoreCase)
                        // No Restrictions is a null Company/FedUID reference, not company ID 1.
                        && !(Section.Key.Equals("alteregos", StringComparison.OrdinalIgnoreCase)
                            && (column.Name.Equals("Company", StringComparison.OrdinalIgnoreCase)
                                || column.Name.Equals("FedUID", StringComparison.OrdinalIgnoreCase))));
                return field;
            }).ToArray();
        Status = record is null
            ? "New " + Section.Label.ToLowerInvariant() + " record. Save to add it."
            : "Editing " + record.Label + ". Changes are written only when you select Save.";
        OnPropertyChanged(nameof(CanDelete));
        OnPropertyChanged(nameof(CanChangeEmployee));
        OnPropertyChanged(nameof(CanChangeEmployer));
        OnPropertyChanged(nameof(IsDirty));
    }

    public void Reload(object? selectKey = null)
    {
        _reloading = true;
        try
        {
            _schema = _database.Read(Section, _workerUid, companyMode: _companyMode);
            LoadContractEmployee();
            Available = _schema.Available;
            Records = _schema.Rows;
            _pendingRecordDeletions.Clear();
            _creatingNewRecord = StagesRecordDeletes && Records.Count == 0;
            if (Section.Key == "attributes")
            {
                _attributeDraft.Clear();
                foreach (var row in _schema.Rows)
                {
                    if (!row.Values.TryGetValue("Attribute", out var raw) ||
                        !int.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture), out var code))
                        continue;
                    _attributeDraft.Add(new AttributeDraft
                    {
                        Key = row.Key,
                        Code = code,
                        Hidden = row.Values.TryGetValue("Hidden", out var h) && Convert.ToBoolean(h),
                        Permanent = row.Values.TryGetValue("Permanent", out var p) && Convert.ToBoolean(p)
                    });
                }
                _attributeDraftDirty = false;
            }
            SelectedContract = ContractOptions.FirstOrDefault(item =>
                selectKey is not null && Equals(item.Record.Key, selectKey))
                ?? ContractOptions.FirstOrDefault();
            Status = _schema.Error ?? Section.Description;
            if (!Available) { SelectedRecord = null; Fields = []; return; }
            var target = Records.FirstOrDefault(row => selectKey is not null
                && Equals(row.Key, selectKey)) ?? Records.FirstOrDefault();
            if (target is null)
            {
                _selectedRecord = null;
                OnPropertyChanged(nameof(SelectedRecord));
                Populate(null);
            }
            else
            {
                _selectedRecord = null;
                SelectedRecord = target;
            }
        }
        catch (Exception ex)
        {
            Available = false;
            Status = "Unable to load " + Section.Label + ": " + ex.Message;
            Fields = [];
            Records = [];
            SelectedContract = null;
        }
        finally
        {
            _reloading = false;
        }
    }

    private bool AllowDiscardCurrentRecord()
    {
        if (!Fields.Any(item => item.IsDirty)
            && !(_companyMode && Section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase)
                && SelectedRecord is not null && SelectedEmployeeUid != _initialEmployeeUid))
            return true;
        return MessageBox.Show("This record has unsaved edits. Discard those edits?",
            EditorTitle, MessageBoxButton.YesNo, MessageBoxImage.Question)
            == MessageBoxResult.Yes;
    }

    private bool AllowDiscard()
    {
        if (!IsDirty) return true;
        return MessageBox.Show(
            "This section has unsaved changes. Discard them?",
            EditorTitle, MessageBoxButton.YesNo, MessageBoxImage.Question)
            == MessageBoxResult.Yes;
    }

    private bool AddRecord()
    {
        if (!Available || !MultipleRecords
            || !(StagesRecordDeletes ? AllowDiscardCurrentRecord() : AllowDiscard())) return false;
        _creatingNewRecord = StagesRecordDeletes;
        _selectedRecord = null;
        OnPropertyChanged(nameof(SelectedRecord));
        Populate(null);
        return true;
    }

    private void OpenSelectedContract()
    {
        if (!Section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase)
            || !Available || SelectedContract is null)
            return;
        SelectedRecord = SelectedContract.Record;
        ContractEditorOpen = true;
    }

    private void BeginContract()
    {
        if (!Section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase)
            || !Available || !AllowDiscard())
            return;
        AddRecord();
        ContractEditorOpen = true;
    }

    public void OpenSoloAlterEgo(object? recordKey)
    {
        _soloAlterEgoMode = true;
        if (recordKey is null)
        {
            if (AddRecord())
                AlterEgoEditorOpen = true;
            return;
        }
        var target = Convert.ToString(recordKey, CultureInfo.InvariantCulture);
        var match = Records.FirstOrDefault(r =>
            Equals(r.Key, recordKey) ||
            string.Equals(Convert.ToString(r.Key, CultureInfo.InvariantCulture), target, StringComparison.OrdinalIgnoreCase));
        if (match is not null)
        {
            SelectedRecord = match;
            AlterEgoEditorOpen = true;
        }
        else if (AddRecord())
        {
            AlterEgoEditorOpen = true;
        }
    }

    public void OpenSoloContract(object? recordKey)
    {
        _soloContractMode = true;
        OnPropertyChanged(nameof(CanChangeEmployer));
        if (recordKey is null)
        {
            BeginContract();
            return;
        }
        var target = Convert.ToString(recordKey, CultureInfo.InvariantCulture);
        var match = Records.FirstOrDefault(r =>
            Equals(r.Key, recordKey) ||
            string.Equals(Convert.ToString(r.Key, CultureInfo.InvariantCulture), target, StringComparison.OrdinalIgnoreCase));
        if (match is not null)
        {
            SelectedRecord = match;
            ContractEditorOpen = true;
        }
        else
        {
            BeginContract();
        }
    }

    private void ReturnToContractSelection()
    {
        if (!Section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase)
            || !AllowDiscard())
            return;
        if (_soloContractMode)
        {
            _back();
            return;
        }
        var key = SelectedRecord?.Key;
        ContractEditorOpen = false;
        Reload(key);
    }

    private void DeleteSelectedContract()
    {
        if (!Section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase)
            || !Available || SelectedContract is null || !AllowDiscard())
            return;
        SelectedRecord = SelectedContract.Record;
        DeleteRecord();
    }

    private void ValidateAttributeAssignment()
    {
        if (!Section.Key.Equals("attributes", StringComparison.OrdinalIgnoreCase)) return;
        var selected = Fields.FirstOrDefault(entry =>
            entry.Column.Equals("Attribute", StringComparison.OrdinalIgnoreCase));
        if (selected is null || (SelectedRecord is not null && !selected.IsDirty)) return;
        if (!int.TryParse(selected.Text, NumberStyles.Integer, CultureInfo.InvariantCulture,
                out var code) || !WorkerAttributeRegistry.Definitions.ContainsKey(code))
            throw new ArgumentException("Select a recognized worker attribute.");
        foreach (var row in Records)
        {
            if (SelectedRecord is not null && Equals(row.Key, SelectedRecord.Key)) continue;
            if (!row.Values.TryGetValue("Attribute", out var raw) || raw is null) continue;
            var other = Convert.ToInt32(raw, CultureInfo.InvariantCulture);
            if (other == code)
                throw new InvalidOperationException("The worker already has this attribute.");
            if (WorkerAttributeRegistry.Definitions.ContainsKey(other)
                && WorkerAttributeRegistry.Incompatible(other, code))
                throw new InvalidOperationException("This attribute conflicts with an existing worker attribute.");
        }
    }

    private void ValidateNumericRatings()
    {
        if (Section.Key is not ("skills" or "popularity" or "health" or "business")) return;
        foreach (var entry in Fields.Where(item => item.IsNumber
            && !string.IsNullOrWhiteSpace(item.Text)))
        {
            if (!decimal.TryParse(entry.Text, NumberStyles.Number,
                    CultureInfo.InvariantCulture, out var rating)
                || rating < 0m || rating > 100m)
                throw new ArgumentException(entry.Label + " must be between 0 and 100.");
        }
    }

    private void ValidateSpecializedFields()
    {
        if (Section.Key is not ("alteregos" or "jobhistory" or "businesshistory"))
            return;
        string? Read(string name) => Fields.FirstOrDefault(item =>
            item.Column.Equals(name, StringComparison.OrdinalIgnoreCase))?.Text;
        if (Section.Key == "alteregos")
        {
            if ((_creatingNewRecord || Fields.Any(item => item.IsDirty))
                && string.IsNullOrWhiteSpace(Read("Name"))
                && Fields.Any(item => item.Column.Equals("Name", StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("Alter ego Name is required.");
            if (Read("Biography") is { Length: > 5000 })
                throw new ArgumentException("Alter ego Biography must not exceed 5,000 characters.");
            foreach (var name in new[] { "Usage", "MinAgeToUse", "MaxAgeToUse" })
            {
                var value = Read(name);
                if (string.IsNullOrWhiteSpace(value)) continue;
                if (!int.TryParse(value, NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out var result)
                    || result < 0 || result > 100)
                    throw new ArgumentException(name + " must be a whole number between 0 and 100.");
            }
            if (int.TryParse(Read("MinAgeToUse"), out var minAge)
                && int.TryParse(Read("MaxAgeToUse"), out var maxAge)
                && minAge > maxAge)
                throw new ArgumentException("Minimum alter ego age cannot exceed maximum age.");
        }
        else
        {
            var start = Fields.FirstOrDefault(item =>
                item.Column.Equals("StartDate", StringComparison.OrdinalIgnoreCase));
            var end = Fields.FirstOrDefault(item =>
                item.Column.Equals("EndDate", StringComparison.OrdinalIgnoreCase));
            if (start?.Date is DateTime from && end?.Date is DateTime to && from > to)
                throw new ArgumentException("Employment end date cannot precede the start date.");
        }
    }

    private void ValidateContractFields()
    {
        if (!Section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase))
            return;
        if (_companyMode && SelectedEmployeeUid is null)
            throw new ArgumentException("Select a worker before saving a contract.");
        var lookup = _schema.Columns.ToDictionary(column => column.Name,
            StringComparer.OrdinalIgnoreCase);
        foreach (var entry in Fields.Where(item =>
                     SelectedRecord is null || item.IsDirty))
        {
            if (!lookup.TryGetValue(entry.Column, out var column)) continue;
            var value = entry.Text.Trim();
            if (column.Type == typeof(byte) && value.Length > 0
                && (!byte.TryParse(value, NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out _)))
                throw new ArgumentException(entry.Label + " must be a Byte code from 0 to 255.");
            if (entry.Column.Equals("ExpiresIn", StringComparison.OrdinalIgnoreCase)
                && value.Length > 0
                && (!int.TryParse(value, NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out var duration) || duration < -1))
                throw new ArgumentException("Expires In must be -1 for ongoing or a nonnegative value.");
            if (entry.Column is "Wage" or "Downside" or "BonusAmount")
            {
                if (value.Length > 0 && (!decimal.TryParse(value, NumberStyles.Number,
                        CultureInfo.InvariantCulture, out var money) || money < 0m))
                    throw new ArgumentException(entry.Label + " must be a nonnegative amount.");
            }
            if (entry.Column.Equals("Biography", StringComparison.OrdinalIgnoreCase)
                && entry.Text.Length > 5000)
                throw new ArgumentException("Contract biography must not exceed 5,000 characters.");
        }
        if (SelectedRecord is null && (!_companyMode || _soloContractMode)
            && Fields.FirstOrDefault(entry =>
                entry.Column.Equals("Employer", StringComparison.OrdinalIgnoreCase))
                is { Text: var employer }
            && string.IsNullOrWhiteSpace(employer))
            throw new ArgumentException("Select a company before creating a contract.");
    }

    private void Save()
    {
        if (!Available) return;
        try
        {
            if (Section.Key == "attributes")
            {
                CaptureAttributeFlags();
                _database.SaveAttributeDraft(_schema, _workerUid,
                    _attributeDraft.Select(d => (d.Key, d.Code, d.Hidden, d.Permanent)).ToArray());
                Reload();
                Status = "Attributes saved to the selected editor database.";
                return;
            }
            // Do not save a partially mapped popularity record. Region labels
            // are a presentation layer over the exact Over1..Over72 MDB columns.
            if (Section.Key == "popularity"
                && !WorkerSpecializedLayouts.HasCompletePopularitySchema(
                    _schema.Columns.Select(column => column.Name)))
                throw new InvalidOperationException(
                    "The selected database does not contain all 72 Over fields. " +
                    "Popularity changes were not written.");
            ValidateAttributeAssignment();
            ValidateNumericRatings();
            ValidateContractFields();
            ValidateSpecializedFields();
            if (StagesRecordDeletes && SelectedRecord is null && !_creatingNewRecord
                && _pendingRecordDeletions.Count == 0)
            {
                Status = "Select Add Record before creating a new entry.";
                return;
            }
            if (StagesRecordDeletes && SelectedRecord is not null
                && !Fields.Any(item => item.IsDirty)
                && _pendingRecordDeletions.Count == 0)
            {
                Status = "No unsaved changes.";
                return;
            }
            var edits = Fields.Where(field => SelectedRecord is null || field.IsDirty)
                .ToDictionary(field => field.Column,
                    field => field.IsBoolean ? (object)field.Checked : field.Text,
                    StringComparer.OrdinalIgnoreCase);
            object? key = SelectedRecord?.Key;
            if (!StagesRecordDeletes || _creatingNewRecord || Fields.Any(item => item.IsDirty)
                || (_companyMode && Section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase)
                    && SelectedEmployeeUid != _initialEmployeeUid))
            {
                if (_companyMode && Section.Key.Equals("contracts", StringComparison.OrdinalIgnoreCase))
                {
                    var employeeUid = SelectedEmployeeUid
                        ?? throw new ArgumentException("Select a worker before saving a contract.");
                    object targetCompanyUid = _workerUid;
                    if (_soloContractMode && _employerField is not null
                        && int.TryParse(_employerField.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var pickedCompany)
                        && pickedCompany > 0)
                    {
                        targetCompanyUid = pickedCompany;
                    }
                    key = _database.Save(_schema, employeeUid, key, edits, companyUid: targetCompanyUid);
                }
                else
                {
                    key = _database.Save(_schema, _workerUid, key, edits);
                }
            }
            var deletedCount = _pendingRecordDeletions.Count;
            foreach (var deletedKey in _pendingRecordDeletions)
                _database.Delete(_schema, _workerUid, deletedKey, companyMode: _companyMode);
            Reload(key);
            Status = deletedCount > 0
                ? "Saved " + Section.Label + " and deleted " + deletedCount + " record(s)."
                : "Saved " + Section.Label + " to the selected editor database.";
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
        }
    }

    private void DeleteRecord()
    {
        if (Section.Key == "attributes")
        {
            if (SelectedRecord is null) return;
            CaptureAttributeFlags();
            _attributeDraft.RemoveAll(d => Equals(d.Key, SelectedRecord.Key));
            _attributeDraftDirty = true;
            ShowAttributeDraft();
            Status = "Attribute removal pending. Select Save to commit.";
            return;
        }
        if (!CanDelete || SelectedRecord?.Key is not object key) return;
        if (MessageBox.Show("Delete " + SelectedRecord.Label + "?",
                EditorTitle, MessageBoxButton.YesNo,
                MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;
        if (StagesRecordDeletes)
        {
            _pendingRecordDeletions.Add(key);
            Records = Records.Where(row => !Equals(row.Key, key)).ToArray();
            _creatingNewRecord = false;
            _reloading = true;
            try
            {
                _selectedRecord = null;
                OnPropertyChanged(nameof(SelectedRecord));
                var next = Records.FirstOrDefault();
                if (next is null) Populate(null);
                else SelectedRecord = next;
            }
            finally { _reloading = false; }
            Status = "Record marked for deletion. Select Save to commit or Reload to discard.";
            OnPropertyChanged(nameof(IsDirty));
            OnPropertyChanged(nameof(CanDelete));
            return;
        }
        try
        {
            _database.Delete(_schema, _workerUid, key, companyMode: _companyMode);
            ContractEditorOpen = false;
            Reload();
            Status = "Record deleted from the selected editor database.";
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
        }
    }

    private Dictionary<string, int> ReadLivePopularityRatings()
    {
        var ratings = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in Fields)
        {
            if (!item.Column.StartsWith("Over", StringComparison.OrdinalIgnoreCase)) continue;
            if (!int.TryParse(item.Column[4..], NumberStyles.Integer, CultureInfo.InvariantCulture, out var num)) continue;
            if (num is < 1 or > 72) continue;

            var val = int.TryParse(item.Text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
                ? Math.Clamp(parsed, 0, 100)
                : 0;

            var regionLabel = DatabaseClassificationCatalog.WorkerProfile.BasedIn.FirstOrDefault(o => o.Code == 8 + num)?.Label;
            if (string.IsNullOrWhiteSpace(regionLabel)) continue;

            var resolved = CompanySizeEngine.Resolve(regionLabel);
            if (resolved is not null)
                ratings[$"{resolved.Value.MarketKey}/{resolved.Value.Region}"] = val;
        }
        return ratings;
    }

    private void ViewSizeCriteria()
    {
        if (!ShowCompanySizeActions) return;
        try
        {
            var (companyName, homeLocation, limitSize) = ReadCompanySizeMeta();
            var ratings = ReadLivePopularityRatings();
            CompanySizeWindow.ShowFor(companyName, homeLocation, ratings, limitSize);
        }
        catch (Exception ex)
        {
            Status = "Unable to load size criteria: " + ex.Message;
            PwrMessageBox.ShowError(Status, "Company Size Criteria");
        }
    }

    private void CalculateCompanySize()
    {
        if (!ShowCompanySizeActions) return;
        try
        {
            var (companyName, homeLocation, limitSize) = ReadCompanySizeMeta();
            var ratings = ReadLivePopularityRatings();
            var size = CompanySizeEngine.Calculate(homeLocation, ratings, limitSize);

            var message = !string.IsNullOrWhiteSpace(homeLocation)
                ? $"Based in {homeLocation} and with these popularity values, this company would be {size} sized."
                : $"With no home region set and these popularity values, this company would be {size} sized.";

            Status = $"Estimated Size for {companyName}: {size}";
            PwrMessageBox.ShowMessage(message, "Estimated Size");
        }
        catch (Exception ex)
        {
            Status = "Unable to calculate company size: " + ex.Message;
            PwrMessageBox.ShowError(Status, "Estimated Size");
        }
    }

    private (string Name, string? HomeLocation, int LimitSize) ReadCompanySizeMeta()
    {
        var builder = new OleDbConnectionStringBuilder
        {
            Provider = "Microsoft.ACE.OLEDB.12.0",
            DataSource = AccessDatabaseService.ValidateMdbPath(_databasePath)
        };
        builder["Mode"] = "Read";
        using var connection = new OleDbConnection(builder.ConnectionString);
        connection.Open();

        var companyId = Convert.ToInt32(_workerUid, CultureInfo.InvariantCulture);
        var (name, basedInCode, limitSize) = CompanySizeEngine.ReadCompanyMeta(connection, companyId);
        var homeLocation = DatabaseClassificationCatalog.WorkerProfile.BasedIn.FirstOrDefault(o => o.Code == basedInCode)?.Label;
        return (name, homeLocation, limitSize);
    }
}