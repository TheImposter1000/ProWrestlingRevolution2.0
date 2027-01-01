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
    ImageSource? Backdrop);

public sealed record GlobalWorkersSnapshot(
    string PlayerCompanyName,
    string PlayerCompanyInitials,
    IReadOnlyList<GlobalWorkerItem> Workers);

public static class GlobalWorkersService
{
    private sealed record CompanyInfo(int Uid, string Name, string Initials, string LogoFileName);

    public static GlobalWorkersSnapshot LoadAllWorkers(
        string? databasePath,
        int playerCompanyUid,
        string? pictureFolder,
        IReadOnlyList<InsiderStory>? news = null)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            return new GlobalWorkersSnapshot("Company", "PWR", []);

        using var conn = Open(databasePath);
        var tables = GetTables(conn);
        var gameDate = ResolveGameDate(conn, tables);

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
        var attributes = ReadVisibleAttributes(conn, tables);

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

            var primaryContract = workerContracts.FirstOrDefault(c => FirstInt(c, "Employer", "FedUID", "CompanyUID") == playerCompanyUid)
                                  ?? workerContracts.FirstOrDefault();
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
                new("USA", SkinAssets.FlagUSA, Bool(w, "USA")),
                new("Canada", SkinAssets.FlagCanada, Bool(w, "Canada")),
                new("Mexico", SkinAssets.FlagMexico, Bool(w, "Mexico")),
                new("British Isles", SkinAssets.FlagBritishIsles, Bool(w, "UK", "BritishIsles")),
                new("Japan", SkinAssets.FlagJapan, Bool(w, "Japan")),
                new("Europe", SkinAssets.FlagEurope, Bool(w, "Europe")),
                new("Oceania", SkinAssets.FlagOceania, Bool(w, "OZ", "Oceania")),
                new("India", SkinAssets.FlagIndia, Bool(w, "India")),
                new("South America", SkinAssets.FlagSouthAmerica, Bool(w, "SouthAmerica")),
                new("Africa", SkinAssets.FlagAfrica, Bool(w, "Africa")),
                new("Continental Asia", SkinAssets.FlagContinentalAsia, Bool(w, "ContinentalAsia"))
            };

            var avgPop = AveragePop(popRow);
            var estMonthly = EstimateMonthlyCost(avgPop);
            var estPerShow = EstimatePerShowCost(avgPop);
            var playerCode = string.IsNullOrWhiteSpace(playerCompany.Initials)
                ? playerCompany.Name
                : playerCompany.Initials;

            var isExclusiveElsewhere = workerContracts.Any(c =>
                FirstInt(c, "Employer", "FedUID", "CompanyUID") != playerCompanyUid && Bool(c, "Exclusive"));
            var willingnessText = isEmployedByPlayer
                ? $"Already contracted to {playerCode}"
                : isExclusiveElsewhere
                    ? "Under an exclusive contract elsewhere"
                    : "Willing to negotiate";

            var alignmentLabel = primaryContract is not null
                ? Coded(primaryContract, "Alignment", DatabaseClassificationCatalog.ContractAlignment)
                : string.Empty;
            var usualAlignmentText = alignmentLabel.Equals("Heel", StringComparison.OrdinalIgnoreCase)
                ? "Usually a heel"
                : alignmentLabel.Equals("Face", StringComparison.OrdinalIgnoreCase)
                    ? "Usually a babyface"
                    : "Comfortable as face or heel";

            var divisionCompetitionText = isFemale
                ? "Competes in the women's division"
                : "Competes in the men's division";

            var employerTenureText = BuildEmployerTenureLine(workerContracts, companies);

            var isActive = !Bool(w, "Injured") && !Bool(w, "OnHiatus", "Hiatus") &&
                           !(primaryContract is not null && Bool(primaryContract, "Inactive", "OnHiatus", "Injured"));
            var availabilityText = ResolveAvailabilityText(primaryContract, w);
            var employmentStatusText = BuildEmploymentSummary(workerContracts, companies, gameDate);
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
                $"${estMonthly:N0} per month",
                $"${estPerShow:N0} per show",
                $"Negotiations with {playerCode}...",
                willingnessText,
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
                backdrop));
        }

        return new GlobalWorkersSnapshot(
            playerCompany.Name,
            playerCompany.Initials,
            items.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList());
    }

    private static int EstimateMonthlyCost(int avgPop)
    {
        var raw = 400 + (avgPop * avgPop * 2.5);
        return Math.Max(300, (int)(Math.Round(raw / 100.0) * 100));
    }

    private static int EstimatePerShowCost(int avgPop)
    {
        var raw = 20 + (avgPop * avgPop * 0.14);
        return Math.Max(20, (int)(Math.Round(raw / 10.0) * 10));
    }

    private static string BuildEmployerTenureLine(IReadOnlyList<DataRow> contracts, Dictionary<int, CompanyInfo> companies)
    {
        if (contracts.Count == 0) return "Currently a free agent";
        var fedUid = FirstInt(contracts[0], "Employer", "FedUID", "CompanyUID");
        var code = companies.TryGetValue(fedUid, out var comp)
            ? (string.IsNullOrWhiteSpace(comp.Initials) ? comp.Name : comp.Initials)
            : $"Company #{fedUid}";
        return contracts.Count == 1
            ? $"Currently working for {code}"
            : $"Currently working for {contracts.Count} companies (led by {code})";
    }

    private static string BuildEmploymentSummary(
        IReadOnlyList<DataRow> contracts,
        Dictionary<int, CompanyInfo> companies,
        DateTime gameDate)
    {
        if (contracts.Count == 0)
            return "Currently unemployed (Free Agent).";

        var lines = new List<string>(contracts.Count);
        foreach (var c in contracts)
        {
            var fedUid = FirstInt(c, "Employer", "FedUID", "CompanyUID");
            var compName = companies.TryGetValue(fedUid, out var comp)
                ? (string.IsNullOrWhiteSpace(comp.Initials) ? comp.Name : comp.Initials)
                : $"Company #{fedUid}";
            var display = ContractSaveService.Display(c, DateOnly.FromDateTime(gameDate), compName);
            var typeLabel = !string.IsNullOrWhiteSpace(display.Type) && !display.Type.Equals("Unavailable", StringComparison.OrdinalIgnoreCase)
                ? display.Type
                : (Bool(c, "Exclusive") ? "Written" : "Handshake");
            var expiryLabel = !string.IsNullOrWhiteSpace(display.Expires) && !display.Expires.Equals("Unavailable", StringComparison.OrdinalIgnoreCase)
                ? display.Expires
                : "Ongoing";
            lines.Add($"Currently employed by {compName} ({typeLabel}, {expiryLabel})");
        }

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

    private static string ResolveAvailabilityText(DataRow? contractRow, DataRow workerRow)
    {
        if (Bool(contractRow, "Injured") || Bool(workerRow, "Injured")) return "Currently injured.";
        if (Bool(contractRow, "OnHiatus", "Hiatus") || Bool(workerRow, "OnHiatus", "Hiatus")) return "Currently on hiatus.";
        if (Bool(contractRow, "Suspended")) return "Currently suspended.";
        return "Currently available to work (not injured or absent).";
    }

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
            dict[uid] = new CompanyInfo(uid, name, initials, logo);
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

    private static DateTime ResolveGameDate(OleDbConnection conn, HashSet<string> tables)
    {
        try
        {
            return SaveDatabase.RequireGameDate(conn);
        }
        catch
        {
            var table = FirstTable(tables, "tblInfo", "tblDatabaseInfo", "tblDatabaseDetails", "tblSaveInfo", "tblWorld");
            if (table is not null)
            {
                var first = ReadTable(conn, table).FirstOrDefault();
                var dt = Date(first, "CurrentGameDate", "GameStartDate", "CurrentDate", "GameDate", "Date", "StartDate");
                if (dt.HasValue) return dt.Value;
            }
            return DateTime.Today;
        }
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

    private static Dictionary<int, AttributeDefinition[]> ReadVisibleAttributes(OleDbConnection conn, HashSet<string> tables)
    {
        var table = FirstTable(tables, "tblAttribute", "tblAttributes");
        if (table is null) return new();
        return ReadTable(conn, table)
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

    private static int AveragePop(DataRow? popRow)
    {
        if (popRow is null) return 0;
        var values = new List<double>();
        foreach (var col in WorkerSpecializedLayouts.PopularityColumns)
        {
            if (!popRow.Table.Columns.Contains(col) || popRow[col] == DBNull.Value) continue;
            if (double.TryParse(Convert.ToString(popRow[col], CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
                values.Add(d);
        }
        return values.Count == 0 ? 0 : (int)Math.Round(values.Average());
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

    private static OleDbConnection Open(string databasePath)
    {
        var conn = new OleDbConnection($"Provider=Microsoft.ACE.OLEDB.12.0;Data Source={databasePath};Persist Security Info=False;");
        conn.Open();
        return conn;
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