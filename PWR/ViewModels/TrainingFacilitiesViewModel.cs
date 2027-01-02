using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Windows.Input;
using System.Windows.Media;
using PWR.Services;

namespace PWR.ViewModels;

public sealed class TrainingFacilitiesViewModel : ViewModelBase
{
    private readonly Action _closeAction;
    private readonly List<TrainingFacilityItem> _allFacilities = [];

    private string _searchText = string.Empty;
    private string _selectedTypeFilter = "All Types";
    private string _selectedOwnershipFilter = "All Ownership";
    private bool _isFilterOpen;
    private bool _isHelpOpen;
    private bool _sortAlumniByDate;
    private TrainingFacilityItem? _selectedFacility;

    public TrainingFacilitiesViewModel(string? databasePath, string? pictureFolder, Action closeAction)
    {
        _closeAction = closeAction;

        SearchCommand = new ParameterRelayCommand<object>(_ => ApplyFilter());
        ClearFilterCommand = new ParameterRelayCommand<object>(_ => ClearFilters());
        ToggleFilterCommand = new ParameterRelayCommand<object>(_ => IsFilterOpen = !IsFilterOpen);
        ToggleHelpCommand = new ParameterRelayCommand<object>(_ => IsHelpOpen = !IsHelpOpen);
        ToggleAlumniSortCommand = new ParameterRelayCommand<object>(_ =>
        {
            SortAlumniByDate = !SortAlumniByDate;
        });
        CloseCommand = new ParameterRelayCommand<object>(_ => _closeAction());

        var loaded = TrainingFacilitiesService.LoadFacilities(databasePath, pictureFolder);
        _allFacilities.AddRange(loaded);

        ApplyFilter();
    }

    public ImageSource? BackgroundImage => SkinAssets.TrainingFacilitiesBackground;

    public ObservableCollection<TrainingFacilityItem> FilteredFacilities { get; } = [];

    public IReadOnlyList<string> TypeFilterOptions { get; } =
    [
        "All Types",
        "Wrestling School",
        "Dojo",
        "Performance Centre"
    ];

    public IReadOnlyList<string> OwnershipFilterOptions { get; } =
    [
        "All Ownership",
        "Company-Owned",
        "Independent"
    ];

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (Set(ref _searchText, value ?? string.Empty))
                ApplyFilter();
        }
    }

    public string SelectedTypeFilter
    {
        get => _selectedTypeFilter;
        set
        {
            if (Set(ref _selectedTypeFilter, value ?? "All Types"))
                ApplyFilter();
        }
    }

    public string SelectedOwnershipFilter
    {
        get => _selectedOwnershipFilter;
        set
        {
            if (Set(ref _selectedOwnershipFilter, value ?? "All Ownership"))
                ApplyFilter();
        }
    }

    public bool IsFilterOpen
    {
        get => _isFilterOpen;
        set => Set(ref _isFilterOpen, value);
    }

    public bool IsHelpOpen
    {
        get => _isHelpOpen;
        set => Set(ref _isHelpOpen, value);
    }

    public string HelpText =>
        "Browse wrestling schools, dojos, and performance centres across the world. " +
        "Use the search bar or bottom Search filter to narrow by name, company, type, or ownership. " +
        "Click the left/right arrows in the Alumni header to switch between alphabetical and graduation-date sorting.";

    public bool SortAlumniByDate
    {
        get => _sortAlumniByDate;
        set
        {
            if (Set(ref _sortAlumniByDate, value))
            {
                OnPropertyChanged(nameof(AlumniHeaderText));
                OnPropertyChanged(nameof(DisplayedAlumni));
            }
        }
    }

    public TrainingFacilityItem? SelectedFacility
    {
        get => _selectedFacility;
        set
        {
            if (Set(ref _selectedFacility, value))
                RaiseSelectedFacilityProperties();
        }
    }

    public bool HasSelectedFacility => SelectedFacility is not null;
    public bool HasNoFacilities => FilteredFacilities.Count == 0;

    public ImageSource? SelectedLogo => SelectedFacility?.Logo ?? SkinAssets.NoLogo ?? SkinAssets.NoBackdrop;
    public string HeadlineText => SelectedFacility?.HeadlineText ?? string.Empty;
    public string ProfileText => string.IsNullOrWhiteSpace(SelectedFacility?.Profile)
        ? "No profile description recorded for this training facility."
        : SelectedFacility!.Profile;

    public string ActiveDateRangeText => SelectedFacility?.ActiveDateRangeText ?? string.Empty;
    public string OwnershipText => SelectedFacility?.OwnershipText ?? string.Empty;
    public string LocationText => SelectedFacility?.LocationName ?? string.Empty;

    public string TrainingText => SelectedFacility is null
        ? string.Empty
        : $"Training at {SelectedFacility.Training}%";

    public Brush TrainingBrush => GetRatingBrush(SelectedFacility?.Training ?? 0);

    public string FacilitiesText => SelectedFacility is null
        ? string.Empty
        : $"Facilities at {SelectedFacility.Facilities}%";

    public Brush FacilitiesBrush => SelectedFacility is null
        ? FrozenBrush(0xD6, 0xD9, 0xDF)
        : (SelectedFacility.Facilities >= 85
            ? FrozenBrush(0x47, 0xD1, 0xE8)
            : FrozenBrush(0xD6, 0xD9, 0xDF));

    public string AlumniHeaderText => SortAlumniByDate ? "Alumni (By Date)" : "Alumni (By Name)";

    public IReadOnlyList<TrainingFacilityAlumnus> DisplayedAlumni
    {
        get
        {
            if (SelectedFacility is null || SelectedFacility.Alumni.Count == 0)
                return [];

            return SortAlumniByDate
                ? SelectedFacility.Alumni
                    .OrderByDescending(a => a.DebutDate ?? DateTime.MinValue)
                    .ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ToList()
                : SelectedFacility.Alumni
                    .OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
        }
    }

    public bool HasAlumni => DisplayedAlumni.Count > 0;
    public bool HasNoAlumni => !HasAlumni;

    public string GraduationNarrativeText => SelectedFacility is null
        ? string.Empty
        : BuildGraduationNarrative(SelectedFacility);

    public string TaughtStylesSummaryText => SelectedFacility is null
        ? string.Empty
        : BuildTaughtStylesLine(SelectedFacility);

    public IReadOnlyList<PerformanceCentreAttendee> PerformanceCentreAttendees =>
        SelectedFacility is { IsPerformanceCentre: true }
            ? SelectedFacility.PerformanceCentreAttendees
            : [];

    public bool HasPerformanceCentreAttendees => PerformanceCentreAttendees.Count > 0;
    public bool HasNoPerformanceCentreAttendees => !HasPerformanceCentreAttendees;

    public string PerformanceCentreEmptyText
    {
        get
        {
            if (SelectedFacility is null)
                return string.Empty;

            return SelectedFacility.IsPerformanceCentre
                ? "No workers are currently assigned to this performance centre."
                : "This facility is not a performance centre.";
        }
    }

    public ICommand SearchCommand { get; }
    public ICommand ClearFilterCommand { get; }
    public ICommand ToggleFilterCommand { get; }
    public ICommand ToggleHelpCommand { get; }
    public ICommand ToggleAlumniSortCommand { get; }
    public ICommand CloseCommand { get; }

    private void ApplyFilter()
    {
        int? previousUid = SelectedFacility?.Uid;
        string term = SearchText.Trim();

        IEnumerable<TrainingFacilityItem> query = _allFacilities;

        if (!string.IsNullOrWhiteSpace(term))
        {
            query = query.Where(f =>
                f.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                f.OwnerCompanyName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                f.OwnerCompanyInitials.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                f.LocationName.Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        if (SelectedTypeFilter != "All Types")
        {
            query = query.Where(f => f.FacilityTypeDisplayName.Equals(SelectedTypeFilter, StringComparison.OrdinalIgnoreCase));
        }

        if (SelectedOwnershipFilter == "Company-Owned")
        {
            query = query.Where(f => f.OwnerCompanyUid > 0);
        }
        else if (SelectedOwnershipFilter == "Independent")
        {
            query = query.Where(f => f.OwnerCompanyUid <= 0);
        }

        FilteredFacilities.Clear();
        foreach (var item in query)
            FilteredFacilities.Add(item);

        SelectedFacility = previousUid.HasValue
            ? FilteredFacilities.FirstOrDefault(f => f.Uid == previousUid.Value) ?? FilteredFacilities.FirstOrDefault()
            : FilteredFacilities.FirstOrDefault();

        OnPropertyChanged(nameof(HasNoFacilities));
    }

    private void ClearFilters()
    {
        _searchText = string.Empty;
        _selectedTypeFilter = "All Types";
        _selectedOwnershipFilter = "All Ownership";
        OnPropertyChanged(nameof(SearchText));
        OnPropertyChanged(nameof(SelectedTypeFilter));
        OnPropertyChanged(nameof(SelectedOwnershipFilter));
        ApplyFilter();
    }

    private void RaiseSelectedFacilityProperties()
    {
        OnPropertyChanged(nameof(HasSelectedFacility));
        OnPropertyChanged(nameof(SelectedLogo));
        OnPropertyChanged(nameof(HeadlineText));
        OnPropertyChanged(nameof(ProfileText));
        OnPropertyChanged(nameof(ActiveDateRangeText));
        OnPropertyChanged(nameof(OwnershipText));
        OnPropertyChanged(nameof(LocationText));
        OnPropertyChanged(nameof(TrainingText));
        OnPropertyChanged(nameof(TrainingBrush));
        OnPropertyChanged(nameof(FacilitiesText));
        OnPropertyChanged(nameof(FacilitiesBrush));
        OnPropertyChanged(nameof(DisplayedAlumni));
        OnPropertyChanged(nameof(HasAlumni));
        OnPropertyChanged(nameof(HasNoAlumni));
        OnPropertyChanged(nameof(GraduationNarrativeText));
        OnPropertyChanged(nameof(TaughtStylesSummaryText));
        OnPropertyChanged(nameof(PerformanceCentreAttendees));
        OnPropertyChanged(nameof(HasPerformanceCentreAttendees));
        OnPropertyChanged(nameof(HasNoPerformanceCentreAttendees));
        OnPropertyChanged(nameof(PerformanceCentreEmptyText));
    }

    private static string BuildGraduationNarrative(TrainingFacilityItem f)
    {
        if (!f.AllowGraduations)
            return $"{f.Name} does not currently produce regular graduating classes.";

        var sb = new StringBuilder();

        string scheduleSentence = f.GraduationCode switch
        {
            0 => $"Students graduate from {f.Name} at different times during the year.",
            >= 1 and <= 12 => $"Students graduate from {f.Name} in {new DateTime(2000, f.GraduationCode, 1).ToString("MMMM", System.Globalization.CultureInfo.InvariantCulture)} each year.",
            _ => $"Students graduate from {f.Name} at different times during the year."
        };
        sb.Append(scheduleSentence);

        int estimatedPerYear = Math.Max(1, (int)Math.Round(1 + (f.Training / 16.0)));
        sb.Append($" Roughly {estimatedPerYear} {(estimatedPerYear == 1 ? "student" : "students")} would be expected to turn professional over the course of a year.");

        string genderSentence = f.GraduatesCode switch
        {
            1 => " All the students would be male.",
            2 => " Most of the students would be male.",
            3 => " Students are a mix of male and female.",
            4 => " Most of the students would be female.",
            5 => " All the students would be female.",
            _ => " Students are a mix of male and female."
        };
        sb.Append(genderSentence);

        string aiSentence = f.AiGraduateHiringCode switch
        {
            2 => " If controlled by an AI company, eligible graduates have a higher chance than normal of being hired.",
            3 => " If controlled by an AI company, eligible graduates have a much higher chance than normal of being hired.",
            4 => " If controlled by an AI company, eligible graduates are hired automatically when space permits.",
            _ => " If controlled by an AI company, eligible graduates have a normal chance of being hired."
        };
        sb.Append(aiSentence);

        return sb.ToString();
    }

    private static string BuildTaughtStylesLine(TrainingFacilityItem f)
    {
        if (f.TeachesAllStyles)
            return $"{f.Name} teaches every style of wrestling.";

        if (f.TaughtStyles.Count == 0)
            return $"{f.Name} does not list any specific wrestling styles.";

        if (f.TaughtStyles.Count == 1)
            return $"{f.Name} specializes in {f.TaughtStyles[0]} wrestling.";

        string allButLast = string.Join(", ", f.TaughtStyles.Take(f.TaughtStyles.Count - 1));
        return $"{f.Name} teaches {allButLast}, and {f.TaughtStyles[^1]} styles.";
    }

    private static Brush GetRatingBrush(int rating)
    {
        if (rating >= 85) return FrozenBrush(0x47, 0xD1, 0xE8); // Cyan
        if (rating >= 70) return FrozenBrush(0x6D, 0xD4, 0x7E); // Green
        if (rating >= 50) return FrozenBrush(0xE8, 0xB9, 0x4B); // Gold
        if (rating >= 30) return FrozenBrush(0xE5, 0x8A, 0x45); // Orange
        return FrozenBrush(0xE0, 0x52, 0x52);                   // Red
    }

    private static SolidColorBrush FrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }
}