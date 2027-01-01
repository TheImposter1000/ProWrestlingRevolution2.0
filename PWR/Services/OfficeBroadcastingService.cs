using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PWR.Editor;

namespace PWR.Services;

// =============================================================================
// 1. COMMENTARY MODELS
// =============================================================================

public sealed record CommentaryWorkerOption(
    int WorkerUid,
    string Name,
    int PlayByPlay,
    int Colour,
    bool IsCommentatorRole,
    ImageSource? Portrait,
    string ProfileSummary)
{
    public bool IsNone => WorkerUid <= 0;
    public override string ToString() => Name;
}

public sealed record CommentaryAssignment(
    string TargetKey,
    string TargetLabel,
    int Slot1Uid,
    int Slot2Uid,
    int Slot3Uid,
    int ExperienceScore)
{
    public override string ToString() => TargetLabel;
}

public sealed record CommentaryChemistryLink(
    int Worker1Uid,
    int Worker2Uid,
    string Level,
    string Note);

public sealed record CommentaryExperienceLink(
    int Worker1Uid,
    int Worker2Uid,
    int LevelCode,
    string LevelLabel);

public sealed record CommentarySnapshot(
    string CompanyName,
    string CompanyInitials,
    IReadOnlyList<CommentaryAssignment> Targets,
    IReadOnlyList<CommentaryWorkerOption> RosterWorkers,
    IReadOnlyList<CommentaryChemistryLink> ChemistryLinks,
    IReadOnlyList<CommentaryExperienceLink> ExperienceLinks);

// =============================================================================
// 2. BROADCASTING & COVERAGE MODELS
// =============================================================================

public sealed record RegionCoverageEntry(
    string Area,
    string ColumnName,
    string RegionName,
    int SizeCode,
    string SizeLabel)
{
    public bool HasCoverage => SizeCode > 0;
}

public sealed record BroadcasterInfo(
    int BroadcasterUid,
    string Name,
    string BroadcasterType,
    string MethodCategory,
    string TypeCategory,
    string Style,
    string WrestlingStance,
    string RiskLevel,
    string FoundedText,
    string PictureFile,
    ImageSource? Logo,
    int MinPrestige,
    int MinSizeCode,
    int MinQuality,
    int DefaultRevenueShare,
    IReadOnlyList<RegionCoverageEntry> RegionCoverage,
    string BasedInArea = "Any / Worldwide",
    int MinPopularity = 0,
    int MinPopRegions = 1,
    string MinProductionLabel = "Professional",
    string MinBroadcastQualityLabel = "In House",
    string Description = "")
{
    public string HeaderSubtitle => BuildSubtitle();

    private string BuildSubtitle()
    {
        if (string.IsNullOrWhiteSpace(BroadcasterType))
            return Name;
        var lower = BroadcasterType.Trim().ToLowerInvariant();
        var article = lower.Length > 0 && "aeiou".Contains(lower[0]) ? "an" : "a";
        var suffix = lower.EndsWith("service", StringComparison.OrdinalIgnoreCase)
            || lower.EndsWith("network", StringComparison.OrdinalIgnoreCase)
            || lower.EndsWith("channel", StringComparison.OrdinalIgnoreCase)
            ? lower
            : $"{lower} service";
        return $"{Name}, {article} {suffix}";
    }
}

public sealed record BroadcastDealRecord(
    int DealUid,
    int BroadcasterUid,
    string BroadcasterName,
    bool IsForEvents,
    int ShowUid,
    string ShowName,
    string TimeSlot,
    string ExpiryDateText,
    string EpisodeLimitText,
    int MinQuality,
    int RevenueSharePercent,
    bool RetainsOwnPlatformRights,
    BroadcasterInfo Broadcaster,
    string Purpose = "Default");

public sealed record CompanyShowOption(
    int ShowUid,
    string Name,
    bool IsEvent);

public sealed record BroadcasterPublicDeal(
    int BroadcasterUid,
    bool IsForEvents,
    string DisplayName);

public sealed record BroadcastingSnapshot(
    string CompanyName,
    string CompanyInitials,
    int CompanyPrestige,
    int CompanySizeCode,
    DateTime GameDate,
    IReadOnlyList<BroadcastDealRecord> CurrentDeals,
    IReadOnlyList<BroadcasterInfo> AllBroadcasters,
    IReadOnlyList<CompanyShowOption> CompanyShows,
    ImageSource? CompanyLogo = null,
    string CompanyArea = "United States",
    int CompanyMaxPop = 60,
    string CompanyProductionLabel = "Professional",
    string CompanyBroadcastQualityLabel = "In House",
    IReadOnlyList<BroadcasterPublicDeal>? AllPublicDeals = null);

// =============================================================================
// 3. SERVICE IMPLEMENTATION
// =============================================================================

public sealed record BroadcastCoverageRegionDef(string Area, string ColumnName, string DisplayName);

public static class OfficeBroadcastingService
{
    public static readonly IReadOnlyList<BroadcastCoverageRegionDef> AllCoverageRegions =
    [
        // United States (11)
        new("United States", "CoverageGreatLakes", "Great Lakes"),
        new("United States", "CoverageMidAtlantic", "Mid Atlantic"),
        new("United States", "CoverageMidSouth", "Mid South"),
        new("United States", "CoverageMidWest", "Mid West"),
        new("United States", "CoverageNewEngland", "New England"),
        new("United States", "CoverageNorthWest", "North West"),
        new("United States", "CoverageSouthEast", "South East"),
        new("United States", "CoverageSouthWest", "South West"),
        new("United States", "CoverageTriState", "Tri State"),
        new("United States", "CoveragePuertoRico", "Puerto Rico"),
        new("United States", "CoverageHawaii", "Hawaii"),

        // Canada (7)
        new("Canada", "CoverageAlberta", "Alberta"),
        new("Canada", "CoverageBritishColumbia", "British Columbia"),
        new("Canada", "CoverageManitoba", "Manitoba"),
        new("Canada", "CoverageOntario", "Ontario"),
        new("Canada", "CoverageQuebec", "Quebec"),
        new("Canada", "CoverageSaskatchewan", "Saskatchewan"),
        new("Canada", "CoverageTheMaritimes", "The Maritimes"),

        // Mexico (6)
        new("Mexico", "CoverageCentro", "Centro"),
        new("Mexico", "CoverageNoreste", "Noreste"),
        new("Mexico", "CoverageNoroccidente", "Noroccidente"),
        new("Mexico", "CoverageOccidente", "Occidente"),
        new("Mexico", "CoverageSur", "Sur"),
        new("Mexico", "CoverageSureste", "Sureste"),

        // British Isles (6)
        new("British Isles", "CoverageMidlands", "Midlands"),
        new("British Isles", "CoverageNorthernEngland", "Northern England"),
        new("British Isles", "CoverageSouthernEngland", "Southern England"),
        new("British Isles", "CoverageIreland", "Ireland"),
        new("British Isles", "CoverageScotland", "Scotland"),
        new("British Isles", "CoverageWales", "Wales"),

        // Europe (8)
        new("Europe", "CoverageCentralEurope", "Central Europe"),
        new("Europe", "CoverageEasternEurope", "Eastern Europe"),
        new("Europe", "CoverageEasternCentralEurope", "Eastern-Central Europe"),
        new("Europe", "CoverageIberia", "Iberia"),
        new("Europe", "CoverageNorthernEurope", "Northern Europe"),
        new("Europe", "CoverageSouthernEurope", "Southern Europe"),
        new("Europe", "CoverageSouthernMediterranean", "Southern Mediterranean"),
        new("Europe", "CoverageWesternEurope", "Western Europe"),

        // Japan (8)
        new("Japan", "CoverageChubu", "Chubu"),
        new("Japan", "CoverageChugoku", "Chugoku"),
        new("Japan", "CoverageHokkaido", "Hokkaido"),
        new("Japan", "CoverageKansai", "Kansai"),
        new("Japan", "CoverageKanto", "Kanto"),
        new("Japan", "CoverageKyushu", "Kyushu"),
        new("Japan", "CoverageShikoku", "Shikoku"),
        new("Japan", "CoverageTohoku", "Tohoku"),

        // India (4)
        new("India", "CoverageEasternIndia", "Eastern India"),
        new("India", "CoverageNorthernIndia", "Northern India"),
        new("India", "CoverageSouthernIndia", "Southern India"),
        new("India", "CoverageWesternIndia", "Western India"),

        // Oceania (7)
        new("Oceania", "CoverageNewSouthWales", "New South Wales"),
        new("Oceania", "CoverageNewZealand", "New Zealand"),
        new("Oceania", "CoverageQueensland", "Queensland"),
        new("Oceania", "CoverageSouthAustralia", "South Australia"),
        new("Oceania", "CoverageTasmania", "Tasmania"),
        new("Oceania", "CoverageVictoria", "Victoria"),
        new("Oceania", "CoverageWesternAustralia", "Western Australia"),

        // South America (5)
        new("South America", "CoverageNorthernSouthAmerica", "Northern South America"),
        new("South America", "CoverageAndeanRegion", "Andean Region"),
        new("South America", "CoverageBrazil", "Brazil"),
        new("South America", "CoverageSouthernCone", "Southern Cone"),
        new("South America", "CoverageOtherSouthAmerica", "Other South America"),

        // Africa (5)
        new("Africa", "CoverageNorthAfrica", "North Africa"),
        new("Africa", "CoverageWestAfrica", "West Africa"),
        new("Africa", "CoverageCentralAfrica", "Central Africa"),
        new("Africa", "CoverageEastAfrica", "East Africa"),
        new("Africa", "CoverageSouthernAfrica", "Southern Africa"),

        // Continental Asia (5)
        new("Continental Asia", "CoverageChina", "China"),
        new("Continental Asia", "CoverageKorea", "Korea"),
        new("Continental Asia", "CoverageSoutheastAsia", "Southeast Asia"),
        new("Continental Asia", "CoverageCentralAsia", "Central Asia"),
        new("Continental Asia", "CoverageWesternAsia", "Western Asia")
    ];
    // -------------------------------------------------------------------------
    // COMMENTARY
    // -------------------------------------------------------------------------

    public static CommentarySnapshot LoadCommentary(string? databasePath, int companyUid, string? pictureFolder)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            return new CommentarySnapshot("Company", "CO", [new("EVENTS", "Events", 0, 0, 0, 80)], [], [], []);

        using var conn = Open(databasePath);
        var tables = GetTables(conn);
        var company = ReadCompanyMeta(conn, tables, companyUid);
        var companyBackdrop = LoadCompanyBackdrop(pictureFolder, company.Initials, company.LogoFileName);
        var workers = ReadWorkerLookup(conn, tables);
        var contracts = ReadCompanyContracts(conn, tables, companyUid);
        var skills = ReadWorkerRows(conn, tables, "tblWorkerSkills");

        var roster = new List<CommentaryWorkerOption>();
        foreach (var c in contracts)
        {
            var uid = FirstInt(c, "Employee", "WorkerUID", "Worker_UID", "Worker");
            if (uid <= 0) continue;
            workers.TryGetValue(uid, out var w);
            var name = Text(c, "Name") is { Length: > 0 } cn ? cn : Text(w, "Name");
            if (string.IsNullOrWhiteSpace(name)) continue;

            skills.TryGetValue(uid, out var sk);
            var pbp = Math.Clamp(FirstRoundedInt(sk, "Announcing", "PlayByPlay", "Play_By_Play", "Announcer"), 0, 100);
            var colour = Math.Clamp(FirstRoundedInt(sk, "ColorCommentary", "ColourCommentary", "Colour", "Colour_Commentary", "Color", "Microphone"), 0, 100);
            var isCommentator = Bool(c, "PlayByPlay", "ColourCommentator", "Announcer", "Colour");

            var picFile = Text(c, "Picture") is { Length: > 0 } cp ? cp : Text(w, "Picture");
            var portrait = LoadWorkerPortrait(pictureFolder, picFile, companyBackdrop);
            var alignment = Text(c, "Alignment");
            var push = Text(c, "Push");
            var summary =
                $"{name}\n" +
                $"Play By Play: {pbp}   |   Colour: {colour}\n" +
                $"Commentator Role: {(isCommentator ? "Yes" : "No")}" +
                (string.IsNullOrWhiteSpace(alignment) ? "" : $"\nAlignment: {alignment}") +
                (string.IsNullOrWhiteSpace(push) ? "" : $"\nPush: {push}");

            roster.Add(new CommentaryWorkerOption(uid, name, pbp, colour, isCommentator, portrait, summary));
        }

        roster = roster
            .GroupBy(r => r.WorkerUid)
            .Select(g => g.First())
            .OrderByDescending(r => r.IsCommentatorRole)
            .ThenByDescending(r => Math.Max(r.PlayByPlay, r.Colour))
            .ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Build target list: Events + each company TV Show
        var saved = ReadSavedCommentaryTeams(conn, tables, companyUid);
        var targets = new List<CommentaryAssignment>();

        // Default fallback announcers: best PBP + best Colour on roster
        var defaultPbp = roster.Where(r => r.IsCommentatorRole).OrderByDescending(r => r.PlayByPlay).FirstOrDefault()?.WorkerUid ?? 0;
        var defaultColour = roster.Where(r => r.IsCommentatorRole && r.WorkerUid != defaultPbp).OrderByDescending(r => r.Colour).FirstOrDefault()?.WorkerUid ?? 0;

        void AddTarget(string key, string label, int fallback1, int fallback2, int fallback3)
        {
            if (saved.TryGetValue(key, out var rec))
            {
                targets.Add(new CommentaryAssignment(key, label, rec.Slot1, rec.Slot2, rec.Slot3, rec.Exp));
            }
            else
            {
                targets.Add(new CommentaryAssignment(key, label, fallback1, fallback2, fallback3, fallback1 > 0 && fallback2 > 0 ? 75 : 40));
            }
        }

        AddTarget("EVENTS", "Events", defaultPbp, defaultColour, 0);

        var tvTable = FirstTable(tables, "tblTVShow", "tblTVShows", "tblCompanyTVShow", "tblTV");
        if (tvTable is not null)
        {
            foreach (var row in ReadTable(conn, tvTable))
            {
                var fed = FirstInt(row, "FedUID", "CompanyUID", "Fed_UID", "Company_UID", "PromotionUID");
                if (fed > 0 && fed != companyUid) continue;
                var showUid = FirstInt(row, "UID", "TVShowUID", "ShowUID", "ID");
                var showName = Text(row, "Name", "ShowName", "TVShowName");
                if (string.IsNullOrWhiteSpace(showName)) continue;
                var a1 = FirstInt(row, "Announcer1", "Commentator1", "PlayByPlayUID");
                var a2 = FirstInt(row, "Announcer2", "Commentator2", "Colour1UID");
                var a3 = FirstInt(row, "Announcer3", "Commentator3", "Colour2UID");
                AddTarget($"TV:{showUid}", showName, a1 > 0 ? a1 : defaultPbp, a2 > 0 ? a2 : defaultColour, a3);
            }
        }

        var chemistry = ReadCommentaryChemistry(conn, tables);
        var experience = ReadCommentaryExperience(conn, tables);
        return new CommentarySnapshot(company.Name, company.Initials, targets, roster, chemistry, experience);
    }

    public static void SaveCommentary(string? databasePath, int companyUid, CommentaryAssignment assignment)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            return;

        using var conn = Open(databasePath);
        EnsureCommentaryTable(conn);

        using (var del = conn.CreateCommand())
        {
            del.CommandText = "DELETE FROM [tblOfficeCommentaryTeam] WHERE [CompanyUID] = ? AND [TargetKey] = ?";
            del.Parameters.AddWithValue("@c", companyUid);
            del.Parameters.AddWithValue("@k", assignment.TargetKey);
            del.ExecuteNonQuery();
        }

        using (var ins = conn.CreateCommand())
        {
            ins.CommandText =
                "INSERT INTO [tblOfficeCommentaryTeam] ([CompanyUID], [TargetKey], [TargetLabel], [Slot1UID], [Slot2UID], [Slot3UID], [Experience]) " +
                "VALUES (?, ?, ?, ?, ?, ?, ?)";
            ins.Parameters.AddWithValue("@c", companyUid);
            ins.Parameters.AddWithValue("@k", assignment.TargetKey);
            ins.Parameters.AddWithValue("@l", assignment.TargetLabel);
            ins.Parameters.AddWithValue("@s1", assignment.Slot1Uid);
            ins.Parameters.AddWithValue("@s2", assignment.Slot2Uid);
            ins.Parameters.AddWithValue("@s3", assignment.Slot3Uid);
            ins.Parameters.AddWithValue("@e", assignment.ExperienceScore);
            ins.ExecuteNonQuery();
        }
    }

    private static void EnsureCommentaryTable(OleDbConnection conn)
    {
        var tables = GetTables(conn);
        if (tables.Contains("tblOfficeCommentaryTeam")) return;
        using var cmd = conn.CreateCommand();
        cmd.CommandText =
            "CREATE TABLE [tblOfficeCommentaryTeam] (" +
            "[UID] AUTOINCREMENT PRIMARY KEY, " +
            "[CompanyUID] INTEGER, " +
            "[TargetKey] TEXT(80), " +
            "[TargetLabel] TEXT(120), " +
            "[Slot1UID] INTEGER, " +
            "[Slot2UID] INTEGER, " +
            "[Slot3UID] INTEGER, " +
            "[Experience] INTEGER)";
        cmd.ExecuteNonQuery();
    }

    private static Dictionary<string, (int Slot1, int Slot2, int Slot3, int Exp)> ReadSavedCommentaryTeams(
        OleDbConnection conn, HashSet<string> tables, int companyUid)
    {
        var map = new Dictionary<string, (int, int, int, int)>(StringComparer.OrdinalIgnoreCase);
        if (tables.Contains("tblOfficeCommentaryTeam"))
        {
            foreach (var row in ReadTable(conn, "tblOfficeCommentaryTeam"))
            {
                if (FirstInt(row, "CompanyUID", "FedUID") != companyUid) continue;
                var key = Text(row, "TargetKey");
                if (string.IsNullOrWhiteSpace(key)) continue;
                map[key] = (
                    FirstInt(row, "Slot1UID"),
                    FirstInt(row, "Slot2UID"),
                    FirstInt(row, "Slot3UID"),
                    Math.Clamp(FirstInt(row, "Experience"), 0, 100));
            }
        }

        // Also check native announcer table if present and not overridden
        var nativeTable = FirstTable(tables, "tblAnnouncerTeam", "tblCompanyAnnouncers", "tblCommentaryTeam");
        if (nativeTable is not null)
        {
            foreach (var row in ReadTable(conn, nativeTable))
            {
                var fed = FirstInt(row, "FedUID", "CompanyUID", "Fed_UID", "Company_UID");
                if (fed > 0 && fed != companyUid) continue;
                var key = Text(row, "TargetKey");
                if (string.IsNullOrWhiteSpace(key))
                {
                    var tvUid = FirstInt(row, "TVShowUID", "ShowUID");
                    key = tvUid > 0 ? $"TV:{tvUid}" : "EVENTS";
                }
                if (map.ContainsKey(key)) continue;
                map[key] = (
                    FirstInt(row, "Announcer1", "Commentator1", "Worker1UID", "Slot1UID"),
                    FirstInt(row, "Announcer2", "Commentator2", "Worker2UID", "Slot2UID"),
                    FirstInt(row, "Announcer3", "Commentator3", "Worker3UID", "Slot3UID"),
                    Math.Clamp(FirstInt(row, "Experience", "TeamExperience"), 0, 100));
            }
        }

        return map;
    }

    private static List<CommentaryChemistryLink> ReadCommentaryChemistry(OleDbConnection conn, HashSet<string> tables)
    {
        var list = new List<CommentaryChemistryLink>();
        var table = FirstTable(tables, "tblChemistry", "tblWorkerChemistry");
        if (table is null) return list;

        foreach (var row in ReadTable(conn, table))
        {
            var w1 = FirstInt(row, "Worker1", "Worker1UID", "WorkerA", "Worker_1");
            var w2 = FirstInt(row, "Worker2", "Worker2UID", "WorkerB", "Worker_2");
            if (w1 <= 0 || w2 <= 0) continue;
            var type = Text(row, "Type", "ChemistryType", "Category");
            if (!string.IsNullOrWhiteSpace(type) &&
                !type.Contains("Announc", StringComparison.OrdinalIgnoreCase) &&
                !type.Contains("Comment", StringComparison.OrdinalIgnoreCase) &&
                !type.Contains("Booth", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            var level = DecodeOption(Text(row, "Level", "Value", "ChemistryLevel", "Rating"), DatabaseClassificationCatalog.ChemistryLevel, "Neutral");
            var note = Text(row, "Description", "Note", "Notes");
            list.Add(new CommentaryChemistryLink(w1, w2, level, note));
        }

        return list;
    }

    private static List<CommentaryExperienceLink> ReadCommentaryExperience(OleDbConnection conn, HashSet<string> tables)
    {
        var list = new List<CommentaryExperienceLink>();
        var table = FirstTable(tables, "tblCommentaryExperience", "tblAnnouncerExperience", "tblCommentaryExp");
        if (table is null) return list;

        foreach (var row in ReadTable(conn, table))
        {
            var w1 = FirstInt(row, "Worker1", "Worker1UID", "WorkerA", "Worker_1", "Announcer1", "Commentator1");
            var w2 = FirstInt(row, "Worker2", "Worker2UID", "WorkerB", "Worker_2", "Announcer2", "Commentator2");
            if (w1 <= 0 || w2 <= 0) continue;

            var raw = Text(row, "Experience", "CommentaryExperience", "Level", "Value", "Rating", "Score");
            var (code, label) = DecodeCommentaryExperience(raw);
            if (code > 0)
                list.Add(new CommentaryExperienceLink(w1, w2, code, label));
        }

        return list;
    }

    private static (int Code, string Label) DecodeCommentaryExperience(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return (0, string.Empty);

        if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var num))
        {
            var rounded = (int)Math.Round(num);
            if (rounded is >= 1 and <= 4)
            {
                var lbl = DatabaseClassificationCatalog.CommentaryExperience
                    .FirstOrDefault(o => o.Code == rounded)?.Label ?? "Adequate";
                return (rounded, lbl);
            }
            if (rounded > 4)
            {
                return rounded switch
                {
                    >= 80 => (4, "Excellent"),
                    >= 55 => (3, "Adequate"),
                    >= 30 => (2, "Low"),
                    _ => (1, "Very Low")
                };
            }
            return (0, string.Empty);
        }

        var matched = DatabaseClassificationCatalog.CommentaryExperience
            .FirstOrDefault(o => o.Label.Equals(raw.Trim(), StringComparison.OrdinalIgnoreCase));
        if (matched is not null)
            return (matched.Code ?? 0, matched.Label);

        return (0, string.Empty);
    }

    // -------------------------------------------------------------------------
    // BROADCASTING & COVERAGE
    // -------------------------------------------------------------------------

    public static BroadcastingSnapshot LoadBroadcasting(string? databasePath, int companyUid, string? pictureFolder)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
        {
            return new BroadcastingSnapshot("Company", "CO", 50, 3, DateTime.Today, [], [], []);
        }

        using var conn = Open(databasePath);
        var tables = GetTables(conn);
        var company = ReadCompanyMeta(conn, tables, companyUid);
        var gameDate = ResolveGameDate(conn, tables);

        var broadcasters = ReadBroadcasters(conn, tables, pictureFolder);
        var broadcasterByUid = broadcasters.ToDictionary(b => b.BroadcasterUid);
        var shows = ReadCompanyShows(conn, tables, companyUid);
        var showNameByUid = shows.Where(s => !s.IsEvent).ToDictionary(s => s.ShowUid, s => s.Name);

        var deals = ReadCompanyDeals(conn, tables, companyUid, broadcasterByUid, showNameByUid, gameDate);
        var publicDeals = ReadAllPublicDeals(conn, tables);

        var companyLogo = LoadCompanyLogo(pictureFolder, company.LogoFileName);
        return new BroadcastingSnapshot(
            company.Name,
            company.Initials,
            company.Prestige,
            company.SizeCode,
            gameDate,
            deals,
            broadcasters,
            shows,
            companyLogo,
            company.Area,
            company.MaxPop,
            company.ProductionLabel,
            company.BroadcastQualityLabel,
            publicDeals);
    }

    public static void SaveBroadcastDeal(
        string? databasePath,
        int companyUid,
        int broadcasterUid,
        bool isForEvents,
        int showUid,
        string showName,
        string timeSlot,
        DateTime expiryDate,
        int episodeLimit,
        int minQuality,
        int revenueSharePercent,
        bool retainsOwnPlatformRights,
        string purpose = "Default")
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            return;

        using var conn = Open(databasePath);
        EnsureBroadcastDealTable(conn);

        using (var del = conn.CreateCommand())
        {
            del.CommandText =
                "DELETE FROM [tblOfficeBroadcastDeal] WHERE [CompanyUID] = ? AND [BroadcasterUID] = ? AND [IsForEvents] = ? AND [ShowUID] = ?";
            del.Parameters.AddWithValue("@c", companyUid);
            del.Parameters.AddWithValue("@b", broadcasterUid);
            del.Parameters.AddWithValue("@e", isForEvents ? 1 : 0);
            del.Parameters.AddWithValue("@s", showUid);
            del.ExecuteNonQuery();
        }

        using (var ins = conn.CreateCommand())
        {
            ins.CommandText =
                "INSERT INTO [tblOfficeBroadcastDeal] " +
                "([CompanyUID], [BroadcasterUID], [IsForEvents], [ShowUID], [ShowName], [TimeSlot], [ExpiryDate], [EpisodeLimit], [MinQuality], [RevenueShare], [RetainsOwnRights]) " +
                "VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)";
            ins.Parameters.AddWithValue("@c", companyUid);
            ins.Parameters.AddWithValue("@b", broadcasterUid);
            ins.Parameters.AddWithValue("@e", isForEvents ? 1 : 0);
            ins.Parameters.AddWithValue("@s", showUid);
            ins.Parameters.AddWithValue("@sn", showName ?? string.Empty);
            ins.Parameters.AddWithValue("@ts", timeSlot ?? "On Demand");
            ins.Parameters.AddWithValue("@ex", expiryDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            ins.Parameters.AddWithValue("@ep", episodeLimit);
            ins.Parameters.AddWithValue("@mq", minQuality);
            ins.Parameters.AddWithValue("@rs", revenueSharePercent);
            ins.Parameters.AddWithValue("@rr", retainsOwnPlatformRights ? 1 : 0);
            ins.ExecuteNonQuery();
        }
    }

    public static void CancelBroadcastDeal(string? databasePath, int companyUid, int dealUid, int broadcasterUid, bool isForEvents, int showUid)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            return;

        using var conn = Open(databasePath);
        var tables = GetTables(conn);
        if (tables.Contains("tblOfficeBroadcastDeal"))
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText =
                "DELETE FROM [tblOfficeBroadcastDeal] WHERE [CompanyUID] = ? AND [BroadcasterUID] = ? AND [IsForEvents] = ? AND [ShowUID] = ?";
            cmd.Parameters.AddWithValue("@c", companyUid);
            cmd.Parameters.AddWithValue("@b", broadcasterUid);
            cmd.Parameters.AddWithValue("@e", isForEvents ? 1 : 0);
            cmd.Parameters.AddWithValue("@s", showUid);
            cmd.ExecuteNonQuery();
        }

        var nativeTable = FirstTable(tables, "tblBroadcastingAgreement", "tblBroadcasting", "tblBroadcastDeal", "tblBroadcasterDeal", "tblTVDeal");
        if (nativeTable is not null && dealUid > 0)
        {
            try
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = $"DELETE FROM [{nativeTable}] WHERE [UID] = ?";
                cmd.Parameters.AddWithValue("@id", dealUid);
                cmd.ExecuteNonQuery();
            }
            catch
            {
                // Ignore if schema uses a different PK column
            }
        }
    }

    private static void EnsureBroadcastDealTable(OleDbConnection conn)
    {
        var tables = GetTables(conn);
        if (tables.Contains("tblOfficeBroadcastDeal")) return;
        using var cmd = conn.CreateCommand();
        cmd.CommandText =
            "CREATE TABLE [tblOfficeBroadcastDeal] (" +
            "[UID] AUTOINCREMENT PRIMARY KEY, " +
            "[CompanyUID] INTEGER, " +
            "[BroadcasterUID] INTEGER, " +
            "[IsForEvents] INTEGER, " +
            "[ShowUID] INTEGER, " +
            "[ShowName] TEXT(120), " +
            "[TimeSlot] TEXT(60), " +
            "[ExpiryDate] TEXT(32), " +
            "[EpisodeLimit] INTEGER, " +
            "[MinQuality] INTEGER, " +
            "[RevenueShare] INTEGER, " +
            "[RetainsOwnRights] INTEGER)";
        cmd.ExecuteNonQuery();
    }

    private static List<BroadcasterInfo> ReadBroadcasters(OleDbConnection conn, HashSet<string> tables, string? pictureFolder)
    {
        var list = new List<BroadcasterInfo>();
        var table = FirstTable(tables, "tblBroadcaster", "tblBroadcasters");
        if (table is null) return list;

        foreach (var row in ReadTable(conn, table))
        {
            var uid = FirstInt(row, "UID", "BroadcasterUID", "ID");
            var name = Text(row, "Name", "BroadcasterName");
            if (uid <= 0 || string.IsNullOrWhiteSpace(name)) continue;

            var bType = DecodeOption(Text(row, "BroadcasterType", "Type", "DistributionType"), DatabaseClassificationCatalog.BroadcasterType, "Internet Subscription");
            var style = DecodeOption(Text(row, "BroadcastStyle", "Style", "Focus"), DatabaseClassificationCatalog.BroadcastStyle, "Mainstream");
            var stance = DecodeOption(Text(row, "WrestlingStance", "Stance", "AttitudeToWrestling"), DatabaseClassificationCatalog.WrestlingStance, "Neutral");
            var risk = DecodeOption(Text(row, "BroadcastRisk", "Risk", "RiskLevel"), DatabaseClassificationCatalog.BroadcastRisk, "Medium");

            var (methodCat, typeCat) = SplitBroadcasterType(bType);
            var founded = FormatFoundedDate(row);
            var picFile = Text(row, "Picture", "Logo", "PictureFile");
            var logo = LoadBroadcasterLogo(pictureFolder, picFile);

            var minPrestige = Math.Clamp(FirstInt(row, "MinPrestige", "MinimumPrestige", "RequiredPrestige"), 0, 100);
            var minSize = Math.Clamp(FirstInt(row, "MinSize", "MinimumSize", "RequiredSize"), 0, 7);
            var minQuality = Math.Clamp(FirstInt(row, "MinQuality", "MinimumQuality", "QualityThreshold"), 0, 100);
            if (minQuality == 0) minQuality = 38;
            var revShare = Math.Clamp(FirstInt(row, "RevenueShare", "CompanyShare", "DefaultRevenueShare"), 0, 100);
            if (revShare == 0) revShare = 40;

            var regions = new List<RegionCoverageEntry>();
            foreach (var def in AllCoverageRegions)
            {
                var sizeCode = ResolveCoverageSizeCode(row, def.ColumnName, def.DisplayName);
                var label = sizeCode <= 0
                    ? "None"
                    : DatabaseClassificationCatalog.BroadcasterSize.FirstOrDefault(o => o.Code == sizeCode)?.Label ?? "Small";
                regions.Add(new RegionCoverageEntry(def.Area, def.ColumnName, def.DisplayName, sizeCode, label));
            }

            var basedIn = DecodeOption(Text(row, "BasedIn", "GameArea", "Area", "RequiredArea"), DatabaseClassificationCatalog.Broadcaster.DefaultGameAreaOptions, "Any / Worldwide");
            var minPop = Math.Clamp(FirstRoundedInt(row, "MinPop", "MinPopularity", "MinimumPopularity", "RequiredPop"), 0, 100);
            var minPopRegions = Math.Max(1, FirstInt(row, "MinPopRegions", "RequiredRegions", "PopRegions"));
            var minProd = Text(row, "MinProduction", "MinimumProduction", "ProductionValues");
            if (string.IsNullOrWhiteSpace(minProd)) minProd = "Professional";
            var minBq = DecodeOption(Text(row, "MinBroadcastQuality", "MinimumBroadcastQuality", "BroadcastQuality"), DatabaseClassificationCatalog.BroadcastQuality, "In House");
            var description = Text(row, "Description", "Bio", "Profile", "Notes", "Summary");

            list.Add(new BroadcasterInfo(
                uid,
                name,
                bType,
                methodCat,
                typeCat,
                style,
                stance,
                risk,
                founded,
                picFile,
                logo,
                minPrestige,
                minSize,
                minQuality,
                revShare,
                regions,
                basedIn,
                minPop,
                minPopRegions,
                minProd,
                minBq,
                description));
        }

        return list.OrderBy(b => b.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static List<BroadcastDealRecord> ReadCompanyDeals(
        OleDbConnection conn,
        HashSet<string> tables,
        int companyUid,
        Dictionary<int, BroadcasterInfo> broadcasterByUid,
        Dictionary<int, string> showNameByUid,
        DateTime gameDate)
    {
        var results = new List<BroadcastDealRecord>();
        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // 1. Read user-negotiated deals from tblOfficeBroadcastDeal first (highest priority)
        if (tables.Contains("tblOfficeBroadcastDeal"))
        {
            foreach (var row in ReadTable(conn, "tblOfficeBroadcastDeal"))
            {
                if (FirstInt(row, "CompanyUID", "FedUID") != companyUid) continue;
                var bUid = FirstInt(row, "BroadcasterUID");
                if (!broadcasterByUid.TryGetValue(bUid, out var broadcaster)) continue;
                var isForEvents = Bool(row, "IsForEvents");
                var showUid = FirstInt(row, "ShowUID");
                var showName = Text(row, "ShowName");
                if (string.IsNullOrWhiteSpace(showName) && !isForEvents && showNameByUid.TryGetValue(showUid, out var resolved))
                    showName = resolved;

                var key = $"{bUid}|{(isForEvents ? "E" : "T")}|{showUid}";
                if (!seenKeys.Add(key)) continue;

                var timeSlot = Text(row, "TimeSlot");
                if (string.IsNullOrWhiteSpace(timeSlot)) timeSlot = "On Demand";
                var expiryText = FormatExpiryDate(Text(row, "ExpiryDate"), gameDate.AddMonths(12));
                var epLimit = FirstInt(row, "EpisodeLimit");
                var epText = epLimit <= 0 ? "It has no episode limit" : $"It has {epLimit} episodes remaining";
                var minQ = FirstInt(row, "MinQuality");
                var share = FirstInt(row, "RevenueShare");
                var retains = Bool(row, "RetainsOwnRights");

                results.Add(new BroadcastDealRecord(
                    FirstInt(row, "UID"),
                    bUid,
                    broadcaster.Name,
                    isForEvents,
                    showUid,
                    showName,
                    timeSlot,
                    expiryText,
                    epText,
                    minQ > 0 ? minQ : broadcaster.MinQuality,
                    share > 0 ? share : broadcaster.DefaultRevenueShare,
                    retains,
                    broadcaster));
            }
        }

        // 2. Read native broadcasting agreements (tblBroadcasting)
        var nativeTable = FirstTable(tables, "tblBroadcastingAgreement", "tblBroadcasting", "tblBroadcastDeal", "tblBroadcasterDeal", "tblTVDeal");
        if (nativeTable is not null)
        {
            foreach (var row in ReadTable(conn, nativeTable))
            {
                var fed = FirstInt(row, "FedUID", "CompanyUID", "Company", "Fed", "Fed_UID", "Company_UID", "PromotionUID");
                if (fed != companyUid) continue;

                var bUid = FirstInt(row, "BroadcasterUID", "Broadcaster", "Broadcaster_UID", "NetworkUID", "Network");
                if (!broadcasterByUid.TryGetValue(bUid, out var broadcaster)) continue;

                var showUid = FirstInt(row, "TVShowUID", "ShowUID", "TVShow", "Show", "TV_Show_UID");
                var dealTypeText = Text(row, "DealType", "ShowType", "ForType", "Category", "Type", "Purpose");
                var showName = Text(row, "ShowName", "TVShowName");
                if (string.IsNullOrWhiteSpace(showName) && showUid > 0 && showNameByUid.TryGetValue(showUid, out var resolved))
                    showName = resolved;

                var isForEvents = showUid <= 0 &&
                    string.IsNullOrWhiteSpace(showName) &&
                    (Bool(row, "IsForEvents", "ForEvents", "Events") ||
                     string.IsNullOrWhiteSpace(dealTypeText) ||
                     dealTypeText.Contains("Event", StringComparison.OrdinalIgnoreCase) ||
                     dealTypeText.Contains("PPV", StringComparison.OrdinalIgnoreCase) ||
                     dealTypeText == "1" || dealTypeText == "0");

                var key = $"{bUid}|{(isForEvents ? "E" : "T")}|{showUid}|{showName}";
                if (!seenKeys.Add(key)) continue;

                var timeSlot = DecodeOption(Text(row, "TimeSlot", "BroadcastTimeSlot", "Slot", "ShowSlot"), DatabaseClassificationCatalog.BroadcastTimeSlot, "On Demand");
                var expiryRaw = Text(row, "ExpiryDate", "Expires", "EndDate", "ContractEnd", "FinishDate");
                var expiryText = FormatExpiryDate(expiryRaw, gameDate.AddMonths(12));
                var epLimit = FirstInt(row, "EpisodeLimit", "EpisodesRemaining", "Episodes", "MaxEpisodes", "ShowsRemaining");
                var epText = epLimit <= 0 ? "It has no episode limit" : $"It has {epLimit} episodes remaining";
                var minQ = FirstRoundedInt(row, "MinQuality", "MinimumQuality", "MinRating", "MinShowQuality", "Quality");
                var share = FirstRoundedInt(row, "RevenueShare", "CompanyShare", "RevenueSplit", "CompanyRevenuePercent", "Share", "Revenue");
                var retains = row.Table.Columns.Contains("Exclusive")
                    ? !Bool(row, "Exclusive")
                    : !row.Table.Columns.Contains("RetainsOwnRights") || Bool(row, "RetainsOwnRights", "OwnPlatformRights", "RetainFootage", "OwnRights");

                results.Add(new BroadcastDealRecord(
                    FirstInt(row, "UID", "DealUID", "BroadcastingUID", "ID"),
                    bUid,
                    broadcaster.Name,
                    isForEvents,
                    showUid,
                    showName,
                    timeSlot,
                    expiryText,
                    epText,
                    minQ > 0 ? minQ : broadcaster.MinQuality,
                    share > 0 ? share : broadcaster.DefaultRevenueShare,
                    retains,
                    broadcaster));
            }
        }

        return results
            .OrderByDescending(d => d.IsForEvents)
            .ThenBy(d => d.BroadcasterName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(d => d.ShowName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static List<CompanyShowOption> ReadCompanyShows(OleDbConnection conn, HashSet<string> tables, int companyUid)
    {
        var list = new List<CompanyShowOption>();
        var tvTable = FirstTable(tables, "tblTVShow", "tblTVShows", "tblCompanyTVShow", "tblTV");
        if (tvTable is not null)
        {
            foreach (var row in ReadTable(conn, tvTable))
            {
                var fed = FirstInt(row, "FedUID", "CompanyUID", "Fed_UID", "Company_UID", "PromotionUID");
                if (fed > 0 && fed != companyUid) continue;
                var uid = FirstInt(row, "UID", "TVShowUID", "ShowUID", "ID");
                var name = Text(row, "Name", "ShowName", "TVShowName");
                if (uid > 0 && !string.IsNullOrWhiteSpace(name))
                    list.Add(new CompanyShowOption(uid, name, false));
            }
        }
        return list.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static List<BroadcasterPublicDeal> ReadAllPublicDeals(OleDbConnection conn, HashSet<string> tables)
    {
        var list = new List<BroadcasterPublicDeal>();
        var nativeTable = FirstTable(tables, "tblBroadcastingAgreement", "tblBroadcasting", "tblBroadcastDeal", "tblBroadcasterDeal", "tblTVDeal");
        if (nativeTable is null) return list;

        var companyNames = new Dictionary<int, string>();
        var compTable = FirstTable(tables, "tblCompany", "tblFed", "tblCompanies");
        if (compTable is not null)
        {
            foreach (var c in ReadTable(conn, compTable))
            {
                var cid = FirstInt(c, "UID", "FedUID", "CompanyUID", "ID");
                var label = Text(c, "Initials", "ShortName");
                if (string.IsNullOrWhiteSpace(label)) label = Text(c, "Name", "FedName", "CompanyName");
                if (cid > 0 && !string.IsNullOrWhiteSpace(label)) companyNames[cid] = label;
            }
        }

        var tvNames = new Dictionary<int, string>();
        var tvTable = FirstTable(tables, "tblTVShow", "tblTVShows", "tblCompanyTVShow", "tblTV");
        if (tvTable is not null)
        {
            foreach (var s in ReadTable(conn, tvTable))
            {
                var sid = FirstInt(s, "UID", "TVShowUID", "ShowUID", "ID");
                var sname = Text(s, "Name", "ShowName", "TVShowName");
                if (sid > 0 && !string.IsNullOrWhiteSpace(sname)) tvNames[sid] = sname;
            }
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in ReadTable(conn, nativeTable))
        {
            var bUid = FirstInt(row, "BroadcasterUID", "Broadcaster", "Broadcaster_UID", "NetworkUID", "Network");
            if (bUid <= 0) continue;
            var fed = FirstInt(row, "FedUID", "CompanyUID", "Company", "Fed", "Fed_UID", "Company_UID", "PromotionUID");
            var showUid = FirstInt(row, "TVShowUID", "ShowUID", "TVShow", "Show", "TV_Show_UID");
            var showName = Text(row, "ShowName", "TVShowName");
            if (string.IsNullOrWhiteSpace(showName) && showUid > 0 && tvNames.TryGetValue(showUid, out var resolvedShow))
                showName = resolvedShow;

            var isForEvents = showUid <= 0 && string.IsNullOrWhiteSpace(showName);
            var companyLabel = companyNames.TryGetValue(fed, out var cl) ? cl : $"Company #{fed}";
            var display = isForEvents ? $"{companyLabel} Events" : showName;
            if (string.IsNullOrWhiteSpace(display)) continue;

            if (seen.Add($"{bUid}|{(isForEvents ? "E" : "T")}|{display}"))
                list.Add(new BroadcasterPublicDeal(bUid, isForEvents, display));
        }

        return list;
    }

    // -------------------------------------------------------------------------
    // HELPERS
    // -------------------------------------------------------------------------

    private static (string MethodCategory, string TypeCategory) SplitBroadcasterType(string broadcasterType)
    {
        var t = broadcasterType ?? string.Empty;
        var typeCat =
            t.Contains("Terrestrial", StringComparison.OrdinalIgnoreCase) ? "Terrestrial" :
            t.Contains("Cable", StringComparison.OrdinalIgnoreCase) ? "Cable" :
            t.Contains("Satellite", StringComparison.OrdinalIgnoreCase) ? "Satellite" :
            "Internet";

        var methodCat =
            t.Contains("Pay Per View", StringComparison.OrdinalIgnoreCase) || t.Contains("PPV", StringComparison.OrdinalIgnoreCase) ? "Pay Per View" :
            t.Contains("Commercial", StringComparison.OrdinalIgnoreCase) ? "Commercial" :
            t.Contains("Public", StringComparison.OrdinalIgnoreCase) ? "Public" :
            "Subscription";

        return (methodCat, typeCat);
    }

    private static int ResolveCoverageSizeCode(DataRow row, string canonicalCol, string displayName)
    {
        var compact = displayName.Replace(" ", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal);
        string[] candidates =
        [
            canonicalCol,
            compact,
            "Cov_" + compact,
            "Coverage_" + compact,
            displayName.Replace(" ", "_", StringComparison.Ordinal)
        ];

        foreach (var col in candidates)
        {
            if (!row.Table.Columns.Contains(col)) continue;
            var raw = row[col];
            if (raw is null || raw == DBNull.Value) continue;
            var s = Convert.ToString(raw, CultureInfo.InvariantCulture)?.Trim();
            if (string.IsNullOrWhiteSpace(s)) continue;
            if (int.TryParse(s, out var code))
                return Math.Clamp(code, 0, 8);
            var matched = DatabaseClassificationCatalog.BroadcasterSize
                .FirstOrDefault(o => o.Label.Equals(s, StringComparison.OrdinalIgnoreCase));
            if (matched is not null)
                return matched.Code ?? 0;
        }
        return 0;
    }

    private static string FormatFoundedDate(DataRow row)
    {
        var raw = Text(row, "Founded", "Opened", "OpenDate", "StartDate", "Established");
        if (DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            return $"{dt:dd MMMM yyyy} - Present";
        var year = FirstInt(row, "OpenedYear", "FoundedYear", "StartYear");
        if (year > 1900)
            return $"01 January {year} - Present";
        return "01 January 2014 - Present";
    }

    private static string FormatExpiryDate(string raw, DateTime fallback)
    {
        if (DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dt))
            return dt.ToString("dddd dd MMMM yyyy", CultureInfo.InvariantCulture);
        if (!string.IsNullOrWhiteSpace(raw))
            return raw;
        return fallback.ToString("dddd dd MMMM yyyy", CultureInfo.InvariantCulture);
    }

    private static string DecodeOption(string raw, IReadOnlyList<WorkerOption> options, string fallback)
    {
        if (string.IsNullOrWhiteSpace(raw)) return fallback;
        if (int.TryParse(raw, out var code))
            return options.FirstOrDefault(o => o.Code == code)?.Label ?? fallback;
        return raw.Trim();
    }

    private sealed record CompanyMeta(
        string Name,
        string Initials,
        string LogoFileName,
        int Prestige,
        int SizeCode,
        string Area,
        int MaxPop,
        string ProductionLabel,
        string BroadcastQualityLabel);

    private static CompanyMeta ReadCompanyMeta(OleDbConnection conn, HashSet<string> tables, int companyUid)
    {
        var table = FirstTable(tables, "tblCompany", "tblFed", "tblCompanies");
        if (table is null) return new CompanyMeta("Company", "CO", string.Empty, 50, 3, "United States", 60, "Professional", "In House");

        foreach (var row in ReadTable(conn, table))
        {
            var uid = FirstInt(row, "UID", "FedUID", "CompanyUID", "ID");
            if (uid != companyUid) continue;
            var name = Text(row, "Name", "FedName", "CompanyName");
            var initials = Text(row, "Initials", "ShortName");
            if (string.IsNullOrWhiteSpace(initials) && !string.IsNullOrWhiteSpace(name))
            {
                var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                initials = words.Length >= 2
                    ? string.Concat(words.Take(4).Select(w => char.ToUpperInvariant(w[0])))
                    : name.Substring(0, Math.Min(3, name.Length)).ToUpperInvariant();
            }
            var logo = Text(row, "Picture", "Logo", "LogoFile");
            var prestige = Math.Clamp(FirstRoundedInt(row, "Prestige"), 0, 100);
            var size = Math.Clamp(FirstInt(row, "Size", "CompanySize"), 1, 7);
            var area = DecodeOption(Text(row, "BasedIn", "GameArea", "Area"), DatabaseClassificationCatalog.Broadcaster.DefaultGameAreaOptions, "United States");
            var maxPop = Math.Clamp(FirstRoundedInt(row, "Popularity", "HomePop", "MaxPop"), 0, 100);
            if (maxPop == 0) maxPop = Math.Max(30, prestige);
            var prod = Text(row, "ProductionValues", "Production");
            if (string.IsNullOrWhiteSpace(prod)) prod = "Professional";
            var bq = DecodeOption(Text(row, "BroadcastQuality", "BroadcastingQuality"), DatabaseClassificationCatalog.BroadcastQuality, "In House");
            return new CompanyMeta(
                string.IsNullOrWhiteSpace(name) ? "Company" : name,
                string.IsNullOrWhiteSpace(initials) ? "CO" : initials,
                logo,
                prestige,
                size,
                area,
                maxPop,
                prod,
                bq);
        }

        return new CompanyMeta("Company", "CO", string.Empty, 50, 3, "United States", 60, "Professional", "In House");
    }

    private static ImageSource? LoadCompanyLogo(string? pictureFolder, string? logoFileName)
    {
        if (string.IsNullOrWhiteSpace(logoFileName)) return SkinAssets.Placeholder;
        try
        {
            if (!string.IsNullOrWhiteSpace(pictureFolder))
            {
                var img = new PicturePack(pictureFolder).Load(logoFileName, "Logos", "Companies");
                if (img is not null) return img;
            }
        }
        catch { }
        return SkinAssets.Placeholder;
    }

    private static DateTime ResolveGameDate(OleDbConnection conn, HashSet<string> tables)
    {
        try
        {
            return SaveDatabase.RequireGameDate(conn);
        }
        catch
        {
            return DateTime.Today;
        }
    }

    private static ImageSource? LoadBroadcasterLogo(string? pictureFolder, string? pictureName)
    {
        if (string.IsNullOrWhiteSpace(pictureName))
            return SkinAssets.Placeholder;

        try
        {
            if (!string.IsNullOrWhiteSpace(pictureFolder))
            {
                var img = new PicturePack(pictureFolder).Load(pictureName, "Broadcasters", "Logos", "Companies");
                if (img is not null) return img;
            }
        }
        catch { }

        var fileName = Path.GetFileName(pictureName);
        var candidates = new List<string?>();
        if (!string.IsNullOrWhiteSpace(pictureFolder))
        {
            candidates.Add(Path.Combine(GamePaths.Pictures, pictureFolder, "Broadcasters", fileName));
            candidates.Add(Path.Combine(pictureFolder, "Broadcasters", fileName));
        }
        candidates.Add(Path.Combine(GamePaths.Pictures, "Broadcasters", fileName));

        foreach (var basePath in candidates)
        {
            if (string.IsNullOrWhiteSpace(basePath)) continue;
            foreach (var full in WithImageExtensions(basePath))
            {
                if (!File.Exists(full)) continue;
                try
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.UriSource = new Uri(full, UriKind.Absolute);
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }
                catch { }
            }
        }

        return SkinAssets.Placeholder;
    }

    private static ImageSource? LoadCompanyBackdrop(string? pictureFolder, string? companyInitials, string? storedLogoFileName)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(pictureFolder))
                return new PicturePack(pictureFolder).LoadBackdrop(companyInitials, storedLogoFileName);
        }
        catch { }
        return SkinAssets.NoBackdrop;
    }

    private static ImageSource? LoadWorkerPortrait(string? pictureFolder, string? pictureName, ImageSource? backdrop)
    {
        var portrait = LoadRawWorkerPortrait(pictureFolder, pictureName);
        if (portrait is null)
            return SkinAssets.NoPicture;
        return CompositePortraitWithBackdrop(portrait, backdrop ?? SkinAssets.NoBackdrop);
    }

    private static ImageSource? LoadRawWorkerPortrait(string? pictureFolder, string? pictureName)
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
        }
        candidates.Add(Path.Combine(GamePaths.Pictures, "People", fileName));
        candidates.Add(Path.Combine(GamePaths.Pictures, "Workers", fileName));

        foreach (var basePath in candidates)
        {
            if (string.IsNullOrWhiteSpace(basePath)) continue;
            foreach (var full in WithImageExtensions(basePath))
            {
                if (!File.Exists(full)) continue;
                try
                {
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.UriSource = new Uri(full, UriKind.Absolute);
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }
                catch { }
            }
        }
        return null;
    }

    private static ImageSource? CompositePortraitWithBackdrop(ImageSource? portrait, ImageSource? backdrop)
    {
        if (portrait is null) return SkinAssets.NoPicture;
        if (backdrop is null) return portrait;

        try
        {
            const int size = 300;
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                var destRect = new Rect(0, 0, size, size);
                var bw = backdrop.Width;
                var bh = backdrop.Height;
                if (bw > 0 && bh > 0)
                {
                    var scale = Math.Max(size / bw, size / bh);
                    var drawW = bw * scale;
                    var drawH = bh * scale;
                    dc.PushClip(new RectangleGeometry(destRect));
                    dc.DrawImage(backdrop, new Rect((size - drawW) / 2.0, (size - drawH) / 2.0, drawW, drawH));
                    dc.Pop();
                }
                else
                {
                    dc.DrawImage(backdrop, destRect);
                }

                var pw = portrait.Width;
                var ph = portrait.Height;
                if (pw > 0 && ph > 0)
                {
                    var scale = Math.Min(size / pw, size / ph);
                    var drawW = pw * scale;
                    var drawH = ph * scale;
                    dc.DrawImage(portrait, new Rect((size - drawW) / 2.0, (size - drawH) / 2.0, drawW, drawH));
                }
                else
                {
                    dc.DrawImage(portrait, destRect);
                }
            }

            var rtb = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(visual);
            rtb.Freeze();
            return rtb;
        }
        catch
        {
            return portrait;
        }
    }

    private static IEnumerable<string> WithImageExtensions(string basePath)
    {
        yield return basePath;
        if (string.IsNullOrWhiteSpace(Path.GetExtension(basePath)))
        {
            yield return basePath + ".png";
            yield return basePath + ".jpg";
            yield return basePath + ".jpeg";
            yield return basePath + ".gif";
            yield return basePath + ".webp";
        }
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

    private static string? FirstTable(HashSet<string> tables, params string[] names) =>
        names.FirstOrDefault(tables.Contains);

    private static List<DataRow> ReadTable(OleDbConnection conn, string tableName)
    {
        var dt = new DataTable();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"SELECT * FROM [{tableName}]";
        using var adapter = new OleDbDataAdapter(cmd);
        adapter.Fill(dt);
        return dt.Rows.Cast<DataRow>().ToList();
    }

    private static Dictionary<int, DataRow> ReadWorkerLookup(OleDbConnection conn, HashSet<string> tables)
    {
        var dict = new Dictionary<int, DataRow>();
        var table = FirstTable(tables, "tblWorker", "tblWorkers");
        if (table is null) return dict;
        foreach (var row in ReadTable(conn, table))
        {
            var uid = FirstInt(row, "WorkerUID", "UID", "ID");
            if (uid > 0 && !dict.ContainsKey(uid)) dict[uid] = row;
        }
        return dict;
    }

    private static Dictionary<int, DataRow> ReadWorkerRows(OleDbConnection conn, HashSet<string> tables, string tableName)
    {
        var dict = new Dictionary<int, DataRow>();
        if (!tables.Contains(tableName)) return dict;
        foreach (var row in ReadTable(conn, tableName))
        {
            var uid = FirstInt(row, "WorkerUID", "UID", "ID");
            if (uid > 0 && !dict.ContainsKey(uid)) dict[uid] = row;
        }
        return dict;
    }

    private static List<DataRow> ReadCompanyContracts(OleDbConnection conn, HashSet<string> tables, int companyUid)
    {
        var table = FirstTable(tables, "tblContract", "tblContracts");
        if (table is null) return [];
        return ReadTable(conn, table)
            .Where(r => FirstInt(r, "Employer", "FedUID", "CompanyUID", "Fed_UID", "Company_UID", "PromotionUID") == companyUid)
            .ToList();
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
            if (int.TryParse(Convert.ToString(val, CultureInfo.InvariantCulture), out var n))
                return n;
        }
        return 0;
    }

    private static int FirstRoundedInt(DataRow? row, params string[] cols)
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
            if (int.TryParse(s, out var num)) return num != 0;
        }
        return false;
    }
}