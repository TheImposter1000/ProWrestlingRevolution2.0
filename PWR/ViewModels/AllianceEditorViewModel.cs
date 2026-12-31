using System;
using System.Data.OleDb;
using System.Globalization;
using System.IO;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using PWR.Database;
using PWR.Services;
using PWR.Views;

namespace PWR.ViewModels;

/// <summary>
/// Solo Database Editor ViewModel for Alliances (tblAlliance).
/// Maps all 48 columns of tblAlliance.
/// </summary>
public sealed class AllianceEditorViewModel : ViewModelBase
{
    private readonly string _databasePath;
    private readonly Action _back;

    private int? _uid;
    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    // Identity & Profile
    private string _name = "";
    private string _logo = "";
    private string _backdrop = "";
    private BitmapSource? _logoImage;
    private BitmapSource? _backdropImage;
    private string _profile = "";
    private bool _active = true;
    private DateTime? _founded;
    private DateTime? _closed;
    private string _maxMembers = "12";

    // Alliance Type & Structure
    private bool _typePublic;
    private bool _typeConsortium;
    private bool _typeBordered;
    private bool _typeTerritorial;
    private bool _typeProtective;
    private bool _typeTrading;

    // Eligible Gender Divisions
    private bool _eligibleMenOnly = true;
    private bool _eligibleWomenOnly = true;
    private bool _eligibleIntegratedDivision = true;

    // Eligible Game Areas
    private bool _eligibleUnitedStates;
    private bool _eligibleCanada;
    private bool _eligibleMexico;
    private bool _eligibleBritishIsles;
    private bool _eligibleEurope;
    private bool _eligibleJapan;
    private bool _eligibleIndia;
    private bool _eligibleOceania;
    private bool _eligibleSouthAmerica;
    private bool _eligibleAfrica;
    private bool _eligibleContinentalAsia;

    // Eligible Company Sizes
    private bool _eligibleLocal;
    private bool _eligibleTerritorial;
    private bool _eligibleRegional;
    private bool _eligibleNational;
    private bool _eligibleContinental;
    private bool _eligibleInternational;
    private bool _eligibleGlobal;

    // Eligible Product Styles
    private bool _eligibleTraditional;
    private bool _eligibleMainstream;
    private bool _eligibleComedy;
    private bool _eligibleCult;
    private bool _eligibleRisque;
    private bool _eligibleModern;
    private bool _eligibleRealism;
    private bool _eligibleHyperRealism;
    private bool _eligibleHardcore;
    private bool _eligibleLuchaLibre;
    private bool _eligiblePure;
    private bool _eligibleDaredevil;

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING ALLIANCE #{_uid}" : "NEW ALLIANCE";

    public string Name { get => _name; set { if (Set(ref _name, value ?? "")) MarkDirty(); } }
    public string Logo { get => _logo; set { if (Set(ref _logo, value ?? "")) { RefreshImages(); MarkDirty(); } } }
    public string Backdrop { get => _backdrop; set { if (Set(ref _backdrop, value ?? "")) { RefreshImages(); MarkDirty(); } } }
    public BitmapSource? LogoImage { get => _logoImage; private set => Set(ref _logoImage, value); }
    public BitmapSource? BackdropImage { get => _backdropImage; private set => Set(ref _backdropImage, value); }
    public string Profile { get => _profile; set { if (Set(ref _profile, value ?? "")) MarkDirty(); } }
    public bool Active { get => _active; set { if (Set(ref _active, value)) MarkDirty(); } }
    public DateTime? Founded { get => _founded; set { if (Set(ref _founded, value)) MarkDirty(); } }
    public DateTime? Closed { get => _closed; set { if (Set(ref _closed, value)) MarkDirty(); } }
    public string MaxMembers { get => _maxMembers; set { if (Set(ref _maxMembers, value ?? "")) MarkDirty(); } }

    // Alliance Type & Structure
    public bool TypePublic { get => _typePublic; set { if (Set(ref _typePublic, value)) MarkDirty(); } }
    public bool TypeConsortium { get => _typeConsortium; set { if (Set(ref _typeConsortium, value)) MarkDirty(); } }
    public bool TypeBordered { get => _typeBordered; set { if (Set(ref _typeBordered, value)) MarkDirty(); } }
    public bool TypeTerritorial { get => _typeTerritorial; set { if (Set(ref _typeTerritorial, value)) MarkDirty(); } }
    public bool TypeProtective { get => _typeProtective; set { if (Set(ref _typeProtective, value)) MarkDirty(); } }
    public bool TypeTrading { get => _typeTrading; set { if (Set(ref _typeTrading, value)) MarkDirty(); } }

    // Eligible Gender Divisions
    public bool EligibleMenOnly { get => _eligibleMenOnly; set { if (Set(ref _eligibleMenOnly, value)) MarkDirty(); } }
    public bool EligibleWomenOnly { get => _eligibleWomenOnly; set { if (Set(ref _eligibleWomenOnly, value)) MarkDirty(); } }
    public bool EligibleIntegratedDivision { get => _eligibleIntegratedDivision; set { if (Set(ref _eligibleIntegratedDivision, value)) MarkDirty(); } }

    // Eligible Game Areas
    public bool EligibleUnitedStates { get => _eligibleUnitedStates; set { if (Set(ref _eligibleUnitedStates, value)) MarkDirty(); } }
    public bool EligibleCanada { get => _eligibleCanada; set { if (Set(ref _eligibleCanada, value)) MarkDirty(); } }
    public bool EligibleMexico { get => _eligibleMexico; set { if (Set(ref _eligibleMexico, value)) MarkDirty(); } }
    public bool EligibleBritishIsles { get => _eligibleBritishIsles; set { if (Set(ref _eligibleBritishIsles, value)) MarkDirty(); } }
    public bool EligibleEurope { get => _eligibleEurope; set { if (Set(ref _eligibleEurope, value)) MarkDirty(); } }
    public bool EligibleJapan { get => _eligibleJapan; set { if (Set(ref _eligibleJapan, value)) MarkDirty(); } }
    public bool EligibleIndia { get => _eligibleIndia; set { if (Set(ref _eligibleIndia, value)) MarkDirty(); } }
    public bool EligibleOceania { get => _eligibleOceania; set { if (Set(ref _eligibleOceania, value)) MarkDirty(); } }
    public bool EligibleSouthAmerica { get => _eligibleSouthAmerica; set { if (Set(ref _eligibleSouthAmerica, value)) MarkDirty(); } }
    public bool EligibleAfrica { get => _eligibleAfrica; set { if (Set(ref _eligibleAfrica, value)) MarkDirty(); } }
    public bool EligibleContinentalAsia { get => _eligibleContinentalAsia; set { if (Set(ref _eligibleContinentalAsia, value)) MarkDirty(); } }

    // Eligible Company Sizes
    public bool EligibleLocal { get => _eligibleLocal; set { if (Set(ref _eligibleLocal, value)) MarkDirty(); } }
    public bool EligibleTerritorial { get => _eligibleTerritorial; set { if (Set(ref _eligibleTerritorial, value)) MarkDirty(); } }
    public bool EligibleRegional { get => _eligibleRegional; set { if (Set(ref _eligibleRegional, value)) MarkDirty(); } }
    public bool EligibleNational { get => _eligibleNational; set { if (Set(ref _eligibleNational, value)) MarkDirty(); } }
    public bool EligibleContinental { get => _eligibleContinental; set { if (Set(ref _eligibleContinental, value)) MarkDirty(); } }
    public bool EligibleInternational { get => _eligibleInternational; set { if (Set(ref _eligibleInternational, value)) MarkDirty(); } }
    public bool EligibleGlobal { get => _eligibleGlobal; set { if (Set(ref _eligibleGlobal, value)) MarkDirty(); } }

    // Eligible Product Styles
    public bool EligibleTraditional { get => _eligibleTraditional; set { if (Set(ref _eligibleTraditional, value)) MarkDirty(); } }
    public bool EligibleMainstream { get => _eligibleMainstream; set { if (Set(ref _eligibleMainstream, value)) MarkDirty(); } }
    public bool EligibleComedy { get => _eligibleComedy; set { if (Set(ref _eligibleComedy, value)) MarkDirty(); } }
    public bool EligibleCult { get => _eligibleCult; set { if (Set(ref _eligibleCult, value)) MarkDirty(); } }
    public bool EligibleRisque { get => _eligibleRisque; set { if (Set(ref _eligibleRisque, value)) MarkDirty(); } }
    public bool EligibleModern { get => _eligibleModern; set { if (Set(ref _eligibleModern, value)) MarkDirty(); } }
    public bool EligibleRealism { get => _eligibleRealism; set { if (Set(ref _eligibleRealism, value)) MarkDirty(); } }
    public bool EligibleHyperRealism { get => _eligibleHyperRealism; set { if (Set(ref _eligibleHyperRealism, value)) MarkDirty(); } }
    public bool EligibleHardcore { get => _eligibleHardcore; set { if (Set(ref _eligibleHardcore, value)) MarkDirty(); } }
    public bool EligibleLuchaLibre { get => _eligibleLuchaLibre; set { if (Set(ref _eligibleLuchaLibre, value)) MarkDirty(); } }
    public bool EligiblePure { get => _eligiblePure; set { if (Set(ref _eligiblePure, value)) MarkDirty(); } }
    public bool EligibleDaredevil { get => _eligibleDaredevil; set { if (Set(ref _eligibleDaredevil, value)) MarkDirty(); } }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand BrowseLogoCommand { get; }
    public ICommand BrowseBackdropCommand { get; }
    public ICommand SelectAllCommand { get; }
    public ICommand ClearAllCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    private readonly PicturePack _pictures;

    public AllianceEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _pictures = PicturePack.ForDatabase(databasePath);
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        BrowseLogoCommand = new RelayCommand(BrowseLogo);
        BrowseBackdropCommand = new RelayCommand(BrowseBackdrop);
        SelectAllCommand = new RelayCommand(() => SetAllEligibility(true));
        ClearAllCommand = new RelayCommand(() => SetAllEligibility(false));
        SaveCommand = new RelayCommand(SaveRecord);
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(RequestBack);

        if (recordKey is not null && int.TryParse(Convert.ToString(recordKey, CultureInfo.InvariantCulture), out var uid) && uid > 0)
        {
            LoadRecord(uid);
        }
        else
        {
            ResetForNewEntry();
        }
    }

    private void MarkDirty()
    {
        if (!_isLoading) _isDirty = true;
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

    private void RefreshImages()
    {
        LogoImage = string.IsNullOrWhiteSpace(_logo)
            ? null
            : CompanyEditableField.TryLoadPicture(_pictures, _logo, "Logos", "Alliances", "Banners");
        BackdropImage = string.IsNullOrWhiteSpace(_backdrop)
            ? null
            : CompanyEditableField.TryLoadPicture(_pictures, _backdrop, "Banners", "Backdrops", "Logos", "Alliances");
    }

    private void BrowseLogo()
    {
        var folder = _pictures.BrowseDirectory("Logos");
        var dialog = new OpenFileDialog
        {
            Title = "Select Alliance Logo",
            Filter = "Pictures (*.png;*.jpg;*.jpeg;*.gif)|*.png;*.jpg;*.jpeg;*.gif",
            InitialDirectory = Directory.Exists(folder) ? folder : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            CheckFileExists = true
        };
        if (dialog.ShowDialog() != true) return;
        if (!_pictures.TryImport(dialog.FileName, "Logos", out var name)) return;
        Logo = name;
        Status = $"Selected logo: {Logo}";
    }

    private void BrowseBackdrop()
    {
        var folder = _pictures.BrowseDirectory("Banners");
        if (!Directory.Exists(folder)) folder = _pictures.BrowseDirectory("Logos");
        var dialog = new OpenFileDialog
        {
            Title = "Select Alliance Backdrop",
            Filter = "Pictures (*.png;*.jpg;*.jpeg;*.gif)|*.png;*.jpg;*.jpeg;*.gif",
            InitialDirectory = Directory.Exists(folder) ? folder : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            CheckFileExists = true
        };
        if (dialog.ShowDialog() != true) return;
        if (!_pictures.TryImport(dialog.FileName, "Banners", out var name)) return;
        Backdrop = name;
        Status = $"Selected backdrop: {Backdrop}";
    }

    private void SetAllEligibility(bool value)
    {
        EligibleMenOnly = value;
        EligibleWomenOnly = value;
        EligibleIntegratedDivision = value;

        EligibleUnitedStates = value;
        EligibleCanada = value;
        EligibleMexico = value;
        EligibleBritishIsles = value;
        EligibleEurope = value;
        EligibleJapan = value;
        EligibleIndia = value;
        EligibleOceania = value;
        EligibleSouthAmerica = value;
        EligibleAfrica = value;
        EligibleContinentalAsia = value;

        EligibleLocal = value;
        EligibleTerritorial = value;
        EligibleRegional = value;
        EligibleNational = value;
        EligibleContinental = value;
        EligibleInternational = value;
        EligibleGlobal = value;

        EligibleTraditional = value;
        EligibleMainstream = value;
        EligibleComedy = value;
        EligibleCult = value;
        EligibleRisque = value;
        EligibleModern = value;
        EligibleRealism = value;
        EligibleHyperRealism = value;
        EligibleHardcore = value;
        EligibleLuchaLibre = value;
        EligiblePure = value;
        EligibleDaredevil = value;

        Status = value ? "Selected all eligibility options." : "Cleared all eligibility options.";
    }

    private void LoadRecord(int uid)
    {
        _isLoading = true;
        try
        {
            using var connection = OpenConnection(readOnly: true);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                SELECT [UID], [Name], [Logo], [Backdrop], [Profile], [Active], [Founded], [Closed], [MaxMembers],
                       [TypePublic], [TypeConsortium], [TypeBordered], [TypeTerritorial], [TypeProtective], [TypeTrading],
                       [EligibleUnitedStates], [EligibleCanada], [EligibleMexico], [EligibleBritishIsles], [EligibleEurope],
                       [EligibleJapan], [EligibleIndia], [EligibleOceania], [EligibleSouthAmerica], [EligibleAfrica], [EligibleContinentalAsia],
                       [EligibleLocal], [EligibleTerritorial], [EligibleRegional], [EligibleNational], [EligibleContinental],
                       [EligibleInternational], [EligibleGlobal],
                       [EligibleTraditional], [EligibleMainstream], [EligibleComedy], [EligibleCult], [EligibleRisque], [EligibleModern],
                       [EligibleRealism], [EligibleHyperRealism], [EligibleHardcore], [EligibleLuchaLibre], [EligiblePure], [EligibleDaredevil],
                       [EligibleMenOnly], [EligibleWomenOnly], [EligibleIntegratedDivision]
                FROM [tblAlliance]
                WHERE [UID] = ?
                """;
            cmd.Parameters.AddWithValue("?", uid);

            using var r = cmd.ExecuteReader();
            if (!r.Read())
            {
                ResetForNewEntry();
                Status = "Selected alliance was not found. Creating a new alliance.";
                return;
            }

            static string Str(OleDbDataReader rd, int idx) => rd.IsDBNull(idx) ? "" : Convert.ToString(rd.GetValue(idx), CultureInfo.InvariantCulture) ?? "";
            static bool Bool(OleDbDataReader rd, int idx) => !rd.IsDBNull(idx) && Convert.ToBoolean(rd.GetValue(idx), CultureInfo.InvariantCulture);
            static DateTime? Dt(OleDbDataReader rd, int idx) => rd.IsDBNull(idx) ? null : Convert.ToDateTime(rd.GetValue(idx), CultureInfo.InvariantCulture);

            _uid = uid;
            _name = Str(r, 1);
            _logo = Str(r, 2);
            _backdrop = Str(r, 3);
            _profile = Str(r, 4);
            _active = Bool(r, 5);
            _founded = Dt(r, 6);
            _closed = Dt(r, 7);
            _maxMembers = (r.IsDBNull(8) ? 12 : Convert.ToInt32(r.GetValue(8), CultureInfo.InvariantCulture)).ToString(CultureInfo.InvariantCulture);

            _typePublic = Bool(r, 9);
            _typeConsortium = Bool(r, 10);
            _typeBordered = Bool(r, 11);
            _typeTerritorial = Bool(r, 12);
            _typeProtective = Bool(r, 13);
            _typeTrading = Bool(r, 14);

            _eligibleUnitedStates = Bool(r, 15);
            _eligibleCanada = Bool(r, 16);
            _eligibleMexico = Bool(r, 17);
            _eligibleBritishIsles = Bool(r, 18);
            _eligibleEurope = Bool(r, 19);
            _eligibleJapan = Bool(r, 20);
            _eligibleIndia = Bool(r, 21);
            _eligibleOceania = Bool(r, 22);
            _eligibleSouthAmerica = Bool(r, 23);
            _eligibleAfrica = Bool(r, 24);
            _eligibleContinentalAsia = Bool(r, 25);

            _eligibleLocal = Bool(r, 26);
            _eligibleTerritorial = Bool(r, 27);
            _eligibleRegional = Bool(r, 28);
            _eligibleNational = Bool(r, 29);
            _eligibleContinental = Bool(r, 30);
            _eligibleInternational = Bool(r, 31);
            _eligibleGlobal = Bool(r, 32);

            _eligibleTraditional = Bool(r, 33);
            _eligibleMainstream = Bool(r, 34);
            _eligibleComedy = Bool(r, 35);
            _eligibleCult = Bool(r, 36);
            _eligibleRisque = Bool(r, 37);
            _eligibleModern = Bool(r, 38);
            _eligibleRealism = Bool(r, 39);
            _eligibleHyperRealism = Bool(r, 40);
            _eligibleHardcore = Bool(r, 41);
            _eligibleLuchaLibre = Bool(r, 42);
            _eligiblePure = Bool(r, 43);
            _eligibleDaredevil = Bool(r, 44);

            _eligibleMenOnly = Bool(r, 45);
            _eligibleWomenOnly = Bool(r, 46);
            _eligibleIntegratedDivision = Bool(r, 47);

            RefreshImages();
            NotifyAll();
            _isDirty = false;
            Status = $"Loaded alliance '{_name}'.";
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void ResetForNewEntry()
    {
        _isLoading = true;
        try
        {
            _uid = null;
            _name = "";
            _logo = "";
            _backdrop = "";
            _profile = "";
            _active = true;
            _founded = null;
            _closed = null;
            _maxMembers = "12";

            _typePublic = true;
            _typeConsortium = false;
            _typeBordered = false;
            _typeTerritorial = false;
            _typeProtective = false;
            _typeTrading = true;

            _eligibleMenOnly = true;
            _eligibleWomenOnly = true;
            _eligibleIntegratedDivision = true;

            _eligibleUnitedStates = false;
            _eligibleCanada = false;
            _eligibleMexico = false;
            _eligibleBritishIsles = false;
            _eligibleEurope = false;
            _eligibleJapan = false;
            _eligibleIndia = false;
            _eligibleOceania = false;
            _eligibleSouthAmerica = false;
            _eligibleAfrica = false;
            _eligibleContinentalAsia = false;

            _eligibleLocal = false;
            _eligibleTerritorial = false;
            _eligibleRegional = false;
            _eligibleNational = false;
            _eligibleContinental = false;
            _eligibleInternational = false;
            _eligibleGlobal = false;

            _eligibleTraditional = false;
            _eligibleMainstream = false;
            _eligibleComedy = false;
            _eligibleCult = false;
            _eligibleRisque = false;
            _eligibleModern = false;
            _eligibleRealism = false;
            _eligibleHyperRealism = false;
            _eligibleHardcore = false;
            _eligibleLuchaLibre = false;
            _eligiblePure = false;
            _eligibleDaredevil = false;

            RefreshImages();
            NotifyAll();
            _isDirty = false;
            Status = "Enter alliance details and eligibility settings.";
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Logo));
        OnPropertyChanged(nameof(Backdrop));
        OnPropertyChanged(nameof(Profile));
        OnPropertyChanged(nameof(Active));
        OnPropertyChanged(nameof(Founded));
        OnPropertyChanged(nameof(Closed));
        OnPropertyChanged(nameof(MaxMembers));

        OnPropertyChanged(nameof(TypePublic));
        OnPropertyChanged(nameof(TypeConsortium));
        OnPropertyChanged(nameof(TypeBordered));
        OnPropertyChanged(nameof(TypeTerritorial));
        OnPropertyChanged(nameof(TypeProtective));
        OnPropertyChanged(nameof(TypeTrading));

        OnPropertyChanged(nameof(EligibleMenOnly));
        OnPropertyChanged(nameof(EligibleWomenOnly));
        OnPropertyChanged(nameof(EligibleIntegratedDivision));

        OnPropertyChanged(nameof(EligibleUnitedStates));
        OnPropertyChanged(nameof(EligibleCanada));
        OnPropertyChanged(nameof(EligibleMexico));
        OnPropertyChanged(nameof(EligibleBritishIsles));
        OnPropertyChanged(nameof(EligibleEurope));
        OnPropertyChanged(nameof(EligibleJapan));
        OnPropertyChanged(nameof(EligibleIndia));
        OnPropertyChanged(nameof(EligibleOceania));
        OnPropertyChanged(nameof(EligibleSouthAmerica));
        OnPropertyChanged(nameof(EligibleAfrica));
        OnPropertyChanged(nameof(EligibleContinentalAsia));

        OnPropertyChanged(nameof(EligibleLocal));
        OnPropertyChanged(nameof(EligibleTerritorial));
        OnPropertyChanged(nameof(EligibleRegional));
        OnPropertyChanged(nameof(EligibleNational));
        OnPropertyChanged(nameof(EligibleContinental));
        OnPropertyChanged(nameof(EligibleInternational));
        OnPropertyChanged(nameof(EligibleGlobal));

        OnPropertyChanged(nameof(EligibleTraditional));
        OnPropertyChanged(nameof(EligibleMainstream));
        OnPropertyChanged(nameof(EligibleComedy));
        OnPropertyChanged(nameof(EligibleCult));
        OnPropertyChanged(nameof(EligibleRisque));
        OnPropertyChanged(nameof(EligibleModern));
        OnPropertyChanged(nameof(EligibleRealism));
        OnPropertyChanged(nameof(EligibleHyperRealism));
        OnPropertyChanged(nameof(EligibleHardcore));
        OnPropertyChanged(nameof(EligibleLuchaLibre));
        OnPropertyChanged(nameof(EligiblePure));
        OnPropertyChanged(nameof(EligibleDaredevil));
    }

    private void SaveRecord()
    {
        var trimmedName = _name.Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            PwrMessageBox.ShowWarning("Please enter an Alliance Name before saving.", "Missing Name");
            return;
        }

        var maxMembersValue = int.TryParse(_maxMembers.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedMax)
            ? (byte)Math.Clamp(parsedMax, 0, 255)
            : (byte)12;

        try
        {
            using var connection = OpenConnection(readOnly: false);

            if (IsExistingRecord)
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblAlliance]
                    SET [Name] = ?, [Logo] = ?, [Backdrop] = ?, [Profile] = ?, [Active] = ?,
                        [Founded] = ?, [Closed] = ?, [MaxMembers] = ?,
                        [TypePublic] = ?, [TypeConsortium] = ?, [TypeBordered] = ?, [TypeTerritorial] = ?, [TypeProtective] = ?, [TypeTrading] = ?,
                        [EligibleUnitedStates] = ?, [EligibleCanada] = ?, [EligibleMexico] = ?, [EligibleBritishIsles] = ?, [EligibleEurope] = ?,
                        [EligibleJapan] = ?, [EligibleIndia] = ?, [EligibleOceania] = ?, [EligibleSouthAmerica] = ?, [EligibleAfrica] = ?, [EligibleContinentalAsia] = ?,
                        [EligibleLocal] = ?, [EligibleTerritorial] = ?, [EligibleRegional] = ?, [EligibleNational] = ?, [EligibleContinental] = ?,
                        [EligibleInternational] = ?, [EligibleGlobal] = ?,
                        [EligibleTraditional] = ?, [EligibleMainstream] = ?, [EligibleComedy] = ?, [EligibleCult] = ?, [EligibleRisque] = ?, [EligibleModern] = ?,
                        [EligibleRealism] = ?, [EligibleHyperRealism] = ?, [EligibleHardcore] = ?, [EligibleLuchaLibre] = ?, [EligiblePure] = ?, [EligibleDaredevil] = ?,
                        [EligibleMenOnly] = ?, [EligibleWomenOnly] = ?, [EligibleIntegratedDivision] = ?
                    WHERE [UID] = ?
                    """;
                AddParameters(cmd, trimmedName, maxMembersValue);
                cmd.Parameters.AddWithValue("?", _uid!.Value);
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = GetNextUid(connection);
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblAlliance]
                        ([UID], [Name], [Logo], [Backdrop], [Profile], [Active], [Founded], [Closed], [MaxMembers],
                         [TypePublic], [TypeConsortium], [TypeBordered], [TypeTerritorial], [TypeProtective], [TypeTrading],
                         [EligibleUnitedStates], [EligibleCanada], [EligibleMexico], [EligibleBritishIsles], [EligibleEurope],
                         [EligibleJapan], [EligibleIndia], [EligibleOceania], [EligibleSouthAmerica], [EligibleAfrica], [EligibleContinentalAsia],
                         [EligibleLocal], [EligibleTerritorial], [EligibleRegional], [EligibleNational], [EligibleContinental],
                         [EligibleInternational], [EligibleGlobal],
                         [EligibleTraditional], [EligibleMainstream], [EligibleComedy], [EligibleCult], [EligibleRisque], [EligibleModern],
                         [EligibleRealism], [EligibleHyperRealism], [EligibleHardcore], [EligibleLuchaLibre], [EligiblePure], [EligibleDaredevil],
                         [EligibleMenOnly], [EligibleWomenOnly], [EligibleIntegratedDivision])
                    VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?,
                            ?, ?, ?, ?, ?, ?,
                            ?, ?, ?, ?, ?,
                            ?, ?, ?, ?, ?, ?,
                            ?, ?, ?, ?, ?,
                            ?, ?,
                            ?, ?, ?, ?, ?, ?,
                            ?, ?, ?, ?, ?, ?,
                            ?, ?, ?)
                    """;
                cmd.Parameters.AddWithValue("?", nextUid);
                AddParameters(cmd, trimmedName, maxMembersValue);
                cmd.ExecuteNonQuery();
                _uid = nextUid;
            }

            _name = trimmedName;
            _maxMembers = maxMembersValue.ToString(CultureInfo.InvariantCulture);
            OnPropertyChanged(nameof(Name));
            OnPropertyChanged(nameof(MaxMembers));
            OnPropertyChanged(nameof(IsExistingRecord));
            OnPropertyChanged(nameof(ScreenSubtitle));
            _isDirty = false;
            Status = $"Saved alliance '{trimmedName}'.";
            _back();
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Failed to save Alliance:\n{ex.Message}", "Save Error");
        }
    }

    private void AddParameters(OleDbCommand cmd, string trimmedName, byte maxMembersValue)
    {
        cmd.Parameters.AddWithValue("?", trimmedName);
        cmd.Parameters.AddWithValue("?", string.IsNullOrWhiteSpace(_logo) ? "" : _logo.Trim());
        cmd.Parameters.AddWithValue("?", string.IsNullOrWhiteSpace(_backdrop) ? "" : _backdrop.Trim());
        cmd.Parameters.AddWithValue("?", string.IsNullOrWhiteSpace(_profile) ? "" : _profile.Trim());
        cmd.Parameters.AddWithValue("?", _active);
        cmd.Parameters.AddWithValue("?", _founded.HasValue ? _founded.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("?", _closed.HasValue ? _closed.Value : DBNull.Value);
        cmd.Parameters.AddWithValue("?", maxMembersValue);

        cmd.Parameters.AddWithValue("?", _typePublic);
        cmd.Parameters.AddWithValue("?", _typeConsortium);
        cmd.Parameters.AddWithValue("?", _typeBordered);
        cmd.Parameters.AddWithValue("?", _typeTerritorial);
        cmd.Parameters.AddWithValue("?", _typeProtective);
        cmd.Parameters.AddWithValue("?", _typeTrading);

        cmd.Parameters.AddWithValue("?", _eligibleUnitedStates);
        cmd.Parameters.AddWithValue("?", _eligibleCanada);
        cmd.Parameters.AddWithValue("?", _eligibleMexico);
        cmd.Parameters.AddWithValue("?", _eligibleBritishIsles);
        cmd.Parameters.AddWithValue("?", _eligibleEurope);
        cmd.Parameters.AddWithValue("?", _eligibleJapan);
        cmd.Parameters.AddWithValue("?", _eligibleIndia);
        cmd.Parameters.AddWithValue("?", _eligibleOceania);
        cmd.Parameters.AddWithValue("?", _eligibleSouthAmerica);
        cmd.Parameters.AddWithValue("?", _eligibleAfrica);
        cmd.Parameters.AddWithValue("?", _eligibleContinentalAsia);

        cmd.Parameters.AddWithValue("?", _eligibleLocal);
        cmd.Parameters.AddWithValue("?", _eligibleTerritorial);
        cmd.Parameters.AddWithValue("?", _eligibleRegional);
        cmd.Parameters.AddWithValue("?", _eligibleNational);
        cmd.Parameters.AddWithValue("?", _eligibleContinental);
        cmd.Parameters.AddWithValue("?", _eligibleInternational);
        cmd.Parameters.AddWithValue("?", _eligibleGlobal);

        cmd.Parameters.AddWithValue("?", _eligibleTraditional);
        cmd.Parameters.AddWithValue("?", _eligibleMainstream);
        cmd.Parameters.AddWithValue("?", _eligibleComedy);
        cmd.Parameters.AddWithValue("?", _eligibleCult);
        cmd.Parameters.AddWithValue("?", _eligibleRisque);
        cmd.Parameters.AddWithValue("?", _eligibleModern);
        cmd.Parameters.AddWithValue("?", _eligibleRealism);
        cmd.Parameters.AddWithValue("?", _eligibleHyperRealism);
        cmd.Parameters.AddWithValue("?", _eligibleHardcore);
        cmd.Parameters.AddWithValue("?", _eligibleLuchaLibre);
        cmd.Parameters.AddWithValue("?", _eligiblePure);
        cmd.Parameters.AddWithValue("?", _eligibleDaredevil);

        cmd.Parameters.AddWithValue("?", _eligibleMenOnly);
        cmd.Parameters.AddWithValue("?", _eligibleWomenOnly);
        cmd.Parameters.AddWithValue("?", _eligibleIntegratedDivision);
    }

    private static int GetNextUid(OleDbConnection connection)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT MAX([UID]) FROM [tblAlliance]";
        var result = cmd.ExecuteScalar();
        return result is null || result == DBNull.Value
            ? 1
            : Convert.ToInt32(result, CultureInfo.InvariantCulture) + 1;
    }

    private void DeleteRecord()
    {
        if (!IsExistingRecord) return;
        if (!PwrMessageBox.Confirm($"Delete alliance '{_name}'?", "Delete Alliance"))
            return;

        try
        {
            using var connection = OpenConnection(readOnly: false);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblAlliance] WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("?", _uid!.Value);
            cmd.ExecuteNonQuery();

            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Failed to delete Alliance:\n{ex.Message}", "Delete Error");
        }
    }

    private void RequestBack()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes to this Alliance?", "Unsaved Changes"))
            return;
        _back();
    }
}