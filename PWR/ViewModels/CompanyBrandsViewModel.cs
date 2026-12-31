using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using PWR.Database;
using PWR.Editor;
using PWR.Services;

namespace PWR.ViewModels;

public sealed class CompanyBrandsViewModel : ViewModelBase
{
    private readonly CompanyRecordsDatabaseService _database;
    private readonly object _companyUid;
    private readonly Action _back;
    private CompanyRecordData _data;
    private IReadOnlyList<CompanyRecordRow> _brands = [];
    private CompanyRecordRow? _selectedBrand;
    private IReadOnlyList<CompanyEditableField> _allFields = [];
    private BitmapSource? _logoImage;
    private BitmapSource? _backdropImage;
    private bool _available;
    private object? _editingKey;
    private bool _suppressSelection;
    private string _status = "";

    public CompanyEditableField BrandName { get; private set; } = null!;
    public CompanyEditableField BrandLevel { get; private set; } = null!;
    public CompanyEditableField BrandFocus { get; private set; } = null!;
    public CompanyEditableField ProductPreset { get; private set; } = null!;
    public CompanyEditableField CrowdExpressiveness { get; private set; } = null!;
    public CompanyEditableField CrowdTemperament { get; private set; } = null!;
    public CompanyEditableField Logo { get; private set; } = null!;
    public CompanyEditableField Backdrop { get; private set; } = null!;
    public CompanyEditableField Announcer1 { get; private set; } = null!;
    public CompanyEditableField Announcer2 { get; private set; } = null!;
    public CompanyEditableField Announcer3 { get; private set; } = null!;

    public string NavigationButtonLabel => "COMPANY SECTIONS";
    public Action<string>? NavigateSection { get; set; }
    public IReadOnlyList<WorkerEditorNavigationItem> Navigation { get; }

    public bool Available { get => _available; private set => Set(ref _available, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }
    public BitmapSource? LogoImage { get => _logoImage; private set => Set(ref _logoImage, value); }
    public BitmapSource? BackdropImage { get => _backdropImage; private set => Set(ref _backdropImage, value); }
    public IReadOnlyList<CompanyRecordRow> Brands { get => _brands; private set => Set(ref _brands, value); }

    public CompanyRecordRow? SelectedBrand
    {
        get => _selectedBrand;
        set
        {
            if (Equals(_selectedBrand, value)) return;
            if (!_suppressSelection && IsDirty && !ConfirmDiscard())
            {
                OnPropertyChanged(nameof(SelectedBrand));
                return;
            }
            _selectedBrand = value;
            OnPropertyChanged(nameof(SelectedBrand));
            OnPropertyChanged(nameof(HasSelection));
            if (!_suppressSelection)
                LoadSelectedOrNew();
        }
    }

    public bool HasSelection => _selectedBrand is not null;
    public bool CanDelete => _editingKey is not null;
    public bool IsDirty => _allFields.Any(item => item.IsDirty);

    public ICommand AddCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }
    public ICommand BrowseLogoCommand { get; }
    public ICommand BrowseBackdropCommand { get; }

    private readonly PicturePack _pictures;

    public CompanyBrandsViewModel(string databasePath, object companyUid, Action back)
    {
        _pictures = PicturePack.ForDatabase(databasePath);
        _database = new CompanyRecordsDatabaseService(databasePath);
        _companyUid = companyUid;
        _back = back;

        Navigation = CompanySectionCatalog.Sections
            .Select(s => new WorkerEditorNavigationItem(s.Key, s.Label, new RelayCommand(() => NavigateTo(s.Key))))
            .ToArray();

        AddCommand = new RelayCommand(AddNew);
        SaveCommand = new RelayCommand(Save);
        DeleteCommand = new RelayCommand(DeleteCurrent);
        BackCommand = new RelayCommand(GoBack);
        BrowseLogoCommand = new RelayCommand(BrowseLogo);
        BrowseBackdropCommand = new RelayCommand(BrowseBackdrop);

        _data = _database.Read("tblCompanyBrand", multipleRecords: true, _companyUid);
        Reload(selectKey: null);
    }

    private void Reload(object? selectKey)
    {
        _suppressSelection = true;
        try
        {
            Available = _data.Available;
            Brands = _data.Rows;
            Status = _data.Error ?? $"{_data.Rows.Count} brand(s) for {_data.CompanyDisplayName}.";

            if (selectKey is not null)
                _selectedBrand = _data.Rows.FirstOrDefault(r => Equals(r.Key, selectKey)) ?? _data.Rows.FirstOrDefault();
            else
                _selectedBrand = _data.Rows.FirstOrDefault();

            OnPropertyChanged(nameof(SelectedBrand));
            OnPropertyChanged(nameof(HasSelection));
        }
        finally
        {
            _suppressSelection = false;
        }

        LoadSelectedOrNew();
    }

    private void LoadSelectedOrNew()
    {
        if (_selectedBrand is not null)
        {
            _editingKey = _selectedBrand.Key;
            BuildFields(_selectedBrand.Values);
        }
        else
        {
            _editingKey = null;
            BuildFields(new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase));
        }
    }

    private void AddNew()
    {
        if (!Available) return;
        if (IsDirty && !ConfirmDiscard()) return;

        _suppressSelection = true;
        try
        {
            _selectedBrand = null;
            OnPropertyChanged(nameof(SelectedBrand));
            OnPropertyChanged(nameof(HasSelection));
        }
        finally
        {
            _suppressSelection = false;
        }

        _editingKey = null;
        BuildFields(new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase));
        Status = $"Adding new Brand for {_data.CompanyDisplayName}.";
    }

    private void BuildFields(IReadOnlyDictionary<string, object?> values)
    {
        var fields = new List<CompanyEditableField>();
        CompanyEditableField Make(string col, string label, CompanyFieldKind kind,
            IReadOnlyList<WorkerOption>? opts = null, int defaultCode = 0)
        {
            values.TryGetValue(col, out var raw);
            var item = new CompanyEditableField(col, label, kind, raw, opts, defaultCode);
            fields.Add(item);
            return item;
        }

        BrandName = Make("BrandName", "Brand Name", CompanyFieldKind.Text);
        BrandLevel = Make("BrandLevel", "Brand Level", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.BrandLevel, 1);
        BrandFocus = Make("BrandFocus", "Brand Focus", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.BrandFocus, 0);
        ProductPreset = Make("ProductPreset", "Product Preset", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.ProductPresets, 0);
        CrowdExpressiveness = Make("CrowdExpressiveness", "Crowd Expressiveness", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.CrowdExpressiveness, 3);
        CrowdTemperament = Make("CrowdTemperament", "Crowd Temperament", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.CrowdTemperament, 1);
        Logo = Make("Logo", "Logo", CompanyFieldKind.Text);
        Backdrop = Make("Backdrop", "Backdrop", CompanyFieldKind.Text);
        Announcer1 = Make("Announcer1", "Announcer 1", CompanyFieldKind.CodedSelection, _data.Workers, 0);
        Announcer2 = Make("Announcer2", "Announcer 2", CompanyFieldKind.CodedSelection, _data.Workers, 0);
        Announcer3 = Make("Announcer3", "Announcer 3", CompanyFieldKind.CodedSelection, _data.Workers, 0);

        _allFields = fields;

        Logo.PropertyChanged += OnLogoChanged;
        Backdrop.PropertyChanged += OnBackdropChanged;

        RefreshImages();
        NotifyAllFieldProperties();
    }

    private void OnLogoChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CompanyEditableField.Text))
            LogoImage = CompanyEditableField.TryLoadPicture(_pictures, Logo?.Text, "Logos", "Brands");
    }

    private void OnBackdropChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CompanyEditableField.Text))
            BackdropImage = CompanyEditableField.TryLoadPicture(_pictures, Backdrop?.Text, "Brand_Backdrops", "Backdrops", "Brands");
    }

    private void RefreshImages()
    {
        LogoImage = CompanyEditableField.TryLoadPicture(_pictures, Logo?.Text, "Logos", "Brands");
        BackdropImage = CompanyEditableField.TryLoadPicture(_pictures, Backdrop?.Text, "Brand_Backdrops", "Backdrops", "Brands");
    }

    private void BrowseLogo()
    {
        var initialDir = _pictures.BrowseDirectory("Logos");
        var dialog = new OpenFileDialog
        {
            Title = "Select Brand Logo",
            Filter = "Image Files (*.png;*.jpg;*.jpeg;*.gif)|*.png;*.jpg;*.jpeg;*.gif|All Files (*.*)|*.*",
            InitialDirectory = Directory.Exists(initialDir) ? initialDir : ""
        };
        if (dialog.ShowDialog() == true && _pictures.TryImport(dialog.FileName, "Logos", out var name))
            Logo.Text = name;
    }

    private void BrowseBackdrop()
    {
        var initialDir = _pictures.BrowseDirectory("Brand_Backdrops");
        var dialog = new OpenFileDialog
        {
            Title = "Select Brand Backdrop",
            Filter = "Image Files (*.png;*.jpg;*.jpeg;*.gif)|*.png;*.jpg;*.jpeg;*.gif|All Files (*.*)|*.*",
            InitialDirectory = Directory.Exists(initialDir) ? initialDir : ""
        };
        if (dialog.ShowDialog() == true && _pictures.TryImport(dialog.FileName, "Brand_Backdrops", out var name))
            Backdrop.Text = name;
    }

    private void Save()
    {
        if (!Available) return;
        if (string.IsNullOrWhiteSpace(BrandName.Text))
        {
            MessageBox.Show("Enter a Brand Name before saving.", "Brands", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            var payload = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in _allFields)
                payload[item.Column] = item.ToDatabaseValue();

            var savedKey = _database.Save("tblCompanyBrand", multipleRecords: true, _companyUid, _editingKey, payload);
            foreach (var item in _allFields)
                item.MarkClean();

            _data = _database.Read("tblCompanyBrand", multipleRecords: true, _companyUid);
            Reload(savedKey);
            Status = $"Saved brand '{BrandName.Text}'.";
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            MessageBox.Show(Status, "Brands", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void DeleteCurrent()
    {
        if (_editingKey is null) return;
        if (MessageBox.Show($"Delete brand '{BrandName.Text}'?", "Brands",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        try
        {
            _database.Delete("tblCompanyBrand", _editingKey);
            _editingKey = null;
            _data = _database.Read("tblCompanyBrand", multipleRecords: true, _companyUid);
            Reload(selectKey: null);
            Status = "Deleted brand.";
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            MessageBox.Show(Status, "Brands", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void NavigateTo(string key)
    {
        if (key.Equals("brands", StringComparison.OrdinalIgnoreCase)) return;
        if (!ConfirmDiscard()) return;
        NavigateSection?.Invoke(key);
    }

    private void GoBack()
    {
        if (!ConfirmDiscard()) return;
        _back();
    }

    private bool ConfirmDiscard() =>
        !IsDirty || MessageBox.Show("You have unsaved Brand changes. Leave without saving?",
            "Brands", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    private void NotifyAllFieldProperties()
    {
        string[] names =
        [
            nameof(BrandName), nameof(BrandLevel), nameof(BrandFocus),
            nameof(ProductPreset), nameof(CrowdExpressiveness), nameof(CrowdTemperament),
            nameof(Logo), nameof(Backdrop),
            nameof(Announcer1), nameof(Announcer2), nameof(Announcer3),
            nameof(CanDelete)
        ];
        foreach (var n in names) OnPropertyChanged(n);
    }
}