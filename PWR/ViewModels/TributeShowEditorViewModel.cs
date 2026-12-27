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
/// Solo Database Editor ViewModel for Tribute Shows (tblTribute) on TributeShows_Editor.png.
/// Covers all 26 columns of tblTribute.
/// </summary>
public sealed class TributeShowEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> DefaultShowSizeOptions =
    [
        new(0, "Small (Local Tribute)"),
        new(1, "Medium (Regional Tribute)"),
        new(2, "Big (Major Tribute Event)"),
        new(3, "Huge (Landmark Tribute)"),
        new(4, "Historic (All-Time Tribute)")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultTributeDivisionOptions =
    [
        new(0, "Integrated (Men & Women)"),
        new(1, "Men's Division Only"),
        new(2, "Women's Division Only")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultHeldOptions =
    [
        new(0, "Annually"),
        new(1, "Biennially (Every 2 Years)"),
        new(2, "One-Off Special"),
        new(3, "Inactive / Dormant")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultSchedulePositionOptions = BuildSchedulePositions();

    public static readonly IReadOnlyList<WorkerOption> DefaultEventShiftOptions =
    [
        new(0, "Standard"),
        new(1, "Shift Earlier If Conflict"),
        new(2, "Shift Later If Conflict"),
        new(3, "Strict Date (No Shift)")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultMonthOptions =
    [
        new(0, "None (Flexible)"),
        new(1, "January"),
        new(2, "February"),
        new(3, "March"),
        new(4, "April"),
        new(5, "May"),
        new(6, "June"),
        new(7, "July"),
        new(8, "August"),
        new(9, "September"),
        new(10, "October"),
        new(11, "November"),
        new(12, "December")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultGameAreaOptions =
    [
        new(0, "United States"),
        new(1, "Canada"),
        new(2, "Mexico"),
        new(3, "British Isles"),
        new(4, "Europe"),
        new(5, "Japan"),
        new(6, "India"),
        new(7, "Oceania"),
        new(8, "South America"),
        new(9, "Africa"),
        new(10, "Continental Asia")
    ];

    private static IReadOnlyList<WorkerOption> BuildSchedulePositions()
    {
        var list = new List<WorkerOption> { new(0, "Flexible / Any Day") };
        string[] days = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];
        var code = 1;
        for (var w = 1; w <= 4; w++)
            foreach (var d in days)
                list.Add(new WorkerOption(code++, $"Week {w}, {d}"));
        return list;
    }

    private readonly string _databasePath;
    private readonly Action _back;

    private int? _uid;
    private string _name = "";
    private string _logo = "";
    private BitmapSource? _logoPreview;
    private int _tributeToWorkerUid;
    private int _tributeToFedUid;
    private int _size = 2;
    private int _tributeDivision;
    private string _postfix = "1";
    private bool _numerals = true;

    private int _held;
    private int _schedulePosition = 20; // Week 3, Saturday
    private int _eventShift;
    private int _eventLockMonth = 5;
    private DateTime? _nextTributeDate = new DateTime(2026, 5, 16);
    private int _areaUid;

    private bool _usa = true;
    private bool _canada;
    private bool _mexico;
    private bool _britishIsles;
    private bool _europe;
    private bool _japan;
    private bool _india;
    private bool _oceania;
    private bool _southAmerica;
    private bool _africa;
    private bool _continentalAsia;

    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> Workers { get; }
    public IReadOnlyList<WorkerOption> Companies { get; }
    public IReadOnlyList<WorkerOption> ShowSizeOptions => DefaultShowSizeOptions;
    public IReadOnlyList<WorkerOption> TributeDivisionOptions => DefaultTributeDivisionOptions;
    public IReadOnlyList<WorkerOption> HeldOptions => DefaultHeldOptions;
    public IReadOnlyList<WorkerOption> SchedulePositionOptions => DefaultSchedulePositionOptions;
    public IReadOnlyList<WorkerOption> EventShiftOptions => DefaultEventShiftOptions;
    public IReadOnlyList<WorkerOption> MonthOptions => DefaultMonthOptions;
    public IReadOnlyList<WorkerOption> GameAreaOptions => DefaultGameAreaOptions;

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING TRIBUTE SHOW #{_uid}" : "NEW TRIBUTE SHOW";

    public string Name { get => _name; set { if (Set(ref _name, value ?? "")) MarkDirty(); } }
    public string Logo { get => _logo; set { if (Set(ref _logo, value ?? "")) { LoadLogoPreview(); MarkDirty(); } } }
    public BitmapSource? LogoPreview { get => _logoPreview; private set => Set(ref _logoPreview, value); }
    public int TributeToWorkerUid { get => _tributeToWorkerUid; set { if (Set(ref _tributeToWorkerUid, value)) MarkDirty(); } }
    public int TributeToFedUid { get => _tributeToFedUid; set { if (Set(ref _tributeToFedUid, value)) MarkDirty(); } }
    public int Size { get => _size; set { if (Set(ref _size, value)) MarkDirty(); } }
    public int TributeDivision { get => _tributeDivision; set { if (Set(ref _tributeDivision, value)) MarkDirty(); } }
    public string Postfix { get => _postfix; set { if (Set(ref _postfix, value ?? "")) { OnPropertyChanged(nameof(NumeralsLabel)); MarkDirty(); } } }
    public bool Numerals { get => _numerals; set { if (Set(ref _numerals, value)) MarkDirty(); } }

    public string NumeralsLabel
    {
        get
        {
            var n = Math.Clamp(ParseInt(_postfix, 1), 1, 999);
            return $"Use Roman Numerals ({ToRoman(n)})";
        }
    }

    public int Held { get => _held; set { if (Set(ref _held, value)) MarkDirty(); } }
    public int SchedulePosition { get => _schedulePosition; set { if (Set(ref _schedulePosition, value)) MarkDirty(); } }
    public int EventShift { get => _eventShift; set { if (Set(ref _eventShift, value)) MarkDirty(); } }
    public int EventLockMonth { get => _eventLockMonth; set { if (Set(ref _eventLockMonth, value)) MarkDirty(); } }
    public DateTime? NextTributeDate { get => _nextTributeDate; set { if (Set(ref _nextTributeDate, value)) MarkDirty(); } }
    public int AreaUid { get => _areaUid; set { if (Set(ref _areaUid, value)) MarkDirty(); } }

    public bool Usa { get => _usa; set { if (Set(ref _usa, value)) MarkDirty(); } }
    public bool Canada { get => _canada; set { if (Set(ref _canada, value)) MarkDirty(); } }
    public bool Mexico { get => _mexico; set { if (Set(ref _mexico, value)) MarkDirty(); } }
    public bool BritishIsles { get => _britishIsles; set { if (Set(ref _britishIsles, value)) MarkDirty(); } }
    public bool Europe { get => _europe; set { if (Set(ref _europe, value)) MarkDirty(); } }
    public bool Japan { get => _japan; set { if (Set(ref _japan, value)) MarkDirty(); } }
    public bool India { get => _india; set { if (Set(ref _india, value)) MarkDirty(); } }
    public bool Oceania { get => _oceania; set { if (Set(ref _oceania, value)) MarkDirty(); } }
    public bool SouthAmerica { get => _southAmerica; set { if (Set(ref _southAmerica, value)) MarkDirty(); } }
    public bool Africa { get => _africa; set { if (Set(ref _africa, value)) MarkDirty(); } }
    public bool ContinentalAsia { get => _continentalAsia; set { if (Set(ref _continentalAsia, value)) MarkDirty(); } }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand PickLogoCommand { get; }
    public ICommand ClearLogoCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public TributeShowEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        Workers = LoadLookup("tblWorker", "WorkerUID", "Name", "None");
        Companies = LoadLookup("tblCompany", "FedUID", "Name", "None");

        PickLogoCommand = new RelayCommand(PickLogo);
        ClearLogoCommand = new RelayCommand(() => Logo = "");
        SaveCommand = new RelayCommand(SaveRecord);
        DeleteCommand = new RelayCommand(DeleteRecord);
        BackCommand = new RelayCommand(CloseWithPrompt);

        if (recordKey is not null && int.TryParse(Convert.ToString(recordKey, CultureInfo.InvariantCulture), NumberStyles.Integer, CultureInfo.InvariantCulture, out var uid) && uid > 0)
            LoadRecord(uid);
        else
            Status = "Creating a new Tribute Show.";
    }

    private void PickLogo()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Select Tribute Show Logo",
            Filter = "Images|*.png;*.jpg;*.jpeg;*.gif;*.bmp|All Files|*.*"
        };
        if (dlg.ShowDialog() == true)
            Logo = Path.GetFileName(dlg.FileName);
    }

    private void LoadLogoPreview()
    {
        LogoPreview = null;
        if (string.IsNullOrWhiteSpace(_logo)) return;
        try
        {
            var dbDir = Path.GetDirectoryName(_databasePath) ?? "";
            string[] candidates =
            [
                Path.Combine(dbDir, "Events", _logo),
                Path.Combine(dbDir, "Logos", _logo),
                Path.Combine(dbDir, "Pictures", "Events", _logo),
                Path.Combine(dbDir, "Pictures", "Logos", _logo),
                Path.Combine(GamePaths.Pictures, "Events", _logo),
                Path.Combine(GamePaths.Pictures, "Logos", _logo)
            ];
            var found = candidates.FirstOrDefault(File.Exists);
            if (found is null) return;
            using var fs = File.OpenRead(found);
            var img = BitmapFrame.Create(fs, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            img.Freeze();
            LogoPreview = img;
        }
        catch { }
    }

    private void LoadRecord(int uid)
    {
        _isLoading = true;
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                SELECT [UID], [Name], [Logo], [Size], [SchedulePosition], [EventShift], [EventLockMonth],
                       [NextTributeDate], [Postfix], [Numerals], [TributeToWorkerUID], [TributeToFedUID],
                       [AreaUID], [USA], [Canada], [Mexico], [BritishIsles], [Japan], [Europe], [Oceania],
                       [India], [TributeDivision], [Held], [SouthAmerica], [Africa], [ContinentalAsia]
                FROM [tblTribute]
                WHERE [UID] = ?
                """;
            cmd.Parameters.Add("@p1", OleDbType.Integer).Value = uid;

            using var r = cmd.ExecuteReader();
            if (!r.Read())
            {
                Status = $"Tribute Show #{uid} was not found.";
                return;
            }

            static int ReadInt(OleDbDataReader rd, int i) => rd.IsDBNull(i) ? 0 : Convert.ToInt32(rd.GetValue(i), CultureInfo.InvariantCulture);
            static bool ReadBool(OleDbDataReader rd, int i) => !rd.IsDBNull(i) && Convert.ToBoolean(rd.GetValue(i), CultureInfo.InvariantCulture);
            static string ReadStr(OleDbDataReader rd, int i) => rd.IsDBNull(i) ? "" : Convert.ToString(rd.GetValue(i), CultureInfo.InvariantCulture) ?? "";

            _uid = uid;
            _name = ReadStr(r, 1);
            _logo = ReadStr(r, 2);
            _size = ReadInt(r, 3);
            _schedulePosition = ReadInt(r, 4);
            _eventShift = ReadInt(r, 5);
            _eventLockMonth = ReadInt(r, 6);
            _nextTributeDate = r.IsDBNull(7) ? null : Convert.ToDateTime(r.GetValue(7), CultureInfo.InvariantCulture);
            _postfix = ReadInt(r, 8).ToString(CultureInfo.InvariantCulture);
            _numerals = ReadBool(r, 9);
            _tributeToWorkerUid = ReadInt(r, 10);
            _tributeToFedUid = ReadInt(r, 11);
            _areaUid = ReadInt(r, 12);
            _usa = ReadBool(r, 13);
            _canada = ReadBool(r, 14);
            _mexico = ReadBool(r, 15);
            _britishIsles = ReadBool(r, 16);
            _japan = ReadBool(r, 17);
            _europe = ReadBool(r, 18);
            _oceania = ReadBool(r, 19);
            _india = ReadBool(r, 20);
            _tributeDivision = ReadInt(r, 21);
            _held = ReadInt(r, 22);
            _southAmerica = ReadBool(r, 23);
            _africa = ReadBool(r, 24);
            _continentalAsia = ReadBool(r, 25);

            LoadLogoPreview();
            _isDirty = false;
            NotifyAll();
            Status = $"Loaded Tribute Show #{uid}.";
        }
        catch (Exception ex)
        {
            Status = "Failed to load Tribute Show: " + ex.Message;
            PwrMessageBox.ShowError("Unable to load Tribute Show.\n\n" + ex.Message, "Tribute Shows");
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void SaveRecord()
    {
        var showName = _name.Trim();
        if (string.IsNullOrWhiteSpace(showName))
        {
            PwrMessageBox.ShowWarning("Enter a Tribute Name before saving.", "Tribute Shows");
            return;
        }

        var postfixVal = (short)Math.Clamp(ParseInt(_postfix, 1), 0, 999);

        try
        {
            using var conn = OpenConnection(readOnly: false);
            if (_uid.HasValue)
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblTribute] SET
                        [Name] = ?, [Logo] = ?, [Size] = ?, [SchedulePosition] = ?, [EventShift] = ?, [EventLockMonth] = ?,
                        [NextTributeDate] = ?, [Postfix] = ?, [Numerals] = ?, [TributeToWorkerUID] = ?, [TributeToFedUID] = ?,
                        [AreaUID] = ?, [USA] = ?, [Canada] = ?, [Mexico] = ?, [BritishIsles] = ?, [Japan] = ?, [Europe] = ?,
                        [Oceania] = ?, [India] = ?, [TributeDivision] = ?, [Held] = ?, [SouthAmerica] = ?, [Africa] = ?,
                        [ContinentalAsia] = ?
                    WHERE [UID] = ?
                    """;
                AddPayloadParameters(cmd, showName, postfixVal);
                cmd.Parameters.Add("@uid", OleDbType.Integer).Value = _uid.Value;
                cmd.ExecuteNonQuery();
            }
            else
            {
                var nextUid = NextTableUid(conn);
                using var cmd = conn.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblTribute] (
                        [UID], [Name], [Logo], [Size], [SchedulePosition], [EventShift], [EventLockMonth],
                        [NextTributeDate], [Postfix], [Numerals], [TributeToWorkerUID], [TributeToFedUID],
                        [AreaUID], [USA], [Canada], [Mexico], [BritishIsles], [Japan], [Europe],
                        [Oceania], [India], [TributeDivision], [Held], [SouthAmerica], [Africa], [ContinentalAsia]
                    ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """;
                cmd.Parameters.Add("@uid", OleDbType.Integer).Value = nextUid;
                AddPayloadParameters(cmd, showName, postfixVal);
                cmd.ExecuteNonQuery();
                _uid = nextUid;
            }

            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            PwrMessageBox.ShowError("Unable to save Tribute Show.\n\n" + ex.Message, "Tribute Shows");
        }
    }

    private void AddPayloadParameters(OleDbCommand cmd, string showName, short postfixVal)
    {
        cmd.Parameters.AddWithValue("@p1", showName);
        cmd.Parameters.AddWithValue("@p2", _logo.Trim());
        cmd.Parameters.Add("@p3", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_size, 0, 255);
        cmd.Parameters.Add("@p4", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_schedulePosition, 0, 255);
        cmd.Parameters.Add("@p5", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_eventShift, 0, 255);
        cmd.Parameters.Add("@p6", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_eventLockMonth, 0, 255);
        cmd.Parameters.Add("@p7", OleDbType.Date).Value = _nextTributeDate.HasValue ? _nextTributeDate.Value : DBNull.Value;
        cmd.Parameters.Add("@p8", OleDbType.SmallInt).Value = postfixVal;
        cmd.Parameters.Add("@p9", OleDbType.Boolean).Value = _numerals;
        cmd.Parameters.Add("@p10", OleDbType.Integer).Value = _tributeToWorkerUid;
        cmd.Parameters.Add("@p11", OleDbType.Integer).Value = _tributeToFedUid;
        cmd.Parameters.Add("@p12", OleDbType.Integer).Value = _areaUid;
        cmd.Parameters.Add("@p13", OleDbType.Boolean).Value = _usa;
        cmd.Parameters.Add("@p14", OleDbType.Boolean).Value = _canada;
        cmd.Parameters.Add("@p15", OleDbType.Boolean).Value = _mexico;
        cmd.Parameters.Add("@p16", OleDbType.Boolean).Value = _britishIsles;
        cmd.Parameters.Add("@p17", OleDbType.Boolean).Value = _japan;
        cmd.Parameters.Add("@p18", OleDbType.Boolean).Value = _europe;
        cmd.Parameters.Add("@p19", OleDbType.Boolean).Value = _oceania;
        cmd.Parameters.Add("@p20", OleDbType.Boolean).Value = _india;
        cmd.Parameters.Add("@p21", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_tributeDivision, 0, 255);
        cmd.Parameters.Add("@p22", OleDbType.UnsignedTinyInt).Value = (byte)Math.Clamp(_held, 0, 255);
        cmd.Parameters.Add("@p23", OleDbType.Boolean).Value = _southAmerica;
        cmd.Parameters.Add("@p24", OleDbType.Boolean).Value = _africa;
        cmd.Parameters.Add("@p25", OleDbType.Boolean).Value = _continentalAsia;
    }

    private void DeleteRecord()
    {
        if (!_uid.HasValue)
        {
            _back();
            return;
        }
        if (!PwrMessageBox.Confirm($"Delete Tribute Show '{_name}' (#{_uid})?", "Delete Tribute Show"))
            return;
        try
        {
            using var conn = OpenConnection(readOnly: false);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblTribute] WHERE [UID] = ?";
            cmd.Parameters.Add("@p1", OleDbType.Integer).Value = _uid.Value;
            cmd.ExecuteNonQuery();
            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError("Unable to delete Tribute Show.\n\n" + ex.Message, "Tribute Shows");
        }
    }

    private void CloseWithPrompt()
    {
        if (_isDirty && !PwrMessageBox.Confirm("You have unsaved changes. Leave without saving?", "Unsaved Changes"))
            return;
        _back();
    }

    private void NotifyAll()
    {
        OnPropertyChanged(nameof(IsExistingRecord));
        OnPropertyChanged(nameof(ScreenSubtitle));
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Logo));
        OnPropertyChanged(nameof(TributeToWorkerUid));
        OnPropertyChanged(nameof(TributeToFedUid));
        OnPropertyChanged(nameof(Size));
        OnPropertyChanged(nameof(TributeDivision));
        OnPropertyChanged(nameof(Postfix));
        OnPropertyChanged(nameof(Numerals));
        OnPropertyChanged(nameof(NumeralsLabel));
        OnPropertyChanged(nameof(Held));
        OnPropertyChanged(nameof(SchedulePosition));
        OnPropertyChanged(nameof(EventShift));
        OnPropertyChanged(nameof(EventLockMonth));
        OnPropertyChanged(nameof(NextTributeDate));
        OnPropertyChanged(nameof(AreaUid));
        OnPropertyChanged(nameof(Usa));
        OnPropertyChanged(nameof(Canada));
        OnPropertyChanged(nameof(Mexico));
        OnPropertyChanged(nameof(BritishIsles));
        OnPropertyChanged(nameof(Europe));
        OnPropertyChanged(nameof(Japan));
        OnPropertyChanged(nameof(India));
        OnPropertyChanged(nameof(Oceania));
        OnPropertyChanged(nameof(SouthAmerica));
        OnPropertyChanged(nameof(Africa));
        OnPropertyChanged(nameof(ContinentalAsia));
    }

    private void MarkDirty() { if (!_isLoading) _isDirty = true; }

    private static int ParseInt(string raw, int fallback) =>
        int.TryParse((raw ?? "").Replace(",", "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : fallback;

    private static string ToRoman(int number)
    {
        if (number <= 0) return "I";
        (int Val, string Sym)[] map =
        [
            (1000, "M"), (900, "CM"), (500, "D"), (400, "CD"),
            (100, "C"), (90, "XC"), (50, "L"), (40, "XL"),
            (10, "X"), (9, "IX"), (5, "V"), (4, "IV"), (1, "I")
        ];
        var res = "";
        foreach (var (val, sym) in map)
        {
            while (number >= val) { res += sym; number -= val; }
        }
        return res;
    }

    private static int NextTableUid(OleDbConnection conn)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT MAX([UID]) FROM [tblTribute]";
        var val = cmd.ExecuteScalar();
        return val is null || val == DBNull.Value ? 1 : Convert.ToInt32(val, CultureInfo.InvariantCulture) + 1;
    }

    private IReadOnlyList<WorkerOption> LoadLookup(string tableName, string idCol, string nameCol, string zeroLabel)
    {
        var list = new List<WorkerOption> { new(0, zeroLabel) };
        try
        {
            using var conn = OpenConnection(readOnly: true);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"SELECT [{idCol}], [{nameCol}] FROM [{tableName}] ORDER BY [{nameCol}]";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                if (r.IsDBNull(0)) continue;
                var id = Convert.ToInt32(r.GetValue(0), CultureInfo.InvariantCulture);
                var name = r.IsDBNull(1) ? $"#{id}" : Convert.ToString(r.GetValue(1), CultureInfo.InvariantCulture) ?? $"#{id}";
                list.Add(new WorkerOption(id, name));
            }
        }
        catch { }
        return list;
    }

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