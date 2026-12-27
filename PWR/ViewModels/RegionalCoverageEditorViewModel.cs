using PWR.Editor;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;

namespace PWR.ViewModels;

public sealed class RegionalCoverageItemViewModel : ViewModelBase
{
    private int _coverageLevel;
    private readonly Action _onChanged;

    public string AreaName { get; }
    public string ColumnName { get; }
    public string DisplayName { get; }

    public int CoverageLevel
    {
        get => _coverageLevel;
        set
        {
            if (Set(ref _coverageLevel, value))
                _onChanged();
        }
    }

    public RegionalCoverageItemViewModel(CoverageRegionDef def, int level, Action onChanged)
    {
        AreaName = def.AreaName;
        ColumnName = def.ColumnName;
        DisplayName = def.DisplayName;
        _coverageLevel = level;
        _onChanged = onChanged;
    }
}

public sealed class RegionalCoverageAreaSummary : ViewModelBase
{
    private int _activeCount;

    public string AreaName { get; }
    public int TotalCount { get; }
    public int ActiveCount
    {
        get => _activeCount;
        set
        {
            if (Set(ref _activeCount, value))
            {
                OnPropertyChanged(nameof(CountLabel));
                OnPropertyChanged(nameof(HasActiveRegions));
            }
        }
    }

    public string CountLabel => $"{ActiveCount} / {TotalCount}";
    public bool HasActiveRegions => ActiveCount > 0;

    public RegionalCoverageAreaSummary(string areaName, int totalCount, int activeCount)
    {
        AreaName = areaName;
        TotalCount = totalCount;
        _activeCount = activeCount;
    }
}

/// <summary>
/// Sub-screen ViewModel for editing a Broadcaster's 72 regional coverage values across 11 Game Areas
/// on RegionalCoverage_Editor.png.
/// </summary>
public sealed class RegionalCoverageEditorViewModel : ViewModelBase
{
    private readonly Action<IReadOnlyDictionary<string, int>> _onSave;
    private readonly Action _onCancel;
    private readonly List<RegionalCoverageItemViewModel> _allItems;

    private RegionalCoverageAreaSummary? _selectedArea;
    private int _globalPresetLevel = 4; // Medium
    private int _areaPresetLevel = 6;   // Very Big

    public string BroadcasterName { get; }
    public IReadOnlyList<WorkerOption> CoverageSizeOptions => BroadcasterEditorViewModel.DefaultCoverageSizeOptions;
    public ObservableCollection<RegionalCoverageAreaSummary> Areas { get; } = [];
    public ObservableCollection<RegionalCoverageItemViewModel> CurrentAreaLeftRegions { get; } = [];
    public ObservableCollection<RegionalCoverageItemViewModel> CurrentAreaRightRegions { get; } = [];

    public RegionalCoverageAreaSummary? SelectedArea
    {
        get => _selectedArea;
        set
        {
            if (Set(ref _selectedArea, value))
                RefreshCurrentAreaRegions();
        }
    }

    public int GlobalPresetLevel { get => _globalPresetLevel; set => Set(ref _globalPresetLevel, value); }
    public int AreaPresetLevel { get => _areaPresetLevel; set => Set(ref _areaPresetLevel, value); }

    public int ActiveRegionsCount => _allItems.Count(i => i.CoverageLevel > 0);
    public int TotalRegionsCount => _allItems.Count;
    public string ActiveRegionsBadge => $"{ActiveRegionsCount} / {TotalRegionsCount}";
    public string SelectedAreaHeader => SelectedArea is null
        ? "REGIONAL COVERAGE"
        : $"{SelectedArea.AreaName.ToUpperInvariant()} COVERAGE ({SelectedArea.TotalCount} REGIONS)";
    public string SetAllAreaLabel => SelectedArea is null
        ? "Set All in Area"
        : $"Set All in {SelectedArea.AreaName}";

    public ICommand ApplyGlobalPresetCommand { get; }
    public ICommand ClearAllRegionsCommand { get; }
    public ICommand ApplyAreaPresetCommand { get; }
    public ICommand ClearAreaCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand CancelCommand { get; }

    public RegionalCoverageEditorViewModel(
        string broadcasterName,
        IReadOnlyDictionary<string, int> initialCoverage,
        Action<IReadOnlyDictionary<string, int>> onSave,
        Action onCancel)
    {
        BroadcasterName = string.IsNullOrWhiteSpace(broadcasterName) ? "(Unnamed Broadcaster)" : broadcasterName;
        _onSave = onSave;
        _onCancel = onCancel;

        _allItems = BroadcasterEditorViewModel.AllCoverageRegions
            .Select(def => new RegionalCoverageItemViewModel(
                def,
                initialCoverage.TryGetValue(def.ColumnName, out var val) ? val : 0,
                OnAnyRegionChanged))
            .ToList();

        foreach (var group in _allItems.GroupBy(i => i.AreaName))
        {
            Areas.Add(new RegionalCoverageAreaSummary(group.Key, group.Count(), group.Count(x => x.CoverageLevel > 0)));
        }

        ApplyGlobalPresetCommand = new RelayCommand(ApplyGlobalPreset);
        ClearAllRegionsCommand = new RelayCommand(ClearAllRegions);
        ApplyAreaPresetCommand = new RelayCommand(ApplyAreaPreset);
        ClearAreaCommand = new RelayCommand(ClearArea);
        SaveCommand = new RelayCommand(SaveAndReturn);
        CancelCommand = new RelayCommand(_onCancel);

        SelectedArea = Areas.FirstOrDefault();
    }

    private void OnAnyRegionChanged()
    {
        foreach (var area in Areas)
        {
            area.ActiveCount = _allItems.Count(i => i.AreaName == area.AreaName && i.CoverageLevel > 0);
        }
        OnPropertyChanged(nameof(ActiveRegionsCount));
        OnPropertyChanged(nameof(ActiveRegionsBadge));
    }

    private void RefreshCurrentAreaRegions()
    {
        CurrentAreaLeftRegions.Clear();
        CurrentAreaRightRegions.Clear();

        if (SelectedArea is not null)
        {
            var areaItems = _allItems.Where(i => i.AreaName == SelectedArea.AreaName).ToList();
            var split = (areaItems.Count + 1) / 2;
            for (var i = 0; i < areaItems.Count; i++)
            {
                if (i < split) CurrentAreaLeftRegions.Add(areaItems[i]);
                else CurrentAreaRightRegions.Add(areaItems[i]);
            }
        }

        OnPropertyChanged(nameof(SelectedAreaHeader));
        OnPropertyChanged(nameof(SetAllAreaLabel));
    }

    private void ApplyGlobalPreset()
    {
        foreach (var item in _allItems)
            item.CoverageLevel = _globalPresetLevel;
    }

    private void ClearAllRegions()
    {
        foreach (var item in _allItems)
            item.CoverageLevel = 0;
    }

    private void ApplyAreaPreset()
    {
        if (SelectedArea is null) return;
        foreach (var item in _allItems.Where(i => i.AreaName == SelectedArea.AreaName))
            item.CoverageLevel = _areaPresetLevel;
    }

    private void ClearArea()
    {
        if (SelectedArea is null) return;
        foreach (var item in _allItems.Where(i => i.AreaName == SelectedArea.AreaName))
            item.CoverageLevel = 0;
    }

    private void SaveAndReturn()
    {
        var dict = _allItems.ToDictionary(i => i.ColumnName, i => i.CoverageLevel, StringComparer.OrdinalIgnoreCase);
        _onSave(dict);
    }
}