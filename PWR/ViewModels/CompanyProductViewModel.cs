using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using PWR.Database;
using PWR.Editor;

namespace PWR.ViewModels;

public sealed record CompanyProductStyleRow(
    string Key,
    string StyleLabel,
    CompanyEditableField Current,
    CompanyEditableField Minimum,
    CompanyEditableField Maximum);

public sealed class CompanyProductMatchTypeSlider : ViewModelBase
{
    private readonly Action<CompanyProductMatchTypeSlider, int, int> _onUserChanged;
    private int _percentage;

    public string Label { get; }

    public int Percentage
    {
        get => _percentage;
        set
        {
            var clamped = Math.Clamp(value, 0, 100);
            if (_percentage == clamped) return;
            var previous = _percentage;
            _percentage = clamped;
            OnPropertyChanged(nameof(Percentage));
            OnPropertyChanged(nameof(PercentageText));
            _onUserChanged(this, previous, clamped);
        }
    }

    public string PercentageText => $"{_percentage}%";

    public CompanyProductMatchTypeSlider(
        string label,
        int initialPercentage,
        Action<CompanyProductMatchTypeSlider, int, int> onUserChanged)
    {
        Label = label;
        _percentage = Math.Clamp(initialPercentage, 0, 100);
        _onUserChanged = onUserChanged;
    }

    internal void SetSilently(int value)
    {
        var clamped = Math.Clamp(value, 0, 100);
        if (_percentage == clamped) return;
        _percentage = clamped;
        OnPropertyChanged(nameof(Percentage));
        OnPropertyChanged(nameof(PercentageText));
    }
}

/// <summary>
/// Manages an 8-slider match-type distribution that always equals 100%.
/// Moving any slider automatically rebalances the remaining sliders proportionally
/// (largest values absorb the biggest share of the adjustment).
/// </summary>
public sealed class CompanyProductMatchTypeGroup : ViewModelBase
{
    private bool _rebalancing;

    public CompanyProductMatchTypeSlider OneVsOne { get; }
    public CompanyProductMatchTypeSlider TwoVsTwo { get; }
    public CompanyProductMatchTypeSlider ThreeVsThree { get; }
    public CompanyProductMatchTypeSlider Triangle { get; }
    public CompanyProductMatchTypeSlider FourWay { get; }
    public CompanyProductMatchTypeSlider FiveWay { get; }
    public CompanyProductMatchTypeSlider SixWay { get; }
    public CompanyProductMatchTypeSlider BattleRoyal { get; }

    public IReadOnlyList<CompanyProductMatchTypeSlider> All { get; }
    public int Total => All.Sum(item => item.Percentage);

    public CompanyProductMatchTypeGroup(
        int oneVsOne = 60,
        int twoVsTwo = 20,
        int threeVsThree = 5,
        int triangle = 5,
        int fourWay = 5,
        int fiveWay = 3,
        int sixWay = 2,
        int battleRoyal = 0)
    {
        OneVsOne = new CompanyProductMatchTypeSlider("1 vs 1", oneVsOne, OnSliderChanged);
        TwoVsTwo = new CompanyProductMatchTypeSlider("2 vs 2", twoVsTwo, OnSliderChanged);
        ThreeVsThree = new CompanyProductMatchTypeSlider("3 vs 3", threeVsThree, OnSliderChanged);
        Triangle = new CompanyProductMatchTypeSlider("Triangle", triangle, OnSliderChanged);
        FourWay = new CompanyProductMatchTypeSlider("Four Way", fourWay, OnSliderChanged);
        FiveWay = new CompanyProductMatchTypeSlider("Five Way", fiveWay, OnSliderChanged);
        SixWay = new CompanyProductMatchTypeSlider("Six Way", sixWay, OnSliderChanged);
        BattleRoyal = new CompanyProductMatchTypeSlider("Battle Royal", battleRoyal, OnSliderChanged);

        All = [OneVsOne, TwoVsTwo, ThreeVsThree, Triangle, FourWay, FiveWay, SixWay, BattleRoyal];
    }

    private void OnSliderChanged(CompanyProductMatchTypeSlider changed, int previous, int current)
    {
        if (_rebalancing) return;
        _rebalancing = true;
        try
        {
            var delta = current - previous;
            if (delta == 0) return;

            var others = All.Where(item => !ReferenceEquals(item, changed)).ToArray();

            if (delta > 0)
            {
                // Reduce other sliders proportionally to their current values so larger values absorb more.
                var nonZero = others.Where(item => item.Percentage > 0).ToArray();
                var pool = nonZero.Sum(item => item.Percentage);
                if (pool <= 0)
                {
                    changed.SetSilently(100);
                    return;
                }

                var toCut = Math.Min(delta, pool);
                var cuts = new int[nonZero.Length];
                var remainders = new double[nonZero.Length];
                var assigned = 0;

                for (var i = 0; i < nonZero.Length; i++)
                {
                    var exact = toCut * (nonZero[i].Percentage / (double)pool);
                    var whole = Math.Min(nonZero[i].Percentage, (int)Math.Floor(exact));
                    cuts[i] = whole;
                    remainders[i] = exact - whole;
                    assigned += whole;
                }

                var leftover = toCut - assigned;
                if (leftover > 0)
                {
                    var order = Enumerable.Range(0, nonZero.Length)
                        .OrderByDescending(i => remainders[i])
                        .ThenByDescending(i => nonZero[i].Percentage)
                        .ToArray();

                    foreach (var idx in order)
                    {
                        if (leftover <= 0) break;
                        if (cuts[idx] >= nonZero[idx].Percentage) continue;
                        cuts[idx]++;
                        leftover--;
                    }
                }

                for (var i = 0; i < nonZero.Length; i++)
                    nonZero[i].SetSilently(nonZero[i].Percentage - cuts[i]);
            }
            else
            {
                // User lowered this slider; distribute the freed points back so the total stays 100%.
                var toAdd = -delta;
                var nonZero = others.Where(item => item.Percentage > 0).ToArray();

                if (nonZero.Length == 0)
                {
                    // All others were 0; give freed points to the primary fallback slider (1 vs 1, or 2 vs 2 if 1 vs 1 changed).
                    var fallback = ReferenceEquals(changed, OneVsOne) ? TwoVsTwo : OneVsOne;
                    fallback.SetSilently(Math.Min(100, fallback.Percentage + toAdd));
                }
                else
                {
                    var pool = nonZero.Sum(item => item.Percentage);
                    var adds = new int[nonZero.Length];
                    var remainders = new double[nonZero.Length];
                    var assigned = 0;

                    for (var i = 0; i < nonZero.Length; i++)
                    {
                        var room = 100 - nonZero[i].Percentage;
                        var exact = toAdd * (nonZero[i].Percentage / (double)pool);
                        var whole = Math.Min(room, (int)Math.Floor(exact));
                        adds[i] = whole;
                        remainders[i] = exact - whole;
                        assigned += whole;
                    }

                    var leftover = toAdd - assigned;
                    if (leftover > 0)
                    {
                        var order = Enumerable.Range(0, nonZero.Length)
                            .OrderByDescending(i => remainders[i])
                            .ThenByDescending(i => nonZero[i].Percentage)
                            .ToArray();

                        foreach (var idx in order)
                        {
                            if (leftover <= 0) break;
                            if (nonZero[idx].Percentage + adds[idx] >= 100) continue;
                            adds[idx]++;
                            leftover--;
                        }
                    }

                    for (var i = 0; i < nonZero.Length; i++)
                        nonZero[i].SetSilently(nonZero[i].Percentage + adds[i]);
                }
            }

            // Final safeguard: guarantee exact sum of 100.
            var finalSum = All.Sum(item => item.Percentage);
            if (finalSum != 100)
            {
                var diff = 100 - finalSum;
                var target = others.OrderByDescending(item => item.Percentage).First();
                target.SetSilently(Math.Clamp(target.Percentage + diff, 0, 100));
            }
        }
        finally
        {
            _rebalancing = false;
            OnPropertyChanged(nameof(Total));
        }
    }
}

/// <summary>
/// Dedicated ViewModel for the Company Product screen (tblCompanyProduct).
/// Includes official 25 Product Presets auto-fill, 3 Booking &amp; Match Rules tabs
/// (Events, TV Shows, In-Ring), auto-balancing 100% Match Type sliders,
/// mirrored Match/Angle Ratio dropdowns, In-Ring sliders, and live Analysis.
/// </summary>
public sealed class CompanyProductViewModel : ViewModelBase
{
    private readonly CompanyRecordsDatabaseService _database;
    private readonly object _companyUid;
    private readonly Action _back;
    private Action<string>? _navigateSection;
    private CompanyRecordData _data;
    private IReadOnlyList<CompanyEditableField> _allFields = [];
    private IReadOnlyList<CompanyProductStyleRow> _productStyles = [];
    private IReadOnlyList<string> _consequences = [];
    private bool _available;
    private string _status = "";
    private string _activeRulesTab = "Events";
    private bool _suppressUpdates;

    // Top-Left: Product Settings
    public CompanyEditableField StyleName { get; private set; } = null!;
    public CompanyEditableField GenderSetting { get; private set; } = null!;
    public CompanyEditableField FaceHeelDivide { get; private set; } = null!;
    public CompanyEditableField ProductPreset { get; private set; } = null!;
    public CompanyEditableField CrowdExpressiveness { get; private set; } = null!;
    public CompanyEditableField CrowdTemperament { get; private set; } = null!;
    public CompanyEditableField Stables { get; private set; } = null!;
    public CompanyEditableField Managers { get; private set; } = null!;

    // Top-Right Tab 1: Events (built-in 100% match type sliders + mirrored Match/Angle Ratio dropdowns)
    public CompanyProductMatchTypeGroup EventMatchTypes { get; } = new();
    public CompanyEditableField EventMatchRatio { get; private set; } = null!;
    public CompanyEditableField EventAngleRatio { get; private set; } = null!;

    // Top-Right Tab 2: TV Shows (built-in 100% match type sliders + mirrored Match/Angle Ratio dropdowns)
    public CompanyProductMatchTypeGroup TVMatchTypes { get; } = new();
    public CompanyEditableField TVMatchRatio { get; private set; } = null!;
    public CompanyEditableField TVAngleRatio { get; private set; } = null!;

    // Top-Right Tab 3: In-Ring (0-100 sliders + rules)
    public CompanyEditableField MatchIntensity { get; private set; } = null!;
    public CompanyEditableField MatchDanger { get; private set; } = null!;
    public CompanyEditableField SpinalImpactMovesNotAllowed { get; private set; } = null!;
    public CompanyEditableField HighRiskMovesNotAllowed { get; private set; } = null!;
    public CompanyEditableField MatchesCalledInRing { get; private set; } = null!;
    public CompanyEditableField MatchesScripted { get; private set; } = null!;
    public CompanyEditableField AngleDialogueScripted { get; private set; } = null!;
    public CompanyEditableField MensWeightSplit { get; private set; } = null!;
    public CompanyEditableField JuniorWeightLimit { get; private set; } = null!;
    public CompanyEditableField JuniorDivisionName { get; private set; } = null!;
    public CompanyEditableField ContentRating { get; private set; } = null!;
    public CompanyEditableField TALevels { get; private set; } = null!;
    public CompanyEditableField FaceHeelRoles { get; private set; } = null!;
    public CompanyEditableField FaceHeelRules { get; private set; } = null!;

    public int MatchIntensityValue
    {
        get => Math.Clamp(CompanyEditableField.ParseInt(MatchIntensity?.Text, 40), 0, 100);
        set
        {
            if (MatchIntensity is null) return;
            var clamped = Math.Clamp(value, 0, 100);
            var text = clamped.ToString(CultureInfo.InvariantCulture);
            if (MatchIntensity.Text == text) return;
            MatchIntensity.Text = text;
            OnPropertyChanged(nameof(MatchIntensityValue));
            OnPropertyChanged(nameof(MatchIntensityText));
        }
    }

    public string MatchIntensityText => $"{MatchIntensityValue}%";

    public int MatchDangerValue
    {
        get => Math.Clamp(CompanyEditableField.ParseInt(MatchDanger?.Text, 30), 0, 100);
        set
        {
            if (MatchDanger is null) return;
            var clamped = Math.Clamp(value, 0, 100);
            var text = clamped.ToString(CultureInfo.InvariantCulture);
            if (MatchDanger.Text == text) return;
            MatchDanger.Text = text;
            OnPropertyChanged(nameof(MatchDangerValue));
            OnPropertyChanged(nameof(MatchDangerText));
        }
    }

    public string MatchDangerText => $"{MatchDangerValue}%";

    public string NavigationButtonLabel => "COMPANY SECTIONS";
    public Action<string>? NavigateSection
    {
        get => _navigateSection;
        set
        {
            if (_navigateSection == value) return;
            _navigateSection = value;
            OnPropertyChanged(nameof(NavigateSection));
            OnPropertyChanged(nameof(ShowNavigationButton));
        }
    }
    public bool ShowNavigationButton => _navigateSection is not null;
    public IReadOnlyList<WorkerEditorNavigationItem> Navigation { get; }

    public bool Available { get => _available; private set => Set(ref _available, value); }
    public string Status { get => _status; private set => Set(ref _status, value); }
    public IReadOnlyList<CompanyProductStyleRow> ProductStyles { get => _productStyles; private set => Set(ref _productStyles, value); }
    public IReadOnlyList<string> Consequences { get => _consequences; private set => Set(ref _consequences, value); }
    public bool IsDirty => _allFields.Any(item => item.IsDirty);

    public string ActiveRulesTab
    {
        get => _activeRulesTab;
        private set
        {
            if (Set(ref _activeRulesTab, value))
            {
                OnPropertyChanged(nameof(IsEventsTab));
                OnPropertyChanged(nameof(IsTVShowsTab));
                OnPropertyChanged(nameof(IsInRingTab));
            }
        }
    }

    public bool IsEventsTab => ActiveRulesTab == "Events";
    public bool IsTVShowsTab => ActiveRulesTab == "TVShows";
    public bool IsInRingTab => ActiveRulesTab == "InRing";

    public ICommand SelectEventsTabCommand { get; }
    public ICommand SelectTVShowsTabCommand { get; }
    public ICommand SelectInRingTabCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand BackCommand { get; }

    private static readonly IReadOnlyList<WorkerOption> RatioOptions = DatabaseClassificationCatalog.CompanyProduct.RatioOptions;

    public CompanyProductViewModel(string databasePath, object companyUid, Action back)
    {
        _database = new CompanyRecordsDatabaseService(databasePath);
        _companyUid = companyUid;
        _back = back;

        Navigation = CompanySectionCatalog.Sections
            .Select(s => new WorkerEditorNavigationItem(s.Key, s.Label, new RelayCommand(() => NavigateTo(s.Key))))
            .ToArray();

        SelectEventsTabCommand = new RelayCommand(() => ActiveRulesTab = "Events");
        SelectTVShowsTabCommand = new RelayCommand(() => ActiveRulesTab = "TVShows");
        SelectInRingTabCommand = new RelayCommand(() => ActiveRulesTab = "InRing");
        SaveCommand = new RelayCommand(Save);
        BackCommand = new RelayCommand(GoBack);

        _data = _database.Read("tblCompanyProduct", multipleRecords: false, _companyUid);
        BuildFields();
    }

    private void BuildFields()
    {
        _suppressUpdates = true;
        try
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

            // Top-Left: Product Settings
            StyleName = Make("StyleName", "Style Name", CompanyFieldKind.Text);
            GenderSetting = Make("GenderSetting", "Gender Setting", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.GenderSetting, 1);
            FaceHeelDivide = Make("FaceHeelDivide", "Face / Heel Divide", CompanyFieldKind.Boolean);
            ProductPreset = Make("ProductPreset", "Product Presets", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.ProductPresets, 0);
            CrowdExpressiveness = Make("CrowdExpressiveness", "Crowd Expressiveness", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.CrowdExpressiveness, 3);
            CrowdTemperament = Make("CrowdTemperament", "Crowd Temperament", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.CrowdTemperament, 1);
            Stables = Make("Stables", "Stables", CompanyFieldKind.Boolean);
            Managers = Make("Managers", "Managers", CompanyFieldKind.Boolean);

            // Bottom-Left: Product Appeal (Current, Minimum, Maximum)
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
                def.Prefix,
                def.Label,
                Make(def.Prefix + "Current", def.Label + " Current", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.AppealLevels, 0),
                Make(def.Prefix + "Minimum", def.Label + " Min", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.AppealLevels, 0),
                Make(def.Prefix + "Maximum", def.Label + " Max", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.AppealLevels, 0)
            )).ToArray();

            // Top-Right Tab 1 & 2: Events & TV Shows Match Ratio (DB) + mirrored Angle Ratio (UI-derived)
            EventMatchRatio = Make("EventMatchRatio", "Match Ratio", CompanyFieldKind.CodedSelection, RatioOptions, 80);
            var eventAngle = Math.Clamp(100 - EventMatchRatio.SelectedCode, 0, 100);
            EventAngleRatio = new CompanyEditableField("EventAngleRatio", "Angle Ratio", CompanyFieldKind.CodedSelection, eventAngle, RatioOptions, 20);

            TVMatchRatio = Make("TVMatchRatio", "Match Ratio", CompanyFieldKind.CodedSelection, RatioOptions, 70);
            var tvAngle = Math.Clamp(100 - TVMatchRatio.SelectedCode, 0, 100);
            TVAngleRatio = new CompanyEditableField("TVAngleRatio", "Angle Ratio", CompanyFieldKind.CodedSelection, tvAngle, RatioOptions, 30);

            // Top-Right Tab 3: In-Ring
            MatchIntensity = Make("MatchIntensity", "Match Intensity (%)", CompanyFieldKind.Number, defaultCode: 40);
            MatchDanger = Make("MatchDanger", "Match Danger (%)", CompanyFieldKind.Number, defaultCode: 30);
            SpinalImpactMovesNotAllowed = Make("SpinalImpactMovesNotAllowed", "Spinal-impact moves are not allowed", CompanyFieldKind.Boolean);
            HighRiskMovesNotAllowed = Make("HighRiskMovesNotAllowed", "High risk moves are not allowed", CompanyFieldKind.Boolean);
            MatchesCalledInRing = Make("MatchesCalledInRing", "Matches should be called in the ring", CompanyFieldKind.Boolean);
            MatchesScripted = Make("MatchesScripted", "Matches should be scripted", CompanyFieldKind.Boolean);
            AngleDialogueScripted = Make("AngleDialogueScripted", "Angle dialogue should be scripted", CompanyFieldKind.Boolean);
            MensWeightSplit = Make("MensWeightSplit", "Men's Weight Split", CompanyFieldKind.Boolean);
            JuniorWeightLimit = Make("JuniorWeightLimit", "Junior Weight Limit (lbs)", CompanyFieldKind.Number, defaultCode: 205);
            JuniorDivisionName = Make("JuniorDivisionName", "Junior Division Name", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.JuniorDivisionName, 1);
            ContentRating = Make("ContentRating", "Content Rating", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.ContentRating, 4);
            TALevels = Make("TALevels", "T&A Levels", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.TALevels, 0);
            FaceHeelRoles = Make("FaceHeelRoles", "Face / Heel Roles", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.FaceHeelRoles, 0);
            FaceHeelRules = Make("FaceHeelRules", "Face / Heel Rules", CompanyFieldKind.CodedSelection, DatabaseClassificationCatalog.CompanyRecords.FaceHeelRules, 0);

            _allFields = fields;

            ProductPreset.PropertyChanged += OnProductPresetChanged;
            EventMatchRatio.PropertyChanged += OnEventMatchRatioChanged;
            EventAngleRatio.PropertyChanged += OnEventAngleRatioChanged;
            TVMatchRatio.PropertyChanged += OnTVMatchRatioChanged;
            TVAngleRatio.PropertyChanged += OnTVAngleRatioChanged;
            foreach (var row in ProductStyles)
                row.Current.PropertyChanged += OnAppealCurrentChanged;

            OnPropertyChanged(nameof(MatchIntensityValue));
            OnPropertyChanged(nameof(MatchIntensityText));
            OnPropertyChanged(nameof(MatchDangerValue));
            OnPropertyChanged(nameof(MatchDangerText));
        }
        finally
        {
            _suppressUpdates = false;
        }

        UpdateAnalysis();
    }

    private void OnProductPresetChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_suppressUpdates || e.PropertyName != nameof(CompanyEditableField.SelectedCode)) return;
        ApplyProductPreset(ProductPreset.SelectedCode);
    }

    private void OnEventMatchRatioChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_suppressUpdates || e.PropertyName != nameof(CompanyEditableField.SelectedCode)) return;
        _suppressUpdates = true;
        try
        {
            EventAngleRatio.SelectedCode = Math.Clamp(100 - EventMatchRatio.SelectedCode, 0, 100);
        }
        finally
        {
            _suppressUpdates = false;
        }
        UpdateAnalysis();
    }

    private void OnEventAngleRatioChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_suppressUpdates || e.PropertyName != nameof(CompanyEditableField.SelectedCode)) return;
        _suppressUpdates = true;
        try
        {
            EventMatchRatio.SelectedCode = Math.Clamp(100 - EventAngleRatio.SelectedCode, 0, 100);
        }
        finally
        {
            _suppressUpdates = false;
        }
        UpdateAnalysis();
    }

    private void OnTVMatchRatioChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_suppressUpdates || e.PropertyName != nameof(CompanyEditableField.SelectedCode)) return;
        _suppressUpdates = true;
        try
        {
            TVAngleRatio.SelectedCode = Math.Clamp(100 - TVMatchRatio.SelectedCode, 0, 100);
        }
        finally
        {
            _suppressUpdates = false;
        }
        UpdateAnalysis();
    }

    private void OnTVAngleRatioChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_suppressUpdates || e.PropertyName != nameof(CompanyEditableField.SelectedCode)) return;
        _suppressUpdates = true;
        try
        {
            TVMatchRatio.SelectedCode = Math.Clamp(100 - TVAngleRatio.SelectedCode, 0, 100);
        }
        finally
        {
            _suppressUpdates = false;
        }
        UpdateAnalysis();
    }

    private void OnAppealCurrentChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_suppressUpdates || e.PropertyName != nameof(CompanyEditableField.SelectedCode)) return;
        UpdateAnalysis();
    }

    private void ApplyProductPreset(int code)
    {
        if (code < 0 || code >= PresetProfiles.Length) return;
        _suppressUpdates = true;
        try
        {
            var profile = PresetProfiles[code];
            for (var i = 0; i < ProductStyles.Count; i++)
            {
                var start = i * 4;
                ProductStyles[i].Minimum.SelectedCode = profile[start] - '0';
                ProductStyles[i].Current.SelectedCode = profile[start + 1] - '0';
                ProductStyles[i].Maximum.SelectedCode = profile[start + 2] - '0';
            }
        }
        finally
        {
            _suppressUpdates = false;
        }
        UpdateAnalysis();
    }

    private void UpdateAnalysis()
    {
        var list = new List<string>
        {
            $"Audiences expect a {EventMatchRatio.SelectedCode}:{EventAngleRatio.SelectedCode} match-to-angle ratio for Events.",
            $"Audiences will expect a {TVMatchRatio.SelectedCode}:{TVAngleRatio.SelectedCode} match-to-angle ratio for TV Shows."
        };

        var keyFeatures = ProductStyles
            .Where(row => row.Current.SelectedCode == 5)
            .Select(row => row.Key)
            .ToArray();

        var consequences = GetConsequences(keyFeatures);
        if (consequences.Count > 0)
            list.AddRange(consequences);
        else
            list.Add("Set one or more Product Appeal categories to Key Feature to view style consequences.");

        Consequences = list;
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

    private bool ConfirmDiscard() =>
        !IsDirty || MessageBox.Show("You have unsaved Product changes. Leave without saving?",
            "Company Editor", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    // Official 25 Product Preset profiles (Minimum, Current, Maximum per category)
    private static readonly string[] PresetProfiles =
    [
        "005 005 005 005 005 005 005 005 005 005 005 005", // 0 No Preset
        "455 034 012 012 001 001 245 000 001 001 023 001", // 1 Territorial Wrestling
        "355 355 245 001 001 013 001 000 000 001 012 001", // 2 Golden Age Spectacle
        "245 355 245 012 012 134 012 000 001 001 023 012", // 3 New Generation
        "134 355 245 135 245 023 012 000 034 012 012 023", // 4 Attitude Entertainment
        "245 355 023 012 134 245 023 000 023 012 135 135", // 5 Ruthless Aggression
        "245 355 245 012 000 135 012 000 000 001 023 012", // 6 Family Entertainment
        "245 355 134 012 012 245 023 000 012 012 023 023", // 7 Modern Mainstream
        "245 355 023 135 023 134 023 000 023 035 023 023", // 8 Monday Night Spectacle
        "023 023 023 355 245 134 023 000 355 024 035 135", // 9 Extreme Underground
        "135 012 000 023 000 245 245 012 012 012 355 023", // 10 Pure Wrestling
        "134 134 023 134 023 355 134 000 035 035 145 245", // 11 Modern Alternative
        "134 245 023 023 023 355 023 000 023 035 134 355", // 12 High Impact Wrestling
        "245 023 023 001 000 012 245 012 000 000 355 001", // 13 British Technical Wrestling
        "135 023 000 000 000 023 355 135 000 000 245 012", // 14 Classic Strong Style
        "245 023 000 000 000 134 355 012 000 000 245 023", // 15 King's Road
        "134 134 012 012 000 355 245 023 012 023 245 135", // 16 Modern Puroresu
        "023 134 012 012 000 355 245 012 023 012 135 355", // 17 Classic Joshi
        "023 134 024 012 000 355 134 012 012 023 245 245", // 18 Modern Joshi
        "245 134 023 000 000 012 012 000 000 355 023 024", // 19 Traditional Lucha Libre
        "134 245 135 023 012 134 012 000 012 355 023 355", // 20 Lucha Spectacle
        "012 245 134 245 135 134 000 000 023 355 012 245", // 21 Cinematic Wrestling
        "012 134 355 134 023 245 012 000 035 012 035 035", // 22 Comedy and Variety
        "024 012 000 000 000 012 245 355 000 000 245 000", // 23 Shoot Style Wrestling
        "012 012 023 245 135 023 000 000 355 000 000 245", // 24 Deathmatch Wrestling
        "135 012 000 023 000 245 135 000 000 012 355 023"  // 25 Women's Independent Wrestling
    ];

    // Official Key Feature Product Analysis consequences
    private static readonly IReadOnlyDictionary<string, string[]> KeyFeatureConsequences =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["Traditional"] =
            [
                "Will mean wrestlers are rated equally on performance and popularity.",
                "Will make the Hardcore skill less effective.",
                "Will make the Aerial skill less effective.",
                "Will mean fans expect all wrestlers to have a gimmick.",
                "Will attract fans who prefer clearly defined faces and heels.",
                "Will mean fans expect meaningful rivalries and storyline progression.",
                "Will mean each show requires at least one storytelling match.",
                "Will be favorable towards sponsorship opportunities.",
                "Will be suitable for most broadcasting time slots.",
                "Will make the company less susceptible to changes in wrestling industry trends."
            ],
            ["Mainstream"] =
            [
                "Will mean wrestlers are rated more on popularity than performance.",
                "Will make the Brawling skill less effective.",
                "Will make the Hardcore skill less effective.",
                "Will make the Aerial skill less effective.",
                "Will make the Chain Wrestling skill less effective.",
                "Will make the Mat Work skill less effective.",
                "Will make the Submissions skill less effective.",
                "Will mean fans expect all wrestlers to have a gimmick.",
                "Will attract fans who will not respond well to subtle gimmicks.",
                "Will mean fans expect meaningful rivalries and storyline progression.",
                "Will mean each show requires at least one storytelling match.",
                "Will attract fans who will be put off by high risk angles.",
                "Will be highly favorable towards sponsorship opportunities.",
                "Will be suitable for all broadcasting time slots.",
                "Will increase the potential for popularity growth.",
                "Will decrease the potential for fan loyalty growth.",
                "Will make the company less susceptible to changes in wrestling industry trends."
            ],
            ["Comedy"] =
            [
                "Will mean wrestlers are rated more on popularity than performance.",
                "Will make the Brawling skill less effective.",
                "Will make the Hardcore skill less effective.",
                "Will make the Aerial skill less effective.",
                "Will make the Chain Wrestling skill less effective.",
                "Will make the Mat Work skill less effective.",
                "Will make the Submissions skill less effective.",
                "Will make the Comedy skill more effective.",
                "Will mean fans expect all wrestlers to have a gimmick.",
                "Will attract fans who will not respond well to subtle gimmicks.",
                "Will attract fans who respond well to comedy gimmicks.",
                "Will mean each show requires at least one comedy match.",
                "Will attract fans who will be put off by high risk angles.",
                "Will attract fans who will not respond well to overly serious matches.",
                "Will be favorable towards sponsorship opportunities.",
                "Will be suitable for most broadcasting time slots.",
                "Will make the company less susceptible to changes in wrestling industry trends."
            ],
            ["Cult"] =
            [
                "Will mean wrestlers are rated equally on performance and popularity.",
                "Will make the Puroresu skill less effective.",
                "Will make the Aerial skill less effective.",
                "Will make the Chain Wrestling skill less effective.",
                "Will make the Mat Work skill less effective.",
                "Will make the Submissions skill less effective.",
                "Will mean fans expect all wrestlers to have a gimmick.",
                "Will attract fans who respond well to risky gimmicks.",
                "Will attract fans who will not respond well to one-dimensional gimmicks.",
                "Will mean each show requires at least one match aimed at Wild Brawl, Car Crash or Mayhem.",
                "Will prevent the company from getting Afternoon broadcasting time slots.",
                "Will prevent the company from getting Early Evening broadcasting time slots.",
                "Will prevent the company from getting Evening broadcasting time slots.",
                "Will be unfavorable towards sponsorship opportunities.",
                "Will increase the potential for fan loyalty growth.",
                "Will decrease the potential for popularity growth among casual fans.",
                "Will make fans less receptive to major product changes."
            ],
            ["Risque"] =
            [
                "Will mean wrestlers are rated more on popularity than performance.",
                "Will make the Brawling skill less effective.",
                "Will make the Puroresu skill less effective.",
                "Will make the Hardcore skill less effective.",
                "Will make the Aerial skill less effective.",
                "Will make the Chain Wrestling skill less effective.",
                "Will make the Mat Work skill less effective.",
                "Will make the Submissions skill less effective.",
                "Will mean fans expect all wrestlers to have a gimmick.",
                "Will attract fans who respond well to risky gimmicks.",
                "Will attract fans who respond well to adult humor.",
                "Will attract fans who respond well to sexualized content.",
                "Will attract fans who respond well to high risk angles.",
                "Will prevent the company from getting Afternoon broadcasting time slots.",
                "Will prevent the company from getting Early Evening broadcasting time slots.",
                "Will prevent the company from getting Evening broadcasting time slots.",
                "Will prevent the company from getting Prime Time broadcasting time slots.",
                "Will be highly unfavorable towards sponsorship opportunities.",
                "Will make the company less susceptible to changes in wrestling industry trends."
            ],
            ["Modern"] =
            [
                "Will mean wrestlers are rated more on performance than popularity.",
                "Will make the Puroresu skill less effective.",
                "Will make the Hardcore skill less effective.",
                "Will make the Mat Work skill less effective.",
                "Will make the Aerial skill more effective.",
                "Will mean that gimmicks will have little impact.",
                "Will mean each show requires at least one match aimed at High Spots, Car Crash or Steal the Show.",
                "Will attract fans who will not respond well to sports entertainment style finishes.",
                "Will attract fans who respond well to fast paced matches.",
                "Will attract fans who respond well to high risk matches.",
                "Will be unfavorable towards sponsorship opportunities.",
                "Will be suitable for most broadcasting time slots.",
                "Will increase the potential for fan loyalty growth."
            ],
            ["Realism"] =
            [
                "Will mean wrestlers are rated more on performance than popularity.",
                "Will make the Hardcore skill less effective.",
                "Will make the Aerial skill less effective.",
                "Will make the Brawling skill more effective.",
                "Will make the Puroresu skill more effective.",
                "Will make the Psychology skill more effective.",
                "Will mean that gimmicks will have little impact.",
                "Will attract fans who will not respond well to sports entertainment style finishes.",
                "Will attract fans who will be put off by high risk angles.",
                "Will attract fans who respond well to hard hitting matches.",
                "Will be unfavorable towards sponsorship opportunities.",
                "Will be suitable for most broadcasting time slots."
            ],
            ["HyperRealism"] =
            [
                "Will mean wrestlers are rated more on performance than popularity.",
                "Will make the Puroresu skill less effective.",
                "Will make the Hardcore skill less effective.",
                "Will make the Aerial skill less effective.",
                "Will make the Chain Wrestling skill less effective.",
                "Will make the Submissions skill more effective.",
                "Will make the Mat Work skill more effective.",
                "Will mean that gimmicks will have little impact.",
                "Will attract fans who only want to see clean, decisive finishes.",
                "Will attract fans who will be put off by high risk angles.",
                "Will attract fans who respond well to hard hitting matches.",
                "Will prevent the company from getting Afternoon broadcasting time slots.",
                "Will prevent the company from getting Early Evening broadcasting time slots.",
                "Will prevent the company from getting Evening broadcasting time slots.",
                "Will prevent the company from getting Prime Time broadcasting time slots.",
                "Will be highly unfavorable towards sponsorship opportunities."
            ],
            ["Hardcore"] =
            [
                "Will mean wrestlers are rated equally on performance and popularity.",
                "Will make the Puroresu skill less effective.",
                "Will make the Aerial skill less effective.",
                "Will make the Chain Wrestling skill less effective.",
                "Will make the Mat Work skill less effective.",
                "Will make the Submissions skill less effective.",
                "Will make the Hardcore skill more effective.",
                "Will make the Brawling skill more effective.",
                "Will mean fans expect all wrestlers to have a gimmick.",
                "Will attract fans who respond well to risky gimmicks.",
                "Will mean each show requires at least one match aimed at Wild Brawl, Car Crash or Mayhem.",
                "Will attract fans who respond well to high risk matches.",
                "Will attract fans who will be put off by low risk matches.",
                "Will prevent the company from getting Afternoon broadcasting time slots.",
                "Will prevent the company from getting Early Evening broadcasting time slots.",
                "Will prevent the company from getting Evening broadcasting time slots.",
                "Will prevent the company from getting Prime Time broadcasting time slots.",
                "Will prevent the company from getting Late Evening broadcasting time slots.",
                "Will be highly unfavorable towards sponsorship opportunities.",
                "Will increase the potential for fan loyalty growth.",
                "Will decrease the potential for popularity growth among casual fans."
            ],
            ["LuchaLibre"] =
            [
                "Will mean wrestlers are rated equally on performance and popularity.",
                "Will make the Puroresu skill less effective.",
                "Will make the Hardcore skill less effective.",
                "Will make the Aerial skill more effective.",
                "Will make the Chain Wrestling skill more effective.",
                "Will mean fans expect all wrestlers to have a gimmick.",
                "Will mean each show requires at least one match aimed at High Spots, Car Crash or Steal the Show.",
                "Will attract fans who will be put off by high risk angles.",
                "Will mean fans respond well to masked characters.",
                "Will increase the significance of mask versus mask matches.",
                "Will be favorable towards sponsorship opportunities.",
                "Will be suitable for most broadcasting time slots.",
                "Will increase the potential for popularity growth in regions where Lucha Libre is popular."
            ],
            ["Pure"] =
            [
                "Will mean wrestlers are rated more on performance than popularity.",
                "Will make the Brawling skill less effective.",
                "Will make the Hardcore skill less effective.",
                "Will make the Aerial skill less effective.",
                "Will make the Chain Wrestling skill more effective.",
                "Will make the Mat Work skill more effective.",
                "Will make the Submissions skill more effective.",
                "Will mean that gimmicks will have little impact.",
                "Will mean each show requires at least one match aimed at Technical Masterclass.",
                "Will attract fans who only want to see clean, decisive finishes.",
                "Will attract fans who will not respond well to high risk matches.",
                "Will attract fans who will be put off by high risk angles.",
                "Will be highly unfavorable towards sponsorship opportunities.",
                "Will be suitable for most broadcasting time slots.",
                "Will increase the potential for fan loyalty growth.",
                "Will decrease the potential for popularity growth among casual fans."
            ],
            ["Daredevil"] =
            [
                "Will mean wrestlers are rated equally on performance and popularity.",
                "Will make the Puroresu skill less effective.",
                "Will make the Hardcore skill less effective.",
                "Will make the Chain Wrestling skill less effective.",
                "Will make the Mat Work skill less effective.",
                "Will make the Submissions skill less effective.",
                "Will make the Aerial skill more effective.",
                "Will mean fans expect all wrestlers to have a gimmick.",
                "Will mean each show requires at least one match aimed at High Spots, Car Crash or Steal the Show.",
                "Will attract fans who respond well to high risk matches.",
                "Will attract fans who will be put off by low risk matches.",
                "Will prevent the company from getting Afternoon broadcasting time slots.",
                "Will prevent the company from getting Early Evening broadcasting time slots.",
                "Will prevent the company from getting Evening broadcasting time slots.",
                "Will prevent the company from getting Prime Time broadcasting time slots.",
                "Will prevent the company from getting Late Evening broadcasting time slots.",
                "Will be unfavorable towards sponsorship opportunities.",
                "Will make the company less susceptible to changes in wrestling industry trends."
            ]
        };

    private static IReadOnlyList<string> GetConsequences(IEnumerable<string> keyFeatures)
    {
        var messages = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var category in keyFeatures)
        {
            if (!KeyFeatureConsequences.TryGetValue(category, out var list)) continue;
            foreach (var item in list)
                if (seen.Add(item)) messages.Add(item);
        }
        return messages;
    }
}