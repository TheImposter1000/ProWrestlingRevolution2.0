using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PWR.Services;

public record BookingTeamMember(
    int WorkerUid,
    string Name,
    int BookingSkill,
    bool IsHeadBooker,
    ImageSource? Portrait,
    string Personality = "Professional",
    int Age = 30,
    string FanPerception = "a recognizable performer",
    string MoraleText = "Is pleased",
    string AvailabilityText = "Currently available",
    IReadOnlyList<BookingTeamDynamic>? CandidateNotes = null)
{
    public string PersonalityText => $"Has {Personality} personality type";
    public string AgeText => $"{Age} years old";
    public string FanPerceptionText => $"Is considered {FanPerception} by the fans";
    public override string ToString() => Name;
}

public record BookingTeamDynamic(
    string Text,
    bool IsPositive = true,
    bool IsHighlighted = false);

public record BookingTeamSnapshot(
    BookingTeamMember? HeadBooker,
    IReadOnlyList<BookingTeamMember> Assistants,
    IReadOnlyList<BookingTeamDynamic> Dynamics,
    IReadOnlyList<BookingTeamMember> EligibleRoster,
    int StoredCreativeEnergy,
    int EstimatedCePerMeeting);

public record CreativeMeetingWorkerItem(
    int WorkerUid,
    string Name,
    string Subtitle,
    string MetricLabel,
    ImageSource? Portrait);

public record CreativeMeetingSnapshot(
    string CompanyName,
    IReadOnlyList<CreativeMeetingWorkerItem> FranchisePlayers,
    IReadOnlyList<CreativeMeetingWorkerItem> NextBigThings,
    IReadOnlyList<CreativeMeetingWorkerItem> HotProspects,
    IReadOnlyList<CreativeMeetingWorkerItem> TalkTheTalk,
    IReadOnlyList<CreativeMeetingWorkerItem> ShowStoppers,
    IReadOnlyList<CreativeMeetingWorkerItem> RingGenerals,
    IReadOnlyList<CreativeMeetingWorkerItem> TimeDecline,
    IReadOnlyList<CreativeMeetingWorkerItem> HiddenGems);

public record BrandInfo(int BrandUid, int SlotIndex, string Name, int RosterCount)
{
    public override string ToString() => Name;
}

public record BrandRosterWorker(
    int ContractUid,
    int WorkerUid,
    string Name,
    int BrandSlot,
    string BrandName,
    string Alignment,
    string Perception,
    int Popularity,
    ImageSource? Portrait)
{
    public bool IsMajorStar => Perception.Equals("Major Star", StringComparison.OrdinalIgnoreCase);
    public bool IsHeel => Alignment.Equals("Heel", StringComparison.OrdinalIgnoreCase);
    public string Division { get; init; } = "";
}

public record BrandSplitSnapshot(
    string CompanyName,
    IReadOnlyList<BrandInfo> Brands,
    IReadOnlyList<BrandRosterWorker> Workers);

public record ChemistryEntry(
    int Worker1Uid,
    string Worker1Name,
    int Worker2Uid,
    string Worker2Name,
    string Category,
    string RatingLabel,
    bool IsPositive)
{
    public string TypeLabel => Category;
    public string Participants => Worker1Name + " / " + Worker2Name;
    public string Note => Category + ": " + RatingLabel;
    public string EffectLabel => RatingLabel;
    public int EffectRank => RatingLabel switch { "Great" => 4, "Good" => 4, "Neutral" => 2, "Poor" => 1, "Awful" => 1, _ => 2 };
}



public record ChemistrySnapshot(
    string CompanyName,
    IReadOnlyList<ChemistryEntry> Entries);

public record OfficeAwardRow(string AwardName, string Winner, bool IsHighlight = false);

public record OfficeYearAwardsSnapshot(int Year, string CompanyName, IReadOnlyList<OfficeAwardRow> Rows)
{
    public string YearDisplay => $"Year: {Year}";
    public override string ToString() => YearDisplay;
}

public record OfficeAwardsSnapshot(
    string CompanyName,
    IReadOnlyList<OfficeYearAwardsSnapshot> Years);

public record OfficeWorkerOption(
    int WorkerUid,
    string Name,
    ImageSource? Portrait = null,
    string Personality = "Professional",
    int Age = 30,
    string FanPerception = "a recognizable performer",
    string MoraleText = "Is pleased",
    string AvailabilityText = "Currently available",
    int Toughness = 50,
    int Respect = 50,
    int Psychology = 50,
    int Basics = 50,
    int Experience = 5,
    bool IsFemale = false)
{
    public string PersonalityText => $"Has {Personality} personality type";
    public string AgeText => $"{Age} years old";
    public string FanPerceptionText => $"Is considered {FanPerception} by the fans";
    public override string ToString() => Name;
}

public record OfficeFigureheadSnapshot(
    string CompanyName,
    int? FigureheadUid,
    string FigureheadName,
    ImageSource? FigureheadPortrait,
    string SummaryText,
    string PopularityLine,
    string MerchandiseLine,
    string MoraleLine,
    IReadOnlyList<OfficeWorkerOption> Candidates);

public record InnerCircleMemberItem(int WorkerUid, string Name, ImageSource? Portrait);

public record InnerCircleRoleSlot(
    string RoleKey,
    string Title,
    string Description,
    int MaxMembers,
    IReadOnlyList<InnerCircleMemberItem> Members);

public record OfficeInnerCircleSnapshot(
    string CompanyName,
    IReadOnlyList<InnerCircleRoleSlot> Roles,
    IReadOnlyList<OfficeWorkerOption> EligibleWorkers);

public record OfficeRosterWorkerItem(
    int ContractUid,
    int WorkerUid,
    string Name,
    string Alignment,
    string Role,
    string BrandName,
    string Perception,
    int Popularity,
    int Morale,
    bool IsActive,
    bool IsFemale,
    ImageSource? Portrait);

public record OfficeRosterSnapshot(
    string CompanyName,
    IReadOnlyList<OfficeRosterWorkerItem> Workers,
    IReadOnlyList<string> BrandNames);

public record OfficeStableMemberItem(int WorkerUid, string Name, string Role, ImageSource? Portrait);

public record OfficeStableItem(
    int StableUid,
    string Name,
    bool IsActive,
    string Alignment,
    string FormedText,
    IReadOnlyList<OfficeStableMemberItem> Members);

public record OfficeStablesSnapshot(
    string CompanyName,
    IReadOnlyList<OfficeStableItem> Stables,
    IReadOnlyList<OfficeWorkerOption> EligibleWorkers);

public static class OfficeCreativeService
{
    private sealed record CompanyMeta(int Uid, string Name, int HeadBookerUid, int OwnerUid, int FigureheadUid, int StoredCe);

    private sealed record RelationshipRow(int Worker1Uid, int Worker2Uid, string Kind, bool IsPositive);

    private static readonly Dictionary<string, List<int>> SessionBookingAssistants = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, Dictionary<string, List<int>>> SessionInnerCircle = new(StringComparer.OrdinalIgnoreCase);

    private static string SessionKey(string? databasePath, int companyUid) =>
        $"{databasePath ?? "mem"}|{companyUid}";

    // -------------------------------------------------------------------------
    // BOOKING TEAM
    // -------------------------------------------------------------------------
    public static BookingTeamSnapshot LoadBookingTeam(
        string? databasePath,
        int companyUid,
        string? pictureFolder,
        IReadOnlyCollection<int>? overrideAssistantUids = null)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            return new BookingTeamSnapshot(null, [], [], [], 0, 0);

        using var conn = Open(databasePath);
        var tables = GetTables(conn);
        var company = ReadCompanyInfo(conn, tables, companyUid);
        var gameDate = ResolveGameDate(conn, tables);
        var workers = ReadWorkerLookup(conn, tables);
        var contracts = ReadCompanyContracts(conn, tables, companyUid);
        var relationships = ReadRelationships(conn, tables);
        var businessSkills = tables.Contains("tblWorkerBusinessSkills")
            ? ReadTable(conn, "tblWorkerBusinessSkills").GroupBy(r => FirstInt(r, "WorkerUID")).ToDictionary(g => g.Key, g => g.First())
            : new Dictionary<int, DataRow>();

        BookingTeamMember BuildMember(int workerUid, DataRow? contractRow, bool isHeadBooker)
        {
            workers.TryGetValue(workerUid, out var w);
            var name = Text(contractRow, "Name") is { Length: > 0 } cname
                ? cname
                : Text(w, "Name") is { Length: > 0 } wname ? wname : $"Worker #{workerUid}";
            businessSkills.TryGetValue(workerUid, out var business);
            var skill = Math.Clamp(FirstInt(business, "BookingSkill", "Booking", "BookerSkill", "Booker"), 0, 100);
            var portrait = LoadWorkerPortrait(pictureFolder, Text(contractRow, "Picture")) ?? LoadWorkerPortrait(pictureFolder, Text(w, "Picture"));
            var personality = ResolvePersonality(w);
            var age = ResolveAge(w, gameDate);
            var pop = AveragePop(w);
            var perception = ResolveFanPerception(contractRow, pop);
            var morale = ResolveMoraleText(contractRow);
            var availability = ResolveAvailabilityText(contractRow, w);

            return new BookingTeamMember(
                workerUid,
                name,
                skill,
                isHeadBooker,
                portrait,
                personality,
                age,
                perception,
                morale,
                availability);
        }

        var rosterContractsByWorker = contracts
            .GroupBy(r => FirstInt(r, "Employee", "WorkerUID", "Worker_UID", "Worker"))
            .Where(g => g.Key > 0)
            .ToDictionary(g => g.Key, g => g.First());

        BookingTeamMember? headBooker = null;
        if (company.HeadBookerUid > 0)
        {
            rosterContractsByWorker.TryGetValue(company.HeadBookerUid, out var hbContract);
            headBooker = BuildMember(company.HeadBookerUid, hbContract, true);
        }
        var headUid = headBooker?.WorkerUid ?? 0;

        var eligibleBase = rosterContractsByWorker
            .Where(kvp => kvp.Key != headUid)
            .Select(kvp => BuildMember(kvp.Key, kvp.Value, false))
            .OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var assistantUids = ReadStoredBookingAssistants(conn, tables, companyUid, headUid, eligibleBase);
        if (overrideAssistantUids is not null)
        {
            assistantUids = overrideAssistantUids.Where(id => eligibleBase.Any(e => e.WorkerUid == id)).Distinct().Take(5).ToList();
            using var update = new OleDbCommand("UPDATE [tblCompanyPower] SET [BookingTeam1]=?, [BookingTeam2]=?, [BookingTeam3]=?, [BookingTeam4]=?, [BookingTeam5]=? WHERE [FedUID]=?", conn);
            for (int i = 0; i < 5; i++)
                update.Parameters.Add("?", OleDbType.Integer).Value = i < assistantUids.Count ? assistantUids[i] : 0;
            update.Parameters.Add("?", OleDbType.Integer).Value = companyUid;
            if (update.ExecuteNonQuery() != 1) throw new InvalidOperationException("Unable to save booking team.");
        }

        var teamUids = new HashSet<int>(assistantUids);
        if (headUid > 0) teamUids.Add(headUid);

        var nameMap = eligibleBase.ToDictionary(m => m.WorkerUid, m => m.Name);
        if (headBooker is not null) nameMap[headBooker.WorkerUid] = headBooker.Name;

        var eligibleWithNotes = eligibleBase
            .Select(candidate =>
            {
                var notes = BuildCandidateNotes(candidate, headBooker, assistantUids, nameMap, relationships);
                return candidate with { CandidateNotes = notes };
            })
            .ToList();

        var assistants = assistantUids
            .Select(id => eligibleWithNotes.FirstOrDefault(e => e.WorkerUid == id))
            .Where(m => m is not null)
            .Cast<BookingTeamMember>()
            .ToList();

        var dynamics = BuildTeamDynamics(headBooker, assistants, relationships);

        var totalSkill = (headBooker?.BookingSkill ?? 0) + assistants.Sum(a => a.BookingSkill);
        var participants = (headBooker is null ? 0 : 1) + assistants.Count;
        var estimatedCe = participants == 0 ? 0 : (int)Math.Round(totalSkill * (1m + PWR.Gameplay.Management.BookingTeamRules.EfficiencyBonus(participants)));

        return new BookingTeamSnapshot(
            headBooker,
            assistants,
            dynamics,
            eligibleWithNotes,
            company.StoredCe,
            estimatedCe);
    }

    private static List<int> ReadStoredBookingAssistants(
        OleDbConnection conn,
        HashSet<string> tables,
        int companyUid,
        int headUid,
        IReadOnlyList<BookingTeamMember> eligible)
    {
        var power = ReadTable(conn, "tblCompanyPower").FirstOrDefault(r => FirstInt(r, "FedUID") == companyUid);
        return Enumerable.Range(1, 5).Select(i => FirstInt(power, $"BookingTeam{i}"))
            .Where(id => id > 0 && id != headUid && eligible.Any(e => e.WorkerUid == id))
            .Distinct().ToList();
    }

    private static IReadOnlyList<BookingTeamDynamic> BuildCandidateNotes(
        BookingTeamMember candidate,
        BookingTeamMember? headBooker,
        IReadOnlyList<int> assistantUids,
        IReadOnlyDictionary<int, string> nameMap,
        IReadOnlyList<RelationshipRow> relationships)
    {
        var notes = new List<BookingTeamDynamic>();
        var teamIds = new List<int>();
        if (headBooker is not null) teamIds.Add(headBooker.WorkerUid);
        teamIds.AddRange(assistantUids.Where(id => id != candidate.WorkerUid));

        foreach (var rel in relationships)
        {
            int otherUid = 0;
            if (rel.Worker1Uid == candidate.WorkerUid && teamIds.Contains(rel.Worker2Uid))
                otherUid = rel.Worker2Uid;
            else if (rel.Worker2Uid == candidate.WorkerUid && teamIds.Contains(rel.Worker1Uid))
                otherUid = rel.Worker1Uid;

            if (otherUid <= 0) continue;
            var otherName = nameMap.TryGetValue(otherUid, out var n) ? n : $"Worker #{otherUid}";
            notes.Add(new BookingTeamDynamic(
                $"Has {rel.Kind.ToLowerInvariant()} with {otherName}.",
                rel.IsPositive,
                IsHighlighted: notes.Count == 0));
        }

        if (candidate.BookingSkill >= 80)
        {
            notes.Add(new BookingTeamDynamic(
                $"Strong creative mind ({candidate.BookingSkill} Booking Skill) who will significantly boost Creative Energy.",
                true,
                IsHighlighted: notes.Count == 0));
        }
        else if (candidate.BookingSkill >= 60)
        {
            notes.Add(new BookingTeamDynamic(
                $"Solid creative contributor ({candidate.BookingSkill} Booking Skill) for weekly booking meetings.",
                true,
                IsHighlighted: notes.Count == 0));
        }

        if (notes.Count == 0)
        {
            notes.Add(new BookingTeamDynamic(
                "No notable backstage relationships with the current booking team.",
                true,
                IsHighlighted: false));
        }

        return notes;
    }

    private static IReadOnlyList<BookingTeamDynamic> BuildTeamDynamics(
        BookingTeamMember? headBooker,
        IReadOnlyList<BookingTeamMember> assistants,
        IReadOnlyList<RelationshipRow> relationships)
    {
        var all = new List<BookingTeamMember>();
        if (headBooker is not null) all.Add(headBooker);
        all.AddRange(assistants);

        var byId = all.ToDictionary(m => m.WorkerUid, m => m.Name);
        var list = new List<BookingTeamDynamic>();

        foreach (var rel in relationships)
        {
            if (byId.TryGetValue(rel.Worker1Uid, out var n1) && byId.TryGetValue(rel.Worker2Uid, out var n2))
            {
                list.Add(new BookingTeamDynamic(
                    $"{n1} and {n2} share {rel.Kind.ToLowerInvariant()}.",
                    rel.IsPositive,
                    IsHighlighted: list.Count == 0));
            }
        }

        if (list.Count == 0)
        {
            list.Add(new BookingTeamDynamic(
                assistants.Count > 0
                    ? "The current booking team operates professionally with no recorded friction."
                    : "Add up to 5 assistants to expand your booking team dynamics and Creative Energy output.",
                true,
                IsHighlighted: false));
        }

        return list;
    }

    // -------------------------------------------------------------------------
    // CREATIVE MEETING
    // -------------------------------------------------------------------------
    public static CreativeMeetingSnapshot LoadCreativeMeeting(string? databasePath, int companyUid, string? pictureFolder)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            return new CreativeMeetingSnapshot("Company", [], [], [], [], [], [], [], []);

        using var conn = Open(databasePath);
        var tables = GetTables(conn);
        var company = ReadCompanyInfo(conn, tables, companyUid);
        var gameDate = ResolveGameDate(conn, tables);
        var workers = ReadWorkerLookup(conn, tables);
        var contracts = ReadCompanyContracts(conn, tables, companyUid);

        var roster = new List<(int Uid, string Name, DataRow? Worker, DataRow Contract, int Pop, int Age, ImageSource? Portrait)>();
        foreach (var c in contracts)
        {
            var uid = FirstInt(c, "Employee", "WorkerUID", "Worker_UID", "Worker");
            if (uid <= 0) continue;
            workers.TryGetValue(uid, out var w);
            var name = Text(c, "Name") is { Length: > 0 } cn ? cn : Text(w, "Name");
            if (string.IsNullOrWhiteSpace(name)) continue;
            var pop = AveragePop(w);
            var age = ResolveAge(w, gameDate);
            var portrait = LoadWorkerPortrait(pictureFolder, Text(c, "Picture") is { Length: > 0 } cp ? cp : Text(w, "Picture"));
            roster.Add((uid, name, w, c, pop, age, portrait));
        }

        CreativeMeetingWorkerItem MakeItem((int Uid, string Name, DataRow? Worker, DataRow Contract, int Pop, int Age, ImageSource? Portrait) x, string subtitle, string metric) =>
            new(x.Uid, x.Name, subtitle, metric, x.Portrait);

        var franchise = roster
            .OrderByDescending(x => x.Pop + FirstInt(x.Worker, "StarQuality", "Star_Quality", "Charisma") / 2)
            .Take(5)
            .Select(x => MakeItem(x, $"{x.Age} yrs • Pop {x.Pop}", $"SQ {FirstInt(x.Worker, "StarQuality", "Star_Quality")}"))
            .ToList();

        var nextBig = roster
            .Where(x => x.Age <= 28)
            .OrderByDescending(x => FirstInt(x.Worker, "StarQuality", "Star_Quality") + FirstInt(x.Worker, "Charisma"))
            .Take(5)
            .Select(x => MakeItem(x, $"{x.Age} yrs • Rising Star", $"SQ {FirstInt(x.Worker, "StarQuality", "Star_Quality")}"))
            .ToList();

        var hotProspects = roster
            .Where(x => x.Age <= 26)
            .OrderByDescending(x => FirstInt(x.Worker, "Basics") + FirstInt(x.Worker, "Psychology") + FirstInt(x.Worker, "Athleticism"))
            .Take(5)
            .Select(x => MakeItem(x, $"{x.Age} yrs • Prospect", $"BAS {FirstInt(x.Worker, "Basics")}"))
            .ToList();

        var talkers = roster
            .OrderByDescending(x => FirstInt(x.Worker, "Microphone") + FirstInt(x.Worker, "Charisma"))
            .Take(5)
            .Select(x => MakeItem(x, $"Mic {FirstInt(x.Worker, "Microphone")} • Cha {FirstInt(x.Worker, "Charisma")}", $"MIC {FirstInt(x.Worker, "Microphone")}"))
            .ToList();

        var showStoppers = roster
            .OrderByDescending(x => FirstInt(x.Worker, "Flashiness") + FirstInt(x.Worker, "Aerial") + FirstInt(x.Worker, "Selling"))
            .Take(5)
            .Select(x => MakeItem(x, $"Sell {FirstInt(x.Worker, "Selling")} • Flash {FirstInt(x.Worker, "Flashiness")}", $"SEL {FirstInt(x.Worker, "Selling")}"))
            .ToList();

        var ringGenerals = roster
            .OrderByDescending(x => FirstInt(x.Worker, "Psychology") + FirstInt(x.Worker, "Basics"))
            .Take(5)
            .Select(x => MakeItem(x, $"Psy {FirstInt(x.Worker, "Psychology")} • Bas {FirstInt(x.Worker, "Basics")}", $"PSY {FirstInt(x.Worker, "Psychology")}"))
            .ToList();

        var decline = roster
            .Where(x => x.Age >= 38)
            .OrderByDescending(x => x.Age)
            .Take(5)
            .Select(x => MakeItem(x, $"{x.Age} yrs • Veteran", $"AGE {x.Age}"))
            .ToList();

        var hiddenGems = roster
            .Where(x => x.Pop < 55)
            .OrderByDescending(x => FirstInt(x.Worker, "Psychology") + FirstInt(x.Worker, "StarQuality", "Star_Quality"))
            .Take(5)
            .Select(x => MakeItem(x, $"Pop {x.Pop} • Underpushed", $"PSY {FirstInt(x.Worker, "Psychology")}"))
            .ToList();

        return new CreativeMeetingSnapshot(
            company.Name,
            franchise,
            nextBig,
            hotProspects,
            talkers,
            showStoppers,
            ringGenerals,
            decline,
            hiddenGems);
    }

    // -------------------------------------------------------------------------
    // BRAND SPLIT
    // -------------------------------------------------------------------------
    public static BrandSplitSnapshot LoadBrandSplit(string? databasePath, int companyUid, string? pictureFolder)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            return new BrandSplitSnapshot("Company", [], []);

        using var conn = Open(databasePath);
        var tables = GetTables(conn);
        var company = ReadCompanyInfo(conn, tables, companyUid);
        var workers = ReadWorkerLookup(conn, tables);
        var contracts = ReadCompanyContracts(conn, tables, companyUid);

        var brands = ReadBrands(conn, tables, companyUid);
        var brandBySlot = brands.ToDictionary(b => b.SlotIndex, b => b.Name);

        var roster = new List<BrandRosterWorker>();
        foreach (var c in contracts)
        {
            var contractUid = FirstInt(c, "ContractUID", "UID", "ID");
            var workerUid = FirstInt(c, "Employee", "WorkerUID", "Worker_UID", "Worker");
            if (workerUid <= 0) continue;
            workers.TryGetValue(workerUid, out var w);
            var name = Text(c, "Name") is { Length: > 0 } cn ? cn : Text(w, "Name");
            if (string.IsNullOrWhiteSpace(name)) continue;

            var slot = FirstInt(c, "Brand", "BrandSlot", "BrandUID", "Brand_UID");
            if (!brandBySlot.ContainsKey(slot)) slot = 0;
            var brandName = slot > 0 && brandBySlot.TryGetValue(slot, out var bn) ? bn : "Unassigned";
            var alignment = PWR.Editor.DatabaseClassificationCatalog.ContractAlignment.FirstOrDefault(o => o.Code == FirstInt(c, "Alignment"))?.Label ?? "";
            var pop = AveragePop(w);
            var perception = PWR.Editor.DatabaseClassificationCatalog.Contract.PushOptions.FirstOrDefault(o => o.Code == FirstInt(c, "Push"))?.Label ?? "";
            var portrait = LoadWorkerPortrait(pictureFolder, Text(c, "Picture") is { Length: > 0 } cp ? cp : Text(w, "Picture"));

            roster.Add(new BrandRosterWorker(contractUid, workerUid, name, slot, brandName, alignment, perception, pop, portrait) { Division = FirstInt(c, "Division") == 0 ? "None" : Text(c, "Division") });
        }

        var updatedBrands = brands
            .Select(b => b with { RosterCount = roster.Count(r => r.BrandSlot == b.SlotIndex) })
            .ToList();

        return new BrandSplitSnapshot(company.Name, updatedBrands, roster.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList());
    }

    public static bool SaveContractBrand(string? databasePath, int contractUid, int brandSlot)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || contractUid <= 0)
            return false;

        try
        {
            using var conn = Open(databasePath);
            var tables = GetTables(conn);
            var table = FirstTable(tables, "tblContract", "tblContracts");
            if (table is null) return false;

            var cols = GetColumns(conn, table);
            var idCol = FirstColumn(cols, "UID", "ContractUID", "ID");
            var brandCol = FirstColumn(cols, "Brand", "BrandSlot", "BrandUID", "Brand_UID");
            if (idCol is null || brandCol is null) return false;

            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"UPDATE [{table}] SET [{brandCol}] = ? WHERE [{idCol}] = ?";
            cmd.Parameters.AddWithValue("@p1", brandSlot);
            cmd.Parameters.AddWithValue("@p2", contractUid);
            return cmd.ExecuteNonQuery() > 0;
        }
        catch
        {
            return false;
        }
    }

    public static bool CreateBrand(string? databasePath, int companyUid, string brandName)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || string.IsNullOrWhiteSpace(brandName))
            return false;

        try
        {
            using var conn = Open(databasePath);
            var tables = GetTables(conn);
            var table = FirstTable(tables, "tblCompanyBrand");
            if (table is null) return false;

            var cols = GetColumns(conn, table);
            var fedCol = FirstColumn(cols, "FedUID", "CompanyUID", "Fed_UID", "Company_UID", "PromotionUID");
            var nameCol = FirstColumn(cols, "Name", "BrandName", "Brand_Name");
            if (fedCol is null || nameCol is null) return false;

            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"INSERT INTO [{table}] ([{fedCol}], [{nameCol}]) VALUES (?, ?)";
            cmd.Parameters.AddWithValue("@p1", companyUid);
            cmd.Parameters.AddWithValue("@p2", brandName.Trim());
            return cmd.ExecuteNonQuery() > 0;
        }
        catch
        {
            return false;
        }
    }

    public static bool RenameBrand(string? databasePath, int brandUid, string newName)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || brandUid <= 0 || string.IsNullOrWhiteSpace(newName))
            return false;

        try
        {
            using var conn = Open(databasePath);
            var tables = GetTables(conn);
            var table = FirstTable(tables, "tblCompanyBrand");
            if (table is null) return false;

            var cols = GetColumns(conn, table);
            var idCol = FirstColumn(cols, "UID", "BrandUID", "ID");
            var nameCol = FirstColumn(cols, "Name", "BrandName", "Brand_Name");
            if (idCol is null || nameCol is null) return false;

            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"UPDATE [{table}] SET [{nameCol}] = ? WHERE [{idCol}] = ?";
            cmd.Parameters.AddWithValue("@p1", newName.Trim());
            cmd.Parameters.AddWithValue("@p2", brandUid);
            return cmd.ExecuteNonQuery() > 0;
        }
        catch
        {
            return false;
        }
    }

    public static bool DeleteBrand(string? databasePath, int brandUid)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || brandUid <= 0)
            return false;

        try
        {
            using var conn = Open(databasePath);
            var tables = GetTables(conn);
            var table = FirstTable(tables, "tblCompanyBrand");
            if (table is null) return false;

            var cols = GetColumns(conn, table);
            var idCol = FirstColumn(cols, "UID", "BrandUID", "ID");
            if (idCol is null) return false;

            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"DELETE FROM [{table}] WHERE [{idCol}] = ?";
            cmd.Parameters.AddWithValue("@p1", brandUid);
            return cmd.ExecuteNonQuery() > 0;
        }
        catch
        {
            return false;
        }
    }

    // -------------------------------------------------------------------------
    // CHEMISTRY
    // -------------------------------------------------------------------------
    public static ChemistrySnapshot LoadChemistry(string? databasePath, int companyUid)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            return new ChemistrySnapshot("Company", []);

        using var conn = Open(databasePath);
        var tables = GetTables(conn);
        var company = ReadCompanyInfo(conn, tables, companyUid);
        var workers = ReadWorkerLookup(conn, tables);
        var contracts = ReadCompanyContracts(conn, tables, companyUid);

        var companyWorkerUids = contracts
            .Select(c => FirstInt(c, "Employee", "WorkerUID", "Worker_UID", "Worker"))
            .Where(id => id > 0)
            .ToHashSet();

        var entries = new List<ChemistryEntry>();
        var chemTable = FirstTable(tables, "tblChemistry", "tblWorkerChemistry");
        if (chemTable is not null)
        {
            foreach (var row in ReadTable(conn, chemTable))
            {
                var w1 = FirstInt(row, "Worker 1");
                var w2 = FirstInt(row, "Worker 2");
                if (w1 <= 0 || w2 <= 0) continue;
                if (!companyWorkerUids.Contains(w1) || !companyWorkerUids.Contains(w2))
                    continue;

                var n1 = workers.TryGetValue(w1, out var wr1) ? Text(wr1, "Name") : $"Worker #{w1}";
                var n2 = workers.TryGetValue(w2, out var wr2) ? Text(wr2, "Name") : $"Worker #{w2}";
                var category = PWR.Editor.DatabaseClassificationCatalog.ChemistryType.FirstOrDefault(o => o.Code == FirstInt(row, "Chemistry Type"))?.Label;
                var rating = PWR.Editor.DatabaseClassificationCatalog.ChemistryLevel.FirstOrDefault(o => o.Code == FirstInt(row, "Chemistry"))?.Label;
                if (category is null || rating is null) continue;
                var isPositive = rating is "Great" or "Good";

                entries.Add(new ChemistryEntry(w1, n1, w2, n2, category, rating, isPositive));
            }
        }

        return new ChemistrySnapshot(company.Name, entries);
    }

    // -------------------------------------------------------------------------
    // END OF YEAR AWARDS
    // -------------------------------------------------------------------------
    public static OfficeAwardsSnapshot LoadAwards(string? databasePath, int companyUid)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            return new OfficeAwardsSnapshot("Company", []);

        using var conn = Open(databasePath);
        var tables = GetTables(conn);
        var company = ReadCompanyInfo(conn, tables, companyUid);
        var workers = ReadWorkerLookup(conn, tables);
        var teams = ReadTeamLookup(conn, tables);
        var events = ReadEventLookup(conn, tables, companyUid);

        string ResolveWorker(int uid) => uid > 0 && workers.TryGetValue(uid, out var w) ? Text(w, "Name") : "-";
        string ResolveTeam(int uid) => uid > 0 && teams.TryGetValue(uid, out var t) ? t : "-";
        string ResolveEvent(int uid) => uid > 0 && events.TryGetValue(uid, out var e) ? e : "-";

        string ResolveField(DataRow row, string[] cols, Func<int, string> idLookup)
        {
            foreach (var col in cols)
            {
                if (!row.Table.Columns.Contains(col)) continue;
                var raw = row[col];
                if (raw is null || raw == DBNull.Value) continue;
                if (int.TryParse(Convert.ToString(raw, CultureInfo.InvariantCulture), out var id))
                {
                    if (id == 0) return "-";
                    var resolved = idLookup(id);
                    if (!string.IsNullOrWhiteSpace(resolved) && resolved != "-")
                        return resolved;
                }
                else
                {
                    var str = Convert.ToString(raw, CultureInfo.InvariantCulture)?.Trim();
                    if (!string.IsNullOrWhiteSpace(str) && str != "0")
                        return str;
                }
            }
            return "-";
        }

        var years = new List<OfficeYearAwardsSnapshot>();
        var awardTable = FirstTable(tables, "tblEndOfYearCompanyAwards");

        if (awardTable is not null)
        {
            foreach (var row in ReadTable(conn, awardTable))
            {
                var fed = FirstInt(row, "FedUID", "CompanyUID", "Fed_UID", "Company_UID", "PromotionUID");
                if (fed != companyUid) continue;

                var year = FirstInt(row, "AwardsYear");
                if (year <= 0) continue;

                string JoinWorkers(IEnumerable<string> columns)
                {
                    var names = columns.Select(col => ResolveField(row, [col], ResolveWorker)).Where(name => name != "-").ToArray();
                    return names.Length == 0 ? "-" : string.Join(" / ", names);
                }
                var matchWinner = JoinWorkers(Enumerable.Range(1, 6).Select(i => $"MatchOfTheYearCompetitor{i}"));
                var matchCard = ResolveField(row, ["MatchOfTheYearCard", "Match_Of_The_Year_Card", "MOTYCard", "MOTYEvent"], ResolveEvent);
                var matchDisplay = matchWinner != "-" && matchCard != "-" && !matchWinner.Contains(matchCard, StringComparison.OrdinalIgnoreCase)
                    ? $"{matchWinner} — {matchCard}"
                    : (matchWinner != "-" ? matchWinner : matchCard);

                var rows = new List<OfficeAwardRow>
                {
                    new("Wrestler of the Year", ResolveField(row, ["MaleOverallWrestler", "WrestlerOfTheYear", "WOTY", "MaleWrestler"], ResolveWorker), true),
                    new("Female Wrestler of the Year", ResolveField(row, ["FemaleOverallWrestler", "FemaleWrestlerOfTheYear", "FemaleWOTY", "FemaleWrestler"], ResolveWorker), true),
                    new("Tag Team of the Year", JoinWorkers(["MaleTagTeam1", "MaleTagTeam2"]), true),
                    new("Female Tag Team of the Year", JoinWorkers(["FemaleTagTeam1", "FemaleTagTeam2"]), false),
                    new("Match of the Year", matchDisplay, true),
                    new("Event of the Year", ResolveField(row, ["CardOfTheYearEvent", "EventOfTheYear", "CardOfTheYear", "ShowOfTheYear"], ResolveEvent), true),
                    new("Young Wrestler of the Year (Male)", ResolveField(row, ["MaleYoungWrestler", "YoungWrestlerMale", "YoungWrestlerOfTheYearMale", "YoungWrestler"], ResolveWorker), false),
                    new("Young Wrestler of the Year (Female)", ResolveField(row, ["FemaleYoungWrestler", "YoungWrestlerFemale", "YoungWrestlerOfTheYearFemale"], ResolveWorker), false),
                    new("Veteran of the Year (Male)", ResolveField(row, ["MaleVeteranWrestler", "VeteranMale", "VeteranOfTheYearMale", "Veteran"], ResolveWorker), false),
                    new("Veteran of the Year (Female)", ResolveField(row, ["FemaleVeteranWrestler", "VeteranFemale", "VeteranOfTheYearFemale"], ResolveWorker), false),
                    new("Manager of the Year (Male)", ResolveField(row, ["MaleManager", "ManagerMale", "ManagerOfTheYearMale", "Manager"], ResolveWorker), false),
                    new("Manager of the Year (Female)", ResolveField(row, ["FemaleManager", "ManagerFemale", "ManagerOfTheYearFemale"], ResolveWorker), false),
                    new("Announcer of the Year (Male)", ResolveField(row, ["MalePlayByPlay", "AnnouncerMale", "AnnouncerOfTheYearMale", "Announcer"], ResolveWorker), false),
                    new("Announcer of the Year (Female)", ResolveField(row, ["FemalePlayByPlay", "AnnouncerFemale", "AnnouncerOfTheYearFemale"], ResolveWorker), false),
                    new("Colour Commentator of the Year (Male)", ResolveField(row, ["MaleColourCommentator", "ColourMale", "ColorMale", "ColourCommentatorMale"], ResolveWorker), false),
                    new("Colour Commentator of the Year (Female)", ResolveField(row, ["FemaleColourCommentator", "ColourFemale", "ColorFemale", "ColourCommentatorFemale"], ResolveWorker), false),
                    new("Referee of the Year (Male)", ResolveField(row, ["MaleReferee", "RefereeMale", "RefereeOfTheYearMale", "Referee"], ResolveWorker), false),
                    new("Referee of the Year (Female)", ResolveField(row, ["FemaleReferee", "RefereeFemale", "RefereeOfTheYearFemale"], ResolveWorker), false)
                };

                years.Add(new OfficeYearAwardsSnapshot(year, company.Name, rows));
            }
        }

        if (years.Count == 0)
        {
            var currentYear = ResolveGameDate(conn, tables).Year;
            var emptyRows = new List<OfficeAwardRow>
            {
                new("Wrestler of the Year", "-", true),
                new("Female Wrestler of the Year", "-", true),
                new("Tag Team of the Year", "-", true),
                new("Match of the Year", "-", true),
                new("Event of the Year", "-", true)
            };
            years.Add(new OfficeYearAwardsSnapshot(currentYear, company.Name, emptyRows));
        }

        return new OfficeAwardsSnapshot(company.Name, years.OrderByDescending(y => y.Year).ToList());
    }

    // -------------------------------------------------------------------------
    // FIGUREHEAD
    // -------------------------------------------------------------------------
    public static OfficeFigureheadSnapshot LoadFigurehead(string? databasePath, int companyUid, string? pictureFolder)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            return new OfficeFigureheadSnapshot("Company", null, "None Assigned", null, "No figurehead is currently assigned.", "-", "-", "-", []);

        using var conn = Open(databasePath);
        var tables = GetTables(conn);
        var company = ReadCompanyInfo(conn, tables, companyUid);
        var gameDate = ResolveGameDate(conn, tables);
        var workers = ReadWorkerLookup(conn, tables);
        var contracts = ReadCompanyContracts(conn, tables, companyUid);

        var candidates = BuildWorkerOptions(contracts, workers, gameDate, pictureFolder);
        var current = company.FigureheadUid > 0
            ? candidates.FirstOrDefault(c => c.WorkerUid == company.FigureheadUid)
            : null;

        if (current is null)
        {
            return new OfficeFigureheadSnapshot(
                company.Name,
                null,
                "None Assigned",
                null,
                "You have not appointed a company figurehead yet. Choose a top star to represent the promotion.",
                "Attendance & Popularity: Neutral",
                "Merchandise Boost: None",
                "Locker Room Impact: Neutral",
                candidates);
        }

        return new OfficeFigureheadSnapshot(
            company.Name,
            current.WorkerUid,
            current.Name,
            current.Portrait,
            $"{current.Name} currently serves as the public face and figurehead of {company.Name}.",
            $"Fan Standing: {current.FanPerceptionText}",
            "Merchandise Boost: Active for company figurehead",
            $"Morale & Respect: {current.MoraleText} (Respect {current.Respect})",
            candidates);
    }

    public static bool SaveFigurehead(string? databasePath, int companyUid, int? figureheadUid)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || companyUid <= 0)
            return false;

        try
        {
            using var conn = Open(databasePath);
            var tables = GetTables(conn);
            var table = FirstTable(tables, "tblCompany", "tblFed", "tblCompanies", "tblPromotion");
            if (table is null) return false;

            var cols = GetColumns(conn, table);
            var idCol = FirstColumn(cols, "FedUID", "UID", "CompanyUID", "ID");
            var figCol = FirstColumn(cols, "Figurehead", "FigureheadUID", "Figurehead_UID");
            if (idCol is null || figCol is null) return false;

            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"UPDATE [{table}] SET [{figCol}] = ? WHERE [{idCol}] = ?";
            cmd.Parameters.AddWithValue("@p1", figureheadUid ?? 0);
            cmd.Parameters.AddWithValue("@p2", companyUid);
            return cmd.ExecuteNonQuery() > 0;
        }
        catch
        {
            return false;
        }
    }

    // -------------------------------------------------------------------------
    // INNER CIRCLE
    // -------------------------------------------------------------------------
    public static OfficeInnerCircleSnapshot LoadInnerCircle(string? databasePath, int companyUid, string? pictureFolder)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            return new OfficeInnerCircleSnapshot("Company", [], []);

        using var conn = Open(databasePath);
        var tables = GetTables(conn);
        var company = ReadCompanyInfo(conn, tables, companyUid);
        var gameDate = ResolveGameDate(conn, tables);
        var workers = ReadWorkerLookup(conn, tables);
        var contracts = ReadCompanyContracts(conn, tables, companyUid);

        var eligible = BuildWorkerOptions(contracts, workers, gameDate, pictureFolder);
        var byId = eligible.ToDictionary(w => w.WorkerUid, w => w);

        var key = SessionKey(databasePath, companyUid);
        if (!SessionInnerCircle.TryGetValue(key, out var roleMap))
        {
            roleMap = ReadStoredInnerCircle(conn, tables, companyUid);
            SessionInnerCircle[key] = roleMap;
        }

        List<InnerCircleMemberItem> MembersFor(string roleKey)
        {
            if (!roleMap.TryGetValue(roleKey, out var ids)) return [];
            return ids
                .Where(byId.ContainsKey)
                .Select(id => new InnerCircleMemberItem(id, byId[id].Name, byId[id].Portrait))
                .ToList();
        }

        var roles = new List<InnerCircleRoleSlot>
        {
            new("LockerRoomLeaders", "Locker Room Leaders", "Respected veterans who set the backstage standard and keep morale steady.", 5, MembersFor("LockerRoomLeaders")),
            new("ChiefEnforcers", "Chief Enforcers", "Tough, respected locker room figures who deter backstage incidents.", 3, MembersFor("ChiefEnforcers")),
            new("HeadRoadAgent", "Head Road Agent", "Leads match layout and agent feedback across your events.", 1, MembersFor("HeadRoadAgent")),
            new("HeadTrainer", "Head Trainer", "Guides fundamentals and in-ring polish for developing talent.", 1, MembersFor("HeadTrainer")),
            new("HeadScout", "Head Scout", "Identifies emerging talent and evaluates outside prospects.", 1, MembersFor("HeadScout")),
            new("HeadOfMedical", "Head of Medical", "Oversees injury recovery timelines and backstage health protocols.", 1, MembersFor("HeadOfMedical"))
        };

        return new OfficeInnerCircleSnapshot(company.Name, roles, eligible);
    }

    public static bool SaveInnerCircleRole(string? databasePath, int companyUid, string roleKey, IReadOnlyList<int> workerUids)
    {
        var key = SessionKey(databasePath, companyUid);
        if (!SessionInnerCircle.TryGetValue(key, out var roleMap))
        {
            roleMap = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
            SessionInnerCircle[key] = roleMap;
        }

        roleMap[roleKey] = workerUids.Where(id => id > 0).Distinct().ToList();

        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || companyUid <= 0)
            return true;

        try
        {
            using var conn = Open(databasePath);
            var tables = GetTables(conn);
            var table = FirstTable(tables, "tblInnerCircle", "tblCompanyInnerCircle");
            if (table is null) return true;

            var cols = GetColumns(conn, table);
            var fedCol = FirstColumn(cols, "FedUID", "CompanyUID", "Fed_UID", "Company_UID");
            var roleCol = FirstColumn(cols, "RoleKey", "Role", "Position");
            var workerCol = FirstColumn(cols, "Employee", "WorkerUID", "Worker_UID", "Worker");
            if (fedCol is null || roleCol is null || workerCol is null) return true;

            using (var del = conn.CreateCommand())
            {
                del.CommandText = $"DELETE FROM [{table}] WHERE [{fedCol}] = ? AND [{roleCol}] = ?";
                del.Parameters.AddWithValue("@p1", companyUid);
                del.Parameters.AddWithValue("@p2", roleKey);
                del.ExecuteNonQuery();
            }

            foreach (var uid in roleMap[roleKey])
            {
                using var ins = conn.CreateCommand();
                ins.CommandText = $"INSERT INTO [{table}] ([{fedCol}], [{roleCol}], [{workerCol}]) VALUES (?, ?, ?)";
                ins.Parameters.AddWithValue("@p1", companyUid);
                ins.Parameters.AddWithValue("@p2", roleKey);
                ins.Parameters.AddWithValue("@p3", uid);
                ins.ExecuteNonQuery();
            }

            return true;
        }
        catch
        {
            return true;
        }
    }

    private static Dictionary<string, List<int>> ReadStoredInnerCircle(OleDbConnection conn, HashSet<string> tables, int companyUid)
    {
        var map = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
        var table = FirstTable(tables, "tblInnerCircle", "tblCompanyInnerCircle");
        if (table is null) return map;

        foreach (var row in ReadTable(conn, table))
        {
            var fed = FirstInt(row, "FedUID", "CompanyUID", "Fed_UID", "Company_UID");
            if (fed > 0 && fed != companyUid) continue;
            var role = Text(row, "RoleKey", "Role", "Position");
            var uid = FirstInt(row, "Employee", "WorkerUID", "Worker_UID", "Worker");
            if (string.IsNullOrWhiteSpace(role) || uid <= 0) continue;

            if (!map.TryGetValue(role, out var list))
            {
                list = [];
                map[role] = list;
            }
            if (!list.Contains(uid)) list.Add(uid);
        }

        return map;
    }

    // -------------------------------------------------------------------------
    // ROSTER
    // -------------------------------------------------------------------------
    public static OfficeRosterSnapshot LoadRoster(string? databasePath, int companyUid, string? pictureFolder)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            return new OfficeRosterSnapshot("Company", [], ["All Brands"]);

        using var conn = Open(databasePath);
        var tables = GetTables(conn);
        var company = ReadCompanyInfo(conn, tables, companyUid);
        var workers = ReadWorkerLookup(conn, tables);
        var contracts = ReadCompanyContracts(conn, tables, companyUid);
        var brands = ReadBrands(conn, tables, companyUid);
        var brandBySlot = brands.ToDictionary(b => b.SlotIndex, b => b.Name);

        var items = new List<OfficeRosterWorkerItem>();
        foreach (var c in contracts)
        {
            var contractUid = FirstInt(c, "UID", "ContractUID", "ID");
            var workerUid = FirstInt(c, "Employee", "WorkerUID", "Worker_UID", "Worker");
            if (workerUid <= 0) continue;
            workers.TryGetValue(workerUid, out var w);
            var name = Text(c, "Name") is { Length: > 0 } cn ? cn : Text(w, "Name");
            if (string.IsNullOrWhiteSpace(name)) continue;

            var slot = FirstInt(c, "Brand", "BrandSlot", "BrandUID", "Brand_UID");
            var brandName = slot > 0 && brandBySlot.TryGetValue(slot, out var bn) ? bn : "Unassigned";
            var alignment = ResolveAlignment(c);
            var role = Text(c, "Role", "Position", "Push") is { Length: > 0 } rl ? rl : "Wrestler";
            var pop = AveragePop(w);
            var perception = ResolveFanPerception(c, pop);
            var morale = FirstInt(c, "Morale", "Happiness");
            if (morale <= 0) morale = 65;
            var isActive = !Bool(c, "Inactive", "OnHiatus", "Injured");
            var isFemale = ResolveIsFemale(w);
            var portrait = LoadWorkerPortrait(pictureFolder, Text(c, "Picture") is { Length: > 0 } cp ? cp : Text(w, "Picture"));

            items.Add(new OfficeRosterWorkerItem(contractUid, workerUid, name, alignment, role, brandName, perception, pop, morale, isActive, isFemale, portrait));
        }

        var brandNames = new List<string> { "All Brands" };
        brandNames.AddRange(brands.Select(b => b.Name));
        if (items.Any(i => i.BrandName == "Unassigned"))
            brandNames.Add("Unassigned");

        return new OfficeRosterSnapshot(
            company.Name,
            items.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList(),
            brandNames.Distinct(StringComparer.OrdinalIgnoreCase).ToList());
    }

    public static bool ToggleWorkerAlignment(string? databasePath, int contractUid, string newAlignment)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || contractUid <= 0)
            return false;

        try
        {
            using var conn = Open(databasePath);
            var tables = GetTables(conn);
            var table = FirstTable(tables, "tblContract", "tblContracts");
            if (table is null) return false;

            var cols = GetColumns(conn, table);
            var idCol = FirstColumn(cols, "UID", "ContractUID", "ID");
            var alignCol = FirstColumn(cols, "Alignment", "Disposition", "FaceHeel", "Heel");
            if (idCol is null || alignCol is null) return false;

            object value = alignCol.Equals("Heel", StringComparison.OrdinalIgnoreCase)
                ? newAlignment.Equals("Heel", StringComparison.OrdinalIgnoreCase)
                : newAlignment;

            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"UPDATE [{table}] SET [{alignCol}] = ? WHERE [{idCol}] = ?";
            cmd.Parameters.AddWithValue("@p1", value);
            cmd.Parameters.AddWithValue("@p2", contractUid);
            return cmd.ExecuteNonQuery() > 0;
        }
        catch
        {
            return false;
        }
    }

    // -------------------------------------------------------------------------
    // STABLES
    // -------------------------------------------------------------------------
    public static OfficeStablesSnapshot LoadStables(string? databasePath, int companyUid, string? pictureFolder)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            return new OfficeStablesSnapshot("Company", [], []);

        using var conn = Open(databasePath);
        var tables = GetTables(conn);
        var company = ReadCompanyInfo(conn, tables, companyUid);
        var gameDate = ResolveGameDate(conn, tables);
        var workers = ReadWorkerLookup(conn, tables);
        var contracts = ReadCompanyContracts(conn, tables, companyUid);
        var eligible = BuildWorkerOptions(contracts, workers, gameDate, pictureFolder);
        var byId = eligible.ToDictionary(w => w.WorkerUid, w => w);

        var stables = new List<OfficeStableItem>();
        var stableTable = FirstTable(tables, "tblStable", "tblStables");
        if (stableTable is not null)
        {
            foreach (var row in ReadTable(conn, stableTable))
            {
                var fed = FirstInt(row, "FedUID", "CompanyUID", "Fed_UID", "Company_UID", "PromotionUID");
                if (fed > 0 && fed != companyUid) continue;

                var uid = FirstInt(row, "UID", "StableUID", "ID");
                var name = Text(row, "Name", "StableName");
                if (string.IsNullOrWhiteSpace(name)) continue;

                var isActive = !row.Table.Columns.Contains("Active") || Bool(row, "Active");
                var alignment = Text(row, "Alignment", "Disposition") is { Length: > 0 } al ? al : "Heel";
                var formed = Text(row, "Formed", "FormedDate", "Created") is { Length: > 0 } fm ? fm : gameDate.ToString("MMM yyyy", CultureInfo.InvariantCulture);

                var members = new List<OfficeStableMemberItem>();
                for (var i = 1; i <= 10; i++)
                {
                    var mUid = FirstInt(row, $"Member{i}", $"Worker{i}", $"Member_{i}", $"Worker_{i}");
                    if (mUid <= 0) continue;
                    var role = i == 1 ? "Leader" : "Member";
                    if (byId.TryGetValue(mUid, out var opt))
                        members.Add(new OfficeStableMemberItem(mUid, opt.Name, role, opt.Portrait));
                    else if (workers.TryGetValue(mUid, out var wr))
                        members.Add(new OfficeStableMemberItem(mUid, Text(wr, "Name"), role, LoadWorkerPortrait(pictureFolder, Text(wr, "Picture"))));
                }

                stables.Add(new OfficeStableItem(uid, name, isActive, alignment, formed, members));
            }
        }

        return new OfficeStablesSnapshot(company.Name, stables.OrderByDescending(s => s.IsActive).ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList(), eligible);
    }

    public static bool CreateStable(string? databasePath, int companyUid, string name, string alignment, IReadOnlyList<int> memberUids)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || string.IsNullOrWhiteSpace(name))
            return false;

        try
        {
            using var conn = Open(databasePath);
            var tables = GetTables(conn);
            var table = FirstTable(tables, "tblStable", "tblStables");
            if (table is null) return false;

            var cols = GetColumns(conn, table);
            var insertCols = new List<string>();
            var values = new List<object>();

            void AddIfPresent(object val, params string[] candidates)
            {
                var col = FirstColumn(cols, candidates);
                if (col is null || insertCols.Contains(col, StringComparer.OrdinalIgnoreCase)) return;
                insertCols.Add(col);
                values.Add(val);
            }

            AddIfPresent(companyUid, "FedUID", "CompanyUID", "Fed_UID", "Company_UID", "PromotionUID");
            AddIfPresent(name.Trim(), "Name", "StableName");
            AddIfPresent(true, "Active");
            AddIfPresent(alignment, "Alignment", "Disposition");

            for (var i = 0; i < Math.Min(memberUids.Count, 10); i++)
                AddIfPresent(memberUids[i], $"Member{i + 1}", $"Worker{i + 1}", $"Member_{i + 1}", $"Worker_{i + 1}");

            if (insertCols.Count < 2) return false;

            var colSql = string.Join(", ", insertCols.Select(c => $"[{c}]"));
            var paramSql = string.Join(", ", insertCols.Select(_ => "?"));

            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"INSERT INTO [{table}] ({colSql}) VALUES ({paramSql})";
            for (var i = 0; i < values.Count; i++)
                cmd.Parameters.AddWithValue($"@p{i}", values[i]);

            return cmd.ExecuteNonQuery() > 0;
        }
        catch
        {
            return false;
        }
    }

    public static bool SetStableActive(string? databasePath, int stableUid, bool isActive)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || stableUid <= 0)
            return false;

        try
        {
            using var conn = Open(databasePath);
            var tables = GetTables(conn);
            var table = FirstTable(tables, "tblStable", "tblStables");
            if (table is null) return false;

            var cols = GetColumns(conn, table);
            var idCol = FirstColumn(cols, "UID", "StableUID", "ID");
            var activeCol = FirstColumn(cols, "Active");
            if (idCol is null || activeCol is null) return false;

            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"UPDATE [{table}] SET [{activeCol}] = ? WHERE [{idCol}] = ?";
            cmd.Parameters.AddWithValue("@p1", isActive);
            cmd.Parameters.AddWithValue("@p2", stableUid);
            return cmd.ExecuteNonQuery() > 0;
        }
        catch
        {
            return false;
        }
    }

    public static bool DeleteStable(string? databasePath, int stableUid)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || stableUid <= 0)
            return false;

        try
        {
            using var conn = Open(databasePath);
            var tables = GetTables(conn);
            var table = FirstTable(tables, "tblStable", "tblStables");
            if (table is null) return false;

            var cols = GetColumns(conn, table);
            var idCol = FirstColumn(cols, "UID", "StableUID", "ID");
            if (idCol is null) return false;

            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"DELETE FROM [{table}] WHERE [{idCol}] = ?";
            cmd.Parameters.AddWithValue("@p1", stableUid);
            return cmd.ExecuteNonQuery() > 0;
        }
        catch
        {
            return false;
        }
    }

    // -------------------------------------------------------------------------
    // SHARED HELPERS
    // -------------------------------------------------------------------------
    private static List<OfficeWorkerOption> BuildWorkerOptions(
        IReadOnlyList<DataRow> contracts,
        IReadOnlyDictionary<int, DataRow> workers,
        DateTime gameDate,
        string? pictureFolder)
    {
        var seen = new HashSet<int>();
        var list = new List<OfficeWorkerOption>();

        foreach (var c in contracts)
        {
            var uid = FirstInt(c, "Employee", "WorkerUID", "Worker_UID", "Worker");
            if (uid <= 0 || !seen.Add(uid)) continue;
            workers.TryGetValue(uid, out var w);

            var name = Text(c, "Name") is { Length: > 0 } cn ? cn : Text(w, "Name");
            if (string.IsNullOrWhiteSpace(name)) continue;

            var portrait = LoadWorkerPortrait(pictureFolder, Text(c, "Picture") is { Length: > 0 } cp ? cp : Text(w, "Picture"));
            var personality = ResolvePersonality(w);
            var age = ResolveAge(w, gameDate);
            var pop = AveragePop(w);
            var perception = ResolveFanPerception(c, pop);
            var morale = ResolveMoraleText(c);
            var availability = ResolveAvailabilityText(c, w);
            var toughness = FirstInt(w, "Toughness", "Resilience", "Power");
            if (toughness <= 0) toughness = 50;
            var respect = FirstInt(w, "Respect", "Reputation");
            if (respect <= 0) respect = 50;
            var psychology = FirstInt(w, "Psychology");
            if (psychology <= 0) psychology = 50;
            var basics = FirstInt(w, "Basics");
            if (basics <= 0) basics = 50;
            var experience = ResolveExperienceYears(w, gameDate);
            var isFemale = ResolveIsFemale(w);

            list.Add(new OfficeWorkerOption(
                uid,
                name,
                portrait,
                personality,
                age,
                perception,
                morale,
                availability,
                toughness,
                respect,
                psychology,
                basics,
                experience,
                isFemale));
        }

        return list.OrderBy(w => w.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static CompanyMeta ReadCompanyInfo(OleDbConnection conn, HashSet<string> tables, int companyUid)
    {
        var table = FirstTable(tables, "tblFed", "tblCompany", "tblCompanies", "tblPromotion");
        if (table is null) return new CompanyMeta(companyUid, "Company", 0, 0, 0, 0);

        foreach (var row in ReadTable(conn, table))
        {
            var uid = FirstInt(row, "FedUID", "UID", "CompanyUID", "ID");
            if (uid != companyUid) continue;

            var name = Text(row, "Name", "FedName", "CompanyName") is { Length: > 0 } n ? n : "Company";
            var headBooker = FirstInt(row, "Booker", "HeadBooker", "HeadBookerUID", "BookerUID");
            var owner = FirstInt(row, "Owner", "OwnerUID");
            var figurehead = FirstInt(row, "Figurehead", "FigureheadUID", "Figurehead_UID");
            var ce = FirstInt(row, "CreativeEnergy", "Creative_Energy", "StoredCE");
            var powerTable = FirstTable(tables, "tblCompanyPower");
            if (powerTable is not null)
            {
                var power = ReadTable(conn, powerTable).FirstOrDefault(r => FirstInt(r, "FedUID") == uid);
                if (power is not null)
                {
                    headBooker = FirstInt(power, "HeadBooker");
                    owner = FirstInt(power, "Owner");
                    var storedFigurehead = FirstInt(power, "Figurehead");
                    if (storedFigurehead > 0) figurehead = storedFigurehead;
                }
            }
            return new CompanyMeta(uid, name, headBooker, owner, figurehead, ce);
        }

        return new CompanyMeta(companyUid, "Company", 0, 0, 0, 0);
    }

    private static DateTime ResolveGameDate(OleDbConnection conn, HashSet<string> tables)
    {
        var table = FirstTable(tables, "tblInfo", "tblDatabaseInfo", "tblDatabaseDetails", "tblSaveInfo", "tblWorld");
        if (table is not null)
        {
            var first = ReadTable(conn, table).FirstOrDefault();
            var dt = Date(first, "CurrentGameDate", "GameStartDate", "CurrentDate", "GameDate", "Date", "StartDate");
            if (dt.HasValue) return dt.Value;
            var month = FirstInt(first, "GameStartMonth");
            var year = FirstInt(first, "GameStartYear");
            if (month is >= 1 and <= 12 && year is >= 1900 and <= 2500) return new DateTime(year, month, 1);
        }
        return new DateTime(2026, 1, 1);
    }

    private static Dictionary<int, DataRow> ReadWorkerLookup(OleDbConnection conn, HashSet<string> tables)
    {
        var dict = new Dictionary<int, DataRow>();
        var table = FirstTable(tables, "tblWorker", "tblWorkers");
        if (table is null) return dict;

        foreach (var row in ReadTable(conn, table))
        {
            var uid = FirstInt(row, "WorkerUID", "UID", "ID");
            if (uid > 0 && !dict.ContainsKey(uid))
                dict[uid] = row;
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

    private static List<BrandInfo> ReadBrands(OleDbConnection conn, HashSet<string> tables, int companyUid)
    {
        var list = new List<BrandInfo>();
        var table = FirstTable(tables, "tblCompanyBrand");
        if (table is null) return list;

        var slot = 1;
        foreach (var row in ReadTable(conn, table))
        {
            var fed = FirstInt(row, "FedUID", "CompanyUID", "Fed_UID", "Company_UID", "PromotionUID");
            if (fed != companyUid) continue;
            var uid = FirstInt(row, "UID", "BrandUID", "ID");
            var name = Text(row, "Name", "BrandName", "Brand_Name");
            if (uid <= 0 || string.IsNullOrWhiteSpace(name)) continue;
            var explicitSlot = FirstInt(row, "Slot", "BrandSlot", "BrandNumber");
            list.Add(new BrandInfo(uid, uid, name, 0));
            slot++;
        }

        return list;
    }

    private static Dictionary<int, string> ReadTeamLookup(OleDbConnection conn, HashSet<string> tables)
    {
        var dict = new Dictionary<int, string>();
        var table = FirstTable(tables, "tblTeam", "tblTeams", "tblTagTeam", "tblTagTeams");
        if (table is null) return dict;

        foreach (var row in ReadTable(conn, table))
        {
            var uid = FirstInt(row, "UID", "TeamUID", "ID");
            var name = Text(row, "Name", "TeamName");
            if (uid > 0 && !string.IsNullOrWhiteSpace(name) && !dict.ContainsKey(uid))
                dict[uid] = name;
        }
        return dict;
    }

    private static Dictionary<int, string> ReadEventLookup(OleDbConnection conn, HashSet<string> tables, int companyUid)
    {
        var dict = new Dictionary<int, string>();
        foreach (var candidate in new[] { "tblEvent", "tblEvents", "tblCompanyEvent", "tblTVShow" })
        {
            var actual = tables.FirstOrDefault(t => t.Equals(candidate, StringComparison.OrdinalIgnoreCase));
            if (actual is null) continue;

            var rows = ReadTable(conn, actual);
            // Prefer this company's events first
            foreach (var row in rows.OrderByDescending(r => FirstInt(r, "FedUID", "CompanyUID", "Fed_UID", "Company_UID") == companyUid))
            {
                var uid = FirstInt(row, "UID", "EventUID", "ShowUID", "ID");
                var name = Text(row, "Name", "EventName", "ShowName");
                if (uid > 0 && !string.IsNullOrWhiteSpace(name) && !dict.ContainsKey(uid))
                    dict[uid] = name;
            }
        }
        return dict;
    }

    private static List<RelationshipRow> ReadRelationships(OleDbConnection conn, HashSet<string> tables)
    {
        var list = new List<RelationshipRow>();
        if (!tables.Contains("tblWorkerRelationship")) return list;
        foreach (var row in ReadTable(conn, "tblWorkerRelationship"))
        {
            var w1 = FirstInt(row, "Worker 1");
            var w2 = FirstInt(row, "Worker 2");
            if (w1 <= 0 || w2 <= 0) continue;
            void Add(string field, IReadOnlyList<PWR.Editor.WorkerOption> options, int negativeFrom)
            {
                var code = FirstInt(row, field);
                var label = options.FirstOrDefault(o => o.Code == code)?.Label;
                if (code > 0 && !string.IsNullOrWhiteSpace(label))
                    list.Add(new RelationshipRow(w1, w2, label, code < negativeFrom));
            }
            Add("FamilyRelationship", PWR.Editor.DatabaseClassificationCatalog.FamilyRelationship, int.MaxValue);
            Add("PersonalRelationship", PWR.Editor.DatabaseClassificationCatalog.PersonalRelationship, 6);
            Add("ProfessionalRelationship", PWR.Editor.DatabaseClassificationCatalog.ProfessionalRelationship, 6);
            Add("RomanticRelationship", PWR.Editor.DatabaseClassificationCatalog.RomanticRelationship, 4);
        }
        return list;
    }

    private static int ResolveBookingSkill(DataRow? w)
    {
        var explicitSkill = FirstInt(w, "BookingSkill", "Booking_Skill", "Booking", "BookerSkill");
        if (explicitSkill > 0) return Math.Clamp(explicitSkill, 1, 100);

        var psy = FirstInt(w, "Psychology");
        var rep = FirstInt(w, "Respect", "Reputation");
        var cha = FirstInt(w, "Charisma");
        if (psy > 0 || rep > 0 || cha > 0)
            return Math.Clamp((int)Math.Round(psy * 0.55 + rep * 0.25 + cha * 0.20), 25, 99);

        return 55;
    }

    private static string ResolvePersonality(DataRow? w)
    {
        var p = Text(w, "Personality", "PersonalityType", "Personality_Type");
        if (!string.IsNullOrWhiteSpace(p)) return p;

        var prof = FirstInt(w, "Professional", "Professionalism");
        var driven = FirstInt(w, "Driven", "Ambition");
        var loyal = FirstInt(w, "Loyal", "Loyalty");
        if (driven >= 75) return "Driven";
        if (loyal >= 75) return "Stalwart";
        if (prof >= 70) return "Professional";
        return "Professional";
    }

    private static int ResolveAge(DataRow? w, DateTime gameDate)
    {
        var age = FirstInt(w, "Age");
        if (age is >= 16 and <= 90) return age;

        var dob = Date(w, "BirthDate", "DateOfBirth", "DOB", "Born");
        if (dob.HasValue)
        {
            var computed = gameDate.Year - dob.Value.Year;
            if (dob.Value.Date > gameDate.AddYears(-computed)) computed--;
            if (computed is >= 16 and <= 90) return computed;
        }

        var birthYear = FirstInt(w, "BirthYear", "BornYear");
        if (birthYear is >= 1930 and <= 2015)
            return Math.Clamp(gameDate.Year - birthYear, 18, 85);

        return 30;
    }

    private static int ResolveExperienceYears(DataRow? w, DateTime gameDate)
    {
        var exp = FirstInt(w, "Experience", "YearsPro");
        if (exp > 0) return exp;
        var debutYear = FirstInt(w, "DebutYear", "Debut");
        if (debutYear is >= 1950 and <= 2030)
            return Math.Max(0, gameDate.Year - debutYear);
        return 6;
    }

    private static string ResolveFanPerception(DataRow? contractRow, int pop)
    {
        var explicitPerception = Text(contractRow, "Perception", "Push", "CardPosition");
        if (!string.IsNullOrWhiteSpace(explicitPerception))
            return explicitPerception.StartsWith("a ", StringComparison.OrdinalIgnoreCase) || explicitPerception.StartsWith("an ", StringComparison.OrdinalIgnoreCase)
                ? explicitPerception
                : $"a {explicitPerception.ToLowerInvariant()}";

        return pop switch
        {
            >= 80 => "a major star",
            >= 68 => "a star",
            >= 55 => "a well known performer",
            >= 40 => "a recognizable performer",
            _ => "an unimportant performer"
        };
    }

    private static string ResolveMoraleText(DataRow? contractRow)
    {
        var morale = FirstInt(contractRow, "Morale", "Happiness");
        if (morale <= 0) return "Is pleased";
        return morale switch
        {
            >= 85 => "Is ecstatic",
            >= 70 => "Is happy",
            >= 55 => "Is pleased",
            >= 40 => "Is neutral",
            >= 25 => "Is irritated",
            _ => "Is furious"
        };
    }

    private static string ResolveAvailabilityText(DataRow? contractRow, DataRow? workerRow)
    {
        if (Bool(contractRow, "Injured") || Bool(workerRow, "Injured")) return "Currently injured";
        if (Bool(contractRow, "OnHiatus", "Hiatus") || Bool(workerRow, "OnHiatus", "Hiatus")) return "Currently on hiatus";
        if (Bool(contractRow, "Suspended")) return "Currently suspended";
        return "Currently available";
    }

    private static string ResolveAlignment(DataRow? contractRow)
    {
        var txt = Text(contractRow, "Alignment", "Disposition", "FaceHeel");
        if (!string.IsNullOrWhiteSpace(txt))
            return txt.Contains("Heel", StringComparison.OrdinalIgnoreCase) ? "Heel" : "Face";
        return Bool(contractRow, "Heel") ? "Heel" : "Face";
    }

    private static bool ResolveIsFemale(DataRow? w)
    {
        var g = Text(w, "Gender", "Sex");
        if (!string.IsNullOrWhiteSpace(g))
            return g.StartsWith("F", StringComparison.OrdinalIgnoreCase);
        return Bool(w, "Female", "IsFemale");
    }

    private static int AveragePop(DataRow? w)
    {
        if (w is null) return 45;
        var cols = w.Table.Columns.Cast<DataColumn>()
            .Select(c => c.ColumnName)
            .Where(c => c.Contains("Pop", StringComparison.OrdinalIgnoreCase) || c.Contains("Over", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var vals = new List<int>();
        foreach (var col in cols)
        {
            var v = Int(w, col);
            if (v > 0) vals.Add(v);
        }

        return vals.Count > 0 ? (int)Math.Round(vals.Average()) : 45;
    }

    private static ImageSource? LoadWorkerPortrait(string? pictureFolder, string? pictureName)
    {
        if (string.IsNullOrWhiteSpace(pictureFolder) || string.IsNullOrWhiteSpace(pictureName))
            return null;

        var candidates = new[]
        {
            AvatarSelectionService.ResolveWorkerPicturePath(Path.GetFileName(pictureName), pictureFolder),
            Path.Combine(GamePaths.Pictures, pictureFolder, "Workers", Path.GetFileName(pictureName)),
            Path.Combine(pictureFolder, "People", pictureName),
            Path.Combine(pictureFolder, "Workers", pictureName),
            Path.Combine(pictureFolder, pictureName)
        };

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

    private static HashSet<string> GetColumns(OleDbConnection conn, string tableName)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using var schema = conn.GetOleDbSchemaTable(OleDbSchemaGuid.Columns, [null, null, tableName, null]);
        if (schema is null) return set;
        foreach (DataRow row in schema.Rows)
        {
            var name = Convert.ToString(row["COLUMN_NAME"], CultureInfo.InvariantCulture);
            if (!string.IsNullOrWhiteSpace(name)) set.Add(name);
        }
        return set;
    }

    private static string? FirstTable(HashSet<string> tables, params string[] candidates) =>
        candidates.Select(c => tables.FirstOrDefault(t => t.Equals(c, StringComparison.OrdinalIgnoreCase))).FirstOrDefault(t => t is not null);

    private static string? FirstColumn(HashSet<string> cols, params string[] candidates) =>
        candidates.Select(c => cols.FirstOrDefault(x => x.Equals(c, StringComparison.OrdinalIgnoreCase))).FirstOrDefault(x => x is not null);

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

    private static int Int(DataRow? row, string col)
    {
        if (row is null || !row.Table.Columns.Contains(col)) return 0;
        var val = row[col];
        if (val is null || val == DBNull.Value) return 0;
        return int.TryParse(Convert.ToString(val, CultureInfo.InvariantCulture), out var n) ? n : 0;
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