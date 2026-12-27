using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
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

public sealed class NarrativeRequirementItem : ViewModelBase
{
    private string _requirementName = "";
    private int _requirementType;
    private int _requirementUid;
    private int _requirementUid2;
    private string _requirementText = "";
    private string _summaryLine = "";

    public int? Uid { get; set; }
    public string RequirementName { get => _requirementName; set => Set(ref _requirementName, value ?? ""); }
    public int RequirementType { get => _requirementType; set => Set(ref _requirementType, value); }
    public int RequirementUid { get => _requirementUid; set => Set(ref _requirementUid, value); }
    public int RequirementUid2 { get => _requirementUid2; set => Set(ref _requirementUid2, value); }
    public string RequirementText { get => _requirementText; set => Set(ref _requirementText, value ?? ""); }
    public string SummaryLine { get => _summaryLine; set => Set(ref _summaryLine, value ?? ""); }
}

public sealed class NarrativeEffectItem : ViewModelBase
{
    private string _effectName = "";
    private int _effectType;
    private int _effectStrength = 2;
    private int _effectUid;
    private int _effectUid2;
    private string _effectText = "";
    private string _summaryLine = "";

    public int? Uid { get; set; }
    public string EffectName { get => _effectName; set => Set(ref _effectName, value ?? ""); }
    public int EffectType { get => _effectType; set => Set(ref _effectType, value); }
    public int EffectStrength { get => _effectStrength; set => Set(ref _effectStrength, value); }
    public int EffectUid { get => _effectUid; set => Set(ref _effectUid, value); }
    public int EffectUid2 { get => _effectUid2; set => Set(ref _effectUid2, value); }
    public string EffectText { get => _effectText; set => Set(ref _effectText, value ?? ""); }
    public string SummaryLine { get => _summaryLine; set => Set(ref _summaryLine, value ?? ""); }
}

/// <summary>
/// Solo Database Editor ViewModel for Narratives (tblNarrative + tblNarrativeRequirement + tblNarrativeEffect).
/// Maps all 3 tables onto Narrative_Editor.png.
/// </summary>
public sealed class NarrativeEditorViewModel : ViewModelBase
{
    public static readonly IReadOnlyList<WorkerOption> DefaultImportanceOptions =
    [
        new(0, "Minor / Flavour News"),
        new(1, "Standard Industry News"),
        new(2, "Major Industry Event"),
        new(3, "World-Shaking Event")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultRequirementTypeOptions =
    [
        new(0, "Company Is Active"),
        new(1, "Company Is Closed"),
        new(2, "Worker Is Active"),
        new(3, "Worker Works For Company"),
        new(4, "Region Economy >="),
        new(5, "Region Economy <="),
        new(6, "Region Wrestling Industry >="),
        new(7, "Company Size >="),
        new(8, "Worker Popularity >="),
        new(9, "Custom Condition")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultEffectTypeOptions =
    [
        new(0, "Company Prestige Increase"),
        new(1, "Company Prestige Decrease"),
        new(2, "Company Finances Boost"),
        new(3, "Company Finances Loss"),
        new(4, "Company Momentum Boost"),
        new(5, "Area Wrestling Industry"),
        new(6, "Area Economy Shift"),
        new(7, "Worker Popularity Boost"),
        new(8, "Worker Morale Shift"),
        new(9, "News Story Only")
    ];

    public static readonly IReadOnlyList<WorkerOption> DefaultEffectStrengthOptions =
    [
        new(0, "Tiny"),
        new(1, "Small"),
        new(2, "Medium"),
        new(3, "Large"),
        new(4, "Massive")
    ];

    private readonly string _databasePath;
    private readonly Action _back;

    private int? _uid;
    private string _narrativeName = "";
    private DateTime? _startDate;
    private DateTime? _endDate;
    private string _occurrenceChance = "100";
    private int _importance = 2;
    private bool _singleUse = true;
    private int _newsType;

    private string _newsPicture = "";
    private BitmapSource? _newsPicturePreview;
    private string _newsHeadline = "";
    private string _newsArticle = "";

    // Selected Requirement editor fields
    private NarrativeRequirementItem? _selectedRequirement;
    private string _reqName = "";
    private int _reqType;
    private int _reqPrimaryUid;
    private int _reqSecondaryUid;
    private string _reqText = "";

    // Selected Effect editor fields
    private NarrativeEffectItem? _selectedEffect;
    private string _effName = "";
    private int _effType;
    private int _effStrength = 3;
    private int _effPrimaryUid;
    private int _effSecondaryUid;
    private string _effText = "";

    private bool _isDirty;
    private bool _isLoading;
    private string _status = "";

    public IReadOnlyList<WorkerOption> Companies { get; }
    public IReadOnlyList<WorkerOption> Workers { get; }
    public IReadOnlyList<WorkerOption> GameAreas => BroadcasterEditorViewModel.DefaultGameAreaOptions;
    public IReadOnlyList<WorkerOption> AllTargets { get; }
    public IReadOnlyList<WorkerOption> ImportanceOptions => DefaultImportanceOptions;
    public IReadOnlyList<WorkerOption> RequirementTypeOptions => DefaultRequirementTypeOptions;
    public IReadOnlyList<WorkerOption> EffectTypeOptions => DefaultEffectTypeOptions;
    public IReadOnlyList<WorkerOption> EffectStrengthOptions => DefaultEffectStrengthOptions;

    public ObservableCollection<NarrativeRequirementItem> Requirements { get; } = [];
    public ObservableCollection<NarrativeEffectItem> Effects { get; } = [];

    public bool IsExistingRecord => _uid.HasValue;
    public string ScreenSubtitle => IsExistingRecord ? $"EDITING NARRATIVE #{_uid}" : "NEW NARRATIVE";

    public string NarrativeName { get => _narrativeName; set { if (Set(ref _narrativeName, value ?? "")) MarkDirty(); } }
    public DateTime? StartDate { get => _startDate; set { if (Set(ref _startDate, value)) MarkDirty(); } }
    public DateTime? EndDate { get => _endDate; set { if (Set(ref _endDate, value)) MarkDirty(); } }
    public string OccurrenceChance { get => _occurrenceChance; set { if (Set(ref _occurrenceChance, value ?? "")) MarkDirty(); } }
    public int Importance { get => _importance; set { if (Set(ref _importance, value)) MarkDirty(); } }
    public bool SingleUse { get => _singleUse; set { if (Set(ref _singleUse, value)) MarkDirty(); } }

    public string NewsPicture { get => _newsPicture; set { if (Set(ref _newsPicture, value ?? "")) { LoadPicturePreview(); MarkDirty(); } } }
    public BitmapSource? NewsPicturePreview { get => _newsPicturePreview; private set => Set(ref _newsPicturePreview, value); }
    public string NewsHeadline { get => _newsHeadline; set { if (Set(ref _newsHeadline, value ?? "")) MarkDirty(); } }
    public string NewsArticle { get => _newsArticle; set { if (Set(ref _newsArticle, value ?? "")) MarkDirty(); } }

    // Requirement Editor
    public NarrativeRequirementItem? SelectedRequirement
    {
        get => _selectedRequirement;
        set
        {
            if (Set(ref _selectedRequirement, value) && value is not null)
            {
                _reqName = value.RequirementName;
                _reqType = value.RequirementType;
                _reqPrimaryUid = value.RequirementUid;
                _reqSecondaryUid = value.RequirementUid2;
                _reqText = value.RequirementText;
                NotifyRequirementEditor();
            }
        }
    }

    public string ReqName { get => _reqName; set => Set(ref _reqName, value ?? ""); }
    public int ReqType { get => _reqType; set => Set(ref _reqType, value); }
    public int ReqPrimaryUid { get => _reqPrimaryUid; set => Set(ref _reqPrimaryUid, value); }
    public int ReqSecondaryUid { get => _reqSecondaryUid; set => Set(ref _reqSecondaryUid, value); }
    public string ReqText { get => _reqText; set => Set(ref _reqText, value ?? ""); }

    // Effect Editor
    public NarrativeEffectItem? SelectedEffect
    {
        get => _selectedEffect;
        set
        {
            if (Set(ref _selectedEffect, value) && value is not null)
            {
                _effName = value.EffectName;
                _effType = value.EffectType;
                _effStrength = value.EffectStrength;
                _effPrimaryUid = value.EffectUid;
                _effSecondaryUid = value.EffectUid2;
                _effText = value.EffectText;
                NotifyEffectEditor();
            }
        }
    }

    public string EffName { get => _effName; set => Set(ref _effName, value ?? ""); }
    public int EffType { get => _effType; set => Set(ref _effType, value); }
    public int EffStrength { get => _effStrength; set => Set(ref _effStrength, value); }
    public int EffPrimaryUid { get => _effPrimaryUid; set => Set(ref _effPrimaryUid, value); }
    public int EffSecondaryUid { get => _effSecondaryUid; set => Set(ref _effSecondaryUid, value); }
    public string EffText { get => _effText; set => Set(ref _effText, value ?? ""); }

    public string Status { get => _status; private set => Set(ref _status, value); }

    public ICommand PickPictureCommand { get; }
    public ICommand AddRequirementCommand { get; }
    public ICommand UpdateRequirementCommand { get; }
    public ICommand RemoveRequirementCommand { get; }
    public ICommand AddEffectCommand { get; }
    public ICommand UpdateEffectCommand { get; }
    public ICommand RemoveEffectCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand SaveAndContinueCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand BackCommand { get; }

    public NarrativeEditorViewModel(string databasePath, object? recordKey, Action back)
    {
        _databasePath = AccessDatabaseService.ValidateMdbPath(databasePath);
        _back = back;

        Companies = LoadLookup("SELECT [FedUID], [Name] FROM [tblCompany] ORDER BY [Name]", "None", "Company");
        Workers = LoadLookup("SELECT [WorkerUID], [Name] FROM [tblWorker] ORDER BY [Name]", "None", "Worker");

        var targets = new List<WorkerOption> { new(0, "None") };
        foreach (var c in Companies.Where(x => x.Code > 0)) targets.Add(new WorkerOption(c.Code, $"[Company] {c.Label}"));
        foreach (var w in Workers.Where(x => x.Code > 0)) targets.Add(new WorkerOption(w.Code, $"[Worker] {w.Label}"));
        foreach (var a in GameAreas.Where(x => x.Code > 0)) targets.Add(new WorkerOption(a.Code, $"[Area] {a.Label}"));
        AllTargets = targets.GroupBy(x => x.Code).Select(g => g.First()).ToArray();

        PickPictureCommand = new RelayCommand(PickPicture);
        AddRequirementCommand = new RelayCommand(AddRequirement);
        UpdateRequirementCommand = new RelayCommand(UpdateRequirement);
        RemoveRequirementCommand = new RelayCommand(RemoveRequirement);
        AddEffectCommand = new RelayCommand(AddEffect);
        UpdateEffectCommand = new RelayCommand(UpdateEffect);
        RemoveEffectCommand = new RelayCommand(RemoveEffect);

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

    private void PickPicture()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Select News Graphic",
            Filter = "Image Files (*.png;*.jpg;*.jpeg;*.webp)|*.png;*.jpg;*.jpeg;*.webp|All Files (*.*)|*.*"
        };
        if (dialog.ShowDialog() == true)
        {
            NewsPicture = Path.GetFileName(dialog.FileName);
            LoadPictureFromPath(dialog.FileName);
        }
    }

    private void LoadPicturePreview()
    {
        if (string.IsNullOrWhiteSpace(_newsPicture))
        {
            NewsPicturePreview = null;
            return;
        }

        if (File.Exists(_newsPicture))
        {
            LoadPictureFromPath(_newsPicture);
            return;
        }

        var dbDir = Path.GetDirectoryName(_databasePath) ?? "";
        var candidates = new[]
        {
            Path.Combine(dbDir, "News", _newsPicture),
            Path.Combine(dbDir, "Narratives", _newsPicture),
            Path.Combine(dbDir, "Logos", _newsPicture),
            Path.Combine(dbDir, _newsPicture)
        };
        var hit = candidates.FirstOrDefault(File.Exists);
        if (hit is not null) LoadPictureFromPath(hit);
        else NewsPicturePreview = null;
    }

    private void LoadPictureFromPath(string path)
    {
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();
            NewsPicturePreview = bmp;
        }
        catch
        {
            NewsPicturePreview = null;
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

    private string FormatTarget(int uid)
    {
        if (uid <= 0) return "";
        return AllTargets.FirstOrDefault(t => t.Code == uid)?.Label ?? $"#{uid}";
    }

    private void RefreshSummaries()
    {
        for (var i = 0; i < Requirements.Count; i++)
        {
            var item = Requirements[i];
            var typeLabel = RequirementTypeOptions.FirstOrDefault(o => o.Code == item.RequirementType)?.Label ?? $"Type {item.RequirementType}";
            var target = FormatTarget(item.RequirementUid);
            var extra = !string.IsNullOrWhiteSpace(item.RequirementText) ? $" ({item.RequirementText})" : "";
            var detail = !string.IsNullOrWhiteSpace(target) ? $" — {target}{extra}" : extra;
            item.SummaryLine = $"{i + 1}. {typeLabel}{detail}";
        }

        for (var i = 0; i < Effects.Count; i++)
        {
            var item = Effects[i];
            var typeLabel = EffectTypeOptions.FirstOrDefault(o => o.Code == item.EffectType)?.Label ?? $"Effect {item.EffectType}";
            var strength = EffectStrengthOptions.FirstOrDefault(o => o.Code == item.EffectStrength)?.Label ?? $"{item.EffectStrength}";
            var target = FormatTarget(item.EffectUid);
            var detail = !string.IsNullOrWhiteSpace(target) ? $" — {target}" : "";
            item.SummaryLine = $"{i + 1}. {typeLabel}{detail} [{strength}]";
        }
    }

    private void AddRequirement()
    {
        var item = new NarrativeRequirementItem
        {
            RequirementName = string.IsNullOrWhiteSpace(_reqName)
                ? (RequirementTypeOptions.FirstOrDefault(o => o.Code == _reqType)?.Label ?? "Requirement")
                : _reqName.Trim(),
            RequirementType = _reqType,
            RequirementUid = _reqPrimaryUid,
            RequirementUid2 = _reqSecondaryUid,
            RequirementText = (_reqText ?? "").Trim()
        };
        Requirements.Add(item);
        RefreshSummaries();
        SelectedRequirement = item;
        MarkDirty();
        Status = $"Added requirement '{item.RequirementName}'.";
    }

    private void UpdateRequirement()
    {
        if (SelectedRequirement is null)
        {
            AddRequirement();
            return;
        }
        SelectedRequirement.RequirementName = string.IsNullOrWhiteSpace(_reqName)
            ? (RequirementTypeOptions.FirstOrDefault(o => o.Code == _reqType)?.Label ?? "Requirement")
            : _reqName.Trim();
        SelectedRequirement.RequirementType = _reqType;
        SelectedRequirement.RequirementUid = _reqPrimaryUid;
        SelectedRequirement.RequirementUid2 = _reqSecondaryUid;
        SelectedRequirement.RequirementText = (_reqText ?? "").Trim();
        RefreshSummaries();
        MarkDirty();
        Status = $"Updated requirement '{SelectedRequirement.RequirementName}'.";
    }

    private void RemoveRequirement()
    {
        if (SelectedRequirement is null) return;
        Requirements.Remove(SelectedRequirement);
        SelectedRequirement = Requirements.FirstOrDefault();
        RefreshSummaries();
        MarkDirty();
        Status = "Removed requirement.";
    }

    private void AddEffect()
    {
        var item = new NarrativeEffectItem
        {
            EffectName = string.IsNullOrWhiteSpace(_effName)
                ? (EffectTypeOptions.FirstOrDefault(o => o.Code == _effType)?.Label ?? "Effect")
                : _effName.Trim(),
            EffectType = _effType,
            EffectStrength = _effStrength,
            EffectUid = _effPrimaryUid,
            EffectUid2 = _effSecondaryUid,
            EffectText = (_effText ?? "").Trim()
        };
        Effects.Add(item);
        RefreshSummaries();
        SelectedEffect = item;
        MarkDirty();
        Status = $"Added effect '{item.EffectName}'.";
    }

    private void UpdateEffect()
    {
        if (SelectedEffect is null)
        {
            AddEffect();
            return;
        }
        SelectedEffect.EffectName = string.IsNullOrWhiteSpace(_effName)
            ? (EffectTypeOptions.FirstOrDefault(o => o.Code == _effType)?.Label ?? "Effect")
            : _effName.Trim();
        SelectedEffect.EffectType = _effType;
        SelectedEffect.EffectStrength = _effStrength;
        SelectedEffect.EffectUid = _effPrimaryUid;
        SelectedEffect.EffectUid2 = _effSecondaryUid;
        SelectedEffect.EffectText = (_effText ?? "").Trim();
        RefreshSummaries();
        MarkDirty();
        Status = $"Updated effect '{SelectedEffect.EffectName}'.";
    }

    private void RemoveEffect()
    {
        if (SelectedEffect is null) return;
        Effects.Remove(SelectedEffect);
        SelectedEffect = Effects.FirstOrDefault();
        RefreshSummaries();
        MarkDirty();
        Status = "Removed effect.";
    }

    private void LoadRecord(int uid)
    {
        _isLoading = true;
        try
        {
            using var connection = OpenConnection(readOnly: true);

            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = """
                    SELECT [UID], [NarrativeName], [StartDate], [EndDate], [SingleUse],
                           [OccurrenceChance], [Importance], [NewsHeadline], [NewsArticle],
                           [NewsPicture], [NewsType]
                    FROM [tblNarrative]
                    WHERE [UID] = ?
                    """;
                cmd.Parameters.Add("?", OleDbType.Integer).Value = uid;

                using var r = cmd.ExecuteReader();
                if (!r.Read())
                {
                    ResetForNewEntry();
                    Status = "Selected Narrative was not found. Creating a new record.";
                    return;
                }

                static string Str(OleDbDataReader rd, int idx) => rd.IsDBNull(idx) ? "" : Convert.ToString(rd.GetValue(idx), CultureInfo.InvariantCulture) ?? "";
                static int Int(OleDbDataReader rd, int idx) => rd.IsDBNull(idx) ? 0 : Convert.ToInt32(rd.GetValue(idx), CultureInfo.InvariantCulture);
                static DateTime? Dt(OleDbDataReader rd, int idx) => rd.IsDBNull(idx) ? null : Convert.ToDateTime(rd.GetValue(idx), CultureInfo.InvariantCulture);
                static bool Bool(OleDbDataReader rd, int idx) => !rd.IsDBNull(idx) && Convert.ToBoolean(rd.GetValue(idx), CultureInfo.InvariantCulture);

                _uid = uid;
                _narrativeName = Str(r, 1);
                _startDate = Dt(r, 2);
                _endDate = Dt(r, 3);
                _singleUse = Bool(r, 4);
                _occurrenceChance = Int(r, 5).ToString(CultureInfo.InvariantCulture);
                _importance = Int(r, 6);
                _newsHeadline = Str(r, 7);
                _newsArticle = Str(r, 8);
                _newsPicture = Str(r, 9);
                _newsType = Int(r, 10);
            }

            Requirements.Clear();
            using (var reqCmd = connection.CreateCommand())
            {
                reqCmd.CommandText = """
                    SELECT [UID], [RequirementName], [RequirementType], [RequirementUID], [RequirementUID2], [RequirementText]
                    FROM [tblNarrativeRequirement]
                    WHERE [NarrativeUID] = ?
                    ORDER BY [UID]
                    """;
                reqCmd.Parameters.Add("?", OleDbType.Integer).Value = uid;
                using var rr = reqCmd.ExecuteReader();
                while (rr.Read())
                {
                    Requirements.Add(new NarrativeRequirementItem
                    {
                        Uid = rr.IsDBNull(0) ? null : Convert.ToInt32(rr.GetValue(0), CultureInfo.InvariantCulture),
                        RequirementName = rr.IsDBNull(1) ? "" : Convert.ToString(rr.GetValue(1), CultureInfo.InvariantCulture) ?? "",
                        RequirementType = rr.IsDBNull(2) ? 0 : Convert.ToInt32(rr.GetValue(2), CultureInfo.InvariantCulture),
                        RequirementUid = rr.IsDBNull(3) ? 0 : Convert.ToInt32(rr.GetValue(3), CultureInfo.InvariantCulture),
                        RequirementUid2 = rr.IsDBNull(4) ? 0 : Convert.ToInt32(rr.GetValue(4), CultureInfo.InvariantCulture),
                        RequirementText = rr.IsDBNull(5) ? "" : Convert.ToString(rr.GetValue(5), CultureInfo.InvariantCulture) ?? ""
                    });
                }
            }

            Effects.Clear();
            using (var effCmd = connection.CreateCommand())
            {
                effCmd.CommandText = """
                    SELECT [UID], [EffectName], [EffectType], [EffectStrength], [EffectUID], [EffectUID2], [EffectText]
                    FROM [tblNarrativeEffect]
                    WHERE [NarrativeUID] = ?
                    ORDER BY [UID]
                    """;
                effCmd.Parameters.Add("?", OleDbType.Integer).Value = uid;
                using var er = effCmd.ExecuteReader();
                while (er.Read())
                {
                    Effects.Add(new NarrativeEffectItem
                    {
                        Uid = er.IsDBNull(0) ? null : Convert.ToInt32(er.GetValue(0), CultureInfo.InvariantCulture),
                        EffectName = er.IsDBNull(1) ? "" : Convert.ToString(er.GetValue(1), CultureInfo.InvariantCulture) ?? "",
                        EffectType = er.IsDBNull(2) ? 0 : Convert.ToInt32(er.GetValue(2), CultureInfo.InvariantCulture),
                        EffectStrength = er.IsDBNull(3) ? 0 : Convert.ToInt32(er.GetValue(3), CultureInfo.InvariantCulture),
                        EffectUid = er.IsDBNull(4) ? 0 : Convert.ToInt32(er.GetValue(4), CultureInfo.InvariantCulture),
                        EffectUid2 = er.IsDBNull(5) ? 0 : Convert.ToInt32(er.GetValue(5), CultureInfo.InvariantCulture),
                        EffectText = er.IsDBNull(6) ? "" : Convert.ToString(er.GetValue(6), CultureInfo.InvariantCulture) ?? ""
                    });
                }
            }

            RefreshSummaries();
            SelectedRequirement = Requirements.FirstOrDefault();
            SelectedEffect = Effects.FirstOrDefault();
            LoadPicturePreview();
            _isDirty = false;
            NotifyAll();
            Status = $"Loaded narrative '{_narrativeName}' ({Requirements.Count} requirements, {Effects.Count} effects).";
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
            _narrativeName = "";
            _startDate = null;
            _endDate = null;
            _occurrenceChance = "100";
            _importance = 2;
            _singleUse = true;
            _newsType = 0;
            _newsPicture = "";
            _newsPicturePreview = null;
            _newsHeadline = "";
            _newsArticle = "";

            Requirements.Clear();
            Effects.Clear();
            _selectedRequirement = null;
            _selectedEffect = null;

            _reqName = "";
            _reqType = 0;
            _reqPrimaryUid = 0;
            _reqSecondaryUid = 0;
            _reqText = "";

            _effName = "";
            _effType = 0;
            _effStrength = 2;
            _effPrimaryUid = 0;
            _effSecondaryUid = 0;
            _effText = "";

            _isDirty = false;
            NotifyAll();
            NotifyRequirementEditor();
            NotifyEffectEditor();
            Status = "Ready to create a new Narrative.";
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
        OnPropertyChanged(nameof(NarrativeName));
        OnPropertyChanged(nameof(StartDate));
        OnPropertyChanged(nameof(EndDate));
        OnPropertyChanged(nameof(OccurrenceChance));
        OnPropertyChanged(nameof(Importance));
        OnPropertyChanged(nameof(SingleUse));
        OnPropertyChanged(nameof(NewsPicture));
        OnPropertyChanged(nameof(NewsPicturePreview));
        OnPropertyChanged(nameof(NewsHeadline));
        OnPropertyChanged(nameof(NewsArticle));
    }

    private void NotifyRequirementEditor()
    {
        OnPropertyChanged(nameof(ReqName));
        OnPropertyChanged(nameof(ReqType));
        OnPropertyChanged(nameof(ReqPrimaryUid));
        OnPropertyChanged(nameof(ReqSecondaryUid));
        OnPropertyChanged(nameof(ReqText));
    }

    private void NotifyEffectEditor()
    {
        OnPropertyChanged(nameof(EffName));
        OnPropertyChanged(nameof(EffType));
        OnPropertyChanged(nameof(EffStrength));
        OnPropertyChanged(nameof(EffPrimaryUid));
        OnPropertyChanged(nameof(EffSecondaryUid));
        OnPropertyChanged(nameof(EffText));
    }

    private static short ParseChance(string text)
    {
        var clean = (text ?? "").Replace("%", "").Trim();
        if (!int.TryParse(clean, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
            return 100;
        return (short)Math.Clamp(parsed, 0, 100);
    }

    private static byte ClampByte(int value) => (byte)Math.Clamp(value, 0, 255);

    private static int NextTableUid(OleDbConnection connection, string tableName)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = $"SELECT MAX([UID]) FROM [{tableName}]";
        var scalar = cmd.ExecuteScalar();
        return scalar is not null && scalar != DBNull.Value
            ? Convert.ToInt32(scalar, CultureInfo.InvariantCulture) + 1
            : 1;
    }

    private void SaveRecord(bool closeAfterSave)
    {
        var trimmedName = (_narrativeName ?? "").Trim();
        if (string.IsNullOrWhiteSpace(trimmedName))
        {
            PwrMessageBox.ShowWarning("Enter a Narrative Name before saving.", "Narrative");
            return;
        }

        try
        {
            using var connection = OpenConnection(readOnly: false);
            int narrativeUid;

            if (_uid.HasValue)
            {
                narrativeUid = _uid.Value;
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    UPDATE [tblNarrative]
                    SET [NarrativeName] = ?, [StartDate] = ?, [EndDate] = ?, [SingleUse] = ?,
                        [OccurrenceChance] = ?, [Importance] = ?, [NewsHeadline] = ?, [NewsArticle] = ?,
                        [NewsPicture] = ?, [NewsType] = ?
                    WHERE [UID] = ?
                    """;
                cmd.Parameters.Add("?", OleDbType.VarWChar, 255).Value = trimmedName;
                cmd.Parameters.Add("?", OleDbType.Date).Value = _startDate.HasValue ? _startDate.Value : DBNull.Value;
                cmd.Parameters.Add("?", OleDbType.Date).Value = _endDate.HasValue ? _endDate.Value : DBNull.Value;
                cmd.Parameters.Add("?", OleDbType.Boolean).Value = _singleUse;
                cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseChance(_occurrenceChance);
                cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_importance);
                cmd.Parameters.Add("?", OleDbType.VarWChar, 255).Value = (_newsHeadline ?? "").Trim();
                cmd.Parameters.Add("?", OleDbType.LongVarWChar).Value = _newsArticle ?? "";
                cmd.Parameters.Add("?", OleDbType.VarWChar, 255).Value = (_newsPicture ?? "").Trim();
                cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_newsType);
                cmd.Parameters.Add("?", OleDbType.Integer).Value = narrativeUid;
                cmd.ExecuteNonQuery();
            }
            else
            {
                narrativeUid = NextTableUid(connection, "tblNarrative");
                using var cmd = connection.CreateCommand();
                cmd.CommandText = """
                    INSERT INTO [tblNarrative]
                    ([UID], [NarrativeName], [StartDate], [EndDate], [SingleUse],
                     [OccurrenceChance], [Importance], [NewsHeadline], [NewsArticle],
                     [NewsPicture], [NewsType])
                    VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """;
                cmd.Parameters.Add("?", OleDbType.Integer).Value = narrativeUid;
                cmd.Parameters.Add("?", OleDbType.VarWChar, 255).Value = trimmedName;
                cmd.Parameters.Add("?", OleDbType.Date).Value = _startDate.HasValue ? _startDate.Value : DBNull.Value;
                cmd.Parameters.Add("?", OleDbType.Date).Value = _endDate.HasValue ? _endDate.Value : DBNull.Value;
                cmd.Parameters.Add("?", OleDbType.Boolean).Value = _singleUse;
                cmd.Parameters.Add("?", OleDbType.SmallInt).Value = ParseChance(_occurrenceChance);
                cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_importance);
                cmd.Parameters.Add("?", OleDbType.VarWChar, 255).Value = (_newsHeadline ?? "").Trim();
                cmd.Parameters.Add("?", OleDbType.LongVarWChar).Value = _newsArticle ?? "";
                cmd.Parameters.Add("?", OleDbType.VarWChar, 255).Value = (_newsPicture ?? "").Trim();
                cmd.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(_newsType);
                cmd.ExecuteNonQuery();
                _uid = narrativeUid;
            }

            // Replace child requirements cleanly
            using (var delReq = connection.CreateCommand())
            {
                delReq.CommandText = "DELETE FROM [tblNarrativeRequirement] WHERE [NarrativeUID] = ?";
                delReq.Parameters.Add("?", OleDbType.Integer).Value = narrativeUid;
                delReq.ExecuteNonQuery();
            }

            var nextReqUid = NextTableUid(connection, "tblNarrativeRequirement");
            foreach (var req in Requirements)
            {
                using var insReq = connection.CreateCommand();
                insReq.CommandText = """
                    INSERT INTO [tblNarrativeRequirement]
                    ([UID], [NarrativeUID], [RequirementName], [RequirementType], [RequirementUID], [RequirementUID2], [RequirementText])
                    VALUES (?, ?, ?, ?, ?, ?, ?)
                    """;
                insReq.Parameters.Add("?", OleDbType.Integer).Value = nextReqUid++;
                insReq.Parameters.Add("?", OleDbType.Integer).Value = narrativeUid;
                insReq.Parameters.Add("?", OleDbType.VarWChar, 255).Value = req.RequirementName;
                insReq.Parameters.Add("?", OleDbType.SmallInt).Value = (short)Math.Clamp(req.RequirementType, 0, short.MaxValue);
                insReq.Parameters.Add("?", OleDbType.Integer).Value = req.RequirementUid;
                insReq.Parameters.Add("?", OleDbType.Integer).Value = req.RequirementUid2;
                insReq.Parameters.Add("?", OleDbType.VarWChar, 255).Value = req.RequirementText;
                insReq.ExecuteNonQuery();
            }

            // Replace child effects cleanly
            using (var delEff = connection.CreateCommand())
            {
                delEff.CommandText = "DELETE FROM [tblNarrativeEffect] WHERE [NarrativeUID] = ?";
                delEff.Parameters.Add("?", OleDbType.Integer).Value = narrativeUid;
                delEff.ExecuteNonQuery();
            }

            var nextEffUid = NextTableUid(connection, "tblNarrativeEffect");
            foreach (var eff in Effects)
            {
                using var insEff = connection.CreateCommand();
                insEff.CommandText = """
                    INSERT INTO [tblNarrativeEffect]
                    ([UID], [NarrativeUID], [EffectName], [EffectType], [EffectStrength], [EffectUID], [EffectUID2], [EffectText])
                    VALUES (?, ?, ?, ?, ?, ?, ?, ?)
                    """;
                insEff.Parameters.Add("?", OleDbType.Integer).Value = nextEffUid++;
                insEff.Parameters.Add("?", OleDbType.Integer).Value = narrativeUid;
                insEff.Parameters.Add("?", OleDbType.VarWChar, 255).Value = eff.EffectName;
                insEff.Parameters.Add("?", OleDbType.SmallInt).Value = (short)Math.Clamp(eff.EffectType, 0, short.MaxValue);
                insEff.Parameters.Add("?", OleDbType.UnsignedTinyInt).Value = ClampByte(eff.EffectStrength);
                insEff.Parameters.Add("?", OleDbType.Integer).Value = eff.EffectUid;
                insEff.Parameters.Add("?", OleDbType.Integer).Value = eff.EffectUid2;
                insEff.Parameters.Add("?", OleDbType.VarWChar, 255).Value = eff.EffectText;
                insEff.ExecuteNonQuery();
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
                Status = $"Saved narrative '{trimmedName}'. Ready for another entry.";
            }
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Unable to save Narrative.\n\n{ex.Message}", "Narrative");
        }
    }

    private void DeleteRecord()
    {
        if (!_uid.HasValue) return;

        if (!PwrMessageBox.Confirm($"Delete narrative '{_narrativeName}' and all its requirements/effects?", "Delete Narrative"))
            return;

        try
        {
            using var connection = OpenConnection(readOnly: false);

            using (var delReq = connection.CreateCommand())
            {
                delReq.CommandText = "DELETE FROM [tblNarrativeRequirement] WHERE [NarrativeUID] = ?";
                delReq.Parameters.Add("?", OleDbType.Integer).Value = _uid.Value;
                delReq.ExecuteNonQuery();
            }

            using (var delEff = connection.CreateCommand())
            {
                delEff.CommandText = "DELETE FROM [tblNarrativeEffect] WHERE [NarrativeUID] = ?";
                delEff.Parameters.Add("?", OleDbType.Integer).Value = _uid.Value;
                delEff.ExecuteNonQuery();
            }

            using (var cmd = connection.CreateCommand())
            {
                cmd.CommandText = "DELETE FROM [tblNarrative] WHERE [UID] = ?";
                cmd.Parameters.Add("?", OleDbType.Integer).Value = _uid.Value;
                cmd.ExecuteNonQuery();
            }

            _isDirty = false;
            _back();
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError($"Unable to delete Narrative.\n\n{ex.Message}", "Narrative");
        }
    }

    private void RequestBack()
    {
        if (_isDirty && !PwrMessageBox.Confirm("Discard unsaved changes to this Narrative?", "Unsaved Changes"))
            return;
        _back();
    }
}