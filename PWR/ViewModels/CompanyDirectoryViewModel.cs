using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using PWR.Services;

namespace PWR.ViewModels;

public class CompanyDirectoryViewModel : ViewModelBase
{
    public const int RosterPageSize = 18;
    private readonly IReadOnlyList<CompanyDirectoryEntry> _all;
    private IReadOnlyList<CompanyDirectoryEntry> _companies = [];
    private CompanyDirectoryEntry? _selected;
    private string _filterText = "";
    private bool _orderBySize;
    private int _rosterPage;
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
            _rosterPage = 0;
            foreach (var property in new[] { nameof(HasCompany), nameof(Title), nameof(Logo), nameof(Biography),
                nameof(ProfileLines), nameof(PersonnelLines), nameof(StatusLines), nameof(RosterPage),
                nameof(CanPreviousRosterPage), nameof(CanNextRosterPage), nameof(RecentHeadlines),
                nameof(RecentResults), nameof(TelevisionShows) })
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
        "Prestige: " + c.Prestige, "Momentum: " + c.Momentum, c.RosterCount, c.TagTeams, c.Championships, c.ActiveEvents] : [];
    public IReadOnlyList<string> RosterPage => HasCompany ? OrEmpty(SelectedCompany!.Company.Roster
        .Skip(_rosterPage * RosterPageSize).Take(RosterPageSize), "No roster entries recorded.") : [];
    public bool CanPreviousRosterPage => _rosterPage > 0;
    public bool CanNextRosterPage => SelectedCompany is { Company: var c } &&
        (_rosterPage + 1) * RosterPageSize < c.Roster.Count;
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
        PreviousRosterCommand = new RelayCommand(() =>
        {
            if (CanPreviousRosterPage) { _rosterPage--; NotifyRoster(); }
        });
        NextRosterCommand = new RelayCommand(() =>
        {
            if (CanNextRosterPage) { _rosterPage++; NotifyRoster(); }
        });
        ApplyFilter(snapshot.PlayerCompanyUid);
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
    private void NotifyRoster()
    {
        OnPropertyChanged(nameof(RosterPage));
        OnPropertyChanged(nameof(CanPreviousRosterPage));
        OnPropertyChanged(nameof(CanNextRosterPage));
    }
    private static IReadOnlyList<string> OrEmpty(IEnumerable<string> source, string empty)
    {
        var rows = source.ToArray();
        return rows.Length > 0 ? rows : [empty];
    }
}
