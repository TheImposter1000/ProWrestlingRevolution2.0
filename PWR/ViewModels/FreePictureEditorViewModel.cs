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
/// Solo Database Editor ViewModel for Free Pictures (tblFreePics).
/// Maps all 19 columns (natural PK: Picture) onto FreePictures_Editor.png.
/// </summary>
public sealed class FreePictureEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> DefaultGenderOptions =
    [
        new(0, "Male"),
        new(1, "Female"),
        new(2, "Non-Binary / Any")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultMaskColourOptions =
    [
        new(0, "None / Unspecified"),
        new(1, "Black"),
        new(2, "White"),
        new(3, "Red"),
        new(4, "Blue"),
        new(5, "Green"),
        new(6, "Yellow / Gold"),
        new(7, "Silver / Grey"),
        new(8, "Purple"),
        new(9, "Orange"),
        new(10, "Pink"),
        new(11, "Multi-Colour")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultHeightOptions =
    [
        new(0, "Very Short"),
        new(1, "Short"),
        new(2, "Below Average"),
        new(3, "Average"),
        new(4, "Above Average"),
        new(5, "Tall"),
        new(6, "Very Tall"),
        new(7, "Giant")
    ];

    private readonly string _databasePath;
    private readonly Action _back;

    private string? _originalPicture;
    private string _picture = "";
    private BitmapSource? _picturePreview;
    private int _gender;
    private bool _deleteAfterUse = true;
    private DateTime? _availableFrom = new DateTime(1990, 1, 1);
    private DateTime? _availableUntil;
    private bool _masked;
    private int _maskColour;
    private bool _bald;

    private bool _wrestler = true;
    private bool _referee;
    private bool _announcer;
    private bool _colourCommentator;
    private bool _manager;
    private bool _producer;
    private bool _personality;

    private string _minimumWeight = "140";
    private string _maximumWeight = "300";
    private int _minimumHeight = 1;
    private int _maximumHeight = 6;

    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> GenderOptions => DefaultGenderOptions;
    public IReadOnlyList<WorkerOption> MaskColourOptions => DefaultMaskColourOptions;
    public IReadOnlyList<WorkerOption> HeightOptions => DefaultHeightOptions;

    public bool IsExistingRecord => !string.IsNullOrWhiteSpace(_originalPicture);
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING PICTURE: {_originalPicture}" : "NEW FREE PICTURE";

    public string Picture
    {
        get => _picture;
        set
        {
            if (Set(ref _picture, value ?? ""))
            {
                LoadPicturePreview();
                OnPropertyChanged(nameof(PictureSummary));
                MarkDirty();
            }
        }
    }

    public BitmapSource? PicturePreview { get => _picturePreview; private set => Set(ref _picturePreview, value); }
    public int Gender { get => _gender; set { if (Set(ref _gender, value)) { OnPropertyChanged(nameof(PictureSummary)); MarkDirty(); } } }
    public bool DeleteAfterUse { get => _deleteAfterUse; set { if (Set(ref _deleteAfterUse, value)) MarkDirty(); } }
    public DateTime? AvailableFrom { get => _availableFrom; set { if (Set(ref _availableFrom, value)) MarkDirty(); } }
    public DateTime? AvailableUntil { get => _availableUntil; set { if (Set(ref _availableUntil, value)) MarkDirty(); } }
    public bool Masked { get => _masked; set { if (Set(ref _masked, value)) { OnPropertyChanged(nameof(PictureSummary)); MarkDirty(); } } }
    public int MaskColour { get => _maskColour; set { if (Set(ref _maskColour, value)) MarkDirty(); } }
    public bool Bald { get => _bald; set { if (Set(ref _bald, value)) { OnPropertyChanged(nameof(PictureSummary)); MarkDirty(); } } }

    public bool Wrestler { get => _wrestler; set { if (Set(ref _wrestler, value)) { OnPropertyChanged(nameof(ActiveRolesCountText)); MarkDirty(); } } }
    public bool Referee { get => _referee; set { if (Set(ref _referee, value)) { OnPropertyChanged(nameof(ActiveRolesCountText)); MarkDirty(); } } }
    public bool Announcer { get => _announcer; set { if (Set(ref _announcer, value)) { OnPropertyChanged(nameof(ActiveRolesCountText)); MarkDirty(); } } }
    public bool ColourCommentator { get => _colourCommentator; set { if (Set(ref _colourCommentator, value)) { OnPropertyChanged(nameof(ActiveRolesCountText)); MarkDirty(); } } }
    public bool Manager { get => _manager; set { if (Set(ref _manager, value)) { OnPropertyChanged(nameof(ActiveRolesCountText)); MarkDirty(); } } }
    public bool Producer { get => _producer; set { if (Set(ref _producer, value)) { OnPropertyChanged(nameof(ActiveRolesCountText)); MarkDirty(); } } }
    public bool Personality { get => _personality; set { if (Set(ref _personality, value)) { OnPropertyChanged(nameof(ActiveRolesCountText)); MarkDirty(); } } }

    public string MinimumWeight { get => _minimumWeight; set { if (Set(ref _minimumWeight, value ?? "")) MarkDirty(); } }
    public string MaximumWeight { get => _maximumWeight; set { if (Set(ref _maximumWeight, value ?? "")) MarkDirty(); } }
    public int MinimumHeight { get => _minimumHeight; set { if (Set(ref _minimumHeight, value)) MarkDirty(); } }
    public int MaximumHeight { get => _maximumHeight; set { if (Set(ref _maximumHeight, value)) MarkDirty(); } }

    public string ActiveRolesCountText
    {
        get
        {
            var c = (_wrestler ? 1 : 0) + (_referee ? 1 : 0) + (_announcer ? 1 : 0)
                + (_colourCommentator ? 1 : 0) + (_manager ? 1 : 0) + (_producer ? 1 : 0)
                + (_personality ? 1 : 0);
            return $"{c} of 7 Worker Roles Eligible";
        }
    }

    public string PictureSummary
    {
        get
        {
            var file = string.IsNullOrWhiteSpace(_picture) ? "(No picture selected)" : _picture.Trim();
            var gender = GenderOptions.FirstOrDefault(x => x.Code == _gender)?.Label ?? "Male";
            var traits = new List<string>();
            if (_masked) traits.Add("Masked");
            if (_bald) traits.Add("Bald");
            if (traits.Count == 0) traits.Add("Unmasked / Standard");
            return $"{file}  •  {gender}  •  {string.Join(", ", traits)}";
        }
    }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand PickPictureCommand { get; }
    public ICommand ClearPictureCommand { get; }
    public ICommand ClearFromDateCommand { get; }
    public ICommand ClearUntilDateCommand { get; }
    public ICommand SelectAllRolesCommand { get; }
    public ICommand ClearAllRolesCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public FreePictureEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        PickPictureCommand = new RelayCommand(PickPicture);
        ClearPictureCommand = new RelayCommand(() => { Picture = ""; PicturePreview = null; });
        ClearFromDateCommand = new RelayCommand(() => AvailableFrom = null);
        ClearUntilDateCommand = new RelayCommand(() => AvailableUntil = null);
        SelectAllRolesCommand = new RelayCommand(() => { SetAllRoles(true); MarkDirty(); });
        ClearAllRolesCommand = new RelayCommand(() => { SetAllRoles(false); MarkDirty(); });
        SaveCommand = new RelayCommand(() => SaveRecord(closeAfterSave: true));
        SaveAndContinueCommand = new RelayCommand(() => SaveRecord(closeAfterSave: false));
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(CloseWithPrompt);

        var keyStr = Convert.ToString(recordKey, CultureInfo.InvariantCulture)?.Trim();
        if (!string.IsNullOrWhiteSpace(keyStr))
            LoadRecord(keyStr);
        else
            Status = "Creating a new Free Picture entry.";
    }

    private void PickPicture()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Select Free Picture",
            Filter = "Image Files (*.png;*.jpg;*.jpeg;*.gif;*.bmp)|*.png;*.jpg;*.jpeg;*.gif;*.bmp|All Files (*.*)|*.*"
        };
        if (dlg.ShowDialog() == true)
        {
            Picture = Path.GetFileName(dlg.FileName);
            LoadPicturePreview(dlg.FileName);
        }
    }

    private void LoadPicturePreview(string? explicitPath = null)
    {
        try
        {
            string? path = explicitPath;
            if (string.IsNullOrWhiteSpace(path) && !string.IsNullOrWhiteSpace(_picture))
            {
                var dbDir = Path.GetDirectoryName(_databasePath) ?? "";
                var candidates = new[]
                {
                    Path.Combine(dbDir, "People", _picture),
                    Path.Combine(dbDir, "Pictures", "People", _picture),
                    Path.Combine(dbDir, "FreePics", _picture),
                    Path.Combine(dbDir, _picture),
                    _picture
                };
                path = candidates.FirstOrDefault(File.Exists);
            }

            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                PicturePreview = null;
                return;
            }

            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();
            PicturePreview = bmp;
        }
        catch
        {
            PicturePreview = null;
        }
    }

    private void SetAllRoles(bool val)
    {
        _wrestler = val;
        _referee = val;
        _announcer = val;
        _colourCommentator = val;
        _manager = val;
        _producer = val;
        _personality = val;
        NotifyRoles();
    }

    private void LoadRecord(string pictureKey)
    {
        _isLoading = true;
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT [Picture], [Gender], [DeleteAfterUse], [AvailableFrom], [AvailableUntil],
                       [Masked], [MaskColour], [Bald], [Wrestler], [Referee], [Announcer],
                       [ColourCommentator], [Manager], [Producer], [MinimumWeight], [MaximumWeight],
                       [MinimumHeight], [MaximumHeight], [Personality]
                FROM [tblFreePics]
                WHERE [Picture] = ?
                """;
            cmd.Parameters.AddWithValue("@p1", pictureKey);

            using var r = cmd.ExecuteReader();
            if (!r.Read())
            {
                Status = $"Picture '{pictureKey}' was not found.";
                return;
            }

            static bool ReadBool(OleDbDataReader rd, int idx) => !rd.IsDBNull(idx) && Convert.ToBoolean(rd.GetValue(idx), CultureInfo.InvariantCulture);
            static int ReadInt(OleDbDataReader rd, int idx) => rd.IsDBNull(idx) ? 0 : Convert.ToInt32(rd.GetValue(idx), CultureInfo.InvariantCulture);

            _picture = r.IsDBNull(0) ? pictureKey : Convert.ToString(r.GetValue(0), CultureInfo.InvariantCulture) ?? pictureKey;
            _originalPicture = _picture;
            _gender = ReadInt(r, 1);
            _deleteAfterUse = ReadBool(r, 2);
            _availableFrom = r.IsDBNull(3) ? null : Convert.ToDateTime(r.GetValue(3), CultureInfo.InvariantCulture);
            _availableUntil = r.IsDBNull(4) ? null : Convert.ToDateTime(r.GetValue(4), CultureInfo.InvariantCulture);
            _masked = ReadBool(r, 5);
            _maskColour = ReadInt(r, 6);
            _bald = ReadBool(r, 7);
            _wrestler = ReadBool(r, 8);
            _referee = ReadBool(r, 9);
            _announcer = ReadBool(r, 10);
            _colourCommentator = ReadBool(r, 11);
            _manager = ReadBool(r, 12);
            _producer = ReadBool(r, 13);
            _minimumWeight = ReadInt(r, 14).ToString(CultureInfo.InvariantCulture);
            _maximumWeight = ReadInt(r, 15).ToString(CultureInfo.InvariantCulture);
            _minimumHeight = ReadInt(r, 16);
            _maximumHeight = ReadInt(r, 17);
            _personality = ReadBool(r, 18);

            LoadPicturePreview();
            _isDirty = false;
            NotifyAll();
            Status = $"Loaded Free Picture '{_picture}'.";
        }
        catch (Exception ex)
        {
            Status = "Failed to load Free Picture: " + ex.Message;
            PwrMessageBox.ShowError("Unable to load Free Picture.\n\n" + ex.Message, "Free Pictures");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var pic = _picture.Trim();
        if (string.IsNullOrWhiteSpace(pic))
        {
            PwrMessageBox.ShowWarning("Enter or browse for a Picture filename before saving.", "Free Pictures");
            return;
        }

        var minW = (short)Math.Clamp(ParseInt(_minimumWeight, 140), 50, 800);
        var maxW = (short)Math.Clamp(ParseInt(_maximumWeight, 300), minW, 800);
        var minH = (byte)Math.Clamp(_minimumHeight, 0, 7);
        var maxH = (byte)Math.Clamp(Math.Max(_maximumHeight, minH), 0, 7);

        try
        {
            using var conn = OpenConnection(readOnly: false);
            if (!string.IsNullOrWhiteSpace(_originalPicture))
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblFreePics] SET
                        [Picture] = ?, [Gender] = ?, [DeleteAfterUse] = ?, [AvailableFrom] = ?, [AvailableUntil] = ?,
                        [Masked] = ?, [MaskColour] = ?, [Bald] = ?, [Wrestler] = ?, [Referee] = ?, [Announcer] = ?,
                        [ColourCommentator] = ?, [Manager] = ?, [Producer] = ?, [MinimumWeight] = ?, [MaximumWeight] = ?,
                        [MinimumHeight] = ?, [MaximumHeight] = ?, [Personality] = ?
                    WHERE [Picture] = ?
                    """;
                AddPayloadParameters(cmd, pic, minW, maxW, minH, maxH);
                cmd.Parameters.AddWithValue("@origPic", _originalPicture);
                cmd.ExecuteNonQuery();
            }
            else
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblFreePics] (
                        [Picture], [Gender], [DeleteAfterUse], [AvailableFrom], [AvailableUntil],
                        [Masked], [MaskColour], [Bald], [Wrestler], [Referee], [Announcer],
                        [ColourCommentator], [Manager], [Producer], [MinimumWeight], [MaximumWeight],
                        [MinimumHeight], [MaximumHeight], [Personality]
                    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """;
                AddPayloadParameters(cmd, pic, minW, maxW, minH, maxH);
                cmd.ExecuteNonQuery();
            }

            _picture = pic;
            _originalPicture = pic;
            _minimumWeight = minW.ToString(CultureInfo.InvariantCulture);
            _maximumWeight = maxW.ToString(CultureInfo.InvariantCulture);
            _minimumHeight = minH;
            _maximumHeight = maxH;
            _isDirty = false;
            NotifyAll();
            Status = $"Saved Free Picture '{pic}'.";

            if (closeAfterSave)
            {
                _back();
            }
            else
            {
                ResetForNew();
                Status = "Saved. Ready to add another Free Picture.";
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to save Free Picture.\n\n" + ex.Message, "Free Pictures");
        }
    }

    private void AddPayloadParameters(OleDbCommand cmd, string pic, short minW, short maxW, byte minH, byte maxH)
    {
        cmd.Parameters.AddWithValue("@p1", pic);
        cmd.Parameters.Add("@p2", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_gender, 0, 255);
        cmd.Parameters.Add("@p3", OleDbType.Boolean).Value = _deleteAfterUse;
        cmd.Parameters.Add("@p4", OleDbType.Date).Value = _availableFrom.HasValue ? _availableFrom.Value : DBNull.Value;
        cmd.Parameters.Add("@p5", OleDbType.Date).Value = _availableUntil.HasValue ? _availableUntil.Value : DBNull.Value;
        cmd.Parameters.Add("@p6", OleDbType.Boolean).Value = _masked;
        cmd.Parameters.Add("@p7", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_maskColour, 0, 255);
        cmd.Parameters.Add("@p8", OleDbType.Boolean).Value = _bald;
        cmd.Parameters.Add("@p9", OleDbType.Boolean).Value = _wrestler;
        cmd.Parameters.Add("@p10", OleDbType.Boolean).Value = _referee;
        cmd.Parameters.Add("@p11", OleDbType.Boolean).Value = _announcer;
        cmd.Parameters.Add("@p12", OleDbType.Boolean).Value = _colourCommentator;
        cmd.Parameters.Add("@p13", OleDbType.Boolean).Value = _manager;
        cmd.Parameters.Add("@p14", OleDbType.Boolean).Value = _producer;
        cmd.Parameters.Add("@p15", OleDbType.SmallInt).Value = minW;
        cmd.Parameters.Add("@p16", OleDbType.SmallInt).Value = maxW;
        cmd.Parameters.Add("@p17", OleDbType.UnsignedTinyInt).Value = minH;
        cmd.Parameters.Add("@p18", OleDbType.UnsignedTinyInt).Value = maxH;
        cmd.Parameters.Add("@p19", OleDbType.Boolean).Value = _personality;
    }

    private void DeleteRecord()
    {
        if (string.IsNullOrWhiteSpace(_originalPicture))
        {
            _back();
            return;
        }

        if (!PwrMessageBox.Confirm($"Delete Free Picture '{_originalPicture}'?", "Delete Free Picture"))
            return;

        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblFreePics] WHERE [Picture] = ?";
            cmd.Parameters.AddWithValue("@p1", _originalPicture);
            cmd.ExecuteNonQuery();
            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to delete Free Picture.\n\n" + ex.Message, "Free Pictures");
        }
    }

    private void CloseWithPrompt()
    {
        if (_isDirty && !PwrMessageBox.Confirm("You have unsaved changes. Leave without saving?", "Unsaved Changes"))
            return;
        _back();
    }

    private void ResetForNew()
    {
        _isLoading = true;
        _originalPicture = null;
        _picture = "";
        PicturePreview = null;
        _gender = 0;
        _deleteAfterUse = true;
        _availableFrom = new DateTime(1990, 1, 1);
        _availableUntil = null;
        _masked = false;
        _maskColour = 0;
        _bald = false;
        SetAllRoles(false);
        _wrestler = true;
        _minimumWeight = "140";
        _maximumWeight = "300";
        _minimumHeight = 1;
        _maximumHeight = 6;
        _isDirty = false;
        NotifyAll();
        _isLoading = false;
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(Picture));
        OnPropertyChanged(nameof(Gender));
        OnPropertyChanged(nameof(DeleteAfterUse));
        OnPropertyChanged(nameof(AvailableFrom));
        OnPropertyChanged(nameof(AvailableUntil));
        OnPropertyChanged(nameof(Masked));
        OnPropertyChanged(nameof(MaskColour));
        OnPropertyChanged(nameof(Bald));
        OnPropertyChanged(nameof(MinimumWeight));
        OnPropertyChanged(nameof(MaximumWeight));
        OnPropertyChanged(nameof(MinimumHeight));
        OnPropertyChanged(nameof(MaximumHeight));
        OnPropertyChanged(nameof(PictureSummary));
        NotifyRoles();
    }

    private void NotifyRoles()
    {
        OnPropertyChanged(nameof(Wrestler));
        OnPropertyChanged(nameof(Referee));
        OnPropertyChanged(nameof(Announcer));
        OnPropertyChanged(nameof(ColourCommentator));
        OnPropertyChanged(nameof(Manager));
        OnPropertyChanged(nameof(Producer));
        OnPropertyChanged(nameof(Personality));
        OnPropertyChanged(nameof(ActiveRolesCountText));
    }

    private void MarkDirty() { if (!_isLoading) _isDirty = true; }

    private static int ParseInt(string raw, int fallback) =>
        int.TryParse((raw ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : fallback;

    private OleDbConnection OpenConnection(bool readOnly)
    {
        var builder = new OleDbConnectionStringBuilder
        {
            Provider = "Microsoft.ACE.OLEDB.12.0",
            DataSource = _databasePath
        };
        if (readOnly) builder["Mode"] = "Read";
        var conn = new OleDbConnection(builder.ConnectionString);
        conn.Open();
        return conn;
    }
}