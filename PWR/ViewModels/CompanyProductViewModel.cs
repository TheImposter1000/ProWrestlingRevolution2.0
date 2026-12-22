using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using PWR.Database;
using PWR.Editor;

namespace PWR.ViewModels;

public sealed record CompanyProductStyleRow(
    string StyleLabel,
    CompanyEditableField Minimum,
    CompanyEditableField Current,
    CompanyEditableField Maximum);

/// <summary>
/// Dedicated ViewModel for the Company Product screen (tblCompanyProduct).
/// </summary>
public sealed class CompanyProductViewModel : ViewModelBase
{
    private readonly CompanyRecordsDatabaseService _database;
    private readonly object _companyUid;
    private readonly Action _back;
    private CompanyRecordData _data;
    private IReadOnlyList<CompanyEditableField> _allFields = [];
    private IReadOnlyList<CompanyRecordPanel> _panels = [];
    private IReadOnlyList<CompanyProductStyleRow> _productStyles = [];
    private bool _available;
    private string _status = "";

    public string NavigationButtonLabel => "COMPANY SECTIONS";
    public Action<string>? NavigateSection { get; set; }
    public IReadOnlyList<WorkerEditorNavigationItem> Navigation { get; }

    public bool Available { get => _available; private set => Set(ref _available, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }
    public IReadOnlyList<CompanyRecordPanel> Panels { get => _panels; private set => Set(ref _panels, value); }
    public IReadOnlyList<CompanyProductStyleRow> ProductStyles { get => _productStyles; private set => Set(ref _productStyles, value); }
    public bool IsDirty => _allFields.Any(item => item.IsDirty);

    public ICommand SaveCommand { get; }
    public ICommand BackCommand { get; }

    public CompanyProductViewModel(string databasePath, object companyUid, Action back)
    {
        _database = new CompanyRecordsDatabaseService(databasePath);
        _companyUid = companyUid;
        _back = back;

        Navigation = CompanySectionCatalog.Sections
            .Select(s => new WorkerEditorNavigationItem(s.Key, s.Label, new RelayCommand(() => NavigateTo(s.Key))))
            .ToArray();

        SaveCommand = new RelayCommand(Save);
        BackCommand = new RelayCommand(GoBack);

        _data = _database.Read("tblCompanyProduct", multipleRecords: false, _companyUid);
        BuildFields();
    }

    private void BuildFields()
    {
        Available = _data.Available;
        Status = _data.Error ?? "";
        var values = _data.Rows.FirstOrDefault()?.Values
            ?? new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        var fields = new List<CompanyEditableField>();
        CompanyEditableField Make(string col, string label, CompanyFieldKind kind,
            IReadOnlyList<WorkerOption>? opts = null, int defaultCode = 0)
        {
            values.TryGetValue(col, out var raw);
            var item = new CompanyEditableField(col, label, kind, raw, opts, defaultCode);
            fields.Add(item);
            return item;
        }

        var topLeft = new CompanyRecordPanel("PRODUCT IDENTITY & PRESET",
        [
            Make("StyleName", "Style Name", CompanyFieldKind.Text),
            Make("ProductPreset", "Product Preset", CompanyFieldKind.CodedSelection, CompanyRecordLookups.ProductPresets, 0),
            Make("CrowdExpressiveness", "Crowd Expressiveness", CompanyFieldKind.CodedSelection, CompanyRecordLookups.CrowdExpressiveness, 3),
            Make("CrowdTemperament", "Crowd Temperament", CompanyFieldKind.CodedSelection, CompanyRecordLookups.CrowdTemperament, 1),
            Make("GenderSetting", "Gender Setting", CompanyFieldKind.CodedSelection, CompanyRecordLookups.GenderSetting, 1),
            Make("JuniorDivisionName", "Junior Division Name", CompanyFieldKind.CodedSelection, CompanyRecordLookups.JuniorDivisionName, 1),
            Make("ContentRating", "Content Rating", CompanyFieldKind.CodedSelection, CompanyRecordLookups.ContentRating, 4),
            Make("JuniorWeightLimit", "Junior Weight Limit (lbs)", CompanyFieldKind.Number, defaultCode: 205)
        ]);

        var styleDefs = new (string Prefix, string Label)[]
        {
            ("Traditional", "Traditional"),
            ("Mainstream", "Mainstream"),
            ("Comedy", "Comedy"),
            ("Cult", "Cult"),
            ("Risque", "Risqué"),
            ("Modern", "Modern"),
            ("Realism", "Realism"),
            ("HyperRealism", "Hyper Realism"),
            ("Hardcore", "Hardcore"),
            ("LuchaLibre", "Lucha Libre"),
            ("Pure", "Pure"),
            ("Daredevil", "Daredevil")
        };

        ProductStyles = styleDefs.Select(def => new CompanyProductStyleRow(
            def.Label,
            Make(def.Prefix + "Minimum", def.Label + " Min", CompanyFieldKind.CodedSelection, CompanyRecordLookups.AppealLevels, 0),
            Make(def.Prefix + "Current", def.Label + " Current", CompanyFieldKind.CodedSelection, CompanyRecordLookups.AppealLevels, 0),
            Make(def.Prefix + "Maximum", def.Label + " Max", CompanyFieldKind.CodedSelection, CompanyRecordLookups.AppealLevels, 0)
        )).ToArray();

        var topRight = new CompanyRecordPanel("MATCH & AUDIENCE SETTINGS",
        [
            Make("MatchIntensity", "Match Intensity (%)", CompanyFieldKind.Number),
            Make("MatchDanger", "Match Danger (%)", CompanyFieldKind.Number),
            Make("EventMatchRatio", "Event Match Ratio (%)", CompanyFieldKind.Number),
            Make("TVMatchRatio", "TV Match Ratio (%)", CompanyFieldKind.Number),
            Make("TALevels", "T&A Levels", CompanyFieldKind.CodedSelection, CompanyRecordLookups.TALevels, 0),
            Make("FaceHeelRoles", "Face / Heel Roles", CompanyFieldKind.CodedSelection, CompanyRecordLookups.FaceHeelRoles, 0),
            Make("FaceHeelRules", "Face / Heel Enforcement", CompanyFieldKind.CodedSelection, CompanyRecordLookups.FaceHeelRules, 0)
        ]);

        var bottomRight = new CompanyRecordPanel("PRODUCT RULES & TOGGLES",
        [
            Make("FaceHeelDivide", "Face / Heel Divide", CompanyFieldKind.Boolean),
            Make("MensWeightSplit", "Men's Weight Split", CompanyFieldKind.Boolean),
            Make("SpinalImpactMovesNotAllowed", "No Spinal Impact Moves", CompanyFieldKind.Boolean),
            Make("HighRiskMovesNotAllowed", "No High Risk Moves", CompanyFieldKind.Boolean),
            Make("MatchesCalledInRing", "Matches Called In-Ring", CompanyFieldKind.Boolean),
            Make("MatchesScripted", "Matches Scripted", CompanyFieldKind.Boolean),
            Make("AngleDialogueScripted", "Angle Dialogue Scripted", CompanyFieldKind.Boolean),
            Make("Stables", "Stables Enabled", CompanyFieldKind.Boolean),
            Make("Managers", "Managers Enabled", CompanyFieldKind.Boolean)
        ]);

        _allFields = fields;
        Panels = [topLeft, topRight, bottomRight];
    }

    private void Save()
    {
        if (!Available) return;
        try
        {
            var payload = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in _allFields)
                payload[item.Column] = item.ToDatabaseValue();

            _database.Save("tblCompanyProduct", multipleRecords: false, _companyUid, _companyUid, payload);
            foreach (var item in _allFields)
                item.MarkClean();

            Status = $"Saved Product for {_data.CompanyDisplayName}.";
        }
        catch (Exception ex)
        {
            Status = "Save failed: " + ex.Message;
            MessageBox.Show(Status, "Company Editor", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void NavigateTo(string key)
    {
        if (key.Equals("product", StringComparison.OrdinalIgnoreCase)) return;
        if (!ConfirmDiscard()) return;
        NavigateSection?.Invoke(key);
    }

    private void GoBack()
    {
        if (!ConfirmDiscard()) return;
        _back();
    }

    private bool ConfirmDiscard()
    {
        if (!IsDirty) return true;
        return MessageBox.Show("You have unsaved Product changes. Leave without saving?",
            "Company Editor", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
    }
}