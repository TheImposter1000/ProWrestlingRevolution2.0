using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using PWR.Services;

namespace PWR.ViewModels;

public sealed record InsiderDisplayRow(string Label, string Value);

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
    public InsiderSection Section { get; }
    public NewsViewModel News { get; }
    public ICommand BackCommand { get; }
    public string SectionTitle => Section switch
    {
        InsiderSection.Power500 => "POWER 500", InsiderSection.HallOfFame => "HALL OF FAME",
        InsiderSection.HallOfImmortals => "HALL OF IMMORTALS", InsiderSection.AnnualAwards => "ANNUAL END OF YEAR AWARDS",
        InsiderSection.MostPopular => "MOST POPULAR", InsiderSection.OnThisDay => "ON THIS DAY",
        _ => Section.ToString().ToUpperInvariant()
    };
    public string PendingText => $"{SectionTitle} will be connected when its design and gameplay rules are approved.";
    public ImageSource? Background => SkinAssets.InsiderSectionBackground(Section switch
    {
        InsiderSection.News => "Website_News.png",
        InsiderSection.Diary => "Website_Diary.png",
        InsiderSection.AnnualAwards => "Website_Awards.png",
        InsiderSection.Power500 => "Website_Power_500.png",
        InsiderSection.OnThisDay => "Website_OnThisDay.png",
        InsiderSection.HallOfFame => SelectedHall?.IsTag == true ? "Website_HOF_Tag.png" : "Website_HOF_Singles.png",
        InsiderSection.HallOfImmortals => SelectedHall?.IsTag == true ? "HOI_Tag.png" : "HOI_Singles.png",
        _ => "Website_Diary.png"
    });

    public IReadOnlyList<int> RankingYears { get; }
    public int? RankingYear
    {
        get => _rankingYear;
        set
        {
            if (!Set(ref _rankingYear, value)) return;
            OnPropertyChanged(nameof(RankingEntries));
            OnPropertyChanged(nameof(RankingHeading));
            SelectedRank = RankingEntries.FirstOrDefault();
        }
    }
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
    public ImageSource? RankPortrait => _rankPortrait ?? SkinAssets.Placeholder;
    public InsiderYearReview? Review => _review;
    public string RankMatchEmptyText => Review?.Matches.Count is > 0 ? "" : "No match history is available for this selection.";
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
    public ImageSource? FirstPortrait => SelectedHall?.First?.Portrait ?? SkinAssets.Placeholder;
    public ImageSource? SecondPortrait => SelectedHall?.Second?.Portrait ?? SkinAssets.Placeholder;
    // Native 1592 × 797 artwork: use the actual frame interiors, not a scaled rectangle.
    public double FirstX => Section == InsiderSection.HallOfImmortals ? IsTag ? 610 : 835 : IsTag ? 585 : 856;
    public double FirstY => Section == InsiderSection.HallOfImmortals ? IsTag ? 152 : 131 : 137;
    public double PortraitWidth => Section == InsiderSection.HallOfImmortals ? IsTag ? 230 : 247 : 180;
    public double PortraitHeight => Section == InsiderSection.HallOfImmortals ? IsTag ? 214 : 229 : 180;
    public double SecondX => Section == InsiderSection.HallOfImmortals ? 1055 : 1127;
    public double HallInductionX => IsTag ? 520 : 755;
    public double HallInductionWidth => IsTag ? 852 : 382;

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

    public InsiderWebsitePageViewModel(InsiderSection section, NewsViewModel news, InsiderWebsiteArchive archive, Action back)
    {
        Section = section;
        News = news;
        _archive = archive;
        BackCommand = new RelayCommand(back);
        RankingYears = archive.Rankings.Select(r => r.Year).Distinct().OrderByDescending(y => y).ToArray();
        _rankingYear = RankingYears.Count > 0 ? RankingYears[0] : null;
        SelectedRank = RankingEntries.FirstOrDefault();
        AwardYears = archive.Awards.Select(a => a.Year).Distinct().OrderByDescending(y => y).ToArray();
        _awardYear = AwardYears.Count > 0 ? AwardYears[0] : null;
        HallEntries = archive.HallEntries.Where(h => h.IsImmortal == (section == InsiderSection.HallOfImmortals)).ToArray();
        _selectedHall = HallEntries.FirstOrDefault();
        _category = InsiderAnniversaryCategory.Birthdays;
    }
}
