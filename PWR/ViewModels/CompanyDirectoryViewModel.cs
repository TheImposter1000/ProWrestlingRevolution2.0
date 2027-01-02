using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using PWR.Services;

namespace PWR.ViewModels;

public class CompanyDirectoryViewModel : ViewModelBase
{
    private IReadOnlyList<CompanyDirectoryEntry> _all;
    private IReadOnlyList<CompanyDirectoryEntry> _companies = [];
    private CompanyDirectoryEntry? _selected;
    private string _filterText = "";
    private bool _orderBySize;
    private bool _showHomeAreaPopularity;

    public ImageSource? BackgroundImage { get; } = SkinAssets.GameplayCompaniesBackground;
    public bool HasBackground => BackgroundImage is not null;

    public IReadOnlyList<CompanyDirectoryEntry> Companies
    {
        get => _companies;
        private set => Set(ref _companies, value);
    }

    public CompanyDirectoryEntry? SelectedCompany
    {
        get => _selected;
        set
        {
            if (!Set(ref _selected, value)) return;
            foreach (var property in new[] { nameof(HasCompany), nameof(Title), nameof(Logo), nameof(Biography),
                nameof(ProfileLines), nameof(PersonnelLines), nameof(StatusLines), nameof(RosterEntries),
                nameof(RosterPage), nameof(HomeAreaPopularity), nameof(CanPreviousRosterPage),
                nameof(CanNextRosterPage), nameof(RecentHeadlines), nameof(RecentResults), nameof(TelevisionShows) })
                OnPropertyChanged(property);
        }
    }

    public bool HasCompany => SelectedCompany is not null;
    public string Title => SelectedCompany?.Title ?? (Companies.Count == 0 ? "No companies found" : "Select a company");
    public ImageSource? Logo => HasCompany ? SelectedCompany!.Company.Logo ?? SkinAssets.Placeholder : null;
    public string Biography => SelectedCompany?.Company.Biography is { Length: > 0 } text ? text :
        HasCompany ? "No company biography recorded." : "";
    public IReadOnlyList<string> ProfileLines => SelectedCompany is { Company: var c } ? [
        c.Founded, c.Size, c.Ranking, c.Finances, c.BasedIn == "—" ? "—" : "Based in " + c.BasedIn, c.Product] : [];
    public IReadOnlyList<string> PersonnelLines => HasCompany
        ? OrEmpty(SelectedCompany!.Company.Personnel.Select(p => $"{p.Label} ({p.Value})"), "No key personnel recorded.") : [];
    public IReadOnlyList<string> StatusLines => SelectedCompany is { Company: var c } ? [
        c.Prestige, c.Momentum, c.RosterCount, c.TagTeams, c.Championships, c.ActiveEvents] : [];

    public bool IsShowingHomeAreaPopularity => _showHomeAreaPopularity;
    public bool IsShowingRoster => !_showHomeAreaPopularity;
    public string CenterPanelTitle => _showHomeAreaPopularity ? "POPULARITY IN HOME AREA" : "ROSTER";
    public IReadOnlyList<string> RosterEntries => HasCompany
        ? OrEmpty(SelectedCompany!.Company.Roster, "No roster entries recorded.") : [];
    public IReadOnlyList<string> RosterPage => RosterEntries;
    public IReadOnlyList<InsiderRegionPopularity> HomeAreaPopularity =>
        HasCompany ? SelectedCompany!.HomeAreaPopularity : [];
    public bool CanPreviousRosterPage => HasCompany;
    public bool CanNextRosterPage => HasCompany;

    public IReadOnlyList<string> RecentHeadlines => HasCompany ? OrEmpty(SelectedCompany!.News.Select(s => s.Title),
        "No company news headlines recorded.") : [];
    public IReadOnlyList<string> RecentResults => HasCompany ? OrEmpty(SelectedCompany!.Results.Select(r => r.DisplayText),
        "No completed company shows recorded.") : [];
    public string TelevisionShows => HasCompany ? SelectedCompany!.Company.Shows.Count > 0
        ? string.Join(", ", SelectedCompany.Company.Shows.Select(s => s.Name)) : "No current TV shows recorded." : "";

    public string FilterText
    {
        get => _filterText;
        set { if (Set(ref _filterText, value ?? "")) ApplyFilter(); }
    }
    public string OrderText => _orderBySize ? "Ordered: Size" : "Ordered: Name";

    public ICommand SearchCommand { get; }
    public ICommand OrderCommand { get; }
    public ICommand PreviousRosterCommand { get; }
    public ICommand NextRosterCommand { get; }
    public IReadOnlyList<string> DetailButtons { get; } =
        ["View Profile", "Tour Company", "Size", "Roster", "Titles", "Relationships", "Hall of Fame", "Contact"];

    public CompanyDirectoryViewModel(CompanyDirectorySnapshot snapshot)
    {
        _all = snapshot.Companies;
        SearchCommand = new RelayCommand(() => ApplyFilter());
        OrderCommand = new RelayCommand(() =>
        {
            _orderBySize = !_orderBySize;
            OnPropertyChanged(nameof(OrderText));
            ApplyFilter();
        });
        PreviousRosterCommand = new RelayCommand(ToggleCenterPanel);
        NextRosterCommand = new RelayCommand(ToggleCenterPanel);
        ApplyFilter(snapshot.PlayerCompanyUid);
    }

    public void Refresh(CompanyDirectorySnapshot snapshot)
    {
        var selectedUid = SelectedCompany?.CompanyUid ?? snapshot.PlayerCompanyUid;
        _all = snapshot.Companies;
        ApplyFilter(selectedUid);
    }

    private void ToggleCenterPanel()
    {
        if (!HasCompany) return;
        _showHomeAreaPopularity = !_showHomeAreaPopularity;
        OnPropertyChanged(nameof(IsShowingHomeAreaPopularity));
        OnPropertyChanged(nameof(IsShowingRoster));
        OnPropertyChanged(nameof(CenterPanelTitle));
    }

    private void ApplyFilter(int? preferredUid = null)
    {
        var selectedUid = preferredUid ?? SelectedCompany?.CompanyUid;
        var filter = FilterText.Trim();
        var matched = _all.Where(c => c.Name.Contains(filter, StringComparison.OrdinalIgnoreCase)
            || c.Company.Initials.Contains(filter, StringComparison.OrdinalIgnoreCase));
        var ordered = _orderBySize ? matched.OrderByDescending(c => c.Company.SizeCode ?? 0)
            .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase) :
            matched.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase);
        var next = ordered.ToArray();
        Companies = next;
        SelectedCompany = next.FirstOrDefault(c => c.CompanyUid == selectedUid) ?? next.FirstOrDefault();
        OnPropertyChanged(nameof(Title));
    }

    private static IReadOnlyList<string> OrEmpty(IEnumerable<string> source, string empty)
    {
        var rows = source.ToArray();
        return rows.Length > 0 ? rows : [empty];
    }
}