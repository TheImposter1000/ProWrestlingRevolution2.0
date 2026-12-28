using PWR.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;

namespace PWR.ViewModels;

public sealed class AchievementCategoryItemViewModel : ViewModelBase
{
    public string Name { get; }
    public bool IsAllCategory { get; }

    private int _unlockedCount;
    public int UnlockedCount
    {
        get => _unlockedCount;
        set
        {
            if (Set(ref _unlockedCount, value))
            {
                CountText = $"{_unlockedCount} / {TotalCount}";
            }
        }
    }

    public int TotalCount { get; }

    private string _countText;
    public string CountText
    {
        get => _countText;
        private set => Set(ref _countText, value);
    }

    public AchievementCategoryItemViewModel(string name, int unlockedCount, int totalCount, bool isAllCategory = false)
    {
        Name = name;
        IsAllCategory = isAllCategory;
        TotalCount = totalCount;
        _unlockedCount = unlockedCount;
        _countText = $"{unlockedCount} / {totalCount}";
    }
}

public sealed class AchievementItemViewModel : ViewModelBase
{
    public string Id { get; }
    public string Title { get; }
    public string Requirement { get; }
    public string Category { get; }
    public AchievementTier Tier { get; }
    public int Points { get; }
    public int CurrentCount { get; }
    public int TargetCount { get; }
    public string ProgressUnit { get; }
    public string LockedTag { get; }
    public bool IsUnlocked { get; }
    public DateTime? UnlockedAtUtc { get; }

    public ImageSource? Icon { get; }
    public bool HasIcon => Icon is not null;
    public bool ShowFallbackIcon => Icon is null;

    public bool ShowProgressBar => !IsUnlocked && TargetCount > 1;
    public bool ShowLockedLabel => !IsUnlocked && TargetCount <= 1;

    public double ProgressPercent => TargetCount <= 0
        ? 0
        : Math.Clamp((double)CurrentCount / TargetCount * 100.0, 0.0, 100.0);

    public string TierPointsBadge => $"{Tier.ToString().ToUpperInvariant()} • {Points} PTS";

    public string UnlockedText => UnlockedAtUtc.HasValue
        ? $"Unlocked {UnlockedAtUtc.Value.ToLocalTime():MMM dd, yyyy}"
        : "Unlocked";

    public string ProgressLabel => string.IsNullOrWhiteSpace(ProgressUnit)
        ? $"Progress: {CurrentCount} / {TargetCount}"
        : $"Progress: {CurrentCount} / {TargetCount} {ProgressUnit}";

    public string LockedLabel => $"Locked — {LockedTag}";

    public Brush TitleBrush => IsUnlocked
        ? FrozenBrush("#F4F5F8")
        : FrozenBrush("#D2D5DE");

    public Brush BadgeBorderBrush => !IsUnlocked
        ? FrozenBrush("#454957")
        : Tier switch
        {
            AchievementTier.Bronze => FrozenBrush("#B86E3E"),
            AchievementTier.Silver => FrozenBrush("#9FA8B6"),
            AchievementTier.Gold => FrozenBrush("#D7A633"),
            AchievementTier.Platinum => FrozenBrush("#64AEFF"),
            _ => FrozenBrush("#454957")
        };

    public Brush BadgeBackgroundBrush => !IsUnlocked
        ? FrozenBrush("#20232C")
        : Tier switch
        {
            AchievementTier.Bronze => FrozenBrush("#2C1E16"),
            AchievementTier.Silver => FrozenBrush("#242830"),
            AchievementTier.Gold => FrozenBrush("#2E2614"),
            AchievementTier.Platinum => FrozenBrush("#172638"),
            _ => FrozenBrush("#20232C")
        };

    public Brush BadgeTextBrush => !IsUnlocked
        ? FrozenBrush("#9AA0AE")
        : Tier switch
        {
            AchievementTier.Bronze => FrozenBrush("#DDA074"),
            AchievementTier.Silver => FrozenBrush("#D4DBE6"),
            AchievementTier.Gold => FrozenBrush("#F3CA58"),
            AchievementTier.Platinum => FrozenBrush("#88C6FF"),
            _ => FrozenBrush("#9AA0AE")
        };

    public Brush FallbackBoxBorderBrush => BadgeBorderBrush;

    public AchievementItemViewModel(AchievementDefinition def, AchievementProgressRecord? record)
    {
        Id = def.Id;
        Title = def.Title;
        Requirement = def.Requirement;
        Category = def.Category;
        Tier = def.Tier;
        Points = def.Points;
        TargetCount = Math.Max(1, def.TargetCount);
        ProgressUnit = def.ProgressUnit;
        LockedTag = def.LockedTag;
        IsUnlocked = record?.IsUnlocked ?? false;
        CurrentCount = IsUnlocked ? TargetCount : Math.Clamp(record?.CurrentCount ?? 0, 0, TargetCount);
        UnlockedAtUtc = record?.UnlockedAtUtc;
        Icon = AchievementService.LoadBadgeIcon(Tier, IsUnlocked);
    }

    private static SolidColorBrush FrozenBrush(string hex)
    {
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        brush.Freeze();
        return brush;
    }
}

public sealed class AchievementsViewModel : ViewModelBase
{
    public const string StatusAll = "All";
    public const string StatusUnlocked = "Unlocked";
    public const string StatusLocked = "Locked";

    public const string TierAll = "All";
    public const string TierBronze = "Bronze";
    public const string TierSilver = "Silver";
    public const string TierGold = "Gold";
    public const string TierPlatinum = "Platinum";

    public const string SortRecentlyUnlocked = "Recently Unlocked";
    public const string SortTierHighest = "Tier (Highest First)";
    public const string SortTierLowest = "Tier (Lowest First)";
    public const string SortTitleAz = "Title (A-Z)";
    public const string SortProgressHighest = "Progress (Highest First)";

    private readonly List<AchievementItemViewModel> _allItems = [];

    public ObservableCollection<AchievementCategoryItemViewModel> Categories { get; } = [];
    public ObservableCollection<AchievementItemViewModel> FilteredAchievements { get; } = [];

    public IReadOnlyList<string> SortOptions { get; } =
    [
        SortRecentlyUnlocked,
        SortTierHighest,
        SortTierLowest,
        SortTitleAz,
        SortProgressHighest
    ];

    private AchievementCategoryItemViewModel? _selectedCategory;
    public AchievementCategoryItemViewModel? SelectedCategory
    {
        get => _selectedCategory;
        set
        {
            if (Set(ref _selectedCategory, value))
            {
                ApplyFilters();
            }
        }
    }

    private string _searchText = string.Empty;
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (Set(ref _searchText, value ?? string.Empty))
            {
                ApplyFilters();
            }
        }
    }

    private string _selectedStatus = StatusAll;
    public string SelectedStatus
    {
        get => _selectedStatus;
        private set
        {
            if (Set(ref _selectedStatus, value))
            {
                IsStatusAll = value == StatusAll;
                IsStatusUnlocked = value == StatusUnlocked;
                IsStatusLocked = value == StatusLocked;
                ApplyFilters();
            }
        }
    }

    private bool _isStatusAll = true;
    public bool IsStatusAll { get => _isStatusAll; private set => Set(ref _isStatusAll, value); }

    private bool _isStatusUnlocked;
    public bool IsStatusUnlocked { get => _isStatusUnlocked; private set => Set(ref _isStatusUnlocked, value); }

    private bool _isStatusLocked;
    public bool IsStatusLocked { get => _isStatusLocked; private set => Set(ref _isStatusLocked, value); }

    private string _selectedTier = TierAll;
    public string SelectedTier
    {
        get => _selectedTier;
        private set
        {
            if (Set(ref _selectedTier, value))
            {
                IsTierAll = value == TierAll;
                IsTierBronze = value == TierBronze;
                IsTierSilver = value == TierSilver;
                IsTierGold = value == TierGold;
                IsTierPlatinum = value == TierPlatinum;
                ApplyFilters();
            }
        }
    }

    private bool _isTierAll = true;
    public bool IsTierAll { get => _isTierAll; private set => Set(ref _isTierAll, value); }

    private bool _isTierBronze;
    public bool IsTierBronze { get => _isTierBronze; private set => Set(ref _isTierBronze, value); }

    private bool _isTierSilver;
    public bool IsTierSilver { get => _isTierSilver; private set => Set(ref _isTierSilver, value); }

    private bool _isTierGold;
    public bool IsTierGold { get => _isTierGold; private set => Set(ref _isTierGold, value); }

    private bool _isTierPlatinum;
    public bool IsTierPlatinum { get => _isTierPlatinum; private set => Set(ref _isTierPlatinum, value); }

    private string _selectedSort = SortRecentlyUnlocked;
    public string SelectedSort
    {
        get => _selectedSort;
        set
        {
            if (Set(ref _selectedSort, value))
            {
                ApplyFilters();
            }
        }
    }

    private string _unlockedHeaderText = "0 / 60 Unlocked";
    public string UnlockedHeaderText { get => _unlockedHeaderText; private set => Set(ref _unlockedHeaderText, value); }

    private string _completionStatsText = "0% Complete  •  0 / 3,575 PTS";
    public string CompletionStatsText { get => _completionStatsText; private set => Set(ref _completionStatsText, value); }

    private double _overallCompletionPercent;
    public double OverallCompletionPercent { get => _overallCompletionPercent; private set => Set(ref _overallCompletionPercent, value); }

    private string _bronzeCountText = "0 / 25";
    public string BronzeCountText { get => _bronzeCountText; private set => Set(ref _bronzeCountText, value); }

    private string _silverCountText = "0 / 20";
    public string SilverCountText { get => _silverCountText; private set => Set(ref _silverCountText, value); }

    private string _goldCountText = "0 / 12";
    public string GoldCountText { get => _goldCountText; private set => Set(ref _goldCountText, value); }

    private string _platinumCountText = "0 / 3";
    public string PlatinumCountText { get => _platinumCountText; private set => Set(ref _platinumCountText, value); }

    private bool _hasNoResults;
    public bool HasNoResults { get => _hasNoResults; private set => Set(ref _hasNoResults, value); }

    public ICommand BackCommand { get; }
    public ICommand ResetFiltersCommand { get; }

    public ICommand SetStatusAllCommand { get; }
    public ICommand SetStatusUnlockedCommand { get; }
    public ICommand SetStatusLockedCommand { get; }

    public ICommand SetTierAllCommand { get; }
    public ICommand SetTierBronzeCommand { get; }
    public ICommand SetTierSilverCommand { get; }
    public ICommand SetTierGoldCommand { get; }
    public ICommand SetTierPlatinumCommand { get; }

    public AchievementsViewModel(ICommand backCommand)
    {
        BackCommand = backCommand;
        ResetFiltersCommand = new RelayCommand(ResetFilters);

        SetStatusAllCommand = new RelayCommand(() => SelectedStatus = StatusAll);
        SetStatusUnlockedCommand = new RelayCommand(() => SelectedStatus = StatusUnlocked);
        SetStatusLockedCommand = new RelayCommand(() => SelectedStatus = StatusLocked);

        SetTierAllCommand = new RelayCommand(() => SelectedTier = TierAll);
        SetTierBronzeCommand = new RelayCommand(() => SelectedTier = TierBronze);
        SetTierSilverCommand = new RelayCommand(() => SelectedTier = TierSilver);
        SetTierGoldCommand = new RelayCommand(() => SelectedTier = TierGold);
        SetTierPlatinumCommand = new RelayCommand(() => SelectedTier = TierPlatinum);

        Refresh();
    }

    public void Refresh()
    {
        string? prevCategory = SelectedCategory?.Name;
        var progressMap = AchievementService.LoadProgress();

        _allItems.Clear();
        foreach (var def in AchievementService.Catalog)
        {
            progressMap.TryGetValue(def.Id, out var rec);
            _allItems.Add(new AchievementItemViewModel(def, rec));
        }

        // Overview totals
        int totalCount = _allItems.Count;
        int unlockedCount = _allItems.Count(a => a.IsUnlocked);
        int earnedPts = _allItems.Where(a => a.IsUnlocked).Sum(a => a.Points);
        int totalPts = _allItems.Sum(a => a.Points);
        double pct = totalCount == 0 ? 0.0 : (double)unlockedCount / totalCount * 100.0;

        UnlockedHeaderText = $"{unlockedCount} / {totalCount} Unlocked";
        CompletionStatsText = $"{Math.Round(pct):0}% Complete  •  {earnedPts:N0} / {totalPts:N0} PTS";
        OverallCompletionPercent = pct;

        BronzeCountText = $"{_allItems.Count(a => a.Tier == AchievementTier.Bronze && a.IsUnlocked)} / {_allItems.Count(a => a.Tier == AchievementTier.Bronze)}";
        SilverCountText = $"{_allItems.Count(a => a.Tier == AchievementTier.Silver && a.IsUnlocked)} / {_allItems.Count(a => a.Tier == AchievementTier.Silver)}";
        GoldCountText = $"{_allItems.Count(a => a.Tier == AchievementTier.Gold && a.IsUnlocked)} / {_allItems.Count(a => a.Tier == AchievementTier.Gold)}";
        PlatinumCountText = $"{_allItems.Count(a => a.Tier == AchievementTier.Platinum && a.IsUnlocked)} / {_allItems.Count(a => a.Tier == AchievementTier.Platinum)}";

        // Categories sidebar
        Categories.Clear();
        Categories.Add(new AchievementCategoryItemViewModel("All Achievements", unlockedCount, totalCount, isAllCategory: true));
        foreach (string cat in AchievementService.Categories)
        {
            int catUnlocked = _allItems.Count(a => a.Category == cat && a.IsUnlocked);
            int catTotal = _allItems.Count(a => a.Category == cat);
            Categories.Add(new AchievementCategoryItemViewModel(cat, catUnlocked, catTotal));
        }

        SelectedCategory = Categories.FirstOrDefault(c => c.Name == prevCategory) ?? Categories.FirstOrDefault();
        ApplyFilters();
    }

    private void ResetFilters()
    {
        _searchText = string.Empty;
        OnPropertyChanged(nameof(SearchText));

        _selectedStatus = StatusAll;
        IsStatusAll = true;
        IsStatusUnlocked = false;
        IsStatusLocked = false;

        _selectedTier = TierAll;
        IsTierAll = true;
        IsTierBronze = false;
        IsTierSilver = false;
        IsTierGold = false;
        IsTierPlatinum = false;

        _selectedSort = SortRecentlyUnlocked;
        OnPropertyChanged(nameof(SelectedSort));

        _selectedCategory = Categories.FirstOrDefault();
        OnPropertyChanged(nameof(SelectedCategory));

        ApplyFilters();
    }

    private void ApplyFilters()
    {
        IEnumerable<AchievementItemViewModel> query = _allItems;

        if (SelectedCategory is { IsAllCategory: false } cat)
        {
            query = query.Where(a => string.Equals(a.Category, cat.Name, StringComparison.OrdinalIgnoreCase));
        }

        if (SelectedStatus == StatusUnlocked)
        {
            query = query.Where(a => a.IsUnlocked);
        }
        else if (SelectedStatus == StatusLocked)
        {
            query = query.Where(a => !a.IsUnlocked);
        }

        if (SelectedTier != TierAll && Enum.TryParse<AchievementTier>(SelectedTier, true, out var tierFilter))
        {
            query = query.Where(a => a.Tier == tierFilter);
        }

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            string term = SearchText.Trim();
            query = query.Where(a =>
                a.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                a.Requirement.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                a.Category.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        query = SelectedSort switch
        {
            SortTierHighest => query
                .OrderByDescending(a => (int)a.Tier)
                .ThenByDescending(a => a.IsUnlocked)
                .ThenBy(a => a.Title, StringComparer.OrdinalIgnoreCase),
            SortTierLowest => query
                .OrderBy(a => (int)a.Tier)
                .ThenByDescending(a => a.IsUnlocked)
                .ThenBy(a => a.Title, StringComparer.OrdinalIgnoreCase),
            SortTitleAz => query
                .OrderBy(a => a.Title, StringComparer.OrdinalIgnoreCase),
            SortProgressHighest => query
                .OrderByDescending(a => a.IsUnlocked)
                .ThenByDescending(a => a.ProgressPercent)
                .ThenByDescending(a => (int)a.Tier),
            _ => query
                .OrderByDescending(a => a.IsUnlocked)
                .ThenByDescending(a => a.UnlockedAtUtc ?? DateTime.MinValue)
                .ThenByDescending(a => a.ProgressPercent)
                .ThenByDescending(a => (int)a.Tier)
        };

        FilteredAchievements.Clear();
        foreach (var item in query)
        {
            FilteredAchievements.Add(item);
        }

        HasNoResults = FilteredAchievements.Count == 0;
    }
}