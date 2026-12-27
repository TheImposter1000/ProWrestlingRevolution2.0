using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using PWR.Database;
using PWR.Editor;
using PWR.Services;
using PWR.Views;

namespace PWR.ViewModels;

/// <summary>
/// Solo Database Editor ViewModel for Podcasts (tblPodcast).
/// Maps all 19 columns of tblPodcast onto Podcast_Editor.png.
/// </summary>
public sealed class PodcastEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> DefaultPodcastTypeOptions = DatabaseClassificationCatalog.PodcastType;

    public static readonly IReadOnlyList<WorkerOption> DefaultProductionFormatOptions = DatabaseClassificationCatalog.PodcastFormat;

    public static readonly IReadOnlyList<WorkerOption> DefaultReleaseFrequencyOptions = DatabaseClassificationCatalog.PodcastFrequency;

    private readonly string _databasePath;
    private readonly Action _back;

    private int? _uid;
    private string _name = "";
    private string _description = "";
    private string _logo = "";
    private BitmapSource? _logoPreview;
    private int _podcastType;
    private int _productionFormat = 1;
    private bool _isActive = true;

    private int _ownerCompanyUid;
    private int _ownerWorkerUid;
    private DateTime? _establishmentDate;
    private DateTime? _closureDate;
    private int _releaseFrequency = 2;
    private DateTime? _nextReleaseDate;

    private int _associatedEventUid;
    private int _associatedTVShowUid;

    private int _host1Uid;
    private int _host2Uid;
    private int _host3Uid;
    private int _host4Uid;

    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> Companies { get; }
    public IReadOnlyList<WorkerOption> Workers { get; }
    public IReadOnlyList<WorkerOption> Events { get; }
    public IReadOnlyList<WorkerOption> TVShows { get; }
    public IReadOnlyList<WorkerOption> PodcastTypeOptions => DefaultPodcastTypeOptions;
    public IReadOnlyList<WorkerOption> ProductionFormatOptions => DefaultProductionFormatOptions;
    public IReadOnlyList<WorkerOption> ReleaseFrequencyOptions => DefaultReleaseFrequencyOptions;

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING PODCAST #{_uid}" : "NEW PODCAST";

    public string Name { get => _name; set { if (Set(ref _name, value ?? "")) MarkDirty(); } }
    public string Description { get => _description; set { if (Set(ref _description, value ?? "")) MarkDirty(); } }
    public string Logo { get => _logo; set { if (Set(ref _logo, value ?? "")) { LoadLogoPreview(); MarkDirty(); } } }
    public BitmapSource? LogoPreview { get => _logoPreview; private set => Set(ref _logoPreview, value); }
    public int PodcastType { get => _podcastType; set { if (Set(ref _podcastType, value)) MarkDirty(); } }
    public int ProductionFormat { get => _productionFormat; set { if (Set(ref _productionFormat, value)) MarkDirty(); } }
    public bool IsActive { get => _isActive; set { if (Set(ref _isActive, value)) MarkDirty(); } }

    public int OwnerCompanyUid { get => _ownerCompanyUid; set { if (Set(ref _ownerCompanyUid, value)) MarkDirty(); } }
    public int OwnerWorkerUid { get => _ownerWorkerUid; set { if (Set(ref _ownerWorkerUid, value)) MarkDirty(); } }
    public DateTime? EstablishmentDate { get => _establishmentDate; set { if (Set(ref _establishmentDate, value)) MarkDirty(); } }
    public DateTime? ClosureDate { get => _closureDate; set { if (Set(ref _closureDate, value)) MarkDirty(); } }
    public int ReleaseFrequency { get => _releaseFrequency; set { if (Set(ref _releaseFrequency, value)) MarkDirty(); } }
    public DateTime? NextReleaseDate { get => _nextReleaseDate; set { if (Set(ref _nextReleaseDate, value)) MarkDirty(); } }

    public int AssociatedEventUid { get => _associatedEventUid; set { if (Set(ref _associatedEventUid, value)) MarkDirty(); } }
    public int AssociatedTVShowUid { get => _associatedTVShowUid; set { if (Set(ref _associatedTVShowUid, value)) MarkDirty(); } }

    public int Host1Uid { get => _host1Uid; set { if (Set(ref _host1Uid, value)) MarkDirty(); } }
    public int Host2Uid { get => _host2Uid; set { if (Set(ref _host2Uid, value)) MarkDirty(); } }
    public int Host3Uid { get => _host3Uid; set { if (Set(ref _host3Uid, value)) MarkDirty(); } }
    public int Host4Uid { get => _host4Uid; set { if (Set(ref _host4Uid, value)) MarkDirty(); } }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand PickLogoCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public PodcastEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        Companies = LoadLookup("SELECT [FedUID], [Name] FROM [tblCompany] ORDER BY [Name]", "None (Independent)", "Company");
        Workers = LoadLookup("SELECT [WorkerUID], [Name] FROM [tblWorker] ORDER BY [Name]", "None", "Worker");
        Events = LoadLookup("SELECT [UID], [Name] FROM [tblEvent] ORDER BY [Name]", "None", "Event");
        TVShows = LoadLookup("SELECT [UID], [Name] FROM [tblTVShow] ORDER BY [Name]", "None", "TV Show");

        PickLogoCommand = new RelayCommand(PickLogo);
        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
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

    private void PickLogo()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select Podcast Artwork",
            Filter = "Image Files (*.png;*.jpg;*.jpeg;*.webp)|*.png;*.jpg;*.jpeg;*.webp|All Files (*.*)|*.*"
        };
        if (dialog.ShowDialog() == true)
        {
            Logo = Path.GetFileName(dialog.FileName);
            LoadLogoFromPath(dialog.FileName);
        }
    }

    private void LoadLogoPreview()
    {
        if (string.IsNullOrWhiteSpace(_logo))
        {
            LogoPreview = null;
            return;
        }

        if (File.Exists(_logo))
        {
            LoadLogoFromPath(_logo);
            return;
        }

        var dbDir = Path.GetDirectoryName(_databasePath) ?? "";
        var candidates = new[]
        {
            Path.Combine(dbDir, "Logos", _logo),
            Path.Combine(dbDir, "Podcasts", _logo),
            Path.Combine(dbDir, "Pictures", "Logos", _logo),
            Path.Combine(dbDir, _logo)
        };
        var hit = candidates.FirstOrDefault(File.Exists);
        if (hit is not null) LoadLogoFromPath(hit);
        else LogoPreview = null;
    }

    private void LoadLogoFromPath(string path)
    {
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();
            LogoPreview = bmp;
        }
        catch
        {
            LogoPreview = null;
        }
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

    private IReadOnlyList<WorkerOption> LoadLookup(string sql, string noneLabel, string fallbackPrefix)
    {
        var list = new List<WorkerOption> { new(0, noneLabel) };
        try
        {
            using var connection = OpenConnection(readOnly: true);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = sql;
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                if (reader.IsDBNull(0)) continue;
                var id = Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture);
                var label = reader.IsDBNull(1)
                    ? $"{fallbackPrefix} #{id}"
                    : Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture) ?? $"{fallbackPrefix} #{id}";
                list.Add(new WorkerOption(id, label));
            }
        }
        catch
        {
            // Keep default None option
        }
        return list.ToArray();
    }

    private void LoadRecord(int uid)
    {
        _isLoading = true;
        try
        {
            using var connection = OpenConnection(readOnly: true);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                SELECT [UID], [Name], [Description], [Logo], [PodcastType], [ProductionFormat],
                       [OwnerFedUID], [OwnerWorkerUID], [EstablishmentDate], [ClosureDate],
                       [ReleaseFrequency], [NextReleaseDate], [AssociatedEventUID], [AssociatedTVShowUID],
                       [IsActive], [Host1], [Host2], [Host3], [Host4]
                FROM [tblPodcast]
                WHERE [UID] = ?
                """;
            cmd.Parameters.Add("?", OleDbType.Integer).Value = uid;

            using var r = cmd.ExecuteReader();
            if (!r.Read())
            {
                ResetForNewEntry();
                Status = "Selected Podcast was not found. Creating a new record.";
                return;
            }

            static string Str(OleDbDataReader rd, int idx) => rd.IsDBNull(idx) ? "" : Convert.ToString(rd.GetValue(idx), CultureInfo.InvariantCulture) ?? "";
            static int Int(OleDbDataReader rd, int idx) => rd.IsDBNull(idx) ? 0 : Convert.ToInt32(rd.GetValue(idx), CultureInfo.InvariantCulture);
            static DateTime? Dt(OleDbDataReader rd, int idx) => rd.IsDBNull(idx) ? null : Convert.ToDateTime(rd.GetValue(idx), CultureInfo.InvariantCulture);
            static bool Bool(OleDbDataReader rd, int idx) => !rd.IsDBNull(idx) && Convert.ToBoolean(rd.GetValue(idx), CultureInfo.InvariantCulture);

            _uid = uid;
            _name = Str(r, 1);
            _description = Str(r, 2);
            _logo = Str(r, 3);
            _podcastType = Int(r, 4);
            _productionFormat = Int(r, 5);
            _ownerCompanyUid = Int(r, 6);
            _ownerWorkerUid = Int(r, 7);
            _establishmentDate = Dt(r, 8);
            _closureDate = Dt(r, 9);
            _releaseFrequency = Int(r, 10);
            _nextReleaseDate = Dt(r, 11);
            _associatedEventUid = Int(r, 12);
            _associatedTVShowUid = Int(r, 13);
            _isActive = Bool(r, 14);
            _host1Uid = Int(r, 15);
            _host2Uid = Int(r, 16);
            _host3Uid = Int(r, 17);
            _host4Uid = Int(r, 18);

            LoadLogoPreview();
            _isDirty = false;
            NotifyAll();
            Status = $"Loaded podcast '{_name}'.";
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
            _description = "";
            _logo = "";
            _logoPreview = null;
            _podcastType = 0;
            _productionFormat = 1;
            _isActive = true;

            _ownerCompanyUid = 0;
            _ownerWorkerUid = 0;
            _establishmentDate = null;
            _closureDate = null;
            _releaseFrequency = 2;
            _nextReleaseDate = null;

            _associatedEventUid = 0;
            _associatedTVShowUid = 0;

            _host1Uid = 0;
            _host2Uid = 0;
            _host3Uid = 0;
            _host4Uid = 0;

            _isDirty = false;
            NotifyAll();
            Status = "Ready to create a new Podcast.";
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
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(Logo));
        OnPropertyChanged(nameof(LogoPreview));
        OnPropertyChanged(nameof(PodcastType));
        OnPropertyChanged(nameof(ProductionFormat));
        OnPropertyChanged(nameof(IsActive));

        OnPropertyChanged(nameof(OwnerCompanyUid));
        OnPropertyChanged(nameof(OwnerWorkerUid));
        OnPropertyChanged(nameof(EstablishmentDate));
        OnPropertyChanged(nameof(ClosureDate));
        OnPropertyChanged(nameof(ReleaseFrequency));
        OnPropertyChanged(nameof(NextReleaseDate));

        OnPropertyChanged(nameof(AssociatedEventUid));
        OnPropertyChanged(nameof(AssociatedTVShowUid));

        OnPropertyChanged(nameof(Host1Uid));
        OnPropertyChanged(nameof(Host2Uid));
        OnPropertyChanged(nameof(Host3Uid));
        OnPropertyChanged(nameof(Host4Uid));
    }

    private static byte ClampByte(int value) => (byte)Math.Clamp(value, 0, 255);

    private void AddCommonParameters(OleDbCommand cmd, string name)
    {
        cmd.Parameters.Add("?", OleDbType.VarWChar, 255).Value = name;
        cmd.Parameters.Add("?", OleDbType.LongVarWChar).Value = _description ?? "";
        cmd.Parameters.Add("?", OleDbType.VarWChar, 255).Value = (_logo ?? "").Trim();
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_podcastType);
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_productionFormat);
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _ownerCompanyUid;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _ownerWorkerUid;
        cmd.Parameters.Add("?", OleDbType.Date).Value = _establishmentDate.HasValue ? _establishmentDate.Value : DBNull.Value;
        cmd.Parameters.Add("?", OleDbType.Date).Value = _closureDate.HasValue ? _closureDate.Value : DBNull.Value;
        cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_releaseFrequency);
        cmd.Parameters.Add("?", OleDbType.Date).Value = _nextReleaseDate.HasValue ? _nextReleaseDate.Value : DBNull.Value;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _associatedEventUid;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _associatedTVShowUid;
        cmd.Parameters.Add("?", OleDbType.Boolean).Value = _isActive;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _host1Uid;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _host2Uid;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _host3Uid;
        cmd.Parameters.Add("?", OleDbType.Integer).Value = _host4Uid;
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var invalidClassification = DatabaseClassificationCatalog.InvalidSelection(
            ("Podcast Type", DatabaseClassificationCatalog.PodcastType, _podcastType),
            ("Production Format", DatabaseClassificationCatalog.PodcastFormat, _productionFormat));
        if (invalidClassification is null && _podcastType == 0)
            invalidClassification = DatabaseClassificationCatalog.InvalidSelection(
                ("Release Frequency", DefaultReleaseFrequencyOptions, _releaseFrequency));
        if (invalidClassification is not null)
        {
            PwrMessageBox.ShowWarning(invalidClassification, "Invalid Classification");
            return;
        }

        var trimmedName = (_name ?? "").Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            PwrMessageBox.ShowWarning("Enter a Podcast Name before saving.", "Podcast");
            return;
        }

        try
        {
            using var connection = OpenConnection(readOnly: false);

            if (_uid.HasValue)
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblPodcast]
                    SET [Name] = ?, [Description] = ?, [Logo] = ?, [PodcastType] = ?, [ProductionFormat] = ?,
                        [OwnerFedUID] = ?, [OwnerWorkerUID] = ?, [EstablishmentDate] = ?, [ClosureDate] = ?,
                        [ReleaseFrequency] = ?, [NextReleaseDate] = ?, [AssociatedEventUID] = ?, [AssociatedTVShowUID] = ?,
                        [IsActive] = ?, [Host1] = ?, [Host2] = ?, [Host3] = ?, [Host4] = ?
                    WHERE [UID] = ?
                    """;
                AddCommonParameters(cmd, trimmedName);
                cmd.Parameters.Add("?", OleDbType.Integer).Value = _uid.Value;
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = 1;
                using (var maxCmd = connection.CreateCommand())
                {
                    maxCmd.CommandText = "SELECT MAX([UID]) FROM [tblPodcast]";
                    var scalar = maxCmd.ExecuteScalar();
                    if (scalar is not null && scalar != DBNull.Value)
                        nextUid = Convert.ToInt32(scalar, CultureInfo.InvariantCulture) + 1;
                }

                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblPodcast]
                    ([UID], [Name], [Description], [Logo], [PodcastType], [ProductionFormat],
                     [OwnerFedUID], [OwnerWorkerUID], [EstablishmentDate], [ClosureDate],
                     [ReleaseFrequency], [NextReleaseDate], [AssociatedEventUID], [AssociatedTVShowUID],
                     [IsActive], [Host1], [Host2], [Host3], [Host4])
                    VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """;
                cmd.Parameters.Add("?", OleDbType.Integer).Value = nextUid;
                AddCommonParameters(cmd, trimmedName);
                cmd.ExecuteNonQuery();
                _uid = nextUid;
            }

            _isDirty = false;
            OnPropertyChanged(nameof(IsExistingRecord));
            OnPropertyChanged(nameof(ScreenSubtitle));

            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                ResetForNewEntry();
                Status = $"Saved podcast '{trimmedName}'. Ready for another entry.";
            }
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Unable to save Podcast.\n\n{ex.Message}", "Podcast");
        }
    }

    private void DeleteRecord()
    {
        if (!_uid.HasValue) return;

        if (!PwrMessageBox.Confirm($"Delete podcast '{_name}'?", "Delete Podcast"))
            return;

        try
        {
            using var connection = OpenConnection(readOnly: false);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblPodcast] WHERE [UID] = ?";
            cmd.Parameters.Add("?", OleDbType.Integer).Value = _uid.Value;
            cmd.ExecuteNonQuery();

            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Unable to delete Podcast.\n\n{ex.Message}", "Podcast");
        }
    }

    private void RequestBack()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes to this Podcast?", "Unsaved Changes"))
            return;
        _back();
    }
}