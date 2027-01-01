using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PWR.Editor;
using PWR.Gameplay.Attributes;
using PWR.Gameplay.Contracts;
using PWR.Gameplay.CompanyRelationships;
using PWR.ViewModels;

namespace PWR.Services;

public sealed record WorkerRegionFlag(
    string Name,
    ImageSource? FlagImage,
    bool IsActive)
{
    public string ToolTipText => IsActive ? $"{Name}: Active" : $"{Name}: Not active";
}

public sealed record GlobalWorkerItem(
    int WorkerUid,
    string Name,
    string ShortName,
    string Headline,
    string Bio,
    string RoleText,
    string BuildText,
    string StyleText,
    string ExperienceText,
    string BasedInText,
    string PersonalityText,
    bool IsFemale,
    bool IsActive,
    bool IsWrestler,
    bool IsOccasional,
    bool IsManager,
    bool IsReferee,
    bool IsPlayByPlay,
    bool IsColour,
    bool IsPersonality,
    bool IsRoadAgent,
    IReadOnlyList<WorkerRegionFlag> RegionFlags,
    string EstimatedCostHeader,
    string EstimatedMonthlyText,
    string EstimatedPerShowText,
    string NegotiationsHeader,
    string WillingnessText,
    string UsualAlignmentText,
    string DivisionCompetitionText,
    string EmployerTenureText,
    string AvailabilityText,
    string EmploymentStatusText,
    string TitlesAndPowerText,
    int PrimaryContractUid,
    bool IsEmployedByPlayer,
    IReadOnlyList<OfficeRosterField> Skills,
    IReadOnlyList<OfficeRosterField> PopularityAreas,
    IReadOnlyList<string> Attributes,
    IReadOnlyList<string> RecentNews,
    ImageSource? Portrait,
    ImageSource? Backdrop)
{
    public bool IsNegotiationBlocked { get; init; }
}

internal sealed record WorkerNegotiationFeedback(string Message, bool IsBlocked);

public sealed record GlobalWorkersSnapshot(
    string PlayerCompanyName,
    string PlayerCompanyInitials,
    IReadOnlyList<GlobalWorkerItem> Workers);

public static class GlobalWorkersService
{
    private sealed record CompanyInfo(int Uid, string Name, string Initials, string LogoFileName, string HomeArea = "", int FigureheadUid = 0);

    public static GlobalWorkersSnapshot LoadAllWorkers(
        string? databasePath,
        int playerCompanyUid,
        string? pictureFolder,
        IReadOnlyList<InsiderStory>? news = null)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            return new GlobalWorkersSnapshot("Company", "PWR", []);

        using var conn = SaveDatabase.Open(databasePath, readOnly: true);
        var tables = GetTables(conn);
        var gameDate = SaveDatabase.RequireGameDate(conn);
        var date = DateOnly.FromDateTime(gameDate);

        var companies = ReadCompanies(conn, tables);
        var playerCompany = companies.TryGetValue(playerCompanyUid, out var pc)
            ? pc
            : new CompanyInfo(playerCompanyUid, "Company", "PWR", string.Empty);

        var workers = tables.Contains("tblWorker")
            ? ReadTable(conn, "tblWorker")
            : (tables.Contains("tblWorkers") ? ReadTable(conn, "tblWorkers") : []);

        var skills = WorkerRows(conn, tables, "tblWorkerSkills");
        var popularity = WorkerRows(conn, tables, "tblWorkerPopularity");
        var bios = WorkerRows(conn, tables, "tblWorkerBio");
        var attrTable = FirstTable(tables, "tblAttribute", "tblAttributes");
        var attributeRows = attrTable is not null ? ReadTable(conn, attrTable) : [];
        var attributes = ReadVisibleAttributes(attributeRows);
        var attributeIds = attributeRows.GroupBy(r => FirstInt(r, "WorkerUID"))
            .ToDictionary(group => group.Key, group => group.Select(r => FirstInt(r, "Attribute")).ToHashSet());
        var activeAreas = ReadActiveAreas(conn, tables);
        var relationships = ReadRelationships(conn, tables);
        var playerUids = tables.Contains("tblPlayerInfo")
            ? ReadTable(conn, "tblPlayerInfo").Select(r => FirstInt(r, "WorkerUID")).Where(uid => uid > 0).ToHashSet()
            : new HashSet<int>();
        var jobs = tables.Contains("tblJobHistory") ? ReadTable(conn, "tblJobHistory") : [];
        var jobsByWorker = jobs.GroupBy(r => FirstInt(r, "WorkerUID")).ToDictionary(group => group.Key, group => group.ToArray());
        var absences = ReadAbsences(conn, tables, gameDate);

        var contractsTable = FirstTable(tables, "tblContract", "tblContracts");
        var allContracts = contractsTable is not null ? ReadTable(conn, contractsTable) : [];
        var contractsByWorker = allContracts
            .GroupBy(r => FirstInt(r, "Employee", "WorkerUID", "Worker_UID", "Worker"))
            .Where(g => g.Key > 0)
            .ToDictionary(g => g.Key, g => g.ToList());

        var titles = tables.Contains("tblTitleBelt") ? ReadTable(conn, "tblTitleBelt") : [];
        var powerRows = tables.Contains("tblCompanyPower") ? ReadTable(conn, "tblCompanyPower") : [];

        var backdropCache = new Dictionary<int, ImageSource?>();
        ImageSource? GetCompanyBackdrop(int fedUid)
        {
            if (fedUid <= 0) return SkinAssets.NoBackdrop;
            if (backdropCache.TryGetValue(fedUid, out var cached)) return cached;
            ImageSource? img = SkinAssets.NoBackdrop;
            if (companies.TryGetValue(fedUid, out var comp) && !string.IsNullOrWhiteSpace(pictureFolder))
            {
                try
                {
                    img = new PicturePack(pictureFolder).LoadBackdrop(comp.Initials, comp.LogoFileName)
                          ?? SkinAssets.NoBackdrop;
                }
                catch
                {
                    img = SkinAssets.NoBackdrop;
                }
            }
            backdropCache[fedUid] = img;
            return img;
        }

        var items = new List<GlobalWorkerItem>(workers.Count);
        foreach (var w in workers)
        {
            var workerUid = FirstInt(w, "WorkerUID", "UID", "ID");
            if (workerUid <= 0) continue;

            var name = Text(w, "Name");
            if (string.IsNullOrWhiteSpace(name)) continue;

            var shortName = Text(w, "Short Name", "ShortName");
            if (string.IsNullOrWhiteSpace(shortName)) shortName = name;

            skills.TryGetValue(workerUid, out var skillRow);
            popularity.TryGetValue(workerUid, out var popRow);
            bios.TryGetValue(workerUid, out var bioRow);
            contractsByWorker.TryGetValue(workerUid, out var workerContracts);
            workerContracts ??= [];

            var currentContracts = workerContracts.Where(c => CreativeSaveReader.Employment(c, gameDate) == true)
                .OrderByDescending(c => Date(c, "ContractBegins")).ThenBy(c => FirstInt(c, "UID")).ToArray();
            var unresolvedContracts = workerContracts.Where(c => CreativeSaveReader.Employment(c, gameDate) is null).ToArray();
            var primaryContract = currentContracts.FirstOrDefault(c => Employer(c) == playerCompanyUid)
                                  ?? currentContracts.FirstOrDefault();
            var primaryFedUid = primaryContract is not null
                ? FirstInt(primaryContract, "Employer", "FedUID", "CompanyUID")
                : 0;
            var primaryContractUid = primaryContract is not null
                ? FirstInt(primaryContract, "UID", "ContractUID", "ID")
                : 0;
            var isEmployedByPlayer = primaryContract is not null && primaryFedUid == playerCompanyUid;

            var genderText = Coded(w, "Gender", DatabaseClassificationCatalog.WorkerProfile.Gender);
            var isFemale = genderText.Equals("Female", StringComparison.OrdinalIgnoreCase);
            var nationalityText = Coded(w, "Nationality", DatabaseClassificationCatalog.WorkerProfile.Nationality);
            var inRingStatus = Coded(w, "InRingStatus", DatabaseClassificationCatalog.WorkerProfile.InRingStatus);

            var isWrestler = Bool(w, "Wrestler");
            var isOccasional = Bool(w, "Part_Time", "PartTime");
            var isManager = Bool(w, "Manager", "RoleManager");
            var isReferee = Bool(w, "Referee");
            var isPlayByPlay = Bool(w, "PlayByPlay");
            var isColour = Bool(w, "Color", "Colour", "ColourCommentator");
            var isPersonality = Bool(w, "Personality");
            var isRoadAgent = Bool(w, "Producer", "RoadAgent");

            var roleLabels = new List<string>();
            if (isWrestler) roleLabels.Add("Wrestler");
            if (isOccasional) roleLabels.Add("Occasional Wrestler");
            if (isManager) roleLabels.Add("Manager");
            if (isReferee) roleLabels.Add("Referee");
            if (isPlayByPlay) roleLabels.Add("Play-by-Play");
            if (isColour) roleLabels.Add("Colour");
            if (isPersonality) roleLabels.Add("Personality");
            if (isRoadAgent) roleLabels.Add("Road Agent");
            var roleText = roleLabels.Count > 0 ? string.Join(", ", roleLabels) : "Non-Wrestler";

            var age = ResolveAge(w, gameDate);
            var expYears = ResolveExperienceYears(w, gameDate);
            var experienceText = expYears switch
            {
                0 => "Rookie",
                1 => "1 year of experience",
                int y => $"{y} years of experience",
                null => ""
            };

            var isWrestlerHeadline = inRingStatus.Equals("Active", StringComparison.OrdinalIgnoreCase)
                || (inRingStatus.Length == 0 && (isWrestler || isOccasional));
            if (inRingStatus.Contains("Not a Wrestler", StringComparison.OrdinalIgnoreCase)
                || inRingStatus.Contains("Non-Wrestler", StringComparison.OrdinalIgnoreCase))
                isWrestlerHeadline = false;

            var summaryParts = new List<string>();
            if (age.HasValue) summaryParts.Add($"{age}-year-old");
            if (!string.IsNullOrWhiteSpace(genderText)) summaryParts.Add(genderText.ToLowerInvariant());
            if (!string.IsNullOrWhiteSpace(nationalityText)) summaryParts.Add(nationalityText);
            summaryParts.Add(isWrestlerHeadline ? "wrestler" : "non-wrestler");
            var summaryPhrase = string.Join(" ", summaryParts);
            var article = summaryPhrase.Length > 0 &&
                          ("AEIOUaeiou".Contains(summaryPhrase[0]) ||
                           summaryPhrase.StartsWith("8-") ||
                           summaryPhrase.StartsWith("11-") ||
                           summaryPhrase.StartsWith("18-"))
                ? "an" : "a";
            var headline = $"{name} is {article} {summaryPhrase}.";

            var bio = Text(bioRow, "Profile");
            if (string.IsNullOrWhiteSpace(bio)) bio = Text(primaryContract, "Biography");

            var bodyType = Coded(w, "BodyType", DatabaseClassificationCatalog.WorkerProfile.BodyType);
            var height = FirstInt(w, "WorkerHeight", "Height");
            var weight = FirstInt(w, "WorkerWeight", "Weight", "WeightLbs", "Weight_Lbs");
            var buildParts = new List<string>();
            if (height is >= 36 and <= 96)
                buildParts.Add(DatabaseClassificationCatalog.WorkerProfile.FormatHeight(height));
            if (weight > 0) buildParts.Add($"{weight}lbs");
            if (!string.IsNullOrWhiteSpace(bodyType)) buildParts.Add(bodyType);
            var buildText = string.Join(", ", buildParts);

            var styleText = Coded(w, "Style", DatabaseClassificationCatalog.WorkerProfile.Style);
            var basedInText = Coded(w, "BasedIn", DatabaseClassificationCatalog.WorkerProfile.BasedIn);
            var personality = VisiblePersonality(attributes, workerUid);
            var personalityText = string.IsNullOrWhiteSpace(personality)
                ? "Unknown"
                : $"Has {personality} personality type";

            var regionFlags = new List<WorkerRegionFlag>
            {
                Region("USA", "United States", SkinAssets.FlagUSA),
                Region("Canada", "Canada", SkinAssets.FlagCanada),
                Region("Mexico", "Mexico", SkinAssets.FlagMexico),
                Region("British Isles", "British Isles", SkinAssets.FlagBritishIsles),
                Region("Japan", "Japan", SkinAssets.FlagJapan),
                Region("Europe", "Europe", SkinAssets.FlagEurope),
                Region("Oceania", "Oceania", SkinAssets.FlagOceania),
                Region("India", "India", SkinAssets.FlagIndia),
                Region("South America", "South America", SkinAssets.FlagSouthAmerica),
                Region("Africa", "Africa", SkinAssets.FlagAfrica),
                Region("Continental Asia", "Continental Asia", SkinAssets.FlagContinentalAsia)
            };
            WorkerRegionFlag Region(string name, string area, ImageSource? flag) =>
                new(name, flag, activeAreas.Contains(area) && CreativeSaveReader.Willing(w, area));

            var estMonthly = EstimateCost(popRow, playerCompany.HomeArea, ContractPay.Monthly);
            var estPerShow = EstimateCost(popRow, playerCompany.HomeArea, ContractPay.PerAppearance);
            // The established figurehead's negotiation demand already has its own approved modifier.
            if (playerCompany.FigureheadUid == workerUid && isEmployedByPlayer)
            {
                try
                {
                    if (estMonthly is decimal monthly)
                        estMonthly = FigureheadSaveService.WageDemand(conn, null, date, playerCompanyUid, workerUid, monthly);
                    if (estPerShow is decimal appearance)
                        estPerShow = FigureheadSaveService.WageDemand(conn, null, date, playerCompanyUid, workerUid, appearance);
                }
                catch (Exception ex) when (ex is InvalidDataException or ArgumentException or InvalidOperationException)
                {
                    estMonthly = estPerShow = null;
                }
            }
            var playerCode = string.IsNullOrWhiteSpace(playerCompany.Initials)
                ? playerCompany.Name
                : playerCompany.Initials;

            var negotiation = NegotiationFeedback(w, currentContracts, unresolvedContracts.Length > 0,
                playerCompanyUid, playerCompany.HomeArea, activeAreas, date, relationships,
                attributeIds.GetValueOrDefault(workerUid) ?? new HashSet<int>(),
                playerUids.Contains(workerUid) || Bool(w, "User"));
            var visibleIds = attributes.TryGetValue(workerUid, out var visible)
                ? visible.Select(a => a.AttributeUID).ToHashSet() : new HashSet<int>();
            var usualAlignmentText = AlignmentPreference(visibleIds);
            var divisionCompetitionText = CompetitionPreference(w, primaryContract, isWrestler || isOccasional);
            var employerTenureText = BuildEmployerTenureLine(currentContracts, unresolvedContracts.Length > 0,
                jobsByWorker.GetValueOrDefault(workerUid) ?? [], companies, gameDate);

            var availabilityText = ResolveAvailabilityText(currentContracts, w, absences.GetValueOrDefault(workerUid), gameDate);
            var isActive = CreativeSaveReader.InBusiness(w, gameDate) && availabilityText == AvailableText;
            var employmentStatusText = BuildEmploymentSummary(currentContracts, unresolvedContracts, companies);
            var titlesAndPowerText = BuildTitlesAndPowerText(workerUid, titles, powerRows, companies);

            var portraitRaw = LoadWorkerPortrait(pictureFolder, Text(w, "Picture"))
                              ?? (primaryContract is not null ? LoadWorkerPortrait(pictureFolder, Text(primaryContract, "Picture")) : null);
            var portrait = GameplayArtwork.WorkerPortraitLayer(portraitRaw) ?? SkinAssets.NoPicture ?? SkinAssets.Placeholder;
            var backdrop = primaryFedUid > 0 ? GetCompanyBackdrop(primaryFedUid) : SkinAssets.NoBackdrop;

            var skillFields = WorkerSpecializedLayouts.SkillColumns
                .Where(f => skillRow is not null && skillRow.Table.Columns.Contains(f) && skillRow[f] != DBNull.Value)
                .Select(f => new OfficeRosterField(f, FormatRoundedNumeric(skillRow, f)))
                .ToArray();

            var popFields = WorkerSpecializedLayouts.PopularityRegions
                .Where(r => popRow is not null && popRow.Table.Columns.Contains(r.Column) && popRow[r.Column] != DBNull.Value)
                .Select(r => new OfficeRosterField(r.Region, FormatRoundedNumeric(popRow, r.Column)))
                .ToArray();

            var attrList = attributes.TryGetValue(workerUid, out var attrRows)
                ? attrRows.Select(d => d.Name).Distinct().ToArray()
                : [];

            var recentNews = news?
                .Where(n => n.FeaturedWorker?.WorkerUid == workerUid)
                .Select(n => n.Title)
                .ToArray() ?? [];

            items.Add(new GlobalWorkerItem(
                workerUid,
                name,
                shortName,
                headline,
                bio,
                roleText,
                buildText,
                styleText,
                experienceText,
                basedInText,
                personalityText,
                isFemale,
                isActive,
                isWrestler,
                isOccasional,
                isManager,
                isReferee,
                isPlayByPlay,
                isColour,
                isPersonality,
                isRoadAgent,
                regionFlags,
                $"Estimated cost to {playerCode}...",
                FormatEstimatedCost(estMonthly, ContractPay.Monthly),
                FormatEstimatedCost(estPerShow, ContractPay.PerAppearance),
                $"Negotiations with {playerCode}...",
                negotiation.Message,
                usualAlignmentText,
                divisionCompetitionText,
                employerTenureText,
                availabilityText,
                employmentStatusText,
                titlesAndPowerText,
                primaryContractUid,
                isEmployedByPlayer,
                skillFields,
                popFields,
                attrList,
                recentNews,
                portrait,
                backdrop)
            {
                IsNegotiationBlocked = negotiation.IsBlocked
            });
        }

        return new GlobalWorkersSnapshot(
            playerCompany.Name,
            playerCompany.Initials,
            items.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList());
    }

    internal static decimal? EstimateCost(DataRow? popularity, string area, ContractPay pay)
    {
        if (popularity is null || CreativeSaveReader.AreaAverage(popularity, area) is null) return null;
        return ContractSaveService.RegionalMarket(popularity, area, pay);
    }

    // Round presentation only: offers and persisted wages retain the exact market value.
    internal static string FormatEstimatedCost(decimal? amount, ContractPay pay)
    {
        var (increment, basis) = pay == ContractPay.Monthly ? (100m, "month") : (10m, "show");
        if (amount is not decimal value) return $"Estimate unavailable per {basis}";
        var rounded = Math.Round(value / increment, 0, MidpointRounding.AwayFromZero) * increment;
        return rounded.ToString("C0", CultureInfo.GetCultureInfo("en-US")) + " per " + basis;
    }

    private static int Employer(DataRow row) => FirstInt(row, "Employer", "FedUID", "CompanyUID");

    private static string CompanyCode(int uid, Dictionary<int, CompanyInfo> companies) =>
        companies.TryGetValue(uid, out var comp) ? (string.IsNullOrWhiteSpace(comp.Initials) ? comp.Name : comp.Initials)
            : $"Company #{uid}";

    internal static string AlignmentPreference(IReadOnlySet<int> ids)
    {
        var face = ids.Contains(139) || ids.Contains(140);
        var heel = ids.Contains(141) || ids.Contains(142);
        if (face && heel) return "Conflicting alignment preferences";
        if (ids.Contains(139)) return "Strongly prefers to work as a babyface";
        if (ids.Contains(142)) return "Strongly prefers to work as a heel";
        if (face) return "Better as a babyface";
        if (heel) return "Better as a heel";
        return "No stated alignment preference";
    }

    internal static string CompetitionPreference(DataRow worker, DataRow? contract, bool wrestles)
    {
        if (!wrestles) return "Does not compete in the ring";
        return FirstInt(worker, "CompetesAgainst") switch
        {
            1 => "Competes against any division",
            2 => "Competes in the men's division only",
            3 => "Competes in the women's division only",
            4 => "Primarily competes in the men's division",
            5 => "Primarily competes in the women's division",
            _ => FirstInt(contract, "CompetesIn") switch
            {
                1 => "Competes in the men's division",
                2 => "Competes in the women's division",
                3 => "Competes without division restrictions",
                _ => "Division preference not recorded"
            }
        };
    }

    private static ActiveContract? ReadTerms(DataRow row, DateOnly date) =>
        ContractSaveService.Display(row, date, "").Contract;

    internal static WorkerNegotiationFeedback NegotiationFeedback(DataRow worker, IReadOnlyList<DataRow> current,
        bool unresolved, int playerCompanyUid, string homeArea, IReadOnlySet<string> activeAreas,
        DateOnly date, IReadOnlyList<CompanyRelationship> relationships, HashSet<int> ids, bool isUser)
    {
        if (isUser) return new("Cannot negotiate with your own avatar", true);
        if (!CreativeSaveReader.InBusiness(worker, date.ToDateTime(TimeOnly.MinValue)))
            return new("Not currently active in the wrestling business", true);
        if (playerCompanyUid <= 0 || string.IsNullOrEmpty(homeArea) || !activeAreas.Contains(homeArea))
            return new("The company's home Game Area is unavailable", true);
        if (!CreativeSaveReader.Willing(worker, homeArea))
            return new($"Not willing to work in {homeArea}", true);
        if (unresolved) return new("Employment record requires review before negotiations", true);
        var terms = current.Select(r => ReadTerms(r, date)).ToArray();
        if (terms.Any(c => c is null)) return new("Contract terms require review before negotiations", true);
        var contracts = terms.OfType<ActiveContract>().ToArray();
        var own = contracts.FirstOrDefault(c => c.CompanyUid == playerCompanyUid);
        if (own is not null)
        {
            if (own.OnLoan || own.Developmental) return new("On an authorized talent assignment", true);
            if (!ContractRules.CanRenew(own, date)) return new("Already contracted; renewal opens in the final 30 days", true);
            var ownRow = current.First(r => Employer(r) == playerCompanyUid);
            return new(ContractNegotiationRules.Classification(ContractNegotiationRules.Interest(
                ContractSaveService.CurrentInterest(ownRow, ids))) + " for renewal", false);
        }
        if (contracts.Any(c => c.OnLoan || c.Developmental))
            return new("Currently on an authorized talent assignment", true);
        if (contracts.Any(c => !ContractRules.CanApproachRival(c, date)))
            return new("Under an exclusive written contract elsewhere", true);
        var recruitment = CompanyRelationshipRules.Recruitment(playerCompanyUid,
            contracts.Select(c => c.CompanyUid), relationships, renewal: false, authorizedTransfer: false,
            employer => contracts.Where(c => c.CompanyUid == employer).All(c => c.Terms.Kind == ContractKind.Handshake));
        if (!recruitment.Allowed) return new(recruitment.Reason ?? "New negotiations are currently restricted", true);
        // Reuse the implemented initial interest calculation; an external worker has no
        // current morale record with the player's company. Do not invent missing factors.
        var interest = ContractNegotiationRules.Classification(ContractNegotiationRules.Interest(
            ContractSaveService.CurrentInterest(null, ids)));
        if (contracts.Any(c => c.Terms.Exclusive) || recruitment.EmployersToLeave.Count > 0)
            return new(interest + "; current incompatible employment must end before signing", false);
        return new(interest, false);
    }

    private static string BuildEmployerTenureLine(IReadOnlyList<DataRow> contracts, bool unresolved,
        IReadOnlyList<DataRow> jobs, Dictionary<int, CompanyInfo> companies, DateTime gameDate)
    {
        if (contracts.Count == 0) return unresolved ? "Employment status unconfirmed" : "Currently a free agent";
        var lines = new List<string>();
        foreach (var employer in contracts.GroupBy(Employer))
        {
            var code = CompanyCode(employer.Key, companies);
            var begins = jobs.Where(j => Employer(j) == employer.Key &&
                    Date(j, "EmployedFrom") is DateTime start && start.Year >= 1900 && start <= gameDate &&
                    (Date(j, "EmployedUntil") is not DateTime end || end.Year < 1900 || end > gameDate))
                .Select(j => Date(j, "EmployedFrom")).Concat(employer.Select(c => Date(c, "ContractBegins")))
                .Where(d => d.HasValue && d.Value.Year >= 1900 && d.Value <= gameDate)
                .Min();
            int years = begins is DateTime startDate
                ? gameDate.Year - startDate.Year - (startDate.AddYears(gameDate.Year - startDate.Year) > gameDate ? 1 : 0) : 0;
            lines.Add(years > 0 ? $"Has spent {years} {(years == 1 ? "year" : "years")} with {code}" : $"Currently working for {code}");
        }
        return string.Join("\n", lines);
    }

    private static string BuildEmploymentSummary(IReadOnlyList<DataRow> contracts,
        IReadOnlyList<DataRow> unresolved, Dictionary<int, CompanyInfo> companies)
    {
        if (contracts.Count == 0 && unresolved.Count == 0) return "Currently unemployed (Free Agent).";
        var lines = new List<string>();
        foreach (var c in contracts)
        {
            var code = CompanyCode(Employer(c), companies);
            int kind = FirstInt(c, "ContractType"), term = FirstInt(c, "ExpiresIn");
            var type = kind == 1 ? "Written" : "Handshake";
            if (Bool(c, "Exclusive")) type = "Exclusive " + type;
            else if (kind == 1) type = "Nonexclusive Written";
            var expiry = term == -1 && kind == 2 ? "Ongoing"
                : Date(c, "ContractBegins")!.Value.AddMonths(term).ToString("dd MMM yyyy", CultureInfo.InvariantCulture);
            lines.Add($"Currently employed by {code} ({type}, {expiry})");
        }
        foreach (var c in unresolved)
            lines.Add($"Employment with {CompanyCode(Employer(c), companies)} requires review (unresolved contract dates or type).");
        return string.Join("\n", lines);
    }

    private static string BuildTitlesAndPowerText(
        int workerUid,
        IReadOnlyList<DataRow> titles,
        IReadOnlyList<DataRow> powerRows,
        Dictionary<int, CompanyInfo> companies)
    {
        var entries = new List<string>();

        foreach (var p in powerRows)
        {
            var fedUid = FirstInt(p, "FedUID", "CompanyUID");
            var code = companies.TryGetValue(fedUid, out var comp)
                ? (string.IsNullOrWhiteSpace(comp.Initials) ? comp.Name : comp.Initials)
                : $"Company #{fedUid}";
            if (FirstInt(p, "Owner") == workerUid)
                entries.Add($"Owner of {code}");
            if (FirstInt(p, "HeadBooker") == workerUid)
                entries.Add($"Head Booker of {code}");
        }

        foreach (var t in titles)
        {
            if (FirstInt(t, "Status") == 2) continue;
            if (FirstInt(t, "Holder1") == workerUid ||
                FirstInt(t, "Holder2") == workerUid ||
                FirstInt(t, "Holder3") == workerUid)
            {
                var titleName = Text(t, "TitleName");
                if (!string.IsNullOrWhiteSpace(titleName))
                    entries.Add($"Holds the {titleName}");
            }
        }

        return entries.Count > 0
            ? string.Join("\n", entries)
            : "Does not currently hold any titles or positions of power.";
    }

    private const string AvailableText = "Currently available to work (not injured or absent).";

    private static string ResolveAvailabilityText(IReadOnlyList<DataRow> contracts, DataRow worker,
        string? absence, DateTime gameDate)
    {
        if (Bool(worker, "Deceased") || Date(worker, "Death") is DateTime death && death.Year >= 1900 && death <= gameDate)
            return "Deceased.";
        if (Bool(worker, "LeftTheBusiness")) return "Has left the wrestling business.";
        if (Date(worker, "Debut") is DateTime debut && debut > gameDate) return "Has not debuted yet.";
        if (!CreativeSaveReader.InBusiness(worker, gameDate)) return "Not currently active in the wrestling business.";
        if (Bool(worker, "Injured") || contracts.Any(c => Bool(c, "Injured"))) return "Currently injured.";
        if (Bool(worker, "OnHiatus", "Hiatus") || contracts.Any(c => Bool(c, "OnHiatus", "Hiatus"))) return "Currently on hiatus.";
        if (contracts.Any(c => Bool(c, "Suspended"))) return "Currently suspended.";
        return absence ?? AvailableText;
    }

    private static Dictionary<int, string> ReadAbsences(OleDbConnection conn, HashSet<string> tables, DateTime date)
    {
        var result = new Dictionary<int, string>();
        // Runtime absence countdown takes precedence; starting records are used only where
        // the save has no runtime absence table and an explicit future expiry is recorded.
        if (tables.Contains("tblAway"))
        {
            foreach (var row in ReadTable(conn, "tblAway").Where(r => FirstInt(r, "DaysLeft") > 0))
                result[FirstInt(row, "WorkerUID")] = "Currently absent" +
                    (Text(row, "ReasonName", "Reason Name") is { Length: > 0 } reason ? $" ({reason})." : ".");
        }
        else
        {
            foreach (var table in new[] { "tblStartAway", "tblStartInjury" }.Where(tables.Contains))
                foreach (var row in ReadTable(conn, table).Where(r => Date(r, "ExpiryDate") is DateTime end && end.Date > date.Date))
                    result[FirstInt(row, "WorkerUID")] = table == "tblStartInjury" ? "Currently injured." : "Currently absent.";
        }
        return result;
    }

    private static HashSet<string> ReadActiveAreas(OleDbConnection conn, HashSet<string> tables)
    {
        if (!tables.Contains("tblGameAreaStatus")) return new(StringComparer.Ordinal);
        var activeIds = ReadTable(conn, "tblGameAreaStatus").Where(r => Bool(r, "ActiveArea"))
            .Select(r => FirstInt(r, "AreaUID")).ToHashSet();
        return NewGameService.GameAreas.Where(a => activeIds.Contains(a.AreaId))
            .Select(a => a.AreaId == 1 ? "United States" : a.Name).ToHashSet(StringComparer.Ordinal);
    }

    private static CompanyRelationship[] ReadRelationships(OleDbConnection conn, HashSet<string> tables) =>
        !tables.Contains("tblCompanyRelationship") ? [] : ReadTable(conn, "tblCompanyRelationship")
            .Select(r => new CompanyRelationship(FirstInt(r, "UID"), Text(r, "RecordName"),
                FirstInt(r, "FedUID1"), FirstInt(r, "FedUID2"),
                Company1DeclaredWar: Bool(r, "Company1DeclaredWar"),
                Company2DeclaredWar: Bool(r, "Company2DeclaredWar"),
                NoStealing: Bool(r, "NoStealing"))).Where(r => r.Company1 > 0 && r.Company2 > 0).ToArray();

    private static Dictionary<int, CompanyInfo> ReadCompanies(OleDbConnection conn, HashSet<string> tables)
    {
        var dict = new Dictionary<int, CompanyInfo>();
        var table = FirstTable(tables, "tblCompany", "tblFed", "tblCompanies", "tblPromotion");
        if (table is null) return dict;

        foreach (var row in ReadTable(conn, table))
        {
            var uid = FirstInt(row, "FedUID", "UID", "CompanyUID", "ID");
            if (uid <= 0 || dict.ContainsKey(uid)) continue;
            var name = Text(row, "Name", "FedName", "CompanyName");
            var initials = Text(row, "Initials");
            if (string.IsNullOrWhiteSpace(initials) && !string.IsNullOrWhiteSpace(name))
                initials = ResolveInitials(name);
            var logo = Text(row, "Logo", "Picture");
            dict[uid] = new CompanyInfo(uid, name, initials, logo,
                CreativeSaveReader.HomeArea(FirstInt(row, "Based_In")), FirstInt(row, "TheFace"));
        }

        return dict;
    }

    private static string ResolveInitials(string name)
    {
        var parts = name.Split([' ', '-', '_'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 1)
            return parts[0].Length <= 5 ? parts[0].ToUpperInvariant() : parts[0];
        return string.Concat(parts.Select(p => char.ToUpperInvariant(p[0])));
    }

    private static int? ResolveAge(DataRow? w, DateTime gameDate)
    {
        var dob = Date(w, "Born", "BirthDate", "DateOfBirth", "DOB");
        if (dob.HasValue && dob.Value <= gameDate)
        {
            var age = gameDate.Year - dob.Value.Year - (dob.Value.Date > gameDate.AddYears(-(gameDate.Year - dob.Value.Year)).Date ? 1 : 0);
            if (age is >= 12 and <= 100) return age;
        }
        var raw = FirstInt(w, "Age");
        return raw is >= 12 and <= 100 ? raw : null;
    }

    private static int? ResolveExperienceYears(DataRow? w, DateTime gameDate)
    {
        var debut = Date(w, "Debut");
        if (debut.HasValue && debut.Value <= gameDate)
            return Math.Max(0, gameDate.Year - debut.Value.Year - (debut.Value.Date > gameDate.AddYears(-(gameDate.Year - debut.Value.Year)).Date ? 1 : 0));
        var debutYear = FirstInt(w, "DebutYear");
        if (debutYear is >= 1950 and <= 2035)
            return Math.Max(0, gameDate.Year - debutYear);
        return null;
    }

    private static Dictionary<int, AttributeDefinition[]> ReadVisibleAttributes(IReadOnlyList<DataRow> rows)
    {
        return rows
            .Where(r => !Bool(r, "Hidden"))
            .GroupBy(r => FirstInt(r, "WorkerUID"))
            .Where(g => g.Key > 0)
            .ToDictionary(g => g.Key, g => g
                .Select(r => WorkerAttributeRegistry.Definitions.TryGetValue(FirstInt(r, "Attribute"), out var def) ? def : null)
                .OfType<AttributeDefinition>()
                .ToArray());
    }

    private static string VisiblePersonality(IReadOnlyDictionary<int, AttributeDefinition[]> attributes, int uid)
    {
        if (!attributes.TryGetValue(uid, out var defs)) return string.Empty;
        var primary = defs.Where(d => d.Primary).Distinct().ToArray();
        return primary.Length > 0 ? string.Join(" / ", primary.Select(p => p.Name)) : string.Empty;
    }

    private static Dictionary<int, DataRow> WorkerRows(OleDbConnection conn, HashSet<string> tables, string table) =>
        tables.Contains(table)
            ? ReadTable(conn, table)
                .GroupBy(r => FirstInt(r, "WorkerUID"))
                .Where(g => g.Key > 0)
                .ToDictionary(g => g.Key, g => g.First())
            : new();

    private static string Coded(DataRow? row, string field, IReadOnlyList<WorkerOption> options)
    {
        var raw = Text(row, field);
        if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var num))
        {
            var code = (int)Math.Round(num);
            return options.FirstOrDefault(o => o.Code == code)?.Label ?? raw;
        }
        return raw;
    }

    private static string FormatRoundedNumeric(DataRow? row, string col)
    {
        if (row is null || !row.Table.Columns.Contains(col)) return "0";
        var raw = row[col];
        if (raw is null || raw == DBNull.Value) return "0";
        if (double.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
            return ((int)Math.Round(d)).ToString(CultureInfo.InvariantCulture);
        return Convert.ToString(raw, CultureInfo.InvariantCulture)?.Trim() ?? "0";
    }

    private static ImageSource? LoadWorkerPortrait(string? pictureFolder, string? pictureName)
    {
        if (string.IsNullOrWhiteSpace(pictureName)) return null;
        var fileName = Path.GetFileName(pictureName);
        var candidates = new List<string?>();

        if (!string.IsNullOrWhiteSpace(pictureFolder))
        {
            candidates.Add(AvatarSelectionService.ResolveWorkerPicturePath(fileName, pictureFolder));
            candidates.Add(Path.Combine(GamePaths.Pictures, pictureFolder, "People", fileName));
            candidates.Add(Path.Combine(GamePaths.Pictures, pictureFolder, "Workers", fileName));
            candidates.Add(Path.Combine(GamePaths.Pictures, pictureFolder, fileName));
            candidates.Add(Path.Combine(pictureFolder, "People", fileName));
            candidates.Add(Path.Combine(pictureFolder, "Workers", fileName));
            candidates.Add(Path.Combine(pictureFolder, fileName));
        }

        candidates.Add(Path.Combine(GamePaths.Pictures, "People", fileName));
        candidates.Add(Path.Combine(GamePaths.Pictures, "Workers", fileName));
        candidates.Add(Path.Combine(GamePaths.Pictures, fileName));

        foreach (var basePath in candidates)
        {
            if (string.IsNullOrWhiteSpace(basePath)) continue;
            foreach (var path in WithImageExtensions(basePath))
            {
                if (!File.Exists(path)) continue;
                try
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.UriSource = new Uri(path, UriKind.Absolute);
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }
                catch { }
            }
        }
        return null;
    }

    private static IEnumerable<string> WithImageExtensions(string path)
    {
        if (Path.HasExtension(path))
        {
            yield return path;
            yield break;
        }
        yield return path + ".png";
        yield return path + ".jpg";
        yield return path + ".jpeg";
        yield return path + ".gif";
    }

    private static HashSet<string> GetTables(OleDbConnection conn)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var schema = conn.GetOleDbSchemaTable(OleDbSchemaGuid.Tables, [null, null, null, "TABLE"]);
        if (schema is null) return set;
        foreach (DataRow row in schema.Rows)
        {
            var name = Convert.ToString(row["TABLE_NAME"], CultureInfo.InvariantCulture);
            if (!string.IsNullOrWhiteSpace(name)) set.Add(name);
        }
        return set;
    }

    private static string? FirstTable(HashSet<string> tables, params string[] candidates) =>
        candidates.Select(c => tables.FirstOrDefault(t => t.Equals(c, StringComparison.OrdinalIgnoreCase))).FirstOrDefault(t => t is not null);

    private static List<DataRow> ReadTable(OleDbConnection conn, string tableName)
    {
        var dt = new DataTable();
        using var adapter = new OleDbDataAdapter($"SELECT * FROM [{tableName}]", conn);
        adapter.Fill(dt);
        return dt.Rows.Cast<DataRow>().ToList();
    }

    private static string Text(DataRow? row, params string[] cols)
    {
        if (row is null) return string.Empty;
        foreach (var col in cols)
        {
            if (!row.Table.Columns.Contains(col)) continue;
            var val = row[col];
            if (val is null || val == DBNull.Value) continue;
            var s = Convert.ToString(val, CultureInfo.InvariantCulture)?.Trim();
            if (!string.IsNullOrWhiteSpace(s)) return s;
        }
        return string.Empty;
    }

    private static int FirstInt(DataRow? row, params string[] cols)
    {
        if (row is null) return 0;
        foreach (var col in cols)
        {
            if (!row.Table.Columns.Contains(col)) continue;
            var val = row[col];
            if (val is null || val == DBNull.Value) continue;
            if (double.TryParse(Convert.ToString(val, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
                return (int)Math.Round(d);
        }
        return 0;
    }

    private static bool Bool(DataRow? row, params string[] cols)
    {
        if (row is null) return false;
        foreach (var col in cols)
        {
            if (!row.Table.Columns.Contains(col)) continue;
            var val = row[col];
            if (val is null || val == DBNull.Value) continue;
            if (val is bool b) return b;
            var s = Convert.ToString(val, CultureInfo.InvariantCulture)?.Trim();
            if (bool.TryParse(s, out var parsed)) return parsed;
            if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var num)) return Math.Abs(num) > 0.0001;
        }
        return false;
    }

    private static DateTime? Date(DataRow? row, params string[] cols)
    {
        if (row is null) return null;
        foreach (var col in cols)
        {
            if (!row.Table.Columns.Contains(col)) continue;
            var val = row[col];
            if (val is null || val == DBNull.Value) continue;
            if (val is DateTime dt) return dt;
            if (DateTime.TryParse(Convert.ToString(val, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                return parsed;
        }
        return null;
    }
}