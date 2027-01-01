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
using PWR.ViewModels;
using PWR.Gameplay.Attributes;
using PWR.Gameplay.Management;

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
    public string PersonalityText => string.IsNullOrWhiteSpace(Personality) ? "" : $"Has {Personality} personality type";
    public string AgeText => $"{Age} years old";
    public string FanPerceptionText => string.IsNullOrWhiteSpace(FanPerception) ? "" : $"Is considered {FanPerception} by the fans";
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
    public string Role { get; init; } = "";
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
    public string TypeLabel => Category switch
    {
        "Fighting Against" or "Opponents" => "Opponents",
        "Teaming With" or "Tag Team" or "Tag Partners" => "Tag Partners",
        "Managing" or "Manager" => "Manager",
        "Commentating With" or "Announce Team" => "Announce Team",
        _ => Category
    };

    public string Participants => TypeLabel == "Manager"
        ? $"{Worker1Name} managing {Worker2Name}"
        : $"{Worker1Name} & {Worker2Name}";

    public string Note => (TypeLabel, RatingLabel) switch
    {
        ("Opponents", "Great") => "Have great chemistry when fighting each other, consistently lifting match ratings.",
        ("Opponents", "Good") => "Have good chemistry when wrestling each other in singles competition.",
        ("Opponents", "Poor") => "Have awkward timing together and struggle to find rhythm as opponents.",
        ("Opponents", "Awful") => "Have awful chemistry when facing each other; avoid booking in featured matches.",

        ("Tag Partners", "Great") => "Have great chemistry when teaming together, boosting tag team timing and crowd heat.",
        ("Tag Partners", "Good") => "Have good chemistry as tag team partners with crisp double-team pacing.",
        ("Tag Partners", "Poor") => "Have poor chemistry as tag team partners due to clashing ring styles.",
        ("Tag Partners", "Awful") => "Have awful chemistry as a tag team and consistently drag down tag bouts.",

        ("Manager", "Great") => "Have great chemistry as manager and client, adding polish to promos and ringside segments.",
        ("Manager", "Good") => "Have good chemistry together during interviews and ringside appearances.",
        ("Manager", "Poor") => "Have poor chemistry as a pairing, slightly dragging down segment grades.",
        ("Manager", "Awful") => "Have awful chemistry as manager and client; the pairing actively hurts segments.",

        ("Announce Team", "Great") => "Have great chemistry at the commentary desk, elevating broadcast presentation.",
        ("Announce Team", "Good") => "Have good chemistry at the commentary desk, giving broadcasts a smoother flow.",
        ("Announce Team", "Poor") => "Have poor chemistry on commentary and occasionally step on each other's calls.",
        ("Announce Team", "Awful") => "Have awful chemistry at the announce desk, noticeably hurting broadcast flow.",

        (_, "Neutral") => "Have neutral chemistry together with no major bonus or penalty.",
        _ => $"{TypeLabel}: {RatingLabel}"
    };

    public string EffectLabel => RatingLabel switch
    {
        "Great" => "GREAT (+)",
        "Good" => "GOOD (+)",
        "Neutral" => "NEUTRAL",
        "Poor" => "POOR (-)",
        "Awful" => "AWFUL (--)",
        _ => RatingLabel.ToUpperInvariant()
    };

    // 4 = Great (Gold), 3 = Good (Green), 2 = Poor (Red), 1 = Awful (Bright Red), 0 = Neutral (Gray)
    public int EffectRank => RatingLabel switch
    {
        "Great" => 4,
        "Good" => 3,
        "Neutral" => 0,
        "Poor" => 2,
        "Awful" => 1,
        _ => 0
    };
}

public record ChemistrySnapshot(
    string CompanyName,
    IReadOnlyList<ChemistryEntry> Entries);

public record OfficeAwardRow(string AwardName, string Winner, bool IsHighlight = false);

public record OfficeYearAwardsSnapshot(int Year, string CompanyName, IReadOnlyList<OfficeAwardRow> Rows)
{
    public string YearDisplay => Year.ToString();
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
    public int StarQuality { get; init; } = 50;
    public int Charisma { get; init; } = 50;
    public int Popularity { get; init; } = 50;
    public string PersonalityText => string.IsNullOrWhiteSpace(Personality) ? "" : $"Has {Personality} personality type";
    public string AgeText => $"{Age} years old";
    public string FanPerceptionText => string.IsNullOrWhiteSpace(FanPerception) ? "" : $"Is considered {FanPerception} by the fans";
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
    IReadOnlyList<OfficeWorkerOption> Candidates)
{
    public int? HeirUid { get; init; }
    public string HeirName { get; init; } = "";
    public ImageSource? HeirPortrait { get; init; }
    public IReadOnlyList<OfficeWorkerOption> HeirCandidates { get; init; } = [];
    public IReadOnlyDictionary<int, FigureheadAssessment> Assessments { get; init; } = new Dictionary<int, FigureheadAssessment>();
    public IReadOnlySet<int> FigureheadEligible { get; init; } = new HashSet<int>();
    public IReadOnlySet<int> HeirEligible { get; init; } = new HashSet<int>();
    public int FigureheadDays { get; init; }
    public int HeirDays { get; init; }
    public string? DataIssue { get; init; }

}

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
    ImageSource? Portrait)
{
    public string ShortName { get; init; } = Name;
    public string Headline { get; init; } = Name;
    public string Bio { get; init; } = "";
    public string RoleText => Role;
    public string BuildText { get; init; } = "";
    public string StyleText { get; init; } = "";
    public string ExperienceText { get; init; } = "";
    public string BasedInText { get; init; } = "";
    public string PersonalityText { get; init; } = "";
    public bool IsWrestler { get; init; }
    public bool IsHeel => Alignment == "Heel";
    public string PerceptionText { get; init; } = "";
    public string PushText { get; init; } = "";
    public string AlignmentText => string.IsNullOrWhiteSpace(Alignment) ? "" : $"Works {Alignment.ToLowerInvariant()}";
    public string DivisionText { get; init; } = "";
    public string SizeClassText { get; init; } = "";
    public string GimmickText { get; init; } = "";
    public string MoraleText { get; init; } = "";
    public string AvailabilityText { get; init; } = "";
    public string EmploymentStatusText { get; init; } = "";
    public string TitlesAndHonoursText { get; init; } = "";
    public IReadOnlyList<OfficeRosterField> Skills { get; init; } = [];
    public IReadOnlyList<OfficeRosterField> PopularityAreas { get; init; } = [];
    public ContractDisplay? Contract { get; init; }
    public IReadOnlyList<string> Attributes { get; init; } = [];
    public IReadOnlyList<string> RecentNews { get; init; } = [];
    public ImageSource? Backdrop { get; init; }
}

public record OfficeRosterField(string Label, string Value);

public record OfficeRosterSnapshot(
    string CompanyName,
    IReadOnlyList<OfficeRosterWorkerItem> Workers,
    IReadOnlyList<string> BrandNames);

public record OfficeStableMemberItem(int WorkerUid, string Name, string Role, ImageSource? Portrait)
{
    public int SlotIndex { get; init; }
}

public record OfficeStableSlot(int Index, OfficeStableMemberItem? Member)
{
    public bool IsOccupied => Member is not null;
    public string EmptyWatermark => "";
    public ImageSource? Portrait => Member?.Portrait;
    public string Caption => Member is null ? "" : $"{Member.Name} ({Member.Role})";
}

public record OfficeStableItem(
    int StableUid,
    string Name,
    bool IsActive,
    string Alignment,
    string FormedText,
    IReadOnlyList<OfficeStableMemberItem> Members)
{
    public ImageSource? Logo { get; init; }
    public string Description { get; init; } = "";
    public string HeadlineText => Name;
    public string SummaryText => Description;
    public IReadOnlyList<OfficeStableSlot> Slots => Enumerable.Range(1, 18)
        .Select(i => new OfficeStableSlot(i, Members.FirstOrDefault(m => m.SlotIndex == i))).ToArray();
}

public record OfficeStablesSnapshot(
    string CompanyName,
    IReadOnlyList<OfficeStableItem> Stables,
    IReadOnlyList<OfficeWorkerOption> EligibleWorkers);

public static class OfficeCreativeService
{
    private sealed record CompanyMeta(int Uid, string Name, int HeadBookerUid, int OwnerUid, int FigureheadUid, int StoredCe)
    {
        public int HeirUid { get; init; }
        public string Initials { get; init; } = "";
        public string LogoFileName { get; init; } = "";
    }

    private sealed record RelationshipRow(int Worker1Uid, int Worker2Uid, string Kind, bool IsPositive);

    private static readonly Dictionary<string, List<int>> SessionBookingAssistants = new(StringComparer.OrdinalIgnoreCase);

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
        var companyBackdrop = LoadCompanyBackdrop(pictureFolder, company);
        var gameDate = ResolveGameDate(conn, tables);
        var workers = ReadWorkerLookup(conn, tables);
        var contracts = ReadCompanyContracts(conn, tables, companyUid);
        var relationships = ReadRelationships(conn, tables);
        var businessSkills = tables.Contains("tblWorkerBusinessSkills")
            ? ReadTable(conn, "tblWorkerBusinessSkills").GroupBy(r => FirstInt(r, "WorkerUID")).ToDictionary(g => g.Key, g => g.First())
            : new Dictionary<int, DataRow>();

        var attributes = ReadVisibleAttributes(conn, tables);
        var popularityRows = WorkerRows(conn, tables, "tblWorkerPopularity");
        BookingTeamMember BuildMember(int workerUid, DataRow? contractRow, bool isHeadBooker)
        {
            workers.TryGetValue(workerUid, out var w);
            var name = Text(contractRow, "Name") is { Length: > 0 } cname
                ? cname
                : Text(w, "Name") is { Length: > 0 } wname ? wname : $"Worker #{workerUid}";
            businessSkills.TryGetValue(workerUid, out var business);
            var skill = Math.Clamp(FirstInt(business, "BookingSkill", "Booking", "BookerSkill", "Booker"), 0, 100);
            var portrait = LoadWorkerPortrait(pictureFolder, Text(contractRow, "Picture"), companyBackdrop)
                ?? LoadWorkerPortrait(pictureFolder, Text(w, "Picture"), companyBackdrop);
            var personality = VisiblePersonality(attributes, workerUid);
            var age = ResolveAge(w, gameDate);
            var perception = Text(contractRow, "Perception");
            if (string.IsNullOrWhiteSpace(perception))
            {
                popularityRows.TryGetValue(workerUid, out var btPopRow);
                perception = ResolveBrandPerception(AveragePop(btPopRow)).ToLowerInvariant();
            }
            var morale = Text(contractRow, "Morale", "Happiness");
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
        var power = tables.Contains("tblCompanyPower") ? ReadTable(conn, "tblCompanyPower").FirstOrDefault(r => FirstInt(r, "FedUID") == companyUid) : null;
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
        var companyBackdrop = LoadCompanyBackdrop(pictureFolder, company);
        var gameDate = ResolveGameDate(conn, tables);
        var workers = ReadWorkerLookup(conn, tables);
        var contracts = ReadCompanyContracts(conn, tables, companyUid);
        var skills = WorkerRows(conn, tables, "tblWorkerSkills");
        var popularity = WorkerRows(conn, tables, "tblWorkerPopularity");

        var roster = new List<(int Uid, string Name, DataRow? Worker, DataRow Contract, int Pop, int Age, bool IsFemale, string Alignment, ImageSource? Portrait)>();
        foreach (var c in contracts)
        {
            if (!Bool(c, "Wrestler")) continue;
            var uid = FirstInt(c, "Employee", "WorkerUID", "Worker_UID", "Worker");
            if (uid <= 0) continue;
            workers.TryGetValue(uid, out var w);
            var name = Text(c, "Name") is { Length: > 0 } cn ? cn : Text(w, "Name");
            if (string.IsNullOrWhiteSpace(name)) continue;
            popularity.TryGetValue(uid, out var popRow);
            skills.TryGetValue(uid, out var skillRow);
            var pop = AveragePop(popRow);
            var age = ResolveAge(w, gameDate);
            var isFemale = ResolveIsFemale(w);
            var alignment = Coded(c, "Alignment", DatabaseClassificationCatalog.ContractAlignment);
            var portrait = LoadWorkerPortrait(pictureFolder, Text(c, "Picture") is { Length: > 0 } cp ? cp : Text(w, "Picture"), companyBackdrop);
            roster.Add((uid, name, skillRow, c, pop, age, isFemale, alignment, portrait));
        }

        static string PopPhrase(int pop) => pop switch
        {
            >= 85 => "insanely popular",
            >= 75 => "enormously popular",
            >= 65 => "massively over",
            >= 55 => "very popular",
            >= 45 => "well known",
            >= 35 => "moderately popular",
            _ => "little known"
        };

        static string LevelWord(int value) => value switch
        {
            >= 85 => "exceptional",
            >= 75 => "extremely impressive",
            >= 65 => "very strong",
            >= 55 => "solid",
            >= 45 => "decent",
            _ => "developing"
        };

        static string Pronoun(bool isFemale) => isFemale ? "She" : "He";
        static string Possessive(bool isFemale) => isFemale ? "her" : "his";
        static string TwoTraits(int v1, string name1, int v2, string name2, string conj = "and")
        {
            var l1 = LevelWord(v1);
            var l2 = LevelWord(v2);
            return l1 == l2 ? $"{l1} {name1} {conj} {name2}" : $"{l1} {name1} {conj} {l2} {name2}";
        }
        static string ThreeTraits(int v1, string name1, int v2, string name2, int v3, string name3)
        {
            var l1 = LevelWord(v1);
            var l2 = LevelWord(v2);
            var l3 = LevelWord(v3);
            if (l1 == l2 && l2 == l3) return $"{l1} {name1}, {name2}, and {name3}";
            return $"{l1} {name1}, {l2} {name2}, and {l3} {name3}";
        }

        var franchise = roster
            .OrderByDescending(x => x.Pop + FirstInt(x.Worker, "StarQuality", "Star_Quality", "Charisma") / 2)
            .Take(5)
            .Select((x, idx) =>
            {
                var sq = FirstInt(x.Worker, "StarQuality", "Star_Quality");
                var cha = FirstInt(x.Worker, "Charisma");
                var subj = Pronoun(x.IsFemale);
                var poss = Possessive(x.IsFemale);
                var blurb = $"The {PopPhrase(x.Pop)} {x.Name} is currently {x.Age} years old. {subj} has {TwoTraits(sq, "star presence", cha, "charisma")}.";
                if (idx == 0)
                    blurb += $" In terms of {poss} appeal and ability to draw fans in, there is no question that {subj.ToLowerInvariant()} is currently our number one wrestler.";
                else if (x.Alignment.Equals("Heel", StringComparison.OrdinalIgnoreCase))
                    blurb += $" At the moment, in terms of {poss} ability to headline, {subj.ToLowerInvariant()} is one of the primary heels in {company.Name}.";
                else if (x.Alignment.Equals("Face", StringComparison.OrdinalIgnoreCase) || x.Alignment.Equals("Babyface", StringComparison.OrdinalIgnoreCase))
                    blurb += $" At the moment, in terms of {poss} ability to headline, {subj.ToLowerInvariant()} is one of the primary babyfaces in {company.Name}.";
                else
                    blurb += $" At the moment, in terms of {poss} ability to headline, {subj.ToLowerInvariant()} is one of the key wrestlers to watch in {company.Name}.";
                return new CreativeMeetingWorkerItem(x.Uid, x.Name, blurb, string.Empty, x.Portrait);
            })
            .ToList();

        var nextBig = roster
            .Where(x => x.Age <= 28)
            .OrderByDescending(x => FirstInt(x.Worker, "StarQuality", "Star_Quality") + FirstInt(x.Worker, "Charisma"))
            .Take(5)
            .Select(x =>
            {
                var sq = FirstInt(x.Worker, "StarQuality", "Star_Quality");
                var cha = FirstInt(x.Worker, "Charisma");
                var subj = Pronoun(x.IsFemale);
                var blurb = $"At just {x.Age} years old, {x.Name} is viewed as a major future star for {company.Name}. {subj} already shows {TwoTraits(sq, "star presence", cha, "charisma")}.";
                return new CreativeMeetingWorkerItem(x.Uid, x.Name, blurb, string.Empty, x.Portrait);
            })
            .ToList();

        var hotProspects = roster
            .Where(x => x.Age <= 26)
            .OrderByDescending(x => FirstInt(x.Worker, "Basics") + FirstInt(x.Worker, "Psychology") + FirstInt(x.Worker, "Athleticism"))
            .Take(5)
            .Select(x =>
            {
                var bas = FirstInt(x.Worker, "Basics");
                var psy = FirstInt(x.Worker, "Psychology");
                var ath = FirstInt(x.Worker, "Athleticism");
                var subj = Pronoun(x.IsFemale);
                var blurb = $"{x.Name} ({x.Age}) stands out as one of the sharpest young prospects on the roster. {subj} displays {ThreeTraits(bas, "fundamentals", psy, "ring psychology", ath, "athleticism")}.";
                return new CreativeMeetingWorkerItem(x.Uid, x.Name, blurb, string.Empty, x.Portrait);
            })
            .ToList();

        var talkers = roster
            .OrderByDescending(x => FirstInt(x.Worker, "Microphone") + FirstInt(x.Worker, "Charisma"))
            .Take(5)
            .Select(x =>
            {
                var mic = FirstInt(x.Worker, "Microphone");
                var cha = FirstInt(x.Worker, "Charisma");
                var subj = Pronoun(x.IsFemale);
                var blurb = $"{x.Name} is one of the strongest promo artists in {company.Name}. {subj} brings {TwoTraits(mic, "microphone skills", cha, "charisma")} to every angle and interview.";
                return new CreativeMeetingWorkerItem(x.Uid, x.Name, blurb, string.Empty, x.Portrait);
            })
            .ToList();

        var showStoppers = roster
            .OrderByDescending(x => FirstInt(x.Worker, "Flashiness") + FirstInt(x.Worker, "Aerial") + FirstInt(x.Worker, "Selling"))
            .Take(5)
            .Select(x =>
            {
                var sell = FirstInt(x.Worker, "Selling");
                var flash = FirstInt(x.Worker, "Flashiness");
                var subj = Pronoun(x.IsFemale);
                var blurb = $"Known for stealing the spotlight, {x.Name} consistently delivers crowd-pleasing action. {subj} combines {TwoTraits(sell, "selling", flash, "flashiness", "with")} inside the ring.";
                return new CreativeMeetingWorkerItem(x.Uid, x.Name, blurb, string.Empty, x.Portrait);
            })
            .ToList();

        var ringGenerals = roster
            .OrderByDescending(x => FirstInt(x.Worker, "Psychology") + FirstInt(x.Worker, "Basics"))
            .Take(5)
            .Select(x =>
            {
                var psy = FirstInt(x.Worker, "Psychology");
                var bas = FirstInt(x.Worker, "Basics");
                var subj = Pronoun(x.IsFemale);
                var blurb = $"A steady hand between the ropes, {x.Name} is trusted to anchor big matches. {subj} possesses {TwoTraits(psy, "ring psychology", bas, "fundamentals")}, making {x.Name} a true ring general.";
                return new CreativeMeetingWorkerItem(x.Uid, x.Name, blurb, string.Empty, x.Portrait);
            })
            .ToList();

        var decline = roster
            .Where(x => x.Age >= 38)
            .OrderByDescending(x => x.Age)
            .Take(5)
            .Select(x =>
            {
                var poss = Possessive(x.IsFemale);
                var blurb = $"At {x.Age} years old, {x.Name} is entering the twilight of {poss} in-ring career. Creative advises managing {poss} workload carefully to protect {poss} physical condition and preserve match quality.";
                return new CreativeMeetingWorkerItem(x.Uid, x.Name, blurb, string.Empty, x.Portrait);
            })
            .ToList();

        var hiddenGems = roster
            .Where(x => x.Pop < 55)
            .OrderByDescending(x => FirstInt(x.Worker, "Psychology") + FirstInt(x.Worker, "StarQuality", "Star_Quality"))
            .Take(5)
            .Select(x =>
            {
                var psy = FirstInt(x.Worker, "Psychology");
                var sq = FirstInt(x.Worker, "StarQuality", "Star_Quality");
                var subj = Pronoun(x.IsFemale);
                var blurb = $"Currently {PopPhrase(x.Pop)} with fans, {x.Name} may be one of the most overlooked talents on the roster. {subj} quietly boasts {TwoTraits(psy, "ring psychology", sq, "star presence")}.";
                return new CreativeMeetingWorkerItem(x.Uid, x.Name, blurb, string.Empty, x.Portrait);
            })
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
        var companyBackdrop = LoadCompanyBackdrop(pictureFolder, company);
        var workers = ReadWorkerLookup(conn, tables);
        var contracts = ReadCompanyContracts(conn, tables, companyUid);

        var brands = ReadBrands(conn, tables, companyUid);
        var brandBySlot = brands.ToDictionary(b => b.SlotIndex, b => b.Name);

        var popularity = WorkerRows(conn, tables, "tblWorkerPopularity");
        var product = tables.Contains("tblCompanyProduct") ? ReadTable(conn, "tblCompanyProduct").FirstOrDefault(r => FirstInt(r, "FedUID") == companyUid) : null;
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
            popularity.TryGetValue(workerUid, out var popRow);
            var pop = AveragePop(popRow);
            var perception = Text(c, "Perception");
            if (string.IsNullOrWhiteSpace(perception))
                perception = ResolveBrandPerception(pop);
            var portrait = LoadWorkerPortrait(pictureFolder, Text(c, "Picture") is { Length: > 0 } cp ? cp : Text(w, "Picture"), companyBackdrop);

            roster.Add(new BrandRosterWorker(contractUid, workerUid, name, slot, brandName, alignment, perception, pop, portrait)
            {
                Division = FirstInt(c, "Division") == 0 ? "None" : Text(product, $"Division{FirstInt(c, "Division")}"),
                Role = string.Join(", ", new[] { "Wrestler", "PartTime", "RoleManager", "Personality", "PlayByPlay", "ColourCommentator", "Referee", "Producer" }
                    .Where(f => Bool(c, f)).Select(f => WorkerContractPresentation.Labels.TryGetValue(f, out var label) ? label : f))
            });
        }

        var updatedBrands = brands
            .Select(b => b with { RosterCount = roster.Count(r => r.BrandSlot == b.SlotIndex) })
            .ToList();

        return new BrandSplitSnapshot(company.Name, updatedBrands, roster.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList());
    }

    private static string ResolveCompanyInitials(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "Company";
        var parts = name.Split([' ', '-', '_'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 1)
            return parts[0].Length <= 5 ? parts[0].ToUpperInvariant() : parts[0];
        return string.Concat(parts.Select(p => char.ToUpperInvariant(p[0])));
    }

    private static string ResolveBrandPerception(int pop) => pop switch
    {
        >= 75 => "Major Star",
        >= 60 => "Star",
        >= 45 => "Well Known",
        >= 30 => "Recognisable",
        _ => "Unimportant"
    };

    private static string ResolveAutoPush(int pop) => pop switch
    {
        >= 75 => "Main Eventer",
        >= 60 => "Upper Midcarder",
        >= 45 => "Midcarder",
        >= 30 => "Lower Midcarder",
        _ => "Opener"
    };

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

    public static bool ClearContractBrands(string? databasePath, int companyUid)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || companyUid <= 0) return false;
        try
        {
            using var conn = Open(databasePath);
            var columns = GetColumns(conn, "tblContract");
            if (!columns.Contains("Brand") || !columns.Contains("Employer")) return false;
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE [tblContract] SET [Brand] = 0 WHERE [Employer] = ? AND [Brand] <> 0";
            cmd.Parameters.AddWithValue("@company", companyUid);
            cmd.ExecuteNonQuery();
            return true;
        }
        catch { return false; }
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
                if (!companyWorkerUids.Contains(w1) && !companyWorkerUids.Contains(w2))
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

        return new OfficeAwardsSnapshot(company.Name, years.OrderByDescending(y => y.Year).ToList());
    }

    // -------------------------------------------------------------------------
    // FIGUREHEAD
    // -------------------------------------------------------------------------
    public static OfficeFigureheadSnapshot LoadFigurehead(string? databasePath, int companyUid, string? pictureFolder)
    {
        OfficeFigureheadSnapshot Empty(string? issue = null) =>
            new("Company", null, "None Assigned", null, "", "", "", "", []) { DataIssue = issue };
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath)) return Empty();
        try
        {
            using var conn = SaveDatabase.Open(databasePath, true);
            var tables = GetTables(conn);
            var company = ReadCompanyInfo(conn, tables, companyUid);
            var companyBackdrop = LoadCompanyBackdrop(pictureFolder, company);
            var gameDate = SaveDatabase.RequireGameDate(conn);
            var workers = ReadWorkerLookup(conn, tables);
            var contracts = ReadCompanyContracts(conn, tables, companyUid);
            var evidence = FigureheadSaveService.ReadEvidence(conn, null, companyUid, DateOnly.FromDateTime(gameDate));
            var state = evidence.State;
            var options = BuildWorkerOptions(contracts, workers, gameDate, pictureFolder, conn, tables, companyBackdrop)
                .ToDictionary(w => w.WorkerUid);
            OfficeWorkerOption? Current(int? uid)
            {
                if (uid is not int id) return null;
                if (options.TryGetValue(id, out var option)) return option;
                return workers.TryGetValue(id, out var worker)
                    ? new OfficeWorkerOption(id, Text(worker, "Name"), LoadWorkerPortrait(pictureFolder, Text(worker, "Picture"), companyBackdrop))
                    : new OfficeWorkerOption(id, $"Worker #{id}");
            }
            var faceEligible = FigureheadRules.Candidates(state, FigureheadRole.Figurehead, evidence.Workers);
            var heirEligible = FigureheadRules.Candidates(state, FigureheadRole.Heir, evidence.Workers);
            IReadOnlyList<OfficeWorkerOption> Options(IReadOnlyList<FigureheadWorker> list, int? holder)
                => list.Select(w => (int?)w.WorkerUid).Append(holder).Distinct().Select(Current).OfType<OfficeWorkerOption>()
                    .OrderBy(w => w.Name, StringComparer.OrdinalIgnoreCase).ToArray();
            var figurehead = Current(state.FigureheadUid);
            var heir = Current(state.HeirUid);
            var assessments = evidence.Workers.Select(w => evidence.Assess(w.WorkerUid)).OfType<FigureheadAssessment>()
                .ToDictionary(a => a.WorkerUid);
            return new OfficeFigureheadSnapshot(company.Name,state.FigureheadUid,figurehead?.Name??"",figurehead?.Portrait,
                figurehead is null ? "" : $"{figurehead.Name} represents {company.Name}.","","","",Options(faceEligible,state.FigureheadUid))
            {
                HeirUid=state.HeirUid, HeirName=heir?.Name??"", HeirPortrait=heir?.Portrait,
                HeirCandidates=Options(heirEligible,state.HeirUid), Assessments=assessments,
                FigureheadEligible=faceEligible.Select(w=>w.WorkerUid).ToHashSet(),
                HeirEligible=heirEligible.Select(w=>w.WorkerUid).ToHashSet(),
                FigureheadDays=state.FigureheadDays, HeirDays=state.HeirDays
            };
        }
        catch (Exception ex) when (ex is OleDbException or IOException or InvalidOperationException or ArgumentException or FormatException or OverflowException)
        {
            return Empty("Figurehead data could not be verified: " + ex.Message);
        }
    }

    public static bool SaveFigurehead(string? databasePath, int companyUid, int? figureheadUid, bool heir = false)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || companyUid <= 0) return false;
        try
        {
            return FigureheadSaveService.ChangeAppointment(databasePath,companyUid,figureheadUid,
                heir ? FigureheadRole.Heir : FigureheadRole.Figurehead);
        }
        catch { return false; }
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
        var companyBackdrop = LoadCompanyBackdrop(pictureFolder, company);
        var gameDate = ResolveGameDate(conn, tables);
        var workers = ReadWorkerLookup(conn, tables);
        var contracts = ReadCompanyContracts(conn, tables, companyUid);

        var power = tables.Contains("tblCompanyPower")
            ? ReadTable(conn, "tblCompanyPower").FirstOrDefault(r => FirstInt(r, "FedUID") == companyUid)
            : null;
        var excludedUids = ReadUserCharacterUids(conn, tables, workers, contracts);
        if (company.OwnerUid > 0) excludedUids.Add(company.OwnerUid);
        if (company.HeadBookerUid > 0) excludedUids.Add(company.HeadBookerUid);
        var powerOwner = FirstInt(power, "Owner");
        if (powerOwner > 0) excludedUids.Add(powerOwner);
        var powerHeadBooker = FirstInt(power, "HeadBooker");
        if (powerHeadBooker > 0) excludedUids.Add(powerHeadBooker);

        var eligibleContracts = contracts
            .Where(c =>
            {
                var uid = FirstInt(c, "Employee", "WorkerUID", "Worker_UID", "Worker");
                return uid > 0 && !excludedUids.Contains(uid);
            })
            .ToList();

        var eligible = BuildWorkerOptions(eligibleContracts, workers, gameDate, pictureFolder, conn, tables, companyBackdrop);
        var byId = eligible.GroupBy(w => w.WorkerUid).ToDictionary(g => g.Key, g => g.First());
        var roles = InnerCircleFields.Select(role =>
        {
            var members = new List<InnerCircleMemberItem>();
            foreach (var field in role.Fields)
            {
                var uid = FirstInt(power, field);
                if (uid <= 0 || excludedUids.Contains(uid)) continue;
                if (byId.TryGetValue(uid, out var member))
                    members.Add(new(uid, member.Name, member.Portrait));
                else if (workers.TryGetValue(uid, out var worker))
                    members.Add(new(uid, Text(worker, "Name"), LoadWorkerPortrait(pictureFolder, Text(worker, "Picture"), companyBackdrop)));
            }
            return new InnerCircleRoleSlot(role.Key, role.Title, role.Description, role.Fields.Length, members);
        }).ToList();
        return new OfficeInnerCircleSnapshot(company.Name, roles, eligible);
    }

    private static HashSet<int> ReadUserCharacterUids(
        OleDbConnection conn,
        HashSet<string> tables,
        Dictionary<int, DataRow> workers,
        IReadOnlyList<DataRow> contracts)
    {
        var result = new HashSet<int>();

        foreach (var tableName in new[] { "tblUser", "tblUsers", "tblUserCharacter", "tblPlayer", "tblPlayers" })
        {
            if (!tables.Contains(tableName)) continue;
            foreach (var row in ReadTable(conn, tableName))
            {
                var uid = FirstInt(row, "WorkerUID", "UserWorkerUID", "CharacterUID", "AvatarUID", "Employee", "Worker", "Worker_UID", "UID");
                if (uid > 0) result.Add(uid);
            }
        }

        foreach (var tableName in new[] { "tblInfo", "tblSaveInfo", "tblGameInfo", "tblDatabaseInfo" })
        {
            if (!tables.Contains(tableName)) continue;
            foreach (var row in ReadTable(conn, tableName))
            {
                var uid = FirstInt(row, "UserWorkerUID", "PlayerWorkerUID", "AvatarWorkerUID", "UserCharacterUID", "AvatarUID", "UserUID");
                if (uid > 0) result.Add(uid);
            }
        }

        foreach (var kvp in workers)
        {
            if (Bool(kvp.Value, "UserCharacter", "User_Character", "IsUser", "IsUserCharacter", "UserControlled", "IsAvatar", "PlayerControlled"))
                result.Add(kvp.Key);
        }

        foreach (var c in contracts)
        {
            if (Bool(c, "UserCharacter", "User_Character", "IsUser", "IsUserCharacter", "UserControlled", "IsAvatar", "PlayerControlled"))
            {
                var uid = FirstInt(c, "Employee", "WorkerUID", "Worker_UID", "Worker");
                if (uid > 0) result.Add(uid);
            }
        }

        return result;
    }

    private sealed record InnerCircleField(string Key, string Title, string Description, string[] Fields);

    // The same role names and slots already used by CompanyPowerViewModel.
    private static readonly InnerCircleField[] InnerCircleFields =
    [
        new("LockerRoomLeaders", "Locker Room Leaders", "Respected veterans who set the backstage standard.", Enumerable.Range(1, 5).Select(i => $"LockerRoomLeader{i}").ToArray()),
        new("ChiefEnforcers", "Chief Enforcers", "Locker room figures who deter backstage incidents.", Enumerable.Range(1, 3).Select(i => $"ChiefEnforcer{i}").ToArray()),
        new("HeadOfTalentRelations", "Head of Talent Relations", "", ["HeadOfTalentRelations"]),
        new("MoraleOfficer", "Morale Officer", "", ["MoraleOfficer"]),
        new("SeniorProducer", "Senior Producer", "", ["SeniorProducer"]),
        new("SeniorReferee", "Senior Referee", "", ["SeniorReferee"]),
        new("HeadMensTrainer", "Head Men's Trainer", "", ["HeadMensTrainer"]),
        new("HeadWomensTrainer", "Head Women's Trainer", "", ["HeadWomensTrainer"]),
        new("TravelOrganiser", "Travel Organiser", "", ["TravelOrganiser"]),
        new("Stooge", "Stooge", "", ["Stooge"]),
        new("HeadOfTalentDevelopment", "Head of Talent Development", "", ["HeadOfTalentDevelopment"])
    ];

    // -------------------------------------------------------------------------
    // ROSTER
    // -------------------------------------------------------------------------
    private static ImageSource? LoadCompanyBackdrop(string? pictureFolder, CompanyMeta company)
    {
        var code = !string.IsNullOrWhiteSpace(company.Initials)
            ? company.Initials
            : ResolveCompanyInitials(company.Name);
        return LoadCompanyBackdrop(pictureFolder, code, company.LogoFileName);
    }

    private static ImageSource? LoadCompanyBackdrop(string? pictureFolder, string? companyInitials, string? storedLogoFileName)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(pictureFolder))
                return new PicturePack(pictureFolder).LoadBackdrop(companyInitials, storedLogoFileName);
        }
        catch
        {
            // Fall through to neutral Skin/<ActiveSkin>/Graphics/no_backdrop.png
        }
        return SkinAssets.NoBackdrop;
    }

    private static ImageSource? TryLoadPackPicture(string? pictureFolder, string? fileName, params string[] categories)
    {
        if (string.IsNullOrWhiteSpace(pictureFolder) || string.IsNullOrWhiteSpace(fileName))
            return null;
        try
        {
            return new PicturePack(pictureFolder).Load(fileName, categories);
        }
        catch
        {
            return null;
        }
    }

    public static OfficeRosterSnapshot LoadRoster(string? databasePath, int companyUid, string? pictureFolder, IReadOnlyList<InsiderStory>? news = null)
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

        var gameDate = SaveDatabase.RequireGameDate(conn);
        var skills = WorkerRows(conn, tables, "tblWorkerSkills");
        var popularity = WorkerRows(conn, tables, "tblWorkerPopularity");
        var bios = WorkerRows(conn, tables, "tblWorkerBio");
        var attributes = ReadVisibleAttributes(conn, tables);
        var titles = tables.Contains("tblTitleBelt") ? ReadTable(conn, "tblTitleBelt") : [];
        var product = tables.Contains("tblCompanyProduct")
            ? ReadTable(conn, "tblCompanyProduct").FirstOrDefault(r => FirstInt(r, "FedUID") == companyUid) : null;
        var juniorWeightLimit = FirstInt(product, "JuniorWeightLimit");
        if (juniorWeightLimit <= 0) juniorWeightLimit = 205;
        var juniorDivisionName = Coded(product, "JuniorDivisionName", DatabaseClassificationCatalog.CompanyRecords.JuniorDivisionName);
        if (string.IsNullOrWhiteSpace(juniorDivisionName)) juniorDivisionName = "Junior Heavyweight";

        var companyBackdropCode = !string.IsNullOrWhiteSpace(company.Initials) ? company.Initials : ResolveCompanyInitials(company.Name);
        var companyBackdrop = LoadCompanyBackdrop(pictureFolder, companyBackdropCode, company.LogoFileName);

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
            var alignment = Coded(c, "Alignment", DatabaseClassificationCatalog.ContractAlignment);
            string[] roleFields = ["Wrestler", "PartTime", "RoleManager", "Personality", "PlayByPlay", "ColourCommentator", "Referee", "Producer"];
            var role = string.Join(", ", roleFields.Where(f => Bool(c, f))
                .Select(f => WorkerContractPresentation.Labels.TryGetValue(f, out var label) ? label : f));
            popularity.TryGetValue(workerUid, out var popRow);
            skills.TryGetValue(workerUid, out var skillRow);
            bios.TryGetValue(workerUid, out var bioRow);
            var pop = AveragePop(popRow);
            var perception = Text(c, "Perception");
            if (string.IsNullOrWhiteSpace(perception))
                perception = ResolveBrandPerception(pop);
            var morale = FirstInt(c, "Morale", "Happiness");
            var moraleRaw = Text(c, "Morale", "Happiness");
            var moraleDisplay = int.TryParse(moraleRaw, out var moraleNum)
                ? moraleNum switch
                {
                    >= 85 => "Is very happy",
                    >= 70 => "Is happy",
                    >= 50 => "Is pleased",
                    >= 35 => "Is okay",
                    >= 20 => "Is unhappy",
                    _ => "Is very unhappy"
                }
                : moraleRaw.Length > 0 ? moraleRaw : "Is pleased";
            var isActive = !Bool(c, "Inactive", "OnHiatus", "Injured");
            var isFemale = Coded(w, "Gender", DatabaseClassificationCatalog.WorkerProfile.Gender) == "Female";
            var portrait = LoadWorkerPortrait(pictureFolder, Text(c, "Picture") is { Length: > 0 } cp ? cp : Text(w, "Picture"));
            var push = Coded(c, "Push", DatabaseClassificationCatalog.Contract.PushOptions);
            if (string.IsNullOrWhiteSpace(push) || push.Equals("Automatic", StringComparison.OrdinalIgnoreCase))
            {
                if (Bool(c, "Wrestler") || Bool(c, "PartTime"))
                    push = ResolveAutoPush(pop);
                else if (Bool(c, "RoleManager"))
                    push = "Manager";
                else if (Bool(c, "Referee"))
                    push = "Referee";
                else if (Bool(c, "PlayByPlay"))
                    push = "Play-By-Play Announcer";
                else if (Bool(c, "ColourCommentator"))
                    push = "Colour Commentator";
                else if (Bool(c, "Personality"))
                    push = "Personality";
                else if (Bool(c, "Producer"))
                    push = "Producer";
                else
                    push = ResolveAutoPush(pop);
            }
            var pushArticle = push.Length > 0 && "AEIOUaeiou".Contains(push[0]) ? "an" : "a";
            var division = FirstInt(c, "Division");
            var divName = division == 0 ? "None" : Text(product, $"Division{division}");
            var shortName = Text(c, "ShortName");
            if (shortName.Length == 0) shortName = Text(w, "Short Name");
            var bio = Text(c, "Biography");
            if (bio.Length == 0) bio = Text(bioRow, "Profile");
            var bodyType = Coded(w, "BodyType", DatabaseClassificationCatalog.WorkerProfile.BodyType);
            var workerHeight = FirstInt(c, "WorkerHeight", "Height");
            if (workerHeight <= 0) workerHeight = FirstInt(w, "WorkerHeight", "Height");
            var workerWeight = FirstInt(c, "WorkerWeight", "Weight", "WeightLbs", "Weight_Lbs");
            if (workerWeight <= 0) workerWeight = FirstInt(w, "WorkerWeight", "Weight", "WeightLbs", "Weight_Lbs");
            var buildParts = new List<string>();
            if (workerHeight is >= 36 and <= 96)
                buildParts.Add(DatabaseClassificationCatalog.WorkerProfile.FormatHeight(workerHeight));
            if (workerWeight > 0)
                buildParts.Add($"{workerWeight}lbs");
            if (!string.IsNullOrWhiteSpace(bodyType))
                buildParts.Add(bodyType);
            var buildText = string.Join(", ", buildParts);
            var juniorArticle = juniorDivisionName.Length > 0 && "AEIOUXaeioux".Contains(juniorDivisionName[0]) ? "an" : "a";
            var sizeClassText = workerWeight > 0
                ? (workerWeight <= juniorWeightLimit
                    ? $"Is classed as {juniorArticle} {juniorDivisionName.ToLowerInvariant()}"
                    : "Is classed as a heavyweight")
                : "";
            var gimmickRaw = Text(c, "Gimmick");
            var baseAvailability = ResolveAvailabilityText(c, w);
            var availabilityDisplay = baseAvailability == "Currently available"
                ? "Currently available to work (not injured or absent)."
                : baseAvailability;
            var companyInitials = ResolveCompanyInitials(company.Name);
            var contractDisplay = ContractSaveService.Display(c, DateOnly.FromDateTime(gameDate), company.Name);
            var employmentDisplay = contractDisplay.Contract?.Terms.Exclusive == true
                ? $"I only work for {companyInitials}."
                : $"Contracted to {companyInitials}.";
            var heldTitles = string.Join(", ", titles.Where(t => FirstInt(t, "FedUID") == companyUid &&
                Enumerable.Range(1, 3).Any(i => FirstInt(t, $"Holder{i}") == workerUid)).Select(t => Text(t, "TitleName")));
            var actualAge = Date(w, "Born") is DateTime birth && birth <= gameDate
                ? gameDate.Year - birth.Year - (birth.Date > gameDate.AddYears(-(gameDate.Year - birth.Year)).Date ? 1 : 0) : (int?)null;
            var experience = Date(w, "Debut") is DateTime debut && debut <= gameDate
                ? Math.Max(0, gameDate.Year - debut.Year - (debut.Date > gameDate.AddYears(-(gameDate.Year - debut.Year)).Date ? 1 : 0)) : (int?)null;
            var realName = Text(w, "Name");
            var headlineName = !string.IsNullOrWhiteSpace(realName) && !realName.Equals(name, StringComparison.OrdinalIgnoreCase)
                ? $"{name} ({realName})"
                : name;
            var genderText = Coded(w, "Gender", DatabaseClassificationCatalog.WorkerProfile.Gender);
            var nationalityText = Coded(w, "Nationality", DatabaseClassificationCatalog.WorkerProfile.Nationality);
            var inRingStatus = Coded(w, "InRingStatus", DatabaseClassificationCatalog.WorkerProfile.InRingStatus);
            var isWrestlerStatus = inRingStatus.Equals("Active", StringComparison.OrdinalIgnoreCase)
                || (inRingStatus.Length == 0 && (Bool(c, "Wrestler") || Bool(c, "PartTime")));
            if (inRingStatus.Contains("Not a Wrestler", StringComparison.OrdinalIgnoreCase)
                || inRingStatus.Contains("Non-Wrestler", StringComparison.OrdinalIgnoreCase))
                isWrestlerStatus = false;
            var statusRoleLabel = isWrestlerStatus ? "wrestler" : "non-wrestler";
            var summaryParts = new List<string>();
            if (actualAge.HasValue) summaryParts.Add($"{actualAge}-year-old");
            if (!string.IsNullOrWhiteSpace(nationalityText)) summaryParts.Add(nationalityText);
            if (!string.IsNullOrWhiteSpace(genderText)) summaryParts.Add(genderText.ToLowerInvariant());
            summaryParts.Add(statusRoleLabel);
            var summaryPhrase = string.Join(" ", summaryParts);
            var summaryArticle = summaryPhrase.Length > 0 &&
                ("AEIOUaeiou".Contains(summaryPhrase[0]) ||
                 summaryPhrase.StartsWith("8-") ||
                 summaryPhrase.StartsWith("11-") ||
                 summaryPhrase.StartsWith("18-"))
                ? "an" : "a";

            items.Add(new OfficeRosterWorkerItem(contractUid, workerUid, name, alignment, role, brandName, perception, pop, morale, isActive, isFemale, portrait)
            {
                ShortName = shortName.Length > 0 ? shortName : name,
                Headline = $"{headlineName} is {summaryArticle} {summaryPhrase}.",
                Bio = bio,
                BuildText = buildText,
                StyleText = Coded(w, "Style", DatabaseClassificationCatalog.WorkerProfile.Style),
                ExperienceText = experience switch
                {
                    0 => "Rookie",
                    1 => "1 year",
                    int y => $"{y} years",
                    null => ""
                },
                BasedInText = Coded(w, "BasedIn", DatabaseClassificationCatalog.WorkerProfile.BasedIn),
                PersonalityText = VisiblePersonality(attributes, workerUid),
                IsWrestler = Bool(c, "Wrestler") || Bool(c, "PartTime"),
                PerceptionText = $"Is considered {perception.ToLowerInvariant()} outside of {companyInitials}",
                PushText = push.Length > 0 ? $"Is currently being pushed as {pushArticle} {push}" : "",
                DivisionText = divName is "None" or "" ? "Not assigned to a division" : $"In the {divName} division",
                SizeClassText = sizeClassText,
                GimmickText = gimmickRaw.Length > 0 ? $"{gimmickRaw} gimmick" : "",
                MoraleText = moraleDisplay,
                AvailabilityText = availabilityDisplay,
                EmploymentStatusText = employmentDisplay,
                TitlesAndHonoursText = heldTitles.Length > 0 ? heldTitles : "Does not currently hold any titles.",
                Skills = WorkerSpecializedLayouts.SkillColumns.Where(f => skillRow is not null && skillRow.Table.Columns.Contains(f) && skillRow[f] != DBNull.Value)
                    .Select(f => new OfficeRosterField(f, Text(skillRow, f))).ToArray(),
                PopularityAreas = WorkerSpecializedLayouts.PopularityRegions.Where(r => popRow is not null && popRow.Table.Columns.Contains(r.Column) && popRow[r.Column] != DBNull.Value)
                    .Select(r => new OfficeRosterField(r.Region, Text(popRow, r.Column))).ToArray(),
                Attributes = attributes.TryGetValue(workerUid, out var attrRows) ? attrRows.Select(d => d.Name).Distinct().ToArray() : [],
                Contract = contractDisplay,
                RecentNews = news?.Where(n => n.FeaturedWorker?.WorkerUid == workerUid).Select(n => n.Title).ToArray() ?? [],
                Backdrop = companyBackdrop
            });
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

            var code = DatabaseClassificationCatalog.ContractAlignment.FirstOrDefault(o => o.Label == newAlignment)?.Code;
            if (!code.HasValue) return false;
            object value = alignCol.Equals("Heel", StringComparison.OrdinalIgnoreCase)
                ? newAlignment.Equals("Heel", StringComparison.OrdinalIgnoreCase)
                : code.Value;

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
        var companyBackdrop = LoadCompanyBackdrop(pictureFolder, company);
        var gameDate = ResolveGameDate(conn, tables);
        var workers = ReadWorkerLookup(conn, tables);
        var contracts = ReadCompanyContracts(conn, tables, companyUid);
        var eligible = BuildWorkerOptions(contracts, workers, gameDate, pictureFolder, conn, tables, companyBackdrop);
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

                var isActive = FirstInt(row, "Status") == 1;
                var alignment = Coded(row, "Disposition", DatabaseClassificationCatalog.CompanyRecords.StableDisposition);
                var formed = Date(row, "Formed")?.ToString("dd MMM yyyy", CultureInfo.InvariantCulture) ?? "";

                var members = new List<OfficeStableMemberItem>();
                for (var i = 1; i <= 18; i++)
                {
                    var mUid = FirstInt(row, $"Member{i}");
                    if (mUid <= 0) continue;
                    var role = Coded(row, $"MemberRole{i}", DatabaseClassificationCatalog.CompanyRecords.StableMemberRole);
                    if (byId.TryGetValue(mUid, out var opt))
                        members.Add(new OfficeStableMemberItem(mUid, opt.Name, role, opt.Portrait) { SlotIndex = i });
                    else if (workers.TryGetValue(mUid, out var wr))
                        members.Add(new OfficeStableMemberItem(mUid, Text(wr, "Name"), role, LoadWorkerPortrait(pictureFolder, Text(wr, "Picture"), companyBackdrop)) { SlotIndex = i });
                }

                stables.Add(new OfficeStableItem(uid, name, isActive, alignment, formed, members)
                {
                    Description = Text(row, "Description"),
                    Logo = TryLoadPackPicture(pictureFolder, Text(row, "Logo"), "Stables", "Logos", "Banners")
                });
            }
        }

        return new OfficeStablesSnapshot(company.Name, stables.OrderByDescending(s => s.IsActive).ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList(), eligible);
    }

    public static bool CreateStable(string? databasePath, int companyUid, string name, string description, int? leaderUid)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || companyUid <= 0 || string.IsNullOrWhiteSpace(name))
            return false;
        try
        {
            var db = new PWR.Database.CompanyRecordsDatabaseService(databasePath);
            var values = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase)
            {
                ["Name"] = name.Trim(),
                ["Description"] = description,
                ["Status"] = 1,
                ["StableType"] = 1,
                ["Disposition"] = 0,
                ["GenderLimit"] = 0,
                ["MinMembers"] = 3,
                ["MaxMembers"] = 10
            };
            if (leaderUid is > 0)
            {
                values["Member1"] = leaderUid.Value;
                values["MemberRole1"] = 1;
            }
            return db.Save("tblStable", true, companyUid, null, values) is not null;
        }
        catch { return false; }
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
            var activeCol = FirstColumn(cols, "Status");
            if (idCol is null || activeCol is null) return false;

            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"UPDATE [{table}] SET [{activeCol}] = ? WHERE [{idCol}] = ?";
            cmd.Parameters.AddWithValue("@p1", isActive ? 1 : 2);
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
        string? pictureFolder,
        OleDbConnection conn,
        HashSet<string> tables,
        ImageSource? backdrop = null)
    {
        var skills = WorkerRows(conn, tables, "tblWorkerSkills");
        var popularityRows = WorkerRows(conn, tables, "tblWorkerPopularity");
        var attributes = ReadVisibleAttributes(conn, tables);
        var seen = new HashSet<int>();
        var list = new List<OfficeWorkerOption>();

        foreach (var c in contracts)
        {
            var uid = FirstInt(c, "Employee", "WorkerUID", "Worker_UID", "Worker");
            if (uid <= 0 || !seen.Add(uid)) continue;
            workers.TryGetValue(uid, out var w);

            var name = Text(c, "Name") is { Length: > 0 } cn ? cn : Text(w, "Name");
            if (string.IsNullOrWhiteSpace(name)) continue;

            var portrait = LoadWorkerPortrait(pictureFolder, Text(c, "Picture") is { Length: > 0 } cp ? cp : Text(w, "Picture"), backdrop);
            var personality = VisiblePersonality(attributes, uid);
            var age = ResolveAge(w, gameDate);
            popularityRows.TryGetValue(uid, out var popRow);
            var pop = AveragePop(popRow);
            var perception = Text(c, "Perception");
            if (string.IsNullOrWhiteSpace(perception))
                perception = ResolveBrandPerception(pop).ToLowerInvariant();
            var morale = Text(c, "Morale", "Happiness");
            var availability = ResolveAvailabilityText(c, w);
            skills.TryGetValue(uid, out var skillRow);
            var toughness = FirstInt(skillRow, "Toughness");
            var respect = FirstInt(skillRow, "Respect");
            var psychology = FirstInt(skillRow, "Psychology");
            var basics = FirstInt(skillRow, "Basics");
            var starQuality = FirstInt(skillRow, "StarQuality", "Star_Quality");
            var charisma = FirstInt(skillRow, "Charisma");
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
                isFemale)
            {
                StarQuality = starQuality,
                Charisma = charisma,
                Popularity = pop
            });
        }

        return list.OrderBy(w => w.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static CompanyMeta ReadCompanyInfo(OleDbConnection conn, HashSet<string> tables, int companyUid)
    {
        var table = FirstTable(tables, "tblCompany", "tblFed", "tblCompanies", "tblPromotion");
        if (table is null) return new CompanyMeta(companyUid, "Company", 0, 0, 0, 0);

        foreach (var row in ReadTable(conn, table))
        {
            var uid = FirstInt(row, "FedUID", "UID", "CompanyUID", "ID");
            if (uid != companyUid) continue;

            var name = Text(row, "Name", "FedName", "CompanyName") is { Length: > 0 } n ? n : "Company";
            var headBooker = FirstInt(row, "Booker", "HeadBooker", "HeadBookerUID", "BookerUID");
            var owner = FirstInt(row, "Owner", "OwnerUID");
            var figurehead = FirstInt(row, "TheFace");
            var ce = FirstInt(row, "CreativeEnergy", "Creative_Energy", "StoredCE");
            var powerTable = FirstTable(tables, "tblCompanyPower");
            if (powerTable is not null)
            {
                var power = ReadTable(conn, powerTable).FirstOrDefault(r => FirstInt(r, "FedUID") == uid);
                if (power is not null)
                {
                    headBooker = FirstInt(power, "HeadBooker");
                    owner = FirstInt(power, "Owner");
                }
            }
            return new CompanyMeta(uid, name, headBooker, owner, figurehead, ce)
            {
                HeirUid = FirstInt(row, "Heir"),
                Initials = Text(row, "Initials"),
                LogoFileName = Text(row, "Logo", "Picture")
            };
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

    private static int ResolveAge(DataRow? w, DateTime gameDate)
    {
        var age = FirstInt(w, "Age");
        if (age is >= 12 and <= 100) return age;

        var dob = Date(w, "BirthDate", "DateOfBirth", "DOB", "Born");
        if (dob.HasValue)
        {
            var computed = gameDate.Year - dob.Value.Year;
            if (dob.Value.Date > gameDate.AddYears(-computed)) computed--;
            if (computed is >= 12 and <= 100) return computed;
        }

        var birthYear = FirstInt(w, "BirthYear", "BornYear");
        if (birthYear is >= 1920 and <= 2020)
            return Math.Clamp(gameDate.Year - birthYear, 12, 100);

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

    private static string ResolveAvailabilityText(DataRow? contractRow, DataRow? workerRow)
    {
        if (Bool(contractRow, "Injured") || Bool(workerRow, "Injured")) return "Currently injured";
        if (Bool(contractRow, "OnHiatus", "Hiatus") || Bool(workerRow, "OnHiatus", "Hiatus")) return "Currently on hiatus";
        if (Bool(contractRow, "Suspended")) return "Currently suspended";
        return "Currently available";
    }

    private static bool ResolveIsFemale(DataRow? w)
    {
        var g = Text(w, "Gender", "Sex");
        if (!string.IsNullOrWhiteSpace(g))
            return g.StartsWith("F", StringComparison.OrdinalIgnoreCase);
        return Bool(w, "Female", "IsFemale");
    }

    private static Dictionary<int, AttributeDefinition[]> ReadVisibleAttributes(OleDbConnection conn, HashSet<string> tables)
    {
        var table = FirstTable(tables, "tblAttribute", "tblAttributes");
        if (table is null) return new();
        return ReadTable(conn, table).Where(r => !Bool(r, "Hidden"))
            .GroupBy(r => FirstInt(r, "WorkerUID"))
            .Where(g => g.Key > 0).ToDictionary(g => g.Key, g => g
                .Select(r => WorkerAttributeRegistry.Definitions.TryGetValue(FirstInt(r, "Attribute"), out var definition) ? definition : null)
                .OfType<AttributeDefinition>().ToArray());
    }

    private static string VisiblePersonality(IReadOnlyDictionary<int, AttributeDefinition[]> attributes, int uid)
    {
        if (!attributes.TryGetValue(uid, out var definitions)) return "";
        var primary = definitions.Where(d => d.Primary).Distinct().ToArray();
        if (primary.Length > 0)
            return string.Join(" / ", primary.Select(p => p.Name));
        return "";
    }

    private static Dictionary<int, DataRow> WorkerRows(OleDbConnection conn, HashSet<string> tables, string table) =>
        tables.Contains(table) ? ReadTable(conn, table).GroupBy(r => FirstInt(r, "WorkerUID"))
            .Where(g => g.Key > 0).ToDictionary(g => g.Key, g => g.First()) : new();

    private static string Coded(DataRow? row, string field, IReadOnlyList<WorkerOption> options) =>
        int.TryParse(Text(row, field), out var code) ? options.FirstOrDefault(o => o.Code == code)?.Label ?? "" : Text(row, field);

    private static int AveragePop(DataRow? w)
    {
        if (w is null) return 0;
        var values = WorkerSpecializedLayouts.PopularityColumns
            .Where(c => w.Table.Columns.Contains(c) && w[c] != DBNull.Value)
            .Select(c => Int(w, c)).ToArray();
        return values.Length == 0 ? 0 : (int)Math.Round(values.Average());
    }

    private static ImageSource? CompositePortraitWithBackdrop(ImageSource? portrait, ImageSource? backdrop)
    {
        if (portrait is null) return null;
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

    private static ImageSource? LoadWorkerPortrait(string? pictureFolder, string? pictureName, ImageSource? backdrop) =>
        CompositePortraitWithBackdrop(LoadWorkerPortrait(pictureFolder, pictureName), backdrop);

    private static ImageSource? LoadWorkerPortrait(string? pictureFolder, string? pictureName)
    {
        if (string.IsNullOrWhiteSpace(pictureName))
            return null;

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

        // Fallback to root Pictures folders if a pack subfolder wasn't matched.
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

    // =========================================================================
    // STORYLINES (tblStartStoryline / tblStartStorylineParticipants)
    // =========================================================================
    public sealed record StorylineParticipantData(
        int WorkerUid,
        string Name,
        string Alignment,
        string Push,
        string Role,
        string JoinedDateText,
        string SuccessLabel,
        ImageSource? Portrait);

    public sealed record StorylineData(
        int StorylineUid,
        string Name,
        string Description,
        string StorylineType,
        string StartDateText,
        int Heat,
        string ProgressionStage,
        string Status,
        string Importance,
        IReadOnlyList<StorylineParticipantData> Participants);

    public sealed record StorylineSnapshot(
        string CompanyName,
        IReadOnlyList<StorylineData> Storylines,
        IReadOnlyList<StorylineParticipantData> AvailableWorkers);

    private static string FormatStorylineRole(string? raw)
    {
        var v = (raw ?? string.Empty).Trim();
        return v switch
        {
            "" or "1" => "Major Role",
            "2" => "Supporting Role",
            "3" => "Minor Role",
            _ => v.Contains("Role", StringComparison.OrdinalIgnoreCase) ? v : $"{v} Role"
        };
    }

    private static string FormatStorylineStage(string? raw)
    {
        var v = (raw ?? string.Empty).Trim();
        return v switch
        {
            "" or "0" or "1" => "Build",
            "2" => "Escalation",
            "3" => "Peak",
            "4" => "Wind Down",
            "5" => "Blow Off",
            _ => v
        };
    }

    private static string FormatStorylineStatus(string? raw)
    {
        var v = (raw ?? string.Empty).Trim();
        return v switch
        {
            "0" => "Inactive",
            "" or "1" => "Active",
            "2" => "Paused",
            "3" => "Ended",
            _ => v
        };
    }

    private static string FormatStorylineImportance(string? raw)
    {
        var v = (raw ?? string.Empty).Trim();
        return v switch
        {
            "1" => "Minor",
            "2" => "Standard",
            "" or "3" => "Major",
            "4" or "5" => "Main Event",
            _ => v
        };
    }

    public static StorylineSnapshot LoadStorylines(string? databasePath, int companyUid, string? pictureFolder)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            return new StorylineSnapshot("Company", [], []);

        using var conn = Open(databasePath);
        var tables = GetTables(conn);
        var company = ReadCompanyInfo(conn, tables, companyUid);
        var companyBackdrop = LoadCompanyBackdrop(pictureFolder, company);
        var workers = ReadWorkerLookup(conn, tables);
        var contracts = ReadCompanyContracts(conn, tables, companyUid);
        var popularity = WorkerRows(conn, tables, "tblWorkerPopularity");

        var rosterByUid = new Dictionary<int, StorylineParticipantData>();
        foreach (var c in contracts)
        {
            var workerUid = FirstInt(c, "Employee", "WorkerUID", "Worker_UID", "Worker");
            if (workerUid <= 0) continue;
            workers.TryGetValue(workerUid, out var w);
            var name = Text(c, "Name") is { Length: > 0 } cn ? cn : Text(w, "Name");
            if (string.IsNullOrWhiteSpace(name)) continue;

            var alignment = Coded(c, "Alignment", DatabaseClassificationCatalog.ContractAlignment);
            popularity.TryGetValue(workerUid, out var popRow);
            var push = Coded(c, "Push", DatabaseClassificationCatalog.Contract.PushOptions);
            if (string.IsNullOrWhiteSpace(push) || push.Equals("Automatic", StringComparison.OrdinalIgnoreCase))
            {
                var pop = AveragePop(popRow);
                if (Bool(c, "Wrestler") || Bool(c, "PartTime"))
                    push = ResolveAutoPush(pop);
                else if (Bool(c, "RoleManager"))
                    push = "Manager";
                else if (Bool(c, "Referee"))
                    push = "Referee";
                else if (Bool(c, "PlayByPlay"))
                    push = "Play-By-Play Announcer";
                else if (Bool(c, "ColourCommentator"))
                    push = "Colour Commentator";
                else if (Bool(c, "Personality"))
                    push = "Personality";
                else if (Bool(c, "Producer"))
                    push = "Producer";
                else
                    push = ResolveAutoPush(pop);
            }
            var pic = Text(c, "Picture") is { Length: > 0 } cp ? cp : Text(w, "Picture");
            var portrait = LoadWorkerPortrait(pictureFolder, pic, companyBackdrop);

            rosterByUid[workerUid] = new StorylineParticipantData(
                workerUid, name, alignment, push, "Major Role", "", "Neutral", portrait);
        }

        var storylines = new List<StorylineData>();
        var participantsByStoryline = new Dictionary<int, List<StorylineParticipantData>>();
        var usedWorkerUids = new HashSet<int>();

        if (tables.Contains("tblStartStorylineParticipants"))
        {
            foreach (var row in ReadTable(conn, "tblStartStorylineParticipants"))
            {
                var stUid = FirstInt(row, "StorylineUID");
                var wUid = FirstInt(row, "WorkerUID");
                if (stUid <= 0 || wUid <= 0) continue;

                usedWorkerUids.Add(wUid);
                rosterByUid.TryGetValue(wUid, out var r);
                workers.TryGetValue(wUid, out var wRow);
                var name = r?.Name ?? Text(wRow, "Name");
                if (string.IsNullOrWhiteSpace(name)) continue;

                var role = FormatStorylineRole(Text(row, "ParticipantRole"));
                var joinDate = Date(row, "JoinDate")?.ToString("dddd dd MMMM yyyy") ?? Text(row, "JoinDate");
                var fanSuccess = Text(row, "FanSuccess");
                if (string.IsNullOrWhiteSpace(fanSuccess)) fanSuccess = "Neutral";

                if (!participantsByStoryline.TryGetValue(stUid, out var list))
                    participantsByStoryline[stUid] = list = [];

                list.Add(new StorylineParticipantData(
                    wUid,
                    name,
                    r?.Alignment ?? "Face",
                    r?.Push ?? "Opener",
                    role,
                    joinDate,
                    fanSuccess,
                    r?.Portrait ?? LoadWorkerPortrait(pictureFolder, Text(wRow, "Picture"), companyBackdrop)));
            }
        }

        if (tables.Contains("tblStartStoryline"))
        {
            foreach (var row in ReadTable(conn, "tblStartStoryline"))
            {
                var fedUid = FirstInt(row, "FedUID");
                if (companyUid > 0 && fedUid > 0 && fedUid != companyUid) continue;

                var uid = FirstInt(row, "UID");
                var name = Text(row, "StorylineName");
                if (string.IsNullOrWhiteSpace(name)) continue;

                var desc = Text(row, "Description");
                var type = Text(row, "StorylineType");
                if (string.IsNullOrWhiteSpace(type)) type = "Personal Feud";
                var startDate = Date(row, "StartDate")?.ToString("dddd dd MMMM yyyy") ?? Text(row, "StartDate");
                var heat = FirstInt(row, "Heat");
                var stage = FormatStorylineStage(Text(row, "ProgressionStage"));
                var status = FormatStorylineStatus(Text(row, "StorylineStatus"));
                var importance = FormatStorylineImportance(Text(row, "Importance"));

                participantsByStoryline.TryGetValue(uid, out var plist);
                storylines.Add(new StorylineData(
                    uid, name, desc, type, startDate, heat, stage, status, importance, plist ?? []));
            }
        }

        var available = rosterByUid.Values
            .Where(w => !usedWorkerUids.Contains(w.WorkerUid))
            .OrderBy(w => w.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new StorylineSnapshot(
            ResolveCompanyInitials(company.Name),
            storylines.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList(),
            available);
    }

    public static int CreateStoryline(
        string? databasePath,
        int companyUid,
        string name,
        string storylineType,
        string description,
        IReadOnlyList<(int WorkerUid, string Role)> participants)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || string.IsNullOrWhiteSpace(name))
            return 0;

        try
        {
            using var conn = Open(databasePath);
            var tables = GetTables(conn);
            if (!tables.Contains("tblStartStoryline")) return 0;

            using var cmd = conn.CreateCommand();
            cmd.CommandText = "INSERT INTO [tblStartStoryline] ([FedUID], [StorylineName], [Description], [StorylineType], [StartDate], [Heat], [ProgressionStage], [StorylineStatus], [Importance]) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)";
            cmd.Parameters.AddWithValue("@p1", companyUid);
            cmd.Parameters.AddWithValue("@p2", name.Trim());
            cmd.Parameters.AddWithValue("@p3", description.Trim());
            cmd.Parameters.AddWithValue("@p4", storylineType.Trim());
            cmd.Parameters.AddWithValue("@p5", DateTime.Today);
            cmd.Parameters.AddWithValue("@p6", 50);
            cmd.Parameters.AddWithValue("@p7", "Build");
            cmd.Parameters.AddWithValue("@p8", "Active");
            cmd.Parameters.AddWithValue("@p9", "Major");
            cmd.ExecuteNonQuery();

            using var idCmd = conn.CreateCommand();
            idCmd.CommandText = "SELECT @@IDENTITY";
            var newId = Convert.ToInt32(idCmd.ExecuteScalar() ?? 0, CultureInfo.InvariantCulture);

            if (newId > 0 && tables.Contains("tblStartStorylineParticipants"))
            {
                foreach (var (workerUid, role) in participants.DistinctBy(p => p.WorkerUid))
                {
                    if (workerUid <= 0) continue;
                    using var pCmd = conn.CreateCommand();
                    pCmd.CommandText = "INSERT INTO [tblStartStorylineParticipants] ([StorylineUID], [WorkerUID], [ParticipantRole], [JoinDate], [FanSuccess]) VALUES (?, ?, ?, ?, ?)";
                    pCmd.Parameters.AddWithValue("@p1", newId);
                    pCmd.Parameters.AddWithValue("@p2", workerUid);
                    pCmd.Parameters.AddWithValue("@p3", role);
                    pCmd.Parameters.AddWithValue("@p4", DateTime.Today);
                    pCmd.Parameters.AddWithValue("@p5", "Neutral");
                    pCmd.ExecuteNonQuery();
                }
            }

            return newId;
        }
        catch
        {
            return 0;
        }
    }

    public static bool UpdateStoryline(
        string? databasePath,
        int storylineUid,
        string name,
        string storylineType,
        string description,
        string progressionStage)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || storylineUid <= 0)
            return false;

        try
        {
            using var conn = Open(databasePath);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE [tblStartStoryline] SET [StorylineName] = ?, [StorylineType] = ?, [Description] = ?, [ProgressionStage] = ? WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("@p1", name.Trim());
            cmd.Parameters.AddWithValue("@p2", storylineType.Trim());
            cmd.Parameters.AddWithValue("@p3", description.Trim());
            cmd.Parameters.AddWithValue("@p4", progressionStage.Trim());
            cmd.Parameters.AddWithValue("@p5", storylineUid);
            return cmd.ExecuteNonQuery() > 0;
        }
        catch
        {
            return false;
        }
    }

    public static bool RemoveStorylineParticipant(string? databasePath, int storylineUid, int workerUid)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || storylineUid <= 0 || workerUid <= 0)
            return false;

        try
        {
            using var conn = Open(databasePath);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblStartStorylineParticipants] WHERE [StorylineUID] = ? AND [WorkerUID] = ?";
            cmd.Parameters.AddWithValue("@p1", storylineUid);
            cmd.Parameters.AddWithValue("@p2", workerUid);
            return cmd.ExecuteNonQuery() > 0;
        }
        catch
        {
            return false;
        }
    }

    public static bool DeleteStoryline(string? databasePath, int storylineUid)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || storylineUid <= 0)
            return false;

        try
        {
            using var conn = Open(databasePath);
            var tables = GetTables(conn);
            if (tables.Contains("tblStartStorylineParticipants"))
            {
                using var pCmd = conn.CreateCommand();
                pCmd.CommandText = "DELETE FROM [tblStartStorylineParticipants] WHERE [StorylineUID] = ?";
                pCmd.Parameters.AddWithValue("@p1", storylineUid);
                pCmd.ExecuteNonQuery();
            }

            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblStartStoryline] WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("@p1", storylineUid);
            return cmd.ExecuteNonQuery() > 0;
        }
        catch
        {
            return false;
        }
    }

    // =========================================================================
    // TEAMS (tblTagTeam + tblTagTeamExperience)
    // =========================================================================
    public sealed record TagTeamWorkerOption(
        int WorkerUid,
        string Name,
        string Alignment,
        string Push,
        ImageSource? Portrait);

    public sealed record TagTeamData(
        int TeamUid,
        int FedUid,
        string TeamName,
        string RecordName,
        int Partner1Uid,
        string Partner1Name,
        ImageSource? Partner1Portrait,
        int Partner2Uid,
        string Partner2Name,
        ImageSource? Partner2Portrait,
        string TeamType,
        string FormedText,
        string DisbandedText,
        string ReformedText,
        bool IsDisbanded,
        int ManagerUid,
        string ManagerName,
        string Finisher,
        string FinisherDescription,
        string Biography,
        int Experience,
        string CompanyName,
        string CompanyInitials);

    public sealed record TagTeamSnapshot(
        string CompanyName,
        IReadOnlyList<TagTeamData> CompanyTeams,
        IReadOnlyList<TagTeamData> GlobalTeams,
        IReadOnlyList<TagTeamWorkerOption> RosterWorkers);

    private static string FormatTagTeamType(string? raw)
    {
        var v = (raw ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(v) || v == "0")
            return "Permanent Unit";

        if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var code))
        {
            var match = DatabaseClassificationCatalog.CompanyRecords.TeamType.FirstOrDefault(o => o.Code == code);
            if (match is not null)
                return match.Label;
        }

        return v;
    }

    private static int EncodeTagTeamType(string? labelOrCode)
    {
        var v = (labelOrCode ?? string.Empty).Trim();
        if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed > 0)
            return parsed;

        var match = DatabaseClassificationCatalog.CompanyRecords.TeamType
            .FirstOrDefault(o => o.Label.Equals(v, StringComparison.OrdinalIgnoreCase));
        if (match?.Code is int matchedCode)
            return matchedCode;

        return v.ToLowerInvariant() switch
        {
            "regular" or "permanent" or "permanent unit" => 1,
            "unit" or "occasional" => 2,
            "individual" or "individuals" => 3,
            "inactive" or "inactive permanent unit" => 4,
            "inactive unit" => 5,
            "inactive individual" or "inactive individuals" => 6,
            _ => 1
        };
    }

    private static DataTable ReadTableSchema(OleDbConnection conn, string tableName)
    {
        var schema = new DataTable();
        using var adapter = new OleDbDataAdapter($"SELECT * FROM [{tableName}] WHERE 1=0", conn);
        adapter.FillSchema(schema, SchemaType.Source);
        return schema;
    }

    private static bool IsNumericType(Type t) =>
        t == typeof(byte) || t == typeof(sbyte) ||
        t == typeof(short) || t == typeof(ushort) ||
        t == typeof(int) || t == typeof(uint) ||
        t == typeof(long) || t == typeof(ulong) ||
        t == typeof(decimal) || t == typeof(double) || t == typeof(float);

    private static void AddTypedOleDbParameter(OleDbCommand cmd, string name, DataColumn col, object? value)
    {
        if (value is null || value == DBNull.Value)
        {
            if (col.AllowDBNull)
            {
                cmd.Parameters.AddWithValue(name, DBNull.Value);
                return;
            }
            if (col.DataType == typeof(string))
            {
                cmd.Parameters.AddWithValue(name, string.Empty);
                return;
            }
            if (IsNumericType(col.DataType))
            {
                cmd.Parameters.AddWithValue(name, Convert.ChangeType(0, col.DataType, CultureInfo.InvariantCulture));
                return;
            }
            if (col.DataType == typeof(bool))
            {
                cmd.Parameters.AddWithValue(name, false);
                return;
            }
            if (col.DataType == typeof(DateTime))
            {
                var dp = cmd.Parameters.Add(name, OleDbType.Date);
                dp.Value = DateTime.Today;
                return;
            }
            cmd.Parameters.AddWithValue(name, DBNull.Value);
            return;
        }

        if (col.DataType == typeof(DateTime))
        {
            var dt = value is DateTime d ? d.Date : DateTime.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out var parsed) ? parsed.Date : DateTime.Today;
            var dp = cmd.Parameters.Add(name, OleDbType.Date);
            dp.Value = dt;
            return;
        }

        if (col.DataType == typeof(string))
        {
            var s = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
            if (s.Length == 0 && col.AllowDBNull)
            {
                cmd.Parameters.AddWithValue(name, DBNull.Value);
                return;
            }
            if (col.MaxLength > 0 && s.Length > col.MaxLength)
                s = s[..col.MaxLength];
            cmd.Parameters.AddWithValue(name, s);
            return;
        }

        if (IsNumericType(col.DataType))
        {
            var converted = Convert.ChangeType(value, col.DataType, CultureInfo.InvariantCulture);
            cmd.Parameters.AddWithValue(name, converted);
            return;
        }

        if (col.DataType == typeof(bool))
        {
            var b = value is bool bv ? bv : Convert.ToBoolean(value, CultureInfo.InvariantCulture);
            cmd.Parameters.AddWithValue(name, b);
            return;
        }

        cmd.Parameters.AddWithValue(name, value);
    }

    public static TagTeamSnapshot LoadTagTeams(string? databasePath, int companyUid, string? pictureFolder)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            return new TagTeamSnapshot("Company", [], [], []);

        using var conn = Open(databasePath);
        var tables = GetTables(conn);
        var company = ReadCompanyInfo(conn, tables, companyUid);
        var companyBackdrop = LoadCompanyBackdrop(pictureFolder, company);
        var workers = ReadWorkerLookup(conn, tables);
        var contracts = ReadCompanyContracts(conn, tables, companyUid);
        var popularity = WorkerRows(conn, tables, "tblWorkerPopularity");

        var companyInfoMap = new Dictionary<int, (string Name, string Initials)>();
        if (tables.Contains("tblCompany"))
        {
            foreach (var c in ReadTable(conn, "tblCompany"))
            {
                var cid = FirstInt(c, "FedUID", "CompanyUID", "UID");
                var cname = Text(c, "Name");
                var cinit = Text(c, "Initials");
                if (string.IsNullOrWhiteSpace(cinit) && !string.IsNullOrWhiteSpace(cname))
                    cinit = ResolveCompanyInitials(cname);
                if (cid > 0 && !string.IsNullOrWhiteSpace(cname))
                    companyInfoMap[cid] = (cname, cinit);
            }
        }

        var expMap = new Dictionary<(int A, int B), int>();
        if (tables.Contains("tblTagTeamExperience"))
        {
            foreach (var row in ReadTable(conn, "tblTagTeamExperience"))
            {
                var w1 = FirstInt(row, "Worker1");
                var w2 = FirstInt(row, "Worker2");
                if (w1 <= 0 || w2 <= 0) continue;
                var key = w1 < w2 ? (w1, w2) : (w2, w1);
                expMap[key] = FirstInt(row, "Experience");
            }
        }

        var rosterWorkers = new List<TagTeamWorkerOption>();
        var rosterNames = new Dictionary<int, string>();
        var portraitCache = new Dictionary<int, ImageSource?>();

        foreach (var c in contracts)
        {
            var uid = FirstInt(c, "Employee", "WorkerUID", "Worker_UID", "Worker");
            if (uid <= 0) continue;
            workers.TryGetValue(uid, out var w);
            var name = Text(c, "Name") is { Length: > 0 } cn ? cn : Text(w, "Name");
            if (string.IsNullOrWhiteSpace(name)) continue;

            var alignment = Coded(c, "Alignment", DatabaseClassificationCatalog.ContractAlignment);
            if (string.IsNullOrWhiteSpace(alignment)) alignment = "Face";

            var push = Coded(c, "Push", DatabaseClassificationCatalog.Contract.PushOptions);
            if (string.IsNullOrWhiteSpace(push) || push.Equals("Automatic", StringComparison.OrdinalIgnoreCase))
            {
                popularity.TryGetValue(uid, out var popRow);
                var pop = AveragePop(popRow);
                if (Bool(c, "Wrestler") || Bool(c, "PartTime"))
                    push = ResolveAutoPush(pop);
                else if (Bool(c, "RoleManager"))
                    push = "Manager";
                else if (Bool(c, "Referee"))
                    push = "Referee";
                else if (Bool(c, "PlayByPlay"))
                    push = "Play-By-Play Announcer";
                else if (Bool(c, "ColourCommentator"))
                    push = "Colour Commentator";
                else if (Bool(c, "Personality"))
                    push = "Personality";
                else if (Bool(c, "Producer"))
                    push = "Producer";
                else
                    push = ResolveAutoPush(pop);
            }

            var pic = Text(c, "Picture") is { Length: > 0 } cp ? cp : Text(w, "Picture");
            var portrait = LoadWorkerPortrait(pictureFolder, pic, companyBackdrop);
            portraitCache[uid] = portrait;
            rosterNames[uid] = name;

            rosterWorkers.Add(new TagTeamWorkerOption(uid, name, alignment, push, portrait));
        }

        ImageSource? GetPortrait(int uid)
        {
            if (uid <= 0) return null;
            if (portraitCache.TryGetValue(uid, out var cached)) return cached;
            workers.TryGetValue(uid, out var w);
            var img = LoadWorkerPortrait(pictureFolder, Text(w, "Picture"), SkinAssets.NoBackdrop);
            portraitCache[uid] = img;
            return img;
        }

        string GetWorkerName(int uid)
        {
            if (uid <= 0) return string.Empty;
            if (rosterNames.TryGetValue(uid, out var rn)) return rn;
            return workers.TryGetValue(uid, out var w) ? Text(w, "Name") : $"Worker #{uid}";
        }

        var companyTeams = new List<TagTeamData>();
        var globalTeams = new List<TagTeamData>();

        if (tables.Contains("tblTagTeam"))
        {
            foreach (var row in ReadTable(conn, "tblTagTeam"))
            {
                var teamUid = FirstInt(row, "UID");
                var teamName = Text(row, "TeamName");
                var recordName = Text(row, "RecordName");
                if (string.IsNullOrWhiteSpace(teamName)) teamName = recordName;
                if (string.IsNullOrWhiteSpace(teamName)) continue;

                var fedUid = FirstInt(row, "FedUID");
                var p1 = FirstInt(row, "Partner1");
                var p2 = FirstInt(row, "Partner2");
                var mgr = FirstInt(row, "Manager");

                var formedDt = Date(row, "Formed");
                var disbandedDt = Date(row, "Disbanded");
                var reformedDt = Date(row, "Reformed");
                var isDisbanded = disbandedDt.HasValue && (!reformedDt.HasValue || disbandedDt.Value > reformedDt.Value);

                var key = p1 < p2 ? (p1, p2) : (p2, p1);
                var exp = (p1 > 0 && p2 > 0 && expMap.TryGetValue(key, out var eVal)) ? eVal : 0;

                var fedName = string.Empty;
                var fedInit = string.Empty;
                if (fedUid > 0 && companyInfoMap.TryGetValue(fedUid, out var fedInfo))
                {
                    fedName = fedInfo.Name;
                    fedInit = fedInfo.Initials;
                }

                var item = new TagTeamData(
                    teamUid,
                    fedUid,
                    teamName,
                    recordName,
                    p1,
                    GetWorkerName(p1),
                    GetPortrait(p1),
                    p2,
                    GetWorkerName(p2),
                    GetPortrait(p2),
                    FormatTagTeamType(Text(row, "TeamType")),
                    formedDt?.ToString("yyyy-MM-dd") ?? string.Empty,
                    disbandedDt?.ToString("yyyy-MM-dd") ?? string.Empty,
                    reformedDt?.ToString("yyyy-MM-dd") ?? string.Empty,
                    isDisbanded,
                    mgr,
                    mgr > 0 ? GetWorkerName(mgr) : "None",
                    Text(row, "Finisher"),
                    Text(row, "FinisherDescription"),
                    Text(row, "Biography"),
                    exp,
                    fedName,
                    fedInit);

                globalTeams.Add(item);
                if (companyUid > 0 && fedUid == companyUid)
                    companyTeams.Add(item);
            }
        }

        return new TagTeamSnapshot(
            ResolveCompanyInitials(company.Name),
            companyTeams.OrderBy(t => t.TeamName, StringComparer.OrdinalIgnoreCase).ToList(),
            globalTeams.OrderBy(t => t.TeamName, StringComparer.OrdinalIgnoreCase).ToList(),
            rosterWorkers.OrderBy(w => w.Name, StringComparer.OrdinalIgnoreCase).ToList());
    }

    public static int CreateTagTeam(
        string? databasePath,
        int companyUid,
        string teamName,
        string recordName,
        int partner1Uid,
        int partner2Uid,
        string teamType,
        int managerUid,
        string finisher,
        string finisherDescription,
        string biography) =>
        CreateTagTeam(databasePath, companyUid, teamName, recordName, partner1Uid, partner2Uid, teamType, managerUid, finisher, finisherDescription, biography, out _);

    public static int CreateTagTeam(
        string? databasePath,
        int companyUid,
        string teamName,
        string recordName,
        int partner1Uid,
        int partner2Uid,
        string teamType,
        int managerUid,
        string finisher,
        string finisherDescription,
        string biography,
        out string? errorMessage)
    {
        errorMessage = null;
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || string.IsNullOrWhiteSpace(teamName))
        {
            errorMessage = "Database path or team name is missing.";
            return 0;
        }

        try
        {
            using var conn = Open(databasePath);
            var schema = ReadTableSchema(conn, "tblTagTeam");

            DataColumn? FindCol(params string[] names)
            {
                foreach (var n in names)
                {
                    if (schema.Columns.Contains(n))
                        return schema.Columns[n];
                }
                return null;
            }

            var fields = new List<(DataColumn Col, object? Value)>();
            void TryAdd(object? value, params string[] names)
            {
                var col = FindCol(names);
                if (col is not null && !col.AutoIncrement && !col.ReadOnly)
                    fields.Add((col, value));
            }

            var pkCol = FindCol("UID", "TeamUID", "ID");
            var manualUid = 0;
            if (pkCol is not null && !pkCol.AutoIncrement && IsNumericType(pkCol.DataType))
            {
                using var maxCmd = conn.CreateCommand();
                maxCmd.CommandText = $"SELECT MAX([{pkCol.ColumnName}]) FROM [tblTagTeam]";
                var maxRaw = maxCmd.ExecuteScalar();
                manualUid = (maxRaw is null || maxRaw == DBNull.Value ? 0 : Convert.ToInt32(maxRaw, CultureInfo.InvariantCulture)) + 1;
                fields.Add((pkCol, manualUid));
            }

            var cleanTeamName = teamName.Trim();
            var cleanRecordName = string.IsNullOrWhiteSpace(recordName) ? cleanTeamName : recordName.Trim();
            var teamTypeCol = FindCol("TeamType");
            object teamTypeValue = teamTypeCol is not null && IsNumericType(teamTypeCol.DataType)
                ? EncodeTagTeamType(teamType)
                : FormatTagTeamType(teamType);

            var managerCol = FindCol("Manager");
            object? managerValue = managerUid > 0
                ? managerUid
                : (managerCol is not null && IsNumericType(managerCol.DataType) ? 0 : DBNull.Value);

            TryAdd(cleanRecordName, "RecordName");
            TryAdd(cleanTeamName, "TeamName");
            TryAdd(partner1Uid, "Partner1");
            TryAdd(partner2Uid, "Partner2");
            TryAdd(companyUid, "FedUID", "CompanyUID");
            if (teamTypeCol is not null && !teamTypeCol.AutoIncrement && !teamTypeCol.ReadOnly)
                fields.Add((teamTypeCol, teamTypeValue));
            TryAdd(DateTime.Today, "Formed");
            if (managerCol is not null && !managerCol.AutoIncrement && !managerCol.ReadOnly)
                fields.Add((managerCol, managerValue));
            TryAdd((finisher ?? string.Empty).Trim(), "Finisher");
            TryAdd((finisherDescription ?? string.Empty).Trim(), "FinisherDescription");
            TryAdd((biography ?? string.Empty).Trim(), "Biography");

            if (fields.Count == 0)
            {
                errorMessage = "No writable columns found in tblTagTeam.";
                return 0;
            }

            var colSql = string.Join(", ", fields.Select(f => $"[{f.Col.ColumnName}]"));
            var paramSql = string.Join(", ", fields.Select(_ => "?"));

            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"INSERT INTO [tblTagTeam] ({colSql}) VALUES ({paramSql})";
            for (var i = 0; i < fields.Count; i++)
                AddTypedOleDbParameter(cmd, $"@p{i + 1}", fields[i].Col, fields[i].Value);

            cmd.ExecuteNonQuery();

            if (manualUid > 0)
                return manualUid;

            using var idCmd = conn.CreateCommand();
            idCmd.CommandText = "SELECT @@IDENTITY";
            var raw = idCmd.ExecuteScalar();
            var newId = raw is null || raw == DBNull.Value ? 0 : Convert.ToInt32(raw, CultureInfo.InvariantCulture);
            if (newId <= 0 && pkCol is not null)
            {
                using var fallbackCmd = conn.CreateCommand();
                fallbackCmd.CommandText = $"SELECT MAX([{pkCol.ColumnName}]) FROM [tblTagTeam]";
                var fbRaw = fallbackCmd.ExecuteScalar();
                newId = fbRaw is null || fbRaw == DBNull.Value ? 0 : Convert.ToInt32(fbRaw, CultureInfo.InvariantCulture);
            }
            return newId;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return 0;
        }
    }

    public static bool UpdateTagTeam(
        string? databasePath,
        int teamUid,
        int companyUid,
        string teamName,
        string recordName,
        int partner1Uid,
        int partner2Uid,
        string teamType,
        int managerUid,
        string finisher,
        string finisherDescription,
        string biography) =>
        UpdateTagTeam(databasePath, teamUid, companyUid, teamName, recordName, partner1Uid, partner2Uid, teamType, managerUid, finisher, finisherDescription, biography, out _);

    public static bool UpdateTagTeam(
        string? databasePath,
        int teamUid,
        int companyUid,
        string teamName,
        string recordName,
        int partner1Uid,
        int partner2Uid,
        string teamType,
        int managerUid,
        string finisher,
        string finisherDescription,
        string biography,
        out string? errorMessage)
    {
        errorMessage = null;
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || teamUid <= 0)
        {
            errorMessage = "Database path or team UID is invalid.";
            return false;
        }

        try
        {
            using var conn = Open(databasePath);
            var schema = ReadTableSchema(conn, "tblTagTeam");

            DataColumn? FindCol(params string[] names)
            {
                foreach (var n in names)
                {
                    if (schema.Columns.Contains(n))
                        return schema.Columns[n];
                }
                return null;
            }

            var pkCol = FindCol("UID", "TeamUID", "ID");
            if (pkCol is null)
            {
                errorMessage = "Primary key column not found in tblTagTeam.";
                return false;
            }

            var fields = new List<(DataColumn Col, object? Value)>();
            void TryAdd(object? value, params string[] names)
            {
                var col = FindCol(names);
                if (col is not null && !col.AutoIncrement && !col.ReadOnly)
                    fields.Add((col, value));
            }

            var cleanTeamName = teamName.Trim();
            var cleanRecordName = string.IsNullOrWhiteSpace(recordName) ? cleanTeamName : recordName.Trim();
            var teamTypeCol = FindCol("TeamType");
            object teamTypeValue = teamTypeCol is not null && IsNumericType(teamTypeCol.DataType)
                ? EncodeTagTeamType(teamType)
                : FormatTagTeamType(teamType);

            var managerCol = FindCol("Manager");
            object? managerValue = managerUid > 0
                ? managerUid
                : (managerCol is not null && IsNumericType(managerCol.DataType) ? 0 : DBNull.Value);

            TryAdd(cleanRecordName, "RecordName");
            TryAdd(cleanTeamName, "TeamName");
            TryAdd(partner1Uid, "Partner1");
            TryAdd(partner2Uid, "Partner2");
            TryAdd(companyUid, "FedUID", "CompanyUID");
            if (teamTypeCol is not null && !teamTypeCol.AutoIncrement && !teamTypeCol.ReadOnly)
                fields.Add((teamTypeCol, teamTypeValue));
            if (managerCol is not null && !managerCol.AutoIncrement && !managerCol.ReadOnly)
                fields.Add((managerCol, managerValue));
            TryAdd((finisher ?? string.Empty).Trim(), "Finisher");
            TryAdd((finisherDescription ?? string.Empty).Trim(), "FinisherDescription");
            TryAdd((biography ?? string.Empty).Trim(), "Biography");

            if (fields.Count == 0)
            {
                errorMessage = "No writable columns found in tblTagTeam.";
                return false;
            }

            var setSql = string.Join(", ", fields.Select(f => $"[{f.Col.ColumnName}] = ?"));
            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"UPDATE [tblTagTeam] SET {setSql} WHERE [{pkCol.ColumnName}] = ?";
            for (var i = 0; i < fields.Count; i++)
                AddTypedOleDbParameter(cmd, $"@p{i + 1}", fields[i].Col, fields[i].Value);
            AddTypedOleDbParameter(cmd, $"@p{fields.Count + 1}", pkCol, teamUid);

            return cmd.ExecuteNonQuery() > 0;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }
    }

    public static bool SetTagTeamDisbanded(string? databasePath, int teamUid, bool disband)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || teamUid <= 0)
            return false;

        try
        {
            using var conn = Open(databasePath);
            var schema = ReadTableSchema(conn, "tblTagTeam");
            var colName = disband ? "Disbanded" : "Reformed";
            if (!schema.Columns.Contains(colName) || !schema.Columns.Contains("UID"))
                return false;

            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"UPDATE [tblTagTeam] SET [{colName}] = ? WHERE [UID] = ?";
            AddTypedOleDbParameter(cmd, "@p1", schema.Columns[colName]!, DateTime.Today);
            AddTypedOleDbParameter(cmd, "@p2", schema.Columns["UID"]!, teamUid);
            return cmd.ExecuteNonQuery() > 0;
        }
        catch
        {
            return false;
        }
    }

    public static bool DeleteTagTeam(string? databasePath, int teamUid)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || teamUid <= 0)
            return false;

        try
        {
            using var conn = Open(databasePath);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM [tblTagTeam] WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("@p1", teamUid);
            return cmd.ExecuteNonQuery() > 0;
        }
        catch
        {
            return false;
        }
    }

    private static string? ResolveGenerateTeamRegionColumn(string? regionText)
    {
        var r = (regionText ?? string.Empty).Trim().ToLowerInvariant();
        if (r.Length == 0) return null;
        if (r.Contains("usa") || r.Contains("united states") || r.Contains("america") && !r.Contains("south")) return "USA";
        if (r.Contains("canada")) return "Canada";
        if (r.Contains("mexico")) return "Mexico";
        if (r.Contains("british") || r.Contains("united kingdom") || r == "uk") return "BritishIsles";
        if (r.Contains("japan")) return "Japan";
        if (r.Contains("europe")) return "Europe";
        if (r.Contains("oceania") || r.Contains("australia")) return "Oceania";
        if (r.Contains("india")) return "India";
        if (r.Contains("south america")) return "SouthAmerica";
        if (r.Contains("africa")) return "Africa";
        if (r.Contains("continental asia") || r.Contains("asia")) return "ContinentalAsia";
        return null;
    }

    public static string? SuggestTagTeamName(
        string? databasePath,
        int companyUid,
        int partner1Uid,
        int partner2Uid,
        string? currentName = null)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            return null;

        using var conn = Open(databasePath);
        var tables = GetTables(conn);
        var genTable = FirstTable(tables, "tblGenerateTeam", "tblgenerateteam");
        if (genTable is null) return null;

        var rows = ReadTable(conn, genTable);
        if (rows.Count == 0) return null;

        // Resolve company region
        string? regionCol = null;
        var companyTable = FirstTable(tables, "tblCompany", "tblFed", "tblCompanies", "tblPromotion");
        if (companyTable is not null)
        {
            var compRow = ReadTable(conn, companyTable)
                .FirstOrDefault(r => FirstInt(r, "FedUID", "UID", "CompanyUID", "ID") == companyUid);
            if (compRow is not null)
            {
                var regionLabel = Coded(compRow, "BasedIn", DatabaseClassificationCatalog.WorkerProfile.BasedIn);
                if (string.IsNullOrWhiteSpace(regionLabel))
                    regionLabel = Coded(compRow, "Area", DatabaseClassificationCatalog.WorkerProfile.BasedIn);
                if (string.IsNullOrWhiteSpace(regionLabel))
                    regionLabel = Text(compRow, "BasedIn", "Area", "Region");
                regionCol = ResolveGenerateTeamRegionColumn(regionLabel);
            }
        }

        // Resolve partner genders and ages
        var gameDate = ResolveGameDate(conn, tables);
        var workers = ReadWorkerLookup(conn, tables);
        workers.TryGetValue(partner1Uid, out var w1);
        workers.TryGetValue(partner2Uid, out var w2);

        bool? needFemale = null;
        bool needMixed = false;
        if (w1 is not null && w2 is not null)
        {
            var f1 = ResolveIsFemale(w1);
            var f2 = ResolveIsFemale(w2);
            if (f1 && f2) needFemale = true;
            else if (!f1 && !f2) needFemale = false;
            else needMixed = true;
        }
        else if (w1 is not null)
        {
            needFemale = ResolveIsFemale(w1);
        }

        var age1 = w1 is not null ? ResolveAge(w1, gameDate) : 0;
        var age2 = w2 is not null ? ResolveAge(w2, gameDate) : 0;

        // Collect already-used tag team names
        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (tables.Contains("tblTagTeam"))
        {
            foreach (var r in ReadTable(conn, "tblTagTeam"))
            {
                var tn = Text(r, "TeamName");
                if (!string.IsNullOrWhiteSpace(tn)) usedNames.Add(tn);
            }
        }

        var tier1 = new List<string>(); // unused + gender + region + age
        var tier2 = new List<string>(); // unused + gender + region
        var tier3 = new List<string>(); // unused + gender
        var tier4 = new List<string>(); // unused
        var tier5 = new List<string>(); // all

        foreach (var row in rows)
        {
            var name = Text(row, "Name");
            if (string.IsNullOrWhiteSpace(name)) continue;

            var unused = !usedNames.Contains(name);
            bool genderOk = true;
            if (needMixed)
                genderOk = Bool(row, "TeamNameMixed");
            else if (needFemale == true)
                genderOk = Bool(row, "TeamNameFemale");
            else if (needFemale == false)
                genderOk = Bool(row, "TeamNameMale");

            bool regionOk = string.IsNullOrWhiteSpace(regionCol) || Bool(row, regionCol);

            var minAge = FirstInt(row, "MinAge");
            var maxAge = FirstInt(row, "MaxAge");
            bool ageOk = true;
            if (minAge > 0)
            {
                if (age1 > 0 && age1 < minAge) ageOk = false;
                if (age2 > 0 && age2 < minAge) ageOk = false;
            }
            if (maxAge > 0)
            {
                if (age1 > 0 && age1 > maxAge) ageOk = false;
                if (age2 > 0 && age2 > maxAge) ageOk = false;
            }

            tier5.Add(name);
            if (!unused) continue;
            tier4.Add(name);
            if (!genderOk) continue;
            tier3.Add(name);
            if (!regionOk) continue;
            tier2.Add(name);
            if (ageOk) tier1.Add(name);
        }

        var pool = tier1.Count > 0 ? tier1
            : tier2.Count > 0 ? tier2
            : tier3.Count > 0 ? tier3
            : tier4.Count > 0 ? tier4
            : tier5;

        if (pool.Count == 0) return null;

        var filtered = !string.IsNullOrWhiteSpace(currentName) && pool.Count > 1
            ? pool.Where(n => !string.Equals(n, currentName.Trim(), StringComparison.OrdinalIgnoreCase)).ToList()
            : pool;
        if (filtered.Count == 0) filtered = pool;

        return filtered[Random.Shared.Next(filtered.Count)];
    }

    // =========================================================================
    // Office -> Titles
    // =========================================================================

    public sealed record TitleReignData(
        int OrderNumber,
        string ChampionDisplay,
        int Holder1Uid,
        int Holder2Uid,
        int Holder3Uid,
        ImageSource? Holder1Portrait,
        DateTime? ReignBegan,
        DateTime? ReignEnded,
        int Days,
        int Defences,
        string DatesAndDefencesText);

    public sealed record TitleBeltData(
        int Uid,
        string TitleName,
        int FedUid,
        string CompanyInitials,
        string CompanyArea,
        string PictureFile,
        ImageSource? BeltImage,
        string Profile,
        int StatusCode,
        bool IsRetired,
        string TitleType,
        string MatchLimit,
        string GenderLimit,
        int DivisionLimitCode,
        string DivisionLimitName,
        int MinimumWeight,
        int MaximumWeight,
        bool MinisOnly,
        string TitleLevel,
        int Prestige,
        string FixAreaRegion,
        string TitleFunction,
        int BrandSlot,
        string BrandName,
        string EventFrequency,
        string TourFrequency,
        string TVFrequency,
        int Holder1Uid,
        int Holder2Uid,
        int Holder3Uid,
        string Holder1Name,
        string Holder2Name,
        string Holder3Name,
        ImageSource? Holder1Portrait,
        ImageSource? Holder2Portrait,
        ImageSource? Holder3Portrait,
        DateTime? ReignBegan,
        int Defences,
        bool IsAchievement,
        bool AnnualCompetition,
        IReadOnlyList<TitleReignData> Lineage);

    public sealed record TitleBeltSnapshot(
        string CompanyName,
        string CompanyInitials,
        DateTime GameDate,
        IReadOnlyList<TitleBeltData> CompanyTitles,
        IReadOnlyList<TitleBeltData> AllTitles,
        IReadOnlyList<TagTeamWorkerOption> RosterWorkers,
        IReadOnlyList<string> Brands,
        IReadOnlyList<string> Divisions);

    public static ImageSource? LoadBeltPicture(string? pictureFolder, string? pictureName)
    {
        if (string.IsNullOrWhiteSpace(pictureName)) return null;
        var fileName = Path.GetFileName(pictureName);
        var candidates = new List<string?>();
        if (!string.IsNullOrWhiteSpace(pictureFolder))
        {
            candidates.Add(Path.Combine(GamePaths.Pictures, pictureFolder, "Belts", fileName));
            candidates.Add(Path.Combine(GamePaths.Pictures, pictureFolder, "Titles", fileName));
            candidates.Add(Path.Combine(GamePaths.Pictures, pictureFolder, fileName));
            candidates.Add(Path.Combine(pictureFolder, "Belts", fileName));
            candidates.Add(Path.Combine(pictureFolder, "Titles", fileName));
        }
        candidates.Add(Path.Combine(GamePaths.Pictures, "Belts", fileName));
        candidates.Add(Path.Combine(GamePaths.Pictures, "Titles", fileName));

        string[] exts = ["", ".png", ".jpg", ".jpeg", ".gif", ".bmp"];
        foreach (var basePath in candidates)
        {
            if (string.IsNullOrWhiteSpace(basePath)) continue;
            var hasExt = Path.HasExtension(basePath);
            foreach (var ext in hasExt ? new[] { "" } : exts)
            {
                var full = basePath + ext;
                if (!File.Exists(full)) continue;
                try
                {
                    var bmp = new System.Windows.Media.Imaging.BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                    bmp.UriSource = new Uri(full, UriKind.Absolute);
                    bmp.EndInit();
                    bmp.Freeze();
                    return bmp;
                }
                catch { }
            }
        }
        return TryLoadPackPicture(pictureFolder, pictureName, "Belts", "Titles");
    }

    private static string DecodeTitleType(string? raw) => (raw ?? string.Empty).Trim() switch
    {
        "" or "0" or "1" => "Singles",
        "2" => "Tag Team",
        "3" => "Trios",
        _ => raw!.Trim()
    };

    private static int EncodeTitleType(string? label) => (label ?? string.Empty).Trim() switch
    {
        "Tag Team" => 2,
        "Trios" => 3,
        _ => 1
    };

    private static string DecodeTitleLevel(string? raw) => (raw ?? string.Empty).Trim() switch
    {
        "" or "0" or "1" => "Primary",
        "2" => "Secondary",
        "3" => "Tertiary",
        "4" => "Floating",
        _ => raw!.Trim()
    };

    private static int EncodeTitleLevel(string? label) => (label ?? string.Empty).Trim() switch
    {
        "Secondary" => 2,
        "Tertiary" => 3,
        "Floating" => 4,
        _ => 1
    };

    private static string DecodeGenderLimit(string? raw) => (raw ?? string.Empty).Trim() switch
    {
        "" or "0" => "No Limit",
        "1" => "Male Only",
        "2" => "Female Only",
        _ => raw!.Trim()
    };

    private static int EncodeGenderLimit(string? label) => (label ?? string.Empty).Trim() switch
    {
        "Male Only" => 1,
        "Female Only" => 2,
        _ => 0
    };

    private static string DecodeMatchLimit(string? raw) => (raw ?? string.Empty).Trim() switch
    {
        "" or "0" => "Any",
        "1" => "Regular",
        "2" => "Hardcore",
        "3" => "Submission",
        "4" => "Cage",
        _ => raw!.Trim()
    };

    private static int EncodeMatchLimit(string? label) => (label ?? string.Empty).Trim() switch
    {
        "Regular" => 1,
        "Hardcore" => 2,
        "Submission" => 3,
        "Cage" => 4,
        _ => 0
    };

    private static string DecodeTitleFunction(string? raw) => (raw ?? string.Empty).Trim() switch
    {
        "" or "0" or "1" => "Normal",
        "2" => "Tournament",
        "3" => "MitB / Contract",
        _ => raw!.Trim()
    };

    private static int EncodeTitleFunction(string? label) => (label ?? string.Empty).Trim() switch
    {
        "Tournament" => 2,
        "MitB / Contract" => 3,
        _ => 1
    };

    private static string DecodeTitleFrequency(string? raw) => (raw ?? string.Empty).Trim() switch
    {
        "" or "0" or "2" => "Normal",
        "1" => "Never",
        "3" => "Often",
        "4" => "Always",
        _ => raw!.Trim()
    };

    private static int EncodeTitleFrequency(string? label) => (label ?? string.Empty).Trim() switch
    {
        "Never" => 1,
        "Often" => 3,
        "Always" => 4,
        _ => 2
    };

    public static TitleBeltSnapshot LoadOfficeTitles(string? databasePath, int companyUid, string? pictureFolder)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath))
            return new TitleBeltSnapshot("Company", "CPW", DateTime.Today, [], [], [], ["None"], ["No Limit"]);

        using var conn = Open(databasePath);
        var tables = GetTables(conn);
        var company = ReadCompanyInfo(conn, tables, companyUid);
        var companyBackdrop = LoadCompanyBackdrop(pictureFolder, company);
        var companyInitials = ResolveCompanyInitials(company.Name);
        var gameDate = ResolveGameDate(conn, tables);
        var workers = ReadWorkerLookup(conn, tables);
        var contracts = ReadCompanyContracts(conn, tables, companyUid);

        // Company info map (initials + area)
        var companyMap = new Dictionary<int, (string Name, string Initials, string Area)>();
        var companyTable = FirstTable(tables, "tblCompany", "tblFed", "tblCompanies", "tblPromotion");
        if (companyTable is not null)
        {
            foreach (var c in ReadTable(conn, companyTable))
            {
                var cid = FirstInt(c, "FedUID", "CompanyUID", "UID", "ID");
                var cname = Text(c, "Name", "FedName", "CompanyName");
                var cinit = Text(c, "Initials");
                if (string.IsNullOrWhiteSpace(cinit) && !string.IsNullOrWhiteSpace(cname))
                    cinit = ResolveCompanyInitials(cname);
                var area = Coded(c, "BasedIn", DatabaseClassificationCatalog.WorkerProfile.BasedIn);
                if (string.IsNullOrWhiteSpace(area)) area = Text(c, "BasedIn", "Area", "Region");
                if (cid > 0)
                {
                    companyMap[cid] = (cname, cinit, area);
                    if (cid == companyUid && !string.IsNullOrWhiteSpace(cinit))
                        companyInitials = cinit;
                }
            }
        }

        // Brands & Divisions for this company
        var brands = ReadBrands(conn, tables, companyUid);
        var brandBySlot = brands.ToDictionary(b => b.SlotIndex, b => b.Name);
        var brandNames = new List<string> { "None" };
        brandNames.AddRange(brands.Select(b => b.Name));

        var divisionNames = new List<string> { "No Limit" };
        var divisionBySlot = new Dictionary<int, string>();
        if (tables.Contains("tblCompanyProduct"))
        {
            var prod = ReadTable(conn, "tblCompanyProduct").FirstOrDefault(r => FirstInt(r, "FedUID") == companyUid);
            if (prod is not null)
            {
                for (var i = 1; i <= 10; i++)
                {
                    var dn = Text(prod, $"Division{i}");
                    if (!string.IsNullOrWhiteSpace(dn))
                    {
                        divisionBySlot[i] = dn;
                        divisionNames.Add(dn);
                    }
                }
            }
        }

        // Roster workers (prefer contract name)
        var rosterWorkers = new List<TagTeamWorkerOption>();
        var rosterNames = new Dictionary<int, string>();
        var portraitCache = new Dictionary<int, ImageSource?>();

        foreach (var c in contracts)
        {
            var uid = FirstInt(c, "Employee", "WorkerUID", "Worker_UID", "Worker");
            if (uid <= 0) continue;
            workers.TryGetValue(uid, out var w);
            var name = Text(c, "Name") is { Length: > 0 } cn ? cn : Text(w, "Name");
            if (string.IsNullOrWhiteSpace(name)) continue;

            var alignment = Coded(c, "Alignment", DatabaseClassificationCatalog.ContractAlignment);
            if (string.IsNullOrWhiteSpace(alignment)) alignment = "Face";
            var push = Coded(c, "Push", DatabaseClassificationCatalog.Contract.PushOptions);
            if (string.IsNullOrWhiteSpace(push)) push = "Unpushed";
            var pic = Text(c, "Picture") is { Length: > 0 } cp ? cp : Text(w, "Picture");
            var portrait = LoadWorkerPortrait(pictureFolder, pic, companyBackdrop);

            portraitCache[uid] = portrait;
            rosterNames[uid] = name;
            rosterWorkers.Add(new TagTeamWorkerOption(uid, name, alignment, push, portrait));
        }

        string ResolveWorkerName(int uid, string fallback = "")
        {
            if (uid <= 0) return fallback;
            if (rosterNames.TryGetValue(uid, out var rn)) return rn;
            if (workers.TryGetValue(uid, out var w))
            {
                var wn = Text(w, "Name");
                if (!string.IsNullOrWhiteSpace(wn)) return wn;
            }
            return string.IsNullOrWhiteSpace(fallback) ? $"Worker #{uid}" : fallback;
        }

        ImageSource? ResolvePortrait(int uid)
        {
            if (uid <= 0) return null;
            if (portraitCache.TryGetValue(uid, out var cached)) return cached;
            workers.TryGetValue(uid, out var w);
            var img = LoadWorkerPortrait(pictureFolder, Text(w, "Picture"), SkinAssets.NoBackdrop);
            portraitCache[uid] = img;
            return img;
        }

        // Lineage map by Belt UID
        var lineageByBelt = new Dictionary<int, List<TitleReignData>>();
        if (tables.Contains("tblTitleLineage"))
        {
            foreach (var row in ReadTable(conn, "tblTitleLineage"))
            {
                var beltUid = FirstInt(row, "Belt");
                if (beltUid <= 0) continue;

                var orderNum = FirstInt(row, "OrderNumber");
                var h1 = FirstInt(row, "Holder1");
                var h2 = FirstInt(row, "Holder2");
                var h3 = FirstInt(row, "Holder3");
                var n1 = Text(row, "Holder1Name");
                if (string.IsNullOrWhiteSpace(n1) && h1 > 0) n1 = ResolveWorkerName(h1);
                var n2 = Text(row, "Holder2Name");
                if (string.IsNullOrWhiteSpace(n2) && h2 > 0) n2 = ResolveWorkerName(h2);
                var n3 = Text(row, "Holder3Name");
                if (string.IsNullOrWhiteSpace(n3) && h3 > 0) n3 = ResolveWorkerName(h3);

                var names = new[] { n1, n2, n3 }.Where(x => !string.IsNullOrWhiteSpace(x)).ToArray();
                var champDisplay = names.Length > 0 ? string.Join(" & ", names) : "Vacant";

                var began = Date(row, "ReignBegan");
                var ended = Date(row, "ReignEnded");
                var days = (began.HasValue && ended.HasValue && ended.Value >= began.Value)
                    ? Math.Max(0, (int)(ended.Value.Date - began.Value.Date).TotalDays)
                    : 0;
                var defences = FirstInt(row, "Defences");
                var defWord = defences == 1 ? "defence" : "defences";
                var dateRange = (began.HasValue && ended.HasValue)
                    ? $"{began.Value:dd MMMM yyyy} to {ended.Value:dd MMMM yyyy} ({days} days), {defences} {defWord}"
                    : began.HasValue
                        ? $"Since {began.Value:dd MMMM yyyy}, {defences} {defWord}"
                        : $"{defences} {defWord}";

                if (!lineageByBelt.TryGetValue(beltUid, out var list))
                {
                    list = [];
                    lineageByBelt[beltUid] = list;
                }
                list.Add(new TitleReignData(orderNum, champDisplay, h1, h2, h3, ResolvePortrait(h1), began, ended, days, defences, dateRange));
            }
        }

        var companyTitles = new List<TitleBeltData>();
        var allTitles = new List<TitleBeltData>();

        if (tables.Contains("tblTitleBelt"))
        {
            foreach (var row in ReadTable(conn, "tblTitleBelt"))
            {
                var uid = FirstInt(row, "UID");
                var titleName = Text(row, "TitleName");
                if (uid <= 0 || string.IsNullOrWhiteSpace(titleName)) continue;

                var fedUid = FirstInt(row, "FedUID");
                var cInit = string.Empty;
                var cArea = string.Empty;
                if (fedUid > 0 && companyMap.TryGetValue(fedUid, out var cInfo))
                {
                    cInit = cInfo.Initials;
                    cArea = cInfo.Area;
                }

                var picFile = Text(row, "Picture");
                var beltImg = LoadBeltPicture(pictureFolder, picFile);
                var profile = Text(row, "Profile");
                var statusCode = FirstInt(row, "Status");
                var isRetired = statusCode == 2;
                var titleType = DecodeTitleType(Text(row, "TitleType"));
                var matchLimit = DecodeMatchLimit(Text(row, "MatchLimit"));
                var genderLimit = DecodeGenderLimit(Text(row, "GenderLimit"));
                var divCode = FirstInt(row, "DivisionLimit");
                var divName = divCode > 0 && divisionBySlot.TryGetValue(divCode, out var dn) ? dn : "No Limit";
                var minW = FirstInt(row, "MinimumWeight");
                var maxW = FirstInt(row, "MaximumWeight");
                var minisOnly = Bool(row, "MinisOnly", "ExclusiveToMinis");
                var titleLevel = DecodeTitleLevel(Text(row, "TitleLevel"));
                var prestige = Math.Clamp(FirstInt(row, "Prestige"), 0, 100);
                var fixArea = Text(row, "FixAreaRegion");
                if (string.IsNullOrWhiteSpace(fixArea)) fixArea = "Unrestricted";
                var titleFunction = DecodeTitleFunction(Text(row, "TitleFunction"));
                var brandSlot = FirstInt(row, "Brand");
                var brandName = brandSlot > 0 && brandBySlot.TryGetValue(brandSlot, out var bn) ? bn : "None";
                var eventFreq = DecodeTitleFrequency(Text(row, "EventFrequency"));
                var tourFreq = DecodeTitleFrequency(Text(row, "TourFrequency"));
                var tvFreq = DecodeTitleFrequency(Text(row, "TVFrequency"));

                var h1 = FirstInt(row, "Holder1");
                var h2 = FirstInt(row, "Holder2");
                var h3 = FirstInt(row, "Holder3");
                var h1Name = h1 > 0 ? ResolveWorkerName(h1) : string.Empty;
                var h2Name = h2 > 0 ? ResolveWorkerName(h2) : string.Empty;
                var h3Name = h3 > 0 ? ResolveWorkerName(h3) : string.Empty;
                var reignBegan = Date(row, "ReignBegan");
                var defences = FirstInt(row, "Defences");
                var isAchievement = Bool(row, "IsAchievement");
                var annualComp = Bool(row, "AnnualCompetition");

                var lin = lineageByBelt.TryGetValue(uid, out var llist)
                    ? llist.OrderByDescending(x => x.OrderNumber).ThenByDescending(x => x.ReignEnded ?? DateTime.MinValue).ToList()
                    : new List<TitleReignData>();

                var belt = new TitleBeltData(
                    uid, titleName, fedUid, cInit, cArea, picFile, beltImg, profile, statusCode, isRetired,
                    titleType, matchLimit, genderLimit, divCode, divName, minW, maxW, minisOnly,
                    titleLevel, prestige, fixArea, titleFunction, brandSlot, brandName,
                    eventFreq, tourFreq, tvFreq, h1, h2, h3, h1Name, h2Name, h3Name,
                    ResolvePortrait(h1), ResolvePortrait(h2), ResolvePortrait(h3),
                    reignBegan, defences, isAchievement, annualComp, lin);

                allTitles.Add(belt);
                if (fedUid == companyUid)
                    companyTitles.Add(belt);
            }
        }

        return new TitleBeltSnapshot(
            company.Name,
            companyInitials,
            gameDate,
            companyTitles.OrderBy(t => t.IsRetired).ThenBy(t => t.TitleName, StringComparer.OrdinalIgnoreCase).ToList(),
            allTitles.OrderByDescending(t => t.Prestige).ThenBy(t => t.TitleName, StringComparer.OrdinalIgnoreCase).ToList(),
            rosterWorkers.OrderBy(w => w.Name, StringComparer.OrdinalIgnoreCase).ToList(),
            brandNames,
            divisionNames);
    }

    public static int CreateTitleBelt(
        string? databasePath,
        int companyUid,
        string titleName,
        string pictureFile,
        string profile,
        string titleType,
        string matchLimit,
        string genderLimit,
        int divisionLimit,
        int minWeight,
        int maxWeight,
        string titleLevel,
        string fixAreaRegion,
        string titleFunction,
        int brandSlot,
        string eventFreq,
        string tourFreq,
        string tvFreq,
        bool isAchievement,
        bool annualCompetition) =>
        CreateTitleBelt(databasePath, companyUid, titleName, pictureFile, profile, titleType, matchLimit, genderLimit, divisionLimit, minWeight, maxWeight, titleLevel, fixAreaRegion, titleFunction, brandSlot, eventFreq, tourFreq, tvFreq, isAchievement, annualCompetition, out _);

    public static int CreateTitleBelt(
        string? databasePath,
        int companyUid,
        string titleName,
        string pictureFile,
        string profile,
        string titleType,
        string matchLimit,
        string genderLimit,
        int divisionLimit,
        int minWeight,
        int maxWeight,
        string titleLevel,
        string fixAreaRegion,
        string titleFunction,
        int brandSlot,
        string eventFreq,
        string tourFreq,
        string tvFreq,
        bool isAchievement,
        bool annualCompetition,
        out string? errorMessage)
    {
        errorMessage = null;
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || string.IsNullOrWhiteSpace(titleName))
        {
            errorMessage = "Database path or title name is missing.";
            return 0;
        }

        try
        {
            using var conn = Open(databasePath);
            var schema = ReadTableSchema(conn, "tblTitleBelt");

            DataColumn? FindCol(params string[] names)
            {
                foreach (var n in names)
                    if (schema.Columns.Contains(n)) return schema.Columns[n];
                return null;
            }

            var fields = new List<(DataColumn Col, object? Value)>();
            void TryAdd(object? value, params string[] names)
            {
                var col = FindCol(names);
                if (col is not null && !col.AutoIncrement && !col.ReadOnly)
                    fields.Add((col, value));
            }

            var pkCol = FindCol("UID", "TitleUID", "ID");
            var manualUid = 0;
            if (pkCol is not null && !pkCol.AutoIncrement && IsNumericType(pkCol.DataType))
            {
                using var maxCmd = conn.CreateCommand();
                maxCmd.CommandText = $"SELECT MAX([{pkCol.ColumnName}]) FROM [tblTitleBelt]";
                var maxRaw = maxCmd.ExecuteScalar();
                manualUid = (maxRaw is null || maxRaw == DBNull.Value ? 0 : Convert.ToInt32(maxRaw, CultureInfo.InvariantCulture)) + 1;
                fields.Add((pkCol, manualUid));
            }

            var cleanArea = string.Equals(fixAreaRegion, "Unrestricted", StringComparison.OrdinalIgnoreCase)
                ? string.Empty
                : (fixAreaRegion ?? string.Empty).Trim();

            TryAdd(titleName.Trim(), "TitleName");
            TryAdd(companyUid, "FedUID", "CompanyUID");
            TryAdd(companyUid, "OriginalOwner");
            TryAdd(pictureFile?.Trim() ?? string.Empty, "Picture");
            TryAdd(profile?.Trim() ?? string.Empty, "Profile");
            TryAdd(1, "Status");
            TryAdd(EncodeTitleType(titleType), "TitleType");
            TryAdd(EncodeMatchLimit(matchLimit), "MatchLimit");
            TryAdd(EncodeGenderLimit(genderLimit), "GenderLimit");
            TryAdd(Math.Max(0, divisionLimit), "DivisionLimit");
            TryAdd(Math.Max(0, minWeight), "MinimumWeight");
            TryAdd(Math.Max(0, maxWeight), "MaximumWeight");
            TryAdd(EncodeTitleLevel(titleLevel), "TitleLevel");
            TryAdd(titleLevel == "Primary" ? 70 : titleLevel == "Secondary" ? 45 : 25, "Prestige");
            var areaCol = FindCol("FixAreaRegion");
            if (areaCol is not null && !areaCol.AutoIncrement && !areaCol.ReadOnly)
                fields.Add((areaCol, IsNumericType(areaCol.DataType) ? 0 : cleanArea));
            TryAdd(EncodeTitleFunction(titleFunction), "TitleFunction");
            TryAdd(Math.Max(0, brandSlot), "Brand");
            TryAdd(EncodeTitleFrequency(eventFreq), "EventFrequency");
            TryAdd(EncodeTitleFrequency(tourFreq), "TourFrequency");
            TryAdd(EncodeTitleFrequency(tvFreq), "TVFrequency");
            TryAdd(0, "Holder1");
            TryAdd(0, "Holder2");
            TryAdd(0, "Holder3");
            TryAdd(0, "Defences");
            TryAdd(isAchievement, "IsAchievement");
            TryAdd(annualCompetition, "AnnualCompetition");

            var colSql = string.Join(", ", fields.Select(f => $"[{f.Col.ColumnName}]"));
            var paramSql = string.Join(", ", fields.Select(_ => "?"));

            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"INSERT INTO [tblTitleBelt] ({colSql}) VALUES ({paramSql})";
            for (var i = 0; i < fields.Count; i++)
                AddTypedOleDbParameter(cmd, $"@p{i + 1}", fields[i].Col, fields[i].Value);
            cmd.ExecuteNonQuery();

            if (manualUid > 0)
                return manualUid;

            using var idCmd = conn.CreateCommand();
            idCmd.CommandText = "SELECT @@IDENTITY";
            var raw = idCmd.ExecuteScalar();
            var newId = raw is null || raw == DBNull.Value ? 0 : Convert.ToInt32(raw, CultureInfo.InvariantCulture);
            if (newId <= 0 && pkCol is not null)
            {
                using var fbCmd = conn.CreateCommand();
                fbCmd.CommandText = $"SELECT MAX([{pkCol.ColumnName}]) FROM [tblTitleBelt]";
                var fbRaw = fbCmd.ExecuteScalar();
                newId = fbRaw is null || fbRaw == DBNull.Value ? 0 : Convert.ToInt32(fbRaw, CultureInfo.InvariantCulture);
            }
            return newId;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return 0;
        }
    }

    public static bool UpdateTitleBelt(
        string? databasePath,
        int titleUid,
        string titleName,
        string pictureFile,
        string profile,
        string titleType,
        string matchLimit,
        string genderLimit,
        int divisionLimit,
        int minWeight,
        int maxWeight,
        string titleLevel,
        string fixAreaRegion,
        string titleFunction,
        int brandSlot,
        string eventFreq,
        string tourFreq,
        string tvFreq,
        bool isAchievement,
        bool annualCompetition) =>
        UpdateTitleBelt(databasePath, titleUid, titleName, pictureFile, profile, titleType, matchLimit, genderLimit, divisionLimit, minWeight, maxWeight, titleLevel, fixAreaRegion, titleFunction, brandSlot, eventFreq, tourFreq, tvFreq, isAchievement, annualCompetition, out _);

    public static bool UpdateTitleBelt(
        string? databasePath,
        int titleUid,
        string titleName,
        string pictureFile,
        string profile,
        string titleType,
        string matchLimit,
        string genderLimit,
        int divisionLimit,
        int minWeight,
        int maxWeight,
        string titleLevel,
        string fixAreaRegion,
        string titleFunction,
        int brandSlot,
        string eventFreq,
        string tourFreq,
        string tvFreq,
        bool isAchievement,
        bool annualCompetition,
        out string? errorMessage)
    {
        errorMessage = null;
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || titleUid <= 0)
        {
            errorMessage = "Database path or title UID is invalid.";
            return false;
        }

        try
        {
            using var conn = Open(databasePath);
            var schema = ReadTableSchema(conn, "tblTitleBelt");

            DataColumn? FindCol(params string[] names)
            {
                foreach (var n in names)
                    if (schema.Columns.Contains(n)) return schema.Columns[n];
                return null;
            }

            var pkCol = FindCol("UID", "TitleUID", "ID");
            if (pkCol is null)
            {
                errorMessage = "Primary key column not found in tblTitleBelt.";
                return false;
            }

            var fields = new List<(DataColumn Col, object? Value)>();
            void TryAdd(object? value, params string[] names)
            {
                var col = FindCol(names);
                if (col is not null && !col.AutoIncrement && !col.ReadOnly)
                    fields.Add((col, value));
            }

            var cleanArea = string.Equals(fixAreaRegion, "Unrestricted", StringComparison.OrdinalIgnoreCase)
                ? string.Empty
                : (fixAreaRegion ?? string.Empty).Trim();

            TryAdd(titleName.Trim(), "TitleName");
            TryAdd(pictureFile?.Trim() ?? string.Empty, "Picture");
            TryAdd(profile?.Trim() ?? string.Empty, "Profile");
            TryAdd(EncodeTitleType(titleType), "TitleType");
            TryAdd(EncodeMatchLimit(matchLimit), "MatchLimit");
            TryAdd(EncodeGenderLimit(genderLimit), "GenderLimit");
            TryAdd(Math.Max(0, divisionLimit), "DivisionLimit");
            TryAdd(Math.Max(0, minWeight), "MinimumWeight");
            TryAdd(Math.Max(0, maxWeight), "MaximumWeight");
            TryAdd(EncodeTitleLevel(titleLevel), "TitleLevel");
            var areaCol = FindCol("FixAreaRegion");
            if (areaCol is not null && !areaCol.AutoIncrement && !areaCol.ReadOnly)
                fields.Add((areaCol, IsNumericType(areaCol.DataType) ? 0 : cleanArea));
            TryAdd(EncodeTitleFunction(titleFunction), "TitleFunction");
            TryAdd(Math.Max(0, brandSlot), "Brand");
            TryAdd(EncodeTitleFrequency(eventFreq), "EventFrequency");
            TryAdd(EncodeTitleFrequency(tourFreq), "TourFrequency");
            TryAdd(EncodeTitleFrequency(tvFreq), "TVFrequency");
            TryAdd(isAchievement, "IsAchievement");
            TryAdd(annualCompetition, "AnnualCompetition");

            var setSql = string.Join(", ", fields.Select(f => $"[{f.Col.ColumnName}] = ?"));
            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"UPDATE [tblTitleBelt] SET {setSql} WHERE [{pkCol.ColumnName}] = ?";
            for (var i = 0; i < fields.Count; i++)
                AddTypedOleDbParameter(cmd, $"@p{i + 1}", fields[i].Col, fields[i].Value);
            AddTypedOleDbParameter(cmd, $"@p{fields.Count + 1}", pkCol, titleUid);

            return cmd.ExecuteNonQuery() > 0;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }
    }

    public static bool UpdateTitleBeltPicture(string? databasePath, int titleUid, string pictureFile, out string? errorMessage)
    {
        errorMessage = null;
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || titleUid <= 0)
        {
            errorMessage = "Database path or title UID is invalid.";
            return false;
        }

        try
        {
            using var conn = Open(databasePath);
            var schema = ReadTableSchema(conn, "tblTitleBelt");
            if (!schema.Columns.Contains("Picture") || !schema.Columns.Contains("UID"))
            {
                errorMessage = "Picture or UID column not found in tblTitleBelt.";
                return false;
            }

            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE [tblTitleBelt] SET [Picture] = ? WHERE [UID] = ?";
            AddTypedOleDbParameter(cmd, "@p1", schema.Columns["Picture"]!, (pictureFile ?? string.Empty).Trim());
            AddTypedOleDbParameter(cmd, "@p2", schema.Columns["UID"]!, titleUid);
            return cmd.ExecuteNonQuery() > 0;
        }
        catch (Exception ex)
        {
            errorMessage = ex.Message;
            return false;
        }
    }

    public static bool SetTitleRetired(string? databasePath, int titleUid, bool retired)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || titleUid <= 0)
            return false;

        try
        {
            using var conn = Open(databasePath);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE [tblTitleBelt] SET [Status]=? WHERE [UID]=?";
            cmd.Parameters.AddWithValue("@p1", retired ? 2 : 1);
            cmd.Parameters.AddWithValue("@p2", titleUid);
            return cmd.ExecuteNonQuery() > 0;
        }
        catch
        {
            return false;
        }
    }

    public static bool MoveTitleBrand(string? databasePath, int titleUid, int brandSlot)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || titleUid <= 0)
            return false;

        try
        {
            using var conn = Open(databasePath);
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE [tblTitleBelt] SET [Brand]=? WHERE [UID]=?";
            cmd.Parameters.AddWithValue("@p1", Math.Max(0, brandSlot));
            cmd.Parameters.AddWithValue("@p2", titleUid);
            return cmd.ExecuteNonQuery() > 0;
        }
        catch
        {
            return false;
        }
    }

    private static void ArchiveCurrentTitleReign(OleDbConnection conn, HashSet<string> tables, int titleUid, DateTime endDate)
    {
        if (!tables.Contains("tblTitleLineage") || !tables.Contains("tblTitleBelt")) return;
        var beltRow = ReadTable(conn, "tblTitleBelt").FirstOrDefault(r => FirstInt(r, "UID") == titleUid);
        if (beltRow is null) return;

        var h1 = FirstInt(beltRow, "Holder1");
        var h2 = FirstInt(beltRow, "Holder2");
        var h3 = FirstInt(beltRow, "Holder3");
        if (h1 <= 0 && h2 <= 0 && h3 <= 0) return;

        var workers = ReadWorkerLookup(conn, tables);
        string WName(int uid) => uid > 0 && workers.TryGetValue(uid, out var w) ? Text(w, "Name") : string.Empty;

        var maxOrder = 0;
        foreach (var l in ReadTable(conn, "tblTitleLineage"))
        {
            if (FirstInt(l, "Belt") == titleUid)
                maxOrder = Math.Max(maxOrder, FirstInt(l, "OrderNumber"));
        }

        var began = Date(beltRow, "ReignBegan") ?? endDate;
        var defences = FirstInt(beltRow, "Defences");
        var titleName = Text(beltRow, "TitleName");
        var recName = $"{titleName} #{maxOrder + 1}";

        using var ins = conn.CreateCommand();
        ins.CommandText =
            "INSERT INTO [tblTitleLineage] ([RecordName], [Belt], [OrderNumber], [Holder1Name], [Holder1], [Holder2Name], [Holder2], [Holder3Name], [Holder3], [ReignBegan], [ReignEnded], [Defences]) " +
            "VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)";
        ins.Parameters.AddWithValue("@p1", recName);
        ins.Parameters.AddWithValue("@p2", titleUid);
        ins.Parameters.AddWithValue("@p3", maxOrder + 1);
        ins.Parameters.AddWithValue("@p4", WName(h1));
        ins.Parameters.AddWithValue("@p5", h1);
        ins.Parameters.AddWithValue("@p6", WName(h2));
        ins.Parameters.AddWithValue("@p7", h2);
        ins.Parameters.AddWithValue("@p8", WName(h3));
        ins.Parameters.AddWithValue("@p9", h3);
        ins.Parameters.AddWithValue("@p10", began);
        ins.Parameters.AddWithValue("@p11", endDate);
        ins.Parameters.AddWithValue("@p12", defences);
        ins.ExecuteNonQuery();
    }

    public static bool AlterTitleChampion(
        string? databasePath,
        int titleUid,
        int holder1Uid,
        int holder2Uid,
        int holder3Uid,
        DateTime reignBegan,
        int defences,
        bool archivePrevious = true)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || titleUid <= 0)
            return false;

        try
        {
            using var conn = Open(databasePath);
            var tables = GetTables(conn);
            if (archivePrevious)
                ArchiveCurrentTitleReign(conn, tables, titleUid, reignBegan);

            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE [tblTitleBelt] SET [Holder1]=?, [Holder2]=?, [Holder3]=?, [ReignBegan]=?, [Defences]=? WHERE [UID]=?";
            cmd.Parameters.AddWithValue("@p1", Math.Max(0, holder1Uid));
            cmd.Parameters.AddWithValue("@p2", Math.Max(0, holder2Uid));
            cmd.Parameters.AddWithValue("@p3", Math.Max(0, holder3Uid));
            cmd.Parameters.AddWithValue("@p4", reignBegan);
            cmd.Parameters.AddWithValue("@p5", Math.Max(0, defences));
            cmd.Parameters.AddWithValue("@p6", titleUid);
            return cmd.ExecuteNonQuery() > 0;
        }
        catch
        {
            return false;
        }
    }

    public static bool VacateTitle(string? databasePath, int titleUid, DateTime vacatedDate)
    {
        if (string.IsNullOrWhiteSpace(databasePath) || !File.Exists(databasePath) || titleUid <= 0)
            return false;

        try
        {
            using var conn = Open(databasePath);
            var tables = GetTables(conn);
            ArchiveCurrentTitleReign(conn, tables, titleUid, vacatedDate);

            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE [tblTitleBelt] SET [Holder1]=0, [Holder2]=0, [Holder3]=0, [ReignBegan]=NULL, [Defences]=0 WHERE [UID]=?";
            cmd.Parameters.AddWithValue("@p1", titleUid);
            return cmd.ExecuteNonQuery() > 0;
        }
        catch
        {
            return false;
        }
    }
}