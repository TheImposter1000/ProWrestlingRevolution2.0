using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using PWR.Database;
using PWR.Editor;

namespace PWR.ViewModels;

public sealed record TitleLineageHistoryItem(
    string RecordName,
    int BeltUid,
    int OrderNumber,
    string Holder1Name,
    int Holder1Uid,
    string Holder2Name,
    int Holder2Uid,
    string Holder3Name,
    int Holder3Uid,
    DateTime? ReignBegan,
    DateTime? ReignEnded,
    int? Defences)
{
    public string DisplayLine
    {
        get
        {
            var names = new[] { Holder1Name, Holder2Name, Holder3Name }
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => n.Trim())
                .ToArray();

            var holderText = names.Length switch
            {
                0 => "Vacant",
                1 => names[0],
                2 => $"{names[0]} & {names[1]}",
                _ => $"{names[0]}, {names[1]} & {names[2]}"
            };

            var start = ReignBegan.HasValue ? ReignBegan.Value.ToString("dd MMMM yyyy", CultureInfo.InvariantCulture) : "Unknown";
            var end = ReignEnded.HasValue ? ReignEnded.Value.ToString("dd MMMM yyyy", CultureInfo.InvariantCulture) : "Present";
            var defencePart = Defences.HasValue
                ? $" — {Defences.Value} {(Defences.Value == 1 ? "Defence" : "Defences")}"
                : "";

            return $"{OrderNumber}. {holderText} ({start} to {end}){defencePart}";
        }
    }
}

public sealed class CompanyTitleLineageViewModel : ViewModelBase
{
    private readonly string _databasePath;
    private readonly object? _companyUid;
    private readonly Action _back;

    private IReadOnlyList<WorkerOption> _beltOptions = [];
    private IReadOnlyList<WorkerOption> _workerOptions = [];
    private IReadOnlyList<int> _orderOptions = Enumerable.Range(1, 500).ToArray();
    private IReadOnlyList<TitleLineageHistoryItem> _history = [];
    private TitleLineageHistoryItem? _selectedHistoryItem;

    private string? _originalRecordName;
    private string _recordName = "";
    private int _selectedBeltUid;
    private int _orderNumber = 1;
    private string _holder1Name = "";
    private int _holder1Uid;
    private string _holder2Name = "";
    private int _holder2Uid;
    private string _holder3Name = "";
    private int _holder3Uid;
    private DateTime? _reignBegan;
    private DateTime? _reignEnded;
    private string _defencesText = "";

    private bool _suppressSelection;
    private bool _suppressBeltReload;
    private bool _isDirty;
    private string _status = "";

    public IReadOnlyList<WorkerOption> BeltOptions { get => _beltOptions; private set => Set(ref _beltOptions, value); }
    public IReadOnlyList<WorkerOption> WorkerOptions { get => _workerOptions; private set => Set(ref _workerOptions, value); }
    public IReadOnlyList<int> OrderOptions { get => _orderOptions; private set => Set(ref _orderOptions, value); }
    public IReadOnlyList<TitleLineageHistoryItem> History { get => _history; private set => Set(ref _history, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }
    public bool CanDelete => _originalRecordName is not null;

    public TitleLineageHistoryItem? SelectedHistoryItem
    {
        get => _selectedHistoryItem;
        set
        {
            if (Equals(_selectedHistoryItem, value)) return;
            if (!_suppressSelection && _isDirty && !ConfirmDiscard())
            {
                OnPropertyChanged(nameof(SelectedHistoryItem));
                return;
            }
            _selectedHistoryItem = value;
            OnPropertyChanged(nameof(SelectedHistoryItem));
            if (!_suppressSelection && value is not null)
                LoadEntry(value);
        }
    }

    public string RecordName
    {
        get => _recordName;
        set { if (Set(ref _recordName, value ?? "")) _isDirty = true; }
    }

    public int SelectedBeltUid
    {
        get => _selectedBeltUid;
        set
        {
            if (!Set(ref _selectedBeltUid, value)) return;
            if (!_suppressBeltReload)
                LoadHistoryForBelt(value, selectRecordName: null);
        }
    }

    public int OrderNumber
    {
        get => _orderNumber;
        set { if (Set(ref _orderNumber, Math.Max(1, value))) _isDirty = true; }
    }

    public string Holder1Name
    {
        get => _holder1Name;
        set { if (Set(ref _holder1Name, value ?? "")) _isDirty = true; }
    }

    public int Holder1Uid
    {
        get => _holder1Uid;
        set
        {
            int previous = _holder1Uid;
            if (!Set(ref _holder1Uid, value)) return;
            _isDirty = true;
            if (value != HistoricalWorkerReference.CustomUid) AutoFillHolderName(1);
            else if (previous > 0) Holder1Name = "";
        }
    }

    public string Holder2Name
    {
        get => _holder2Name;
        set { if (Set(ref _holder2Name, value ?? "")) _isDirty = true; }
    }

    public int Holder2Uid
    {
        get => _holder2Uid;
        set
        {
            int previous = _holder2Uid;
            if (!Set(ref _holder2Uid, value)) return;
            _isDirty = true;
            if (value != HistoricalWorkerReference.CustomUid) AutoFillHolderName(2);
            else if (previous > 0) Holder2Name = "";
        }
    }

    public string Holder3Name
    {
        get => _holder3Name;
        set { if (Set(ref _holder3Name, value ?? "")) _isDirty = true; }
    }

    public int Holder3Uid
    {
        get => _holder3Uid;
        set
        {
            int previous = _holder3Uid;
            if (!Set(ref _holder3Uid, value)) return;
            _isDirty = true;
            if (value != HistoricalWorkerReference.CustomUid) AutoFillHolderName(3);
            else if (previous > 0) Holder3Name = "";
        }
    }

    public DateTime? ReignBegan
    {
        get => _reignBegan;
        set { if (Set(ref _reignBegan, value)) _isDirty = true; }
    }

    public DateTime? ReignEnded
    {
        get => _reignEnded;
        set { if (Set(ref _reignEnded, value)) _isDirty = true; }
    }

    public string DefencesText
    {
        get => _defencesText;
        set { if (Set(ref _defencesText, value ?? "")) _isDirty = true; }
    }

    public ICommand AutoRecordNameCommand { get; }
    public ICommand AutoHolder1NameCommand { get; }
    public ICommand AutoHolder2NameCommand { get; }
    public ICommand AutoHolder3NameCommand { get; }
    public ICommand NewEntryCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand SaveAndCreateNewCommand { get; }
    public ICommand SaveAndNextInOrderCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public CompanyTitleLineageViewModel(string databasePath, object? companyUid, int? initialBeltUid, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _companyUid = companyUid;
        _back = back;

        AutoRecordNameCommand = new RelayCommand(AutoGenerateRecordName);
        AutoHolder1NameCommand = new RelayCommand(() => AutoFillHolderName(1));
        AutoHolder2NameCommand = new RelayCommand(() => AutoFillHolderName(2));
        AutoHolder3NameCommand = new RelayCommand(() => AutoFillHolderName(3));
        NewEntryCommand = new RelayCommand(() => StartNewEntry(nextOrder: null, defaultStart: null));
        SaveCommand = new RelayCommand(() => SaveCore(afterAction: SaveAfterAction.KeepCurrent));
        SaveAndCreateNewCommand = new RelayCommand(() => SaveCore(afterAction: SaveAfterAction.CreateNew));
        SaveAndNextInOrderCommand = new RelayCommand(() => SaveCore(afterAction: SaveAfterAction.NextInOrder));
        DeleteCommand = new RelayCommand(DeleteCurrent);
        BackCommand = new RelayCommand(GoBack);

        LoadLookups(initialBeltUid);
    }

    private enum SaveAfterAction { KeepCurrent, CreateNew, NextInOrder }

    private OleDbConnection Open(bool writable = false)
    {
        var builder = new OleDbConnectionStringBuilder
        {
            Provider = "Microsoft.ACE.OLEDB.12.0",
            DataSource = _databasePath
        };
        if (!writable) builder["Mode"] = "Read";
        var connection = new OleDbConnection(builder.ConnectionString);
        connection.Open();
        return connection;
    }

    private void LoadLookups(int? initialBeltUid)
    {
        try
        {
            using var connection = Open();

            // Workers
            var workers = new List<WorkerOption> { new(0, "None"), HistoricalWorkerReference.CustomOption };
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = "SELECT [WorkerUID], [Name] FROM [tblWorker] ORDER BY [Name]";
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    var uid = reader.IsDBNull(0) ? 0 : Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture);
                    var name = reader.IsDBNull(1) ? "" : Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture) ?? "";
                    if (uid > 0 && !string.IsNullOrWhiteSpace(name))
                        workers.Add(new WorkerOption(uid, name));
                }
            }
            WorkerOptions = workers;

            // Belts (scoped to company if provided, otherwise all belts)
            var belts = new List<WorkerOption>();
            using (var cmd = connection.CreateCommand())
            {
                if (_companyUid is not null)
                {
                    cmd.CommandText = "SELECT [UID], [TitleName] FROM [tblTitleBelt] WHERE [FedUID] = ? ORDER BY [TitleName]";
                    cmd.Parameters.AddWithValue("@p1", Convert.ToInt32(_companyUid, CultureInfo.InvariantCulture));
                }
                else
                {
                    cmd.CommandText = "SELECT [UID], [TitleName] FROM [tblTitleBelt] ORDER BY [TitleName]";
                }
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    var uid = reader.IsDBNull(0) ? 0 : Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture);
                    var name = reader.IsDBNull(1) ? "" : Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture) ?? "";
                    if (uid != 0)
                        belts.Add(new WorkerOption(uid, string.IsNullOrWhiteSpace(name) ? $"Title #{uid}" : name));
                }
            }
            BeltOptions = belts;

            var chosen = initialBeltUid.HasValue && belts.Any(b => b.Code == initialBeltUid.Value)
                ? initialBeltUid.Value
                : belts.FirstOrDefault()?.Code ?? 0;

            _suppressBeltReload = true;
            SelectedBeltUid = chosen;
            _suppressBeltReload = false;

            if (chosen != 0)
                LoadHistoryForBelt(chosen, selectRecordName: null);
            else
                Status = "No title belts found for this company.";
        }
        catch (Exception ex)
        {
            Status = "Unable to load title lineage: " + ex.Message;
        }
    }

    private void LoadHistoryForBelt(int beltUid, string? selectRecordName)
    {
        _suppressSelection = true;
        try
        {
            var items = new List<TitleLineageHistoryItem>();
            using (var connection = Open())
            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText =
                    "SELECT [RecordName], [Belt], [OrderNumber], [Holder1Name], [Holder1], [Holder2Name], [Holder2], " +
                    "[Holder3Name], [Holder3], [ReignBegan], [ReignEnded], [Defences] " +
                    "FROM [tblTitleLineage] WHERE [Belt] = ? ORDER BY [OrderNumber] DESC";
                cmd.Parameters.AddWithValue("@p1", beltUid);
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    items.Add(new TitleLineageHistoryItem(
                        RecordName: ReadString(reader, 0),
                        BeltUid: ReadInt(reader, 1),
                        OrderNumber: Math.Max(1, ReadInt(reader, 2)),
                        Holder1Name: ReadString(reader, 3),
                        Holder1Uid: ReadInt(reader, 4),
                        Holder2Name: ReadString(reader, 5),
                        Holder2Uid: ReadInt(reader, 6),
                        Holder3Name: ReadString(reader, 7),
                        Holder3Uid: ReadInt(reader, 8),
                        ReignBegan: ReadDate(reader, 9),
                        ReignEnded: ReadDate(reader, 10),
                        Defences: ReadNullableInt(reader, 11)));
                }
            }

            History = items;
            Status = $"{items.Count} lineage record(s) for {GetBeltName(beltUid)}.";

            if (selectRecordName is not null)
                _selectedHistoryItem = items.FirstOrDefault(i => string.Equals(i.RecordName, selectRecordName, StringComparison.OrdinalIgnoreCase));
            else
                _selectedHistoryItem = items.FirstOrDefault();

            OnPropertyChanged(nameof(SelectedHistoryItem));
        }
        catch (Exception ex)
        {
            History = [];
            _selectedHistoryItem = null;
            Status = "Unable to load lineage history: " + ex.Message;
        }
        finally
        {
            _suppressSelection = false;
        }

        if (_selectedHistoryItem is not null)
            LoadEntry(_selectedHistoryItem);
        else
            StartNewEntry(nextOrder: 1, defaultStart: null, skipDirtyCheck: true);
    }

    private void LoadEntry(TitleLineageHistoryItem item)
    {
        _originalRecordName = item.RecordName;
        _recordName = item.RecordName;
        _orderNumber = item.OrderNumber;
        _holder1Name = item.Holder1Name;
        _holder1Uid = item.Holder1Uid;
        _holder2Name = item.Holder2Name;
        _holder2Uid = item.Holder2Uid;
        _holder3Name = item.Holder3Name;
        _holder3Uid = item.Holder3Uid;
        _reignBegan = item.ReignBegan;
        _reignEnded = item.ReignEnded;
        _defencesText = item.Defences.HasValue ? item.Defences.Value.ToString(CultureInfo.InvariantCulture) : "";
        _isDirty = false;
        NotifyEntryProperties();
    }

    private void StartNewEntry(int? nextOrder, DateTime? defaultStart, bool skipDirtyCheck = false)
    {
        if (!skipDirtyCheck && _isDirty && !ConfirmDiscard()) return;

        _suppressSelection = true;
        _selectedHistoryItem = null;
        OnPropertyChanged(nameof(SelectedHistoryItem));
        _suppressSelection = false;

        var order = nextOrder ?? (History.Count > 0 ? History.Max(h => h.OrderNumber) + 1 : 1);
        _originalRecordName = null;
        _orderNumber = Math.Max(1, order);
        _recordName = BuildDefaultRecordName(_selectedBeltUid, _orderNumber);
        _holder1Name = "";
        _holder1Uid = 0;
        _holder2Name = "";
        _holder2Uid = 0;
        _holder3Name = "";
        _holder3Uid = 0;
        _reignBegan = defaultStart;
        _reignEnded = null;
        _defencesText = "";
        _isDirty = false;
        NotifyEntryProperties();
        Status = $"New lineage entry #{_orderNumber} for {GetBeltName(_selectedBeltUid)}.";
    }

    private void AutoGenerateRecordName() =>
        RecordName = BuildDefaultRecordName(SelectedBeltUid, OrderNumber);

    private string BuildDefaultRecordName(int beltUid, int order) =>
        $"{GetBeltName(beltUid)}{order:000}";

    private string GetBeltName(int beltUid) =>
        BeltOptions.FirstOrDefault(b => b.Code == beltUid)?.Label ?? $"Title{beltUid}";

    private void AutoFillHolderName(int slot)
    {
        var uid = slot switch { 1 => Holder1Uid, 2 => Holder2Uid, _ => Holder3Uid };
        if (uid == HistoricalWorkerReference.CustomUid) return;
        var label = uid == 0 ? "" : WorkerOptions.FirstOrDefault(w => w.Code == uid)?.Label ?? "";
        if (slot == 1) Holder1Name = label;
        else if (slot == 2) Holder2Name = label;
        else Holder3Name = label;
    }

    private void SaveCore(SaveAfterAction afterAction)
    {
        if (SelectedBeltUid == 0)
        {
            MessageBox.Show("Select a Belt before saving.", "Title Lineage", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var recName = string.IsNullOrWhiteSpace(RecordName)
            ? BuildDefaultRecordName(SelectedBeltUid, OrderNumber)
            : RecordName.Trim();
        RecordName = recName;

        int? defences = null;
        if (!string.IsNullOrWhiteSpace(DefencesText))
        {
            if (!int.TryParse(DefencesText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) || parsed < 0)
            {
                MessageBox.Show("Defences must be a whole number (or left blank).", "Title Lineage", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            defences = parsed;
        }

        if (!HistoricalWorkerReference.TryHolder(Holder1Uid, Holder1Name, WorkerOptions, out int h1, out string n1) ||
            !HistoricalWorkerReference.TryHolder(Holder2Uid, Holder2Name, WorkerOptions, out int h2, out string n2) ||
            !HistoricalWorkerReference.TryHolder(Holder3Uid, Holder3Name, WorkerOptions, out int h3, out string n3))
        {
            MessageBox.Show("Each historical holder needs a name (1 to 255 characters).",
                "Title Lineage", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        _holder1Uid = h1; _holder1Name = n1;
        _holder2Uid = h2; _holder2Name = n2;
        _holder3Uid = h3; _holder3Name = n3;
        NotifyEntryProperties();

        var savedOrder = OrderNumber;
        var savedEndDate = ReignEnded;

        try
        {
            using var connection = Open(writable: true);
            if (_originalRecordName is not null)
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText =
                    "UPDATE [tblTitleLineage] SET [RecordName]=?, [Belt]=?, [OrderNumber]=?, " +
                    "[Holder1Name]=?, [Holder1]=?, [Holder2Name]=?, [Holder2]=?, [Holder3Name]=?, [Holder3]=?, " +
                    "[ReignBegan]=?, [ReignEnded]=?, [Defences]=? WHERE [RecordName]=? AND [Belt]=?";
                AddEntryParams(cmd, recName, defences);
                AddParam(cmd, _originalRecordName, OleDbType.VarWChar);
                AddParam(cmd, SelectedBeltUid, OleDbType.Integer);
                cmd.ExecuteNonQuery();
            }
            else
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText =
                    "INSERT INTO [tblTitleLineage] ([RecordName], [Belt], [OrderNumber], " +
                    "[Holder1Name], [Holder1], [Holder2Name], [Holder2], [Holder3Name], [Holder3], " +
                    "[ReignBegan], [ReignEnded], [Defences]) VALUES (?,?,?,?,?,?,?,?,?,?,?,?)";
                AddEntryParams(cmd, recName, defences);
                cmd.ExecuteNonQuery();
            }

            _isDirty = false;
            LoadHistoryForBelt(SelectedBeltUid, selectRecordName: recName);
            Status = $"Saved '{recName}'.";

            if (afterAction == SaveAfterAction.CreateNew)
            {
                StartNewEntry(nextOrder: null, defaultStart: savedEndDate, skipDirtyCheck: true);
            }
            else if (afterAction == SaveAfterAction.NextInOrder)
            {
                var nextOrder = savedOrder + 1;
                var existing = History.FirstOrDefault(h => h.OrderNumber == nextOrder);
                if (existing is not null)
                {
                    _suppressSelection = true;
                    _selectedHistoryItem = existing;
                    OnPropertyChanged(nameof(SelectedHistoryItem));
                    _suppressSelection = false;
                    LoadEntry(existing);
                    Status = $"Saved '{recName}'. Loaded #{nextOrder}.";
                }
                else
                {
                    StartNewEntry(nextOrder: nextOrder, defaultStart: savedEndDate, skipDirtyCheck: true);
                    Status = $"Saved '{recName}'. Ready for #{nextOrder}.";
                }
            }
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            MessageBox.Show(Status, "Title Lineage", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void AddEntryParams(OleDbCommand cmd, string recName, int? defences)
    {
        AddParam(cmd, recName, OleDbType.VarWChar);
        AddParam(cmd, SelectedBeltUid, OleDbType.Integer);
        AddParam(cmd, OrderNumber, OleDbType.Integer);
        AddParam(cmd, Holder1Name.Trim(), OleDbType.VarWChar);
        AddParam(cmd, Holder1Uid, OleDbType.Integer);
        AddParam(cmd, Holder2Name.Trim(), OleDbType.VarWChar);
        AddParam(cmd, Holder2Uid, OleDbType.Integer);
        AddParam(cmd, Holder3Name.Trim(), OleDbType.VarWChar);
        AddParam(cmd, Holder3Uid, OleDbType.Integer);
        AddParam(cmd, ReignBegan, OleDbType.Date);
        AddParam(cmd, ReignEnded, OleDbType.Date);
        AddParam(cmd, defences, OleDbType.Integer);
    }

    private static void AddParam(OleDbCommand cmd, object? value, OleDbType type)
    {
        var p = cmd.CreateParameter();
        p.OleDbType = type;
        p.Value = value ?? DBNull.Value;
        cmd.Parameters.Add(p);
    }

    private void DeleteCurrent()
    {
        if (_originalRecordName is null) return;
        if (MessageBox.Show($"Delete lineage record '{_originalRecordName}'?", "Title Lineage",
                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;

        try
        {
            using var connection = Open(writable: true);
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblTitleLineage] WHERE [RecordName] = ? AND [Belt] = ?";
            AddParam(cmd, _originalRecordName, OleDbType.VarWChar);
            AddParam(cmd, SelectedBeltUid, OleDbType.Integer);
            cmd.ExecuteNonQuery();

            _originalRecordName = null;
            _isDirty = false;
            LoadHistoryForBelt(SelectedBeltUid, selectRecordName: null);
            Status = "Deleted lineage entry.";
        }
        catch (Exception ex)
        {
            Status = "Delete failed: " + ex.Message;
            MessageBox.Show(Status, "Title Lineage", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    public void SelectRecordName(string? recordName)
    {
        if (string.IsNullOrWhiteSpace(recordName)) return;
        var match = History.FirstOrDefault(e =>
            e.RecordName.Equals(recordName, StringComparison.OrdinalIgnoreCase));
        if (match is not null)
            SelectedHistoryItem = match;
    }

    private void GoBack()
    {
        if (_isDirty && !ConfirmDiscard()) return;
        _back();
    }

    private bool ConfirmDiscard() =>
        MessageBox.Show("You have unsaved Title Lineage changes. Leave without saving?",
            "Title Lineage", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    private void NotifyEntryProperties()
    {
        string[] names =
        [
            nameof(RecordName), nameof(OrderNumber),
            nameof(Holder1Name), nameof(Holder1Uid),
            nameof(Holder2Name), nameof(Holder2Uid),
            nameof(Holder3Name), nameof(Holder3Uid),
            nameof(ReignBegan), nameof(ReignEnded),
            nameof(DefencesText), nameof(CanDelete)
        ];
        foreach (var n in names) OnPropertyChanged(n);
    }

    private static string ReadString(OleDbDataReader r, int i) =>
        r.IsDBNull(i) ? "" : Convert.ToString(r.GetValue(i), CultureInfo.InvariantCulture) ?? "";

    private static int ReadInt(OleDbDataReader r, int i) =>
        r.IsDBNull(i) ? 0 : Convert.ToInt32(r.GetValue(i), CultureInfo.InvariantCulture);

    private static int? ReadNullableInt(OleDbDataReader r, int i) =>
        r.IsDBNull(i) ? null : Convert.ToInt32(r.GetValue(i), CultureInfo.InvariantCulture);

    private static DateTime? ReadDate(OleDbDataReader r, int i)
    {
        if (r.IsDBNull(i)) return null;
        var v = r.GetValue(i);
        if (v is DateTime dt) return dt;
        return DateTime.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), out var parsed) ? parsed : null;
    }
}