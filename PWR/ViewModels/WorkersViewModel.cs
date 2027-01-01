using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using PWR.Services;
using PWR.Views;

namespace PWR.ViewModels;

public class WorkersViewModel : ViewModelBase
{
    private readonly string? _databasePath;
    private readonly int _playerCompanyUid;
    private readonly string? _pictureFolder;
    private readonly IReadOnlyList<InsiderStory>? _news;
    private readonly HashSet<int> _shortlistedWorkerUids = [];

    private GlobalWorkersSnapshot _snapshot;
    private string _searchText = string.Empty;
    private GlobalWorkerItem? _selectedWorker;
    private string _activeTab = "Status";

    private static readonly Brush AvatarCyanBrush = FreezeBrush(new SolidColorBrush(Color.FromRgb(0x5B, 0xC0, 0xF8)));
    private static readonly Brush AvatarGreenBrush = FreezeBrush(new SolidColorBrush(Color.FromRgb(0x4A, 0xDE, 0x80)));
    private static readonly Brush AvatarLimeBrush = FreezeBrush(new SolidColorBrush(Color.FromRgb(0x9B, 0xE0, 0x40)));
    private static readonly Brush AvatarGoldBrush = FreezeBrush(new SolidColorBrush(Color.FromRgb(0xE6, 0xB8, 0x4C)));
    private static readonly Brush AvatarOrangeBrush = FreezeBrush(new SolidColorBrush(Color.FromRgb(0xF0, 0x8A, 0x38)));
    private static readonly Brush AvatarRedBrush = FreezeBrush(new SolidColorBrush(Color.FromRgb(0xD9, 0x4B, 0x4B)));
    private static readonly Brush AvatarMutedBrush = FreezeBrush(new SolidColorBrush(Color.FromRgb(0xAE, 0xB6, 0xC2)));

    public ImageSource? BackgroundImage => SkinAssets.WorkersStatusBackground;
    public string WorkersListHeader => $"ALL WORKERS ({FilteredWorkers.Count})";

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (Set(ref _searchText, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(FilteredWorkers));
                OnPropertyChanged(nameof(WorkersListHeader));
            }
        }
    }

    public IReadOnlyList<GlobalWorkerItem> FilteredWorkers =>
        string.IsNullOrWhiteSpace(SearchText)
            ? _snapshot.Workers
            : _snapshot.Workers
                .Where(w => w.Name.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase)
                            || w.ShortName.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase))
                .ToList();

    public GlobalWorkerItem? SelectedWorker
    {
        get => _selectedWorker;
        set
        {
            if (Set(ref _selectedWorker, value))
                NotifySelectedWorkerChanged();
        }
    }

    public bool IsStatusTab => _activeTab == "Status";
    public bool IsSkillsTab => _activeTab == "Skills";
    public bool IsPopularityTab => _activeTab == "Popularity";
    public bool IsAttributesTab => _activeTab == "Attributes";
    public bool IsRecentNewsTab => _activeTab == "RecentNews";

    public bool SelectedHasAttributes => SelectedWorker?.Attributes.Count > 0;
    public bool SelectedHasRecentNews => SelectedWorker?.RecentNews.Count > 0;
    public bool IsSelectedShortlisted => SelectedWorker is not null && _shortlistedWorkerUids.Contains(SelectedWorker.WorkerUid);
    public string ShortlistButtonLabel => IsSelectedShortlisted ? "REMOVE SHORTLIST" : "SHORTLIST";

    public IReadOnlyList<OfficeRosterMetric> SelectedPrimaryMentalSkills => BuildSkillGroup(
        ("Brawling", ["Brawling"]),
        ("Puroresu", ["Puroresu"]),
        ("Hardcore", ["Hardcore"]),
        ("Technical", ["Technical"]),
        ("Aerial", ["Aerial"]),
        ("Flashiness", ["Flashiness"]),
        ("Psychology", ["Psychology"]),
        ("Experience", ["Experience"]),
        ("Respect", ["Respect"]),
        ("Reputation", ["Reputation"]));

    public IReadOnlyList<OfficeRosterMetric> SelectedFundamentalPhysicalSkills => BuildSkillGroup(
        ("Basics", ["Basics"]),
        ("Selling", ["Selling"]),
        ("Consistency", ["Consistency"]),
        ("Safety", ["Safety"]),
        ("Stamina", ["Stamina"]),
        ("Athleticism", ["Athleticism"]),
        ("Power", ["Power"]),
        ("Toughness", ["Toughness"]),
        ("Resilience", ["Resilience"]));

    public IReadOnlyList<OfficeRosterMetric> SelectedPerformanceSkills => BuildSkillGroup(
        ("Charisma", ["Charisma"]),
        ("Microphone", ["Microphone"]),
        ("Acting", ["Acting"]),
        ("Star Quality", ["StarQuality", "Star Quality"]),
        ("Sex Appeal", ["SexAppeal", "Sex Appeal"]),
        ("Menace", ["Menace"]));

    public IReadOnlyList<OfficeRosterMetric> SelectedOtherSkills => BuildSkillGroup(
        ("Play By Play", ["Announcing", "PlayByPlay", "Play By Play"]),
        ("Colour", ["ColorCommentary", "ColourCommentary", "Colour"]),
        ("Refereeing", ["Refereeing"]),
        ("Business Reputation", ["BusinessReputation", "Business Reputation"]),
        ("Booking Reputation", ["BookingReputation", "Booking Reputation"]),
        ("Booking Skill", ["BookingSkill", "Booking Skill"]));

    public IReadOnlyList<OfficeRosterAreaGroup> SelectedPopCol1Areas => BuildPopColumn(
        ("UNITED STATES", ["Great Lakes", "Mid Atlantic", "Mid South", "Mid West", "New England", "North West", "South East", "South West", "Tri State", "Puerto Rico", "Hawaii"]),
        ("CANADA", ["Alberta", "British Columbia", "Manitoba", "Ontario", "Quebec", "Saskatchewan", "The Maritimes"]));

    public IReadOnlyList<OfficeRosterAreaGroup> SelectedPopCol2Areas => BuildPopColumn(
        ("MEXICO", ["Centro", "Noreste", "Noroccidente", "Occidente", "Sur", "Sureste"]),
        ("BRITISH ISLES", ["Midlands", "Northern England", "Southern England", "Ireland", "Scotland", "Wales"]),
        ("EUROPE", ["Central Europe", "Eastern Europe", "Eastern-Central Europe", "Iberia", "Northern Europe", "Southern Europe", "Southern Mediterranean", "Western Europe"]));

    public IReadOnlyList<OfficeRosterAreaGroup> SelectedPopCol3Areas => BuildPopColumn(
        ("JAPAN", ["Chubu", "Chugoku", "Hokkaido", "Kansai", "Kanto", "Kyushu", "Shikoku", "Tohoku"]),
        ("INDIA", ["Eastern India", "Northern India", "Southern India", "Western India"]),
        ("OCEANIA", ["New South Wales", "New Zealand", "Queensland", "South Australia", "Tasmania", "Victoria", "Western Australia"]));

    public IReadOnlyList<OfficeRosterAreaGroup> SelectedPopCol4Areas => BuildPopColumn(
        ("SOUTH AMERICA", ["Northern South America", "Andean Region", "Brazil", "Southern Cone", "Other South America"]),
        ("AFRICA", ["North Africa", "West Africa", "Central Africa", "East Africa", "Southern Africa"]),
        ("CONTINENTAL ASIA", ["China", "Korea", "Southeast Asia", "Central Asia", "Western Asia"]));

    public int HeadCondition => 100;
    public int BodyCondition => 100;
    public int ArmsCondition => 100;
    public int LegsCondition => 100;

    public string HeadConditionText => $"{HeadCondition}%";
    public string BodyConditionText => $"{BodyCondition}%";
    public string ArmsConditionText => $"{ArmsCondition}%";
    public string LegsConditionText => $"{LegsCondition}%";

    public Brush HeadConditionBrush => GetHealthBrush(HeadCondition);
    public Brush BodyConditionBrush => GetHealthBrush(BodyCondition);
    public Brush ArmsConditionBrush => GetHealthBrush(ArmsCondition);
    public Brush LegsConditionBrush => GetHealthBrush(LegsCondition);

    public ImageSource? HeadHealthImage => SkinAssets.GetBodyHealthPartImage("Head", GetHealthColorName(HeadCondition));
    public ImageSource? BodyHealthImage => SkinAssets.GetBodyHealthPartImage("Body", GetHealthColorName(BodyCondition));
    public ImageSource? ArmsHealthImage => SkinAssets.GetBodyHealthPartImage("Arms", GetHealthColorName(ArmsCondition));
    public ImageSource? LegsHealthImage => SkinAssets.GetBodyHealthPartImage("Legs", GetHealthColorName(LegsCondition));

    public string SelectedHealthSummary
    {
        get
        {
            if (SelectedWorker is null) return string.Empty;
            var poss = SelectedWorker.IsFemale ? "her" : "his";
            if (!SelectedWorker.IsActive)
                return $"{SelectedWorker.Name} is currently unavailable ({SelectedWorker.AvailabilityText})";
            return $"{SelectedWorker.Name} is considered to have excellent physical health. It does not have any negative impact upon {poss} ability to perform.";
        }
    }

    public string SelectedFatigueText
    {
        get
        {
            if (SelectedWorker is null) return string.Empty;
            var subj = SelectedWorker.IsFemale ? "she" : "he";
            return $"At the moment {subj} is not fatigued at all.";
        }
    }

    public string SelectedCurrentInjuriesText => SelectedWorker is null
        ? string.Empty
        : (SelectedWorker.IsActive ? $"{SelectedWorker.Name} does not currently have any injuries." : SelectedWorker.AvailabilityText);

    public ICommand CloseCommand { get; }
    public ICommand HelpCommand { get; }
    public ICommand OverviewCommand { get; }
    public ICommand SearchCommand { get; }
    public ICommand SelectTabCommand { get; }
    public ICommand NegotiateCommand { get; }
    public ICommand ToggleShortlistCommand { get; }
    public ICommand ShortlistAllCommand { get; }
    public ICommand ActionNoticeCommand { get; }

    public WorkersViewModel(
        string? databasePath,
        int playerCompanyUid,
        string? pictureFolder,
        Action close,
        IReadOnlyList<InsiderStory>? news = null)
    {
        _databasePath = databasePath;
        _playerCompanyUid = playerCompanyUid;
        _pictureFolder = pictureFolder;
        _news = news;

        _snapshot = GlobalWorkersService.LoadAllWorkers(databasePath, playerCompanyUid, pictureFolder, news);
        _selectedWorker = _snapshot.Workers.FirstOrDefault();

        CloseCommand = new RelayCommand(close);
        HelpCommand = new RelayCommand(() =>
            PwrMessageBox.ShowMessage("Browse all active workers in the game world, review their skills, popularity, attributes, and negotiate contracts.", "Workers"));
        OverviewCommand = new RelayCommand(() => SelectTab("Status"));
        SearchCommand = new RelayCommand(() =>
        {
            OnPropertyChanged(nameof(FilteredWorkers));
            OnPropertyChanged(nameof(WorkersListHeader));
            if (SelectedWorker is null || !FilteredWorkers.Contains(SelectedWorker))
                SelectedWorker = FilteredWorkers.FirstOrDefault();
        });
        SelectTabCommand = new ParameterRelayCommand<string>(SelectTab);
        NegotiateCommand = new RelayCommand(NegotiateWithWorker);
        ToggleShortlistCommand = new RelayCommand(ToggleShortlist);
        ShortlistAllCommand = new RelayCommand(ShortlistAllFiltered);
        ActionNoticeCommand = new ParameterRelayCommand<string>(ShowActionNotice);

        NotifySelectedWorkerChanged();
    }

    private void SelectTab(string? tab)
    {
        if (tab is not ("Status" or "Skills" or "Popularity" or "Attributes" or "RecentNews")) return;
        _activeTab = tab;
        foreach (var prop in new[] { nameof(IsStatusTab), nameof(IsSkillsTab), nameof(IsPopularityTab), nameof(IsAttributesTab), nameof(IsRecentNewsTab) })
            OnPropertyChanged(prop);
    }

    private void NegotiateWithWorker()
    {
        if (SelectedWorker is not { } worker || string.IsNullOrWhiteSpace(_databasePath)) return;
        if (worker.IsEmployedByPlayer && worker.PrimaryContractUid > 0)
        {
            try
            {
                var context = ContractSaveService.Negotiation(_databasePath, _playerCompanyUid, worker.PrimaryContractUid);
                var dialog = new PwrContractOfferWindow(worker.Name, context);
                var owner = Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w.IsVisible);
                if (owner is not null) dialog.Owner = owner;
                if (dialog.ShowDialog() != true || dialog.Offer is not { } terms) return;
                var offer = ContractSaveService.SubmitOffer(_databasePath, _playerCompanyUid, worker.PrimaryContractUid, terms);
                PwrMessageBox.ShowMessage($"Offer submitted. {worker.Name} is considering the terms. A response is due on {offer.DueDate:dd MMM yyyy}.", "Contract Negotiation");
                Reload(worker.WorkerUid);
            }
            catch (Exception ex)
            {
                PwrMessageBox.ShowError(ex.Message, "Contract Negotiation");
            }
            return;
        }

        PwrMessageBox.ShowMessage(
            $"{worker.Name}\n{worker.WillingnessText}\n{worker.EstimatedMonthlyText} / {worker.EstimatedPerShowText}\n\nNew-hire contract negotiations are coming in the next contract pass.",
            "Negotiate");
    }

    private void ToggleShortlist()
    {
        if (SelectedWorker is null) return;
        if (!_shortlistedWorkerUids.Add(SelectedWorker.WorkerUid))
            _shortlistedWorkerUids.Remove(SelectedWorker.WorkerUid);

        OnPropertyChanged(nameof(IsSelectedShortlisted));
        OnPropertyChanged(nameof(ShortlistButtonLabel));
    }

    private void ShortlistAllFiltered()
    {
        var count = 0;
        foreach (var w in FilteredWorkers)
        {
            if (_shortlistedWorkerUids.Add(w.WorkerUid))
                count++;
        }
        OnPropertyChanged(nameof(IsSelectedShortlisted));
        OnPropertyChanged(nameof(ShortlistButtonLabel));
        PwrMessageBox.ShowMessage($"Added {count} worker(s) to your shortlist ({_shortlistedWorkerUids.Count} total).", "Shortlist All");
    }

    private void ShowActionNotice(string? action)
    {
        if (SelectedWorker is null || string.IsNullOrWhiteSpace(action)) return;
        var w = SelectedWorker;
        var message = action switch
        {
            "Personal Details" => $"{w.Headline}\nBuild: {w.BuildText}\nStyle: {w.StyleText}\nExperience: {w.ExperienceText}\nBased In: {w.BasedInText}\nPersonality: {w.PersonalityText}",
            "Title History" => $"{w.Name}\n{w.TitlesAndPowerText}",
            "Job History" => $"{w.Name}\n{w.EmploymentStatusText}",
            _ => $"{action} for {w.Name} is not wired up yet — coming in the gameplay pass."
        };
        PwrMessageBox.ShowMessage(message, action);
    }

    private void Reload(int? selectWorkerUid = null)
    {
        _snapshot = GlobalWorkersService.LoadAllWorkers(_databasePath, _playerCompanyUid, _pictureFolder, _news);
        OnPropertyChanged(nameof(FilteredWorkers));
        OnPropertyChanged(nameof(WorkersListHeader));
        SelectedWorker = (selectWorkerUid.HasValue
            ? _snapshot.Workers.FirstOrDefault(w => w.WorkerUid == selectWorkerUid.Value)
            : null) ?? FilteredWorkers.FirstOrDefault();
    }

    private void NotifySelectedWorkerChanged()
    {
        foreach (var prop in new[]
        {
            nameof(SelectedHasAttributes), nameof(SelectedHasRecentNews),
            nameof(IsSelectedShortlisted), nameof(ShortlistButtonLabel),
            nameof(SelectedPrimaryMentalSkills), nameof(SelectedFundamentalPhysicalSkills),
            nameof(SelectedPerformanceSkills), nameof(SelectedOtherSkills),
            nameof(SelectedPopCol1Areas), nameof(SelectedPopCol2Areas),
            nameof(SelectedPopCol3Areas), nameof(SelectedPopCol4Areas),
            nameof(HeadCondition), nameof(BodyCondition), nameof(ArmsCondition), nameof(LegsCondition),
            nameof(HeadConditionText), nameof(BodyConditionText), nameof(ArmsConditionText), nameof(LegsConditionText),
            nameof(HeadConditionBrush), nameof(BodyConditionBrush), nameof(ArmsConditionBrush), nameof(LegsConditionBrush),
            nameof(HeadHealthImage), nameof(BodyHealthImage), nameof(ArmsHealthImage), nameof(LegsHealthImage),
            nameof(SelectedHealthSummary), nameof(SelectedFatigueText), nameof(SelectedCurrentInjuriesText)
        })
        {
            OnPropertyChanged(prop);
        }
    }

    private IReadOnlyList<OfficeRosterMetric> BuildSkillGroup(params (string DisplayLabel, string[] Keys)[] items)
    {
        var skills = SelectedWorker?.Skills;
        var list = new List<OfficeRosterMetric>(items.Length);
        foreach (var (displayLabel, keys) in items)
        {
            var raw = FindSkillValue(skills, keys);
            list.Add(new OfficeRosterMetric(displayLabel, raw, GetSkillBrush(raw)));
        }
        return list;
    }

    private IReadOnlyList<OfficeRosterAreaGroup> BuildPopColumn(params (string AreaName, string[] RegionNames)[] definitions)
    {
        var pop = SelectedWorker?.PopularityAreas;
        var result = new List<OfficeRosterAreaGroup>(definitions.Length);
        foreach (var (areaName, regionNames) in definitions)
        {
            var regions = new List<OfficeRosterMetric>(regionNames.Length);
            foreach (var regionName in regionNames)
            {
                var norm = NormalizeKey(regionName);
                var field = pop?.FirstOrDefault(p => NormalizeKey(p.Label) == norm);
                var val = field is not null && !string.IsNullOrWhiteSpace(field.Value) ? field.Value : "0";
                regions.Add(new OfficeRosterMetric(regionName, val, GetPopularityBrush(val)));
            }
            result.Add(new OfficeRosterAreaGroup(areaName, regions));
        }
        return result;
    }

    private static string FindSkillValue(IReadOnlyList<OfficeRosterField>? skills, params string[] keys)
    {
        if (skills is null || skills.Count == 0) return "0";
        foreach (var key in keys)
        {
            var norm = NormalizeKey(key);
            var match = skills.FirstOrDefault(s => NormalizeKey(s.Label) == norm);
            if (match is not null && !string.IsNullOrWhiteSpace(match.Value))
                return match.Value;
        }
        return "0";
    }

    private static string NormalizeKey(string value) =>
        new string((value ?? string.Empty).Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

    private static Brush GetSkillBrush(string rawValue)
    {
        if (!double.TryParse(rawValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
            return AvatarMutedBrush;
        var v = (int)Math.Round(d);
        if (v >= 80) return AvatarCyanBrush;
        if (v >= 65) return AvatarGreenBrush;
        if (v >= 45) return AvatarGoldBrush;
        if (v >= 25) return AvatarOrangeBrush;
        return AvatarRedBrush;
    }

    private static Brush GetPopularityBrush(string rawValue)
    {
        if (!double.TryParse(rawValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
            return AvatarMutedBrush;
        var v = (int)Math.Round(d);
        if (v >= 75) return AvatarCyanBrush;
        if (v >= 50) return AvatarGreenBrush;
        if (v >= 36) return AvatarGoldBrush;
        return AvatarMutedBrush;
    }

    private static string GetHealthColorName(int pct)
    {
        if (pct >= 90) return "Green";
        if (pct >= 75) return "Lime";
        if (pct >= 55) return "Yellow";
        if (pct >= 35) return "Orange";
        if (pct > 0) return "Red";
        return "White";
    }

    private static Brush GetHealthBrush(int pct)
    {
        if (pct >= 90) return AvatarGreenBrush;
        if (pct >= 75) return AvatarLimeBrush;
        if (pct >= 55) return AvatarGoldBrush;
        if (pct >= 35) return AvatarOrangeBrush;
        if (pct > 0) return AvatarRedBrush;
        return AvatarMutedBrush;
    }

    private static Brush FreezeBrush(SolidColorBrush b)
    {
        b.Freeze();
        return b;
    }
}

public class WorkersDesignData
{
    public ImageSource? BackgroundImage => SkinAssets.WorkersStatusBackground;
    public string WorkersListHeader => "ALL WORKERS (2)";
    public string SearchText { get; set; } = string.Empty;
    public bool IsStatusTab => true;
    public bool IsSkillsTab => false;
    public bool IsPopularityTab => false;
    public bool IsAttributesTab => false;
    public bool IsRecentNewsTab => false;
    public bool SelectedHasAttributes => false;
    public bool SelectedHasRecentNews => false;
    public string ShortlistButtonLabel => "SHORTLIST";

    public IReadOnlyList<GlobalWorkerItem> FilteredWorkers { get; } =
    [
        new(
            1,
            "\"Mad\" Mongo Flash",
            "Mongo Flash",
            "\"Mad\" Mongo Flash is a 28-year-old male American wrestler.",
            "\"Mad\" Mongo Flash is an American wrestler who works exclusively in North America. He is a 6'7\", 345lb worker who uses a Powerhouse style.",
            "Wrestler",
            "6'7\", 345lbs, Bulky",
            "Powerhouse",
            "7 years of experience",
            "Mid West (USA)",
            "Has Irrepressible personality type",
            false,
            true,
            true, false, false, false, false, false, false, false,
            [
                new("USA", SkinAssets.FlagUSA, true),
                new("Canada", SkinAssets.FlagCanada, true),
                new("Mexico", SkinAssets.FlagMexico, true),
                new("British Isles", SkinAssets.FlagBritishIsles, false),
                new("Japan", SkinAssets.FlagJapan, false),
                new("Europe", SkinAssets.FlagEurope, false),
                new("Oceania", SkinAssets.FlagOceania, false),
                new("India", SkinAssets.FlagIndia, false)
            ],
            "Estimated cost to DNA...",
            "$2,700 per month",
            "$40 per show",
            "Negotiations with DNA...",
            "Willing to negotiate",
            "Usually a heel",
            "Competes in the men's division",
            "Currently working for B-Wild",
            "Currently available to work (not injured or absent).",
            "Currently employed by B-Wild (Handshake, Ongoing)",
            "Does not currently hold any titles or positions of power.",
            0,
            false,
            [], [], [], [],
            SkinAssets.NoPicture,
            SkinAssets.NoBackdrop)
    ];

    public GlobalWorkerItem SelectedWorker => FilteredWorkers[0];

    public ICommand? CloseCommand => null;
    public ICommand? HelpCommand => null;
    public ICommand? OverviewCommand => null;
    public ICommand? SearchCommand => null;
    public ICommand? SelectTabCommand => null;
    public ICommand? NegotiateCommand => null;
    public ICommand? ToggleShortlistCommand => null;
    public ICommand? ShortlistAllCommand => null;
    public ICommand? ActionNoticeCommand => null;
}