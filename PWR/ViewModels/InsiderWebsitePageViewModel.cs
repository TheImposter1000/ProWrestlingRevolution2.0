using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using PWR.Services;

namespace PWR.ViewModels;

public sealed record InsiderDisplayRow(string Label, string Value);
public sealed record InsiderPopularWorkerRow(int Rank, InsiderPopularWorker Worker)
{
    public string ListText => $"{Rank}. {Worker.Name}";
}
public sealed record InsiderCompanyRankingRow(int Rank, InsiderCompanyRankingEntry Company)
{
    public string ListText => $"{Rank}. {Company.ListLabel}";
}

public class InsiderWebsitePageViewModel : ViewModelBase
{
    private readonly InsiderWebsiteArchive _archive;
    private int? _rankingYear, _awardYear;
    private InsiderRankedWorker? _selectedRank;
    private InsiderYearReview? _review;
    private ImageSource? _rankPortrait;
    private InsiderHallEntry? _selectedHall;
    private InsiderAnniversaryCategory _category;
    private string _rankSearch = "";

    // Most Popular Wrestlers state
    private string _popularArea = "Area: Worldwide";
    private string _popularCategory = "All Workers";
    private bool _popularActiveOnly = true;
    private bool _isPopularSearchOpen;
    private string _popularSearch = "";
    private InsiderPopularWorkerRow? _selectedPopularWorker;
    private ImageSource? _popularWorkerPortrait;

    // World Company Rankings state
    private string _companyArea = "Area: Worldwide";
    private string _companySizeFilter = "All Sizes";
    private int _companySortMode;
    private bool _isCompanySearchOpen;
    private string _companySearch = "";
    private InsiderCompanyRankingRow? _selectedCompany;
    private ImageSource? _selectedCompanyLogo;

    private static readonly string[] CompanySortLabels = ["SORT: WORLD RANK", "SORT: AVG POP", "SORT: PRESTIGE", "SORT: MOMENTUM"];

    public InsiderSection Section { get; }
    public NewsViewModel News { get; }
    public ICommand BackCommand { get; }
    public ICommand TogglePopularSearchCommand { get; }
    public ICommand TogglePopularActiveCommand { get; }
    public ICommand ToggleCompanySearchCommand { get; }
    public ICommand CycleCompanySortCommand { get; }

    public string SectionTitle => Section switch
    {
        InsiderSection.Power500 => "POWER 500",
        InsiderSection.HallOfFame => "HALL OF FAME",
        InsiderSection.HallOfImmortals => "HALL OF IMMORTALS",
        InsiderSection.AnnualAwards => "ANNUAL END OF YEAR AWARDS",
        InsiderSection.MostPopular => "MOST POPULAR",
        InsiderSection.Ranking => "WORLD COMPANY RANKINGS",
        InsiderSection.OnThisDay => "ON THIS DAY",
        _ => Section.ToString().ToUpperInvariant()
    };

    public string PendingText => $"{SectionTitle} will be connected when its design and gameplay rules are approved.";

    public ImageSource? Background => SkinAssets.InsiderSectionBackground(Section switch
    {
        InsiderSection.News => "Website_News.png",
        InsiderSection.Diary => "Website_Diary.png",
        InsiderSection.AnnualAwards => "Website_Awards.png",
        InsiderSection.Power500 => "Website_Power_500.png",
        InsiderSection.MostPopular => "Website_Most_Popular.png",
        InsiderSection.Ranking => "Website_Ranking.png",
        InsiderSection.OnThisDay => "Website_OnThisDay.png",
        InsiderSection.HallOfFame => SelectedHall?.IsTag == true ? "Website_HOF_Tag.png" : "Website_HOF_Singles.png",
        InsiderSection.HallOfImmortals => SelectedHall?.IsTag == true ? "HOI_Tag.png" : "HOI_Singles.png",
        _ => "Website_Diary.png"
    });

    // --- Existing Power 500 ---
    public IReadOnlyList<int> RankingYears { get; }
    public int? RankingYear
    {
        get => _rankingYear;
        set
        {
            if (!Set(ref _rankingYear, value)) return;
            OnPropertyChanged(nameof(SelectedRankingYear));
            OnPropertyChanged(nameof(RankingEntries));
            OnPropertyChanged(nameof(RankingHeading));
            SelectedRank = RankingEntries.FirstOrDefault();
        }
    }
    public int? SelectedRankingYear { get => RankingYear; set => RankingYear = value; }
    public string RankSearch
    {
        get => _rankSearch;
        set
        {
            if (!Set(ref _rankSearch, value ?? "")) return;
            OnPropertyChanged(nameof(RankingEntries));
            if (!RankingEntries.Contains(SelectedRank)) SelectedRank = RankingEntries.FirstOrDefault();
        }
    }
    public IReadOnlyList<InsiderRankedWorker> RankingEntries => _archive.Rankings.Where(r => r.Year == RankingYear &&
        (RankSearch.Length == 0 || r.Worker.Name.Contains(RankSearch, StringComparison.OrdinalIgnoreCase) ||
        r.Position.ToString().Equals(RankSearch, StringComparison.OrdinalIgnoreCase))).OrderBy(r => r.Position).ToArray();
    public InsiderRankedWorker? SelectedRank
    {
        get => _selectedRank;
        set
        {
            if (!Set(ref _selectedRank, value)) return;
            _review = value is { } rank ? InsiderWebsiteProjection.Review(rank, _archive.Rankings, _archive.Matches, _archive.GameDate) : null;
            _rankPortrait = value?.Worker.Portrait ?? (value is null ? null : InsiderNewsService.LoadPortrait(value.PortraitFile));
            OnPropertyChanged(nameof(Review));
            OnPropertyChanged(nameof(RankPortrait));
            OnPropertyChanged(nameof(RankTitle));
            OnPropertyChanged(nameof(HasSelectedRank));
            OnPropertyChanged(nameof(RankMatchEmptyText));
        }
    }
    public bool HasSelectedRank => SelectedRank is not null;
    public string RankTitle => SelectedRank is { } rank ? $"{rank.Worker.Name}: {rank.Year} in review" : "No recorded Power 500 rankings";
    public string RankingHeading => RankingYear is int year ? $"{year} MATCH HISTORY" : "MATCH HISTORY";
    public ImageSource? RankPortrait => _rankPortrait ?? (SelectedRank is not null ? GameplayArtwork.WorkerCard(null, null) : null);
    public InsiderYearReview? Review => _review;
    public string RankMatchEmptyText => Review?.Matches.Count is > 0 ? "" : "No match history is available for this selection.";

    // --- Existing Awards ---
    public IReadOnlyList<int> AwardYears { get; }
    public int? AwardYear
    {
        get => _awardYear;
        set
        {
            if (!Set(ref _awardYear, value)) return;
            OnPropertyChanged(nameof(AwardRows));
            OnPropertyChanged(nameof(AwardHeading));
        }
    }
    public string AwardHeading => AwardYear is int year ? $"ANNUAL END OF YEAR AWARDS  •  {year}" : "ANNUAL END OF YEAR AWARDS";
    public IReadOnlyList<InsiderDisplayRow> AwardRows => _archive.Awards.Where(a => a.Year == AwardYear)
        .SelectMany(a => a.Awards).Select(a => new InsiderDisplayRow(InsiderAwardNews.Name(a.Category), a.Name)).ToArray();

    // --- Existing Hall of Fame / Immortals ---
    public IReadOnlyList<InsiderHallEntry> HallEntries { get; }
    public InsiderHallEntry? SelectedHall
    {
        get => _selectedHall;
        set
        {
            if (!Set(ref _selectedHall, value)) return;
            foreach (var property in new[] { nameof(Background), nameof(HallTitle), nameof(HallInduction), nameof(HallCredentialTitle),
                nameof(HallHonors), nameof(FirstPortrait), nameof(SecondPortrait), nameof(FirstX), nameof(FirstY), nameof(PortraitWidth), nameof(PortraitHeight),
                nameof(HallInductionX), nameof(HallInductionWidth),
                nameof(SecondX), nameof(IsTag), nameof(HasSelectedHall), nameof(IsFameSelected) })
                OnPropertyChanged(property);
        }
    }
    public bool IsTag => SelectedHall?.IsTag == true;
    public bool HasSelectedHall => SelectedHall is not null;
    public bool IsFameSelected => HasSelectedHall && Section == InsiderSection.HallOfFame;
    public string HallTitle => SelectedHall is not { } entry ? SectionTitle :
        entry.IsImmortal ? $"{entry.Hall.ToUpperInvariant()}  •  {entry.Name}" : entry.Hall.ToUpperInvariant();
    public string HallInduction => SelectedHall?.InductionText ?? "";
    public string HallCredentialTitle => Section == InsiderSection.HallOfImmortals
        ? SelectedHall is { } selected ? $"IMMORTAL CREDENTIALS & CAREER LEGACY  •  CLASS OF {selected.Inducted.Year}" : "IMMORTAL CREDENTIALS & CAREER LEGACY"
        : "INDUCTION CREDENTIALS & CAREER HONORS";
    public IReadOnlyList<string> HallHonors => SelectedHall is not { } entry ? [] :
        entry.Honors.Count > 0 ? entry.Honors : ["No additional credentials recorded."];
    public ImageSource? FirstPortrait => SelectedHall?.First is { } worker ? worker.Portrait ?? GameplayArtwork.WorkerCard(null, null) : null;
    public ImageSource? SecondPortrait => SelectedHall?.Second is { } worker ? worker.Portrait ?? GameplayArtwork.WorkerCard(null, null) : null;
    public double FirstX => Section == InsiderSection.HallOfImmortals ? IsTag ? 610 : 835 : IsTag ? 585 : 856;
    public double FirstY => Section == InsiderSection.HallOfImmortals ? IsTag ? 152 : 131 : 137;
    public double PortraitWidth => Section == InsiderSection.HallOfImmortals ? IsTag ? 230 : 247 : 180;
    public double PortraitHeight => Section == InsiderSection.HallOfImmortals ? IsTag ? 214 : 229 : 180;
    public double SecondX => Section == InsiderSection.HallOfImmortals ? 1055 : 1127;
    public double HallInductionX => IsTag ? 520 : 755;
    public double HallInductionWidth => IsTag ? 852 : 382;

    // --- Existing Diary & On This Day ---
    public IReadOnlyList<InsiderArchiveRow> DiaryRows => _archive.Diary;
    public IReadOnlyList<InsiderAnniversaryCategory> AnniversaryCategories { get; } = Enum.GetValues<InsiderAnniversaryCategory>();
    public InsiderAnniversaryCategory SelectedCategory
    {
        get => _category;
        set { if (Set(ref _category, value)) OnPropertyChanged(nameof(AnniversaryRows)); }
    }
    public string AnniversaryHeading => _archive.GameDate is DateTime date ? $"ON THIS DAY  •  {date:dd MMMM}".ToUpperInvariant() : "ON THIS DAY";
    public IReadOnlyList<InsiderDisplayRow> AnniversaryRows => _archive.Anniversaries.Where(r => r.Category == SelectedCategory)
        .Select(r => new InsiderDisplayRow(r.Name, SelectedCategory == InsiderAnniversaryCategory.Birthdays ||
            SelectedCategory == InsiderAnniversaryCategory.Deaths ? r.Detail : $"{r.Date:dd MMM yyyy}  •  {r.Detail}")).ToArray();

    // --- Shared Area Dropdown Options (all 11 areas / 72 regions) ---
    public IReadOnlyList<string> PopularityAreaOptions { get; } =
    [
        "Area: Worldwide", "Area: United States", "Area: Canada", "Area: Mexico",
        "Area: British Isles", "Area: Japan", "Area: Europe", "Area: Oceania", "Area: India",
        "Area: South America", "Area: Africa", "Area: Continental Asia"
    ];

    // --- Most Popular Wrestlers ---
    public IReadOnlyList<string> PopularWorkerCategories { get; } = ["All Workers", "Main Eventers", "Signed Only", "Free Agents"];
    public string SelectedPopularArea
    {
        get => _popularArea;
        set { if (Set(ref _popularArea, value)) RefreshPopularWorkers(); }
    }
    public string SelectedPopularCategory
    {
        get => _popularCategory;
        set { if (Set(ref _popularCategory, value)) RefreshPopularWorkers(); }
    }
    public bool IsPopularSearchOpen
    {
        get => _isPopularSearchOpen;
        set
        {
            if (!Set(ref _isPopularSearchOpen, value)) return;
            if (!value && PopularSearch.Length > 0) PopularSearch = "";
        }
    }
    public string PopularSearch
    {
        get => _popularSearch;
        set { if (Set(ref _popularSearch, value ?? "")) RefreshPopularWorkers(); }
    }
    public string PopularActiveButtonText => _popularActiveOnly ? "FILTER: ACTIVE" : "FILTER: ALL";
    public IReadOnlyList<InsiderPopularWorkerRow> PopularWorkerEntries { get; private set; } = [];
    public InsiderPopularWorkerRow? SelectedPopularWorker
    {
        get => _selectedPopularWorker;
        set
        {
            if (!Set(ref _selectedPopularWorker, value)) return;
            _popularWorkerPortrait = value is null ? null : InsiderNewsService.LoadPortrait(value.Worker.PortraitFile);
            foreach (var p in new[]
            {
                nameof(PopularWorkerPortrait), nameof(PopularWorkerName), nameof(PopularWorkerSubtitle),
                nameof(PopularWorkerBio), nameof(PopularWorldRankText), nameof(PopularAvgWorldPopText),
                nameof(PopularStrongestAreaText), nameof(PopularMomentumText),
                nameof(PopularUnitedStates), nameof(PopularCanada), nameof(PopularMexico), nameof(PopularBritishIsles),
                nameof(PopularJapan), nameof(PopularEurope), nameof(PopularOceania), nameof(PopularIndia),
                nameof(PopularSouthAmerica), nameof(PopularAfrica), nameof(PopularContinentalAsia)
            }) OnPropertyChanged(p);
        }
    }
    public ImageSource? PopularWorkerPortrait => _popularWorkerPortrait ?? (SelectedPopularWorker is not null ? GameplayArtwork.WorkerCard(null, null) : null);
    public string PopularWorkerName => SelectedPopularWorker?.Worker.Name.ToUpperInvariant() ?? "NO WORKER SELECTED";
    public string PopularWorkerSubtitle => SelectedPopularWorker?.Worker.Subtitle ?? "";
    public string PopularWorkerBio => SelectedPopularWorker?.Worker.Biography ?? "";
    public string PopularWorldRankText => SelectedPopularWorker is { } row ? $"#{row.Rank} Overall" : "-";
    public string PopularAvgWorldPopText => SelectedPopularWorker is { } row ? $"{row.Worker.AvgWorldPop} / 100" : "-";
    public string PopularStrongestAreaText => SelectedPopularWorker?.Worker.StrongestAreaText ?? "-";
    public string PopularMomentumText => SelectedPopularWorker?.Worker.MomentumDisplay ?? "-";
    public IReadOnlyList<InsiderRegionPopularity> PopularUnitedStates => SelectedPopularWorker?.Worker.RegionsFor("United States") ?? [];
    public IReadOnlyList<InsiderRegionPopularity> PopularCanada => SelectedPopularWorker?.Worker.RegionsFor("Canada") ?? [];
    public IReadOnlyList<InsiderRegionPopularity> PopularMexico => SelectedPopularWorker?.Worker.RegionsFor("Mexico") ?? [];
    public IReadOnlyList<InsiderRegionPopularity> PopularBritishIsles => SelectedPopularWorker?.Worker.RegionsFor("British Isles") ?? [];
    public IReadOnlyList<InsiderRegionPopularity> PopularJapan => SelectedPopularWorker?.Worker.RegionsFor("Japan") ?? [];
    public IReadOnlyList<InsiderRegionPopularity> PopularEurope => SelectedPopularWorker?.Worker.RegionsFor("Europe") ?? [];
    public IReadOnlyList<InsiderRegionPopularity> PopularOceania => SelectedPopularWorker?.Worker.RegionsFor("Oceania") ?? [];
    public IReadOnlyList<InsiderRegionPopularity> PopularIndia => SelectedPopularWorker?.Worker.RegionsFor("India") ?? [];
    public IReadOnlyList<InsiderRegionPopularity> PopularSouthAmerica => SelectedPopularWorker?.Worker.RegionsFor("South America") ?? [];
    public IReadOnlyList<InsiderRegionPopularity> PopularAfrica => SelectedPopularWorker?.Worker.RegionsFor("Africa") ?? [];
    public IReadOnlyList<InsiderRegionPopularity> PopularContinentalAsia => SelectedPopularWorker?.Worker.RegionsFor("Continental Asia") ?? [];

    // --- World Company Rankings ---
    public IReadOnlyList<string> CompanySizeOptions { get; }
    public string SelectedCompanyArea
    {
        get => _companyArea;
        set { if (Set(ref _companyArea, value)) RefreshCompanyRankings(); }
    }
    public string SelectedCompanySize
    {
        get => _companySizeFilter;
        set { if (Set(ref _companySizeFilter, value)) RefreshCompanyRankings(); }
    }
    public bool IsCompanySearchOpen
    {
        get => _isCompanySearchOpen;
        set
        {
            if (!Set(ref _isCompanySearchOpen, value)) return;
            if (!value && CompanySearch.Length > 0) CompanySearch = "";
        }
    }
    public string CompanySearch
    {
        get => _companySearch;
        set { if (Set(ref _companySearch, value ?? "")) RefreshCompanyRankings(); }
    }
    public string CompanySortButtonText => CompanySortLabels[_companySortMode];
    public IReadOnlyList<InsiderCompanyRankingRow> CompanyRankingEntries { get; private set; } = [];
    public InsiderCompanyRankingRow? SelectedCompany
    {
        get => _selectedCompany;
        set
        {
            if (!Set(ref _selectedCompany, value)) return;
            _selectedCompanyLogo = value is null ? null : CompanySelectionService.FindLogo(value.Company.LogoName, value.Company.PictureFolder);
            foreach (var p in new[]
            {
                nameof(SelectedCompanyLogo), nameof(CompanyName), nameof(CompanySubtitle),
                nameof(CompanyBio), nameof(CompanyWorldRankText), nameof(CompanySizePrestigeText),
                nameof(CompanyMomentumText), nameof(CompanyHomeAreaText),
                nameof(CompanyUnitedStates), nameof(CompanyCanada), nameof(CompanyMexico), nameof(CompanyBritishIsles),
                nameof(CompanyJapan), nameof(CompanyEurope), nameof(CompanyOceania), nameof(CompanyIndia),
                nameof(CompanySouthAmerica), nameof(CompanyAfrica), nameof(CompanyContinentalAsia)
            }) OnPropertyChanged(p);
        }
    }
    public ImageSource? SelectedCompanyLogo => _selectedCompanyLogo ?? (SelectedCompany is not null ? SkinAssets.NoLogo : null);
    public string CompanyName => SelectedCompany?.Company.DisplayName ?? "NO COMPANY SELECTED";
    public string CompanySubtitle => SelectedCompany?.Company.Subtitle ?? "";
    public string CompanyBio => SelectedCompany?.Company.Biography ?? "";
    public string CompanyWorldRankText => SelectedCompany is { } row ? $"#{row.Company.WorldRank} Company" : "-";
    public string CompanySizePrestigeText => SelectedCompany?.Company.SizePrestigeDisplay ?? "-";
    public string CompanyMomentumText => SelectedCompany?.Company.MomentumDisplay ?? "-";
    public string CompanyHomeAreaText => SelectedCompany?.Company.HomeAreaDisplay ?? "-";
    public IReadOnlyList<InsiderRegionPopularity> CompanyUnitedStates => SelectedCompany?.Company.RegionsFor("United States") ?? [];
    public IReadOnlyList<InsiderRegionPopularity> CompanyCanada => SelectedCompany?.Company.RegionsFor("Canada") ?? [];
    public IReadOnlyList<InsiderRegionPopularity> CompanyMexico => SelectedCompany?.Company.RegionsFor("Mexico") ?? [];
    public IReadOnlyList<InsiderRegionPopularity> CompanyBritishIsles => SelectedCompany?.Company.RegionsFor("British Isles") ?? [];
    public IReadOnlyList<InsiderRegionPopularity> CompanyJapan => SelectedCompany?.Company.RegionsFor("Japan") ?? [];
    public IReadOnlyList<InsiderRegionPopularity> CompanyEurope => SelectedCompany?.Company.RegionsFor("Europe") ?? [];
    public IReadOnlyList<InsiderRegionPopularity> CompanyOceania => SelectedCompany?.Company.RegionsFor("Oceania") ?? [];
    public IReadOnlyList<InsiderRegionPopularity> CompanyIndia => SelectedCompany?.Company.RegionsFor("India") ?? [];
    public IReadOnlyList<InsiderRegionPopularity> CompanySouthAmerica => SelectedCompany?.Company.RegionsFor("South America") ?? [];
    public IReadOnlyList<InsiderRegionPopularity> CompanyAfrica => SelectedCompany?.Company.RegionsFor("Africa") ?? [];
    public IReadOnlyList<InsiderRegionPopularity> CompanyContinentalAsia => SelectedCompany?.Company.RegionsFor("Continental Asia") ?? [];

    public InsiderWebsitePageViewModel(InsiderSection section, NewsViewModel news, InsiderWebsiteArchive archive, Action back)
    {
        Section = section;
        News = news;
        _archive = archive;
        BackCommand = new RelayCommand(back);
        TogglePopularSearchCommand = new RelayCommand(() => IsPopularSearchOpen = !IsPopularSearchOpen);
        TogglePopularActiveCommand = new RelayCommand(() =>
        {
            _popularActiveOnly = !_popularActiveOnly;
            OnPropertyChanged(nameof(PopularActiveButtonText));
            RefreshPopularWorkers();
        });
        ToggleCompanySearchCommand = new RelayCommand(() => IsCompanySearchOpen = !IsCompanySearchOpen);
        CycleCompanySortCommand = new RelayCommand(() =>
        {
            _companySortMode = (_companySortMode + 1) % CompanySortLabels.Length;
            OnPropertyChanged(nameof(CompanySortButtonText));
            RefreshCompanyRankings();
        });

        RankingYears = archive.Rankings.Select(r => r.Year).Distinct().OrderByDescending(y => y).ToArray();
        _rankingYear = RankingYears.Count > 0 ? RankingYears[0] : null;
        SelectedRank = RankingEntries.FirstOrDefault();
        AwardYears = archive.Awards.Select(a => a.Year).Distinct().OrderByDescending(y => y).ToArray();
        _awardYear = AwardYears.Count > 0 ? AwardYears[0] : null;
        HallEntries = archive.HallEntries.Where(h => h.IsImmortal == (section == InsiderSection.HallOfImmortals)).ToArray();
        _selectedHall = HallEntries.FirstOrDefault();
        _category = InsiderAnniversaryCategory.Birthdays;

        CompanySizeOptions = new[] { "All Sizes" }
            .Concat(archive.CompanyRankings.Select(c => c.Size).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase))
            .ToArray();

        RefreshPopularWorkers();
        RefreshCompanyRankings();
    }

    private void RefreshPopularWorkers()
    {
        var areaKey = StripAreaPrefix(_popularArea);
        var query = _archive.PopularWorkers.AsEnumerable();
        if (_popularActiveOnly) query = query.Where(w => w.IsActive);
        query = _popularCategory switch
        {
            "Main Eventers" => query.Where(w => w.IsMainEventer),
            "Signed Only" => query.Where(w => !w.IsFreeAgent),
            "Free Agents" => query.Where(w => w.IsFreeAgent),
            _ => query
        };
        if (!string.IsNullOrWhiteSpace(_popularSearch))
            query = query.Where(w => w.Name.Contains(_popularSearch, StringComparison.OrdinalIgnoreCase) ||
                w.CompanyName.Contains(_popularSearch, StringComparison.OrdinalIgnoreCase));

        var ordered = query
            .OrderByDescending(w => w.AreaAverage(areaKey))
            .ThenByDescending(w => w.AvgWorldPop)
            .ThenBy(w => w.Name, StringComparer.OrdinalIgnoreCase)
            .Select((w, i) => new InsiderPopularWorkerRow(i + 1, w))
            .ToArray();

        PopularWorkerEntries = ordered;
        OnPropertyChanged(nameof(PopularWorkerEntries));
        var previousUid = SelectedPopularWorker?.Worker.WorkerUid;
        SelectedPopularWorker = ordered.FirstOrDefault(r => r.Worker.WorkerUid == previousUid) ?? ordered.FirstOrDefault();
    }

    private void RefreshCompanyRankings()
    {
        var areaKey = StripAreaPrefix(_companyArea);
        var query = _archive.CompanyRankings.AsEnumerable();
        if (!string.Equals(_companySizeFilter, "All Sizes", StringComparison.OrdinalIgnoreCase))
            query = query.Where(c => string.Equals(c.Size, _companySizeFilter, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(_companySearch))
            query = query.Where(c => c.Name.Contains(_companySearch, StringComparison.OrdinalIgnoreCase) ||
                c.Initials.Contains(_companySearch, StringComparison.OrdinalIgnoreCase));

        var ordered = _companySortMode switch
        {
            1 => query.OrderByDescending(c => c.AreaAverage(areaKey)).ThenBy(c => c.WorldRank),
            2 => query.OrderByDescending(c => c.Prestige).ThenBy(c => c.WorldRank),
            3 => query.OrderByDescending(c => c.Momentum).ThenBy(c => c.WorldRank),
            _ => string.Equals(areaKey, "Worldwide", StringComparison.OrdinalIgnoreCase)
                ? query.OrderBy(c => c.WorldRank)
                : query.OrderByDescending(c => c.AreaAverage(areaKey)).ThenBy(c => c.WorldRank)
        };

        var rows = ordered.Select((c, i) => new InsiderCompanyRankingRow(i + 1, c)).ToArray();
        CompanyRankingEntries = rows;
        OnPropertyChanged(nameof(CompanyRankingEntries));
        var previousUid = SelectedCompany?.Company.CompanyUid;
        SelectedCompany = rows.FirstOrDefault(r => r.Company.CompanyUid == previousUid) ?? rows.FirstOrDefault();
    }

    private static string StripAreaPrefix(string value) =>
        value.StartsWith("Area: ", StringComparison.OrdinalIgnoreCase) ? value[6..] : value;
}