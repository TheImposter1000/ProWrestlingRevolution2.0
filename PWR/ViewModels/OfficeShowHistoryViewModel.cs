using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using PWR.Services;

namespace PWR.ViewModels;

public sealed record ShowHistoryListRow(int DisplayNumber, ShowHistoryItem Show)
{
    public string DisplayLine => $"{DisplayNumber:00}. {Show.ShowName}";
}

public sealed class OfficeShowHistoryViewModel : ViewModelBase
{
    private readonly Action _closeAction;
    private readonly List<ShowHistoryItem> _allShows = [];

    private string _selectedYearOption = "All Years";
    private int _showTypeFilterMode; // 0 = All Shows, 1 = Events Only, 2 = TV Shows Only
    private int _sortOrderMode;      // 0 = Date, 1 = Rating, 2 = Attendance, 3 = Name
    private ShowHistoryListRow? _selectedShowRow;
    private ShowHistorySegmentItem? _selectedSegment;
    private bool _isHelpOpen;
    private bool _isSegmentDetailOpen;

    public OfficeShowHistoryViewModel(string? databasePath, int companyUid, Action closeAction)
    {
        _closeAction = closeAction;

        CycleShowTypeFilterCommand = new ParameterRelayCommand<object>(_ =>
        {
            _showTypeFilterMode = (_showTypeFilterMode + 1) % 3;
            OnPropertyChanged(nameof(ShowTypeFilterLabel));
            ApplyFilter();
        });

        CycleSortOrderCommand = new ParameterRelayCommand<object>(_ =>
        {
            _sortOrderMode = (_sortOrderMode + 1) % 4;
            OnPropertyChanged(nameof(SortOrderLabel));
            ApplyFilter();
        });

        ToggleHelpCommand = new ParameterRelayCommand<object>(_ => IsHelpOpen = !IsHelpOpen);
        CloseSegmentDetailCommand = new ParameterRelayCommand<object>(_ => IsSegmentDetailOpen = false);
        CloseCommand = new ParameterRelayCommand<object>(_ => _closeAction());

        _allShows.AddRange(OfficeShowHistoryService.LoadCompanyShowHistory(databasePath, companyUid));

        BuildYearOptions();
        ApplyFilter();
    }

    public ImageSource? BackgroundImage => SkinAssets.OfficeShowHistoryBackground;

    public ObservableCollection<string> YearOptions { get; } = [];
    public ObservableCollection<ShowHistoryListRow> FilteredShows { get; } = [];

    public string SelectedYearOption
    {
        get => _selectedYearOption;
        set
        {
            if (Set(ref _selectedYearOption, value ?? "All Years"))
                ApplyFilter();
        }
    }

    public string ShowTypeFilterLabel => _showTypeFilterMode switch
    {
        1 => "Events Only",
        2 => "TV Shows Only",
        _ => "All Shows"
    };

    public string SortOrderLabel => _sortOrderMode switch
    {
        1 => "Ordered: Rating",
        2 => "Ordered: Attendance",
        3 => "Ordered: Name",
        _ => "Ordered: Date"
    };

    public ShowHistoryListRow? SelectedShowRow
    {
        get => _selectedShowRow;
        set
        {
            if (Set(ref _selectedShowRow, value))
            {
                _selectedSegment = null;
                IsSegmentDetailOpen = false;
                RaiseSelectedShowProperties();
            }
        }
    }

    public ShowHistoryItem? SelectedShow => SelectedShowRow?.Show;
    public bool HasSelectedShow => SelectedShow is not null;
    public bool HasNoShows => FilteredShows.Count == 0;

    public string ShowTitleText => SelectedShow?.ShowName ?? string.Empty;
    public string VenueAndDateText => SelectedShow?.VenueAndDateLine ?? string.Empty;
    public string ShowRatingText => SelectedShow is null ? string.Empty : SelectedShow.OverallRating.ToString();
    public Brush ShowRatingBrush => GetRatingBrush(SelectedShow?.OverallRating ?? 0);
    public string AttendanceText => SelectedShow?.AttendanceText ?? string.Empty;
    public string BroadcastSummaryText => SelectedShow?.BroadcastSummaryText ?? string.Empty;

    public IReadOnlyList<ShowHistorySegmentItem> SelectedShowSegments => SelectedShow?.Segments ?? [];
    public bool HasSegments => SelectedShowSegments.Count > 0;
    public bool HasNoSegments => HasSelectedShow && !HasSegments;

    public ShowHistorySegmentItem? SelectedSegment
    {
        get => _selectedSegment;
        set
        {
            if (Set(ref _selectedSegment, value) && value is not null)
            {
                OnPropertyChanged(nameof(SelectedSegmentDetailTitle));
                OnPropertyChanged(nameof(SelectedSegmentDetailBody));
                IsSegmentDetailOpen = true;
            }
        }
    }

    public bool IsSegmentDetailOpen
    {
        get => _isSegmentDetailOpen;
        set => Set(ref _isSegmentDetailOpen, value);
    }

    public string SelectedSegmentDetailTitle => SelectedSegment is { IsAngle: true }
        ? "ANGLE DETAILS"
        : "MATCH DETAILS";

    public string SelectedSegmentDetailBody => SelectedSegment?.DetailText ?? string.Empty;

    public bool IsHelpOpen
    {
        get => _isHelpOpen;
        set => Set(ref _isHelpOpen, value);
    }

    public string HelpText =>
        "Review past events and TV broadcasts recorded in Show History. Filter by year using the top-left dropdown, " +
        "cycle show types or sort order with the bottom buttons, and click any match or angle row to inspect its details.";

    public ICommand CycleShowTypeFilterCommand { get; }
    public ICommand CycleSortOrderCommand { get; }
    public ICommand ToggleHelpCommand { get; }
    public ICommand CloseSegmentDetailCommand { get; }
    public ICommand CloseCommand { get; }

    private void BuildYearOptions()
    {
        YearOptions.Clear();

        var years = _allShows
            .Select(s => s.Year)
            .Where(y => y > 0)
            .Distinct()
            .OrderByDescending(y => y)
            .ToList();

        foreach (int y in years)
            YearOptions.Add($"Shows From {y}");

        YearOptions.Add("All Years");

        _selectedYearOption = YearOptions.FirstOrDefault() ?? "All Years";
        OnPropertyChanged(nameof(SelectedYearOption));
    }

    private void ApplyFilter()
    {
        int? previousUid = SelectedShow?.Uid;
        IEnumerable<ShowHistoryItem> query = _allShows;

        if (!string.IsNullOrWhiteSpace(SelectedYearOption) &&
            SelectedYearOption.StartsWith("Shows From ", StringComparison.OrdinalIgnoreCase) &&
            int.TryParse(SelectedYearOption["Shows From ".Length..].Trim(), out int year))
        {
            query = query.Where(s => s.Year == year);
        }

        if (_showTypeFilterMode == 1)
            query = query.Where(s => s.IsEvent);
        else if (_showTypeFilterMode == 2)
            query = query.Where(s => s.IsTvShow);

        query = _sortOrderMode switch
        {
            1 => query.OrderByDescending(s => s.OverallRating).ThenByDescending(s => s.ShowDate ?? DateTime.MinValue),
            2 => query.OrderByDescending(s => s.Attendance).ThenByDescending(s => s.ShowDate ?? DateTime.MinValue),
            3 => query.OrderBy(s => s.ShowName, StringComparer.CurrentCultureIgnoreCase).ThenByDescending(s => s.ShowDate ?? DateTime.MinValue),
            _ => query.OrderByDescending(s => s.ShowDate ?? DateTime.MinValue).ThenByDescending(s => s.Uid)
        };

        var ordered = query.ToList();
        FilteredShows.Clear();
        for (int i = 0; i < ordered.Count; i++)
            FilteredShows.Add(new ShowHistoryListRow(i + 1, ordered[i]));

        SelectedShowRow = previousUid.HasValue
            ? FilteredShows.FirstOrDefault(r => r.Show.Uid == previousUid.Value) ?? FilteredShows.FirstOrDefault()
            : FilteredShows.FirstOrDefault();

        OnPropertyChanged(nameof(HasNoShows));
    }

    private void RaiseSelectedShowProperties()
    {
        OnPropertyChanged(nameof(SelectedShow));
        OnPropertyChanged(nameof(HasSelectedShow));
        OnPropertyChanged(nameof(ShowTitleText));
        OnPropertyChanged(nameof(VenueAndDateText));
        OnPropertyChanged(nameof(ShowRatingText));
        OnPropertyChanged(nameof(ShowRatingBrush));
        OnPropertyChanged(nameof(AttendanceText));
        OnPropertyChanged(nameof(BroadcastSummaryText));
        OnPropertyChanged(nameof(SelectedShowSegments));
        OnPropertyChanged(nameof(HasSegments));
        OnPropertyChanged(nameof(HasNoSegments));
        OnPropertyChanged(nameof(SelectedSegment));
    }

    private static Brush GetRatingBrush(int rating)
    {
        if (rating >= 80) return FrozenBrush(0x52, 0xC4, 0xEB); // Cyan
        if (rating >= 65) return FrozenBrush(0x6D, 0xD4, 0x7E); // Green
        if (rating >= 50) return FrozenBrush(0xE8, 0xB9, 0x4B); // Gold
        if (rating >= 35) return FrozenBrush(0xE5, 0x8A, 0x45); // Orange
        return FrozenBrush(0xE0, 0x52, 0x52);                   // Red
    }

    private static SolidColorBrush FrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}