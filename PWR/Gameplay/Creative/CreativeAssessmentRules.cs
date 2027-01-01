using PWR.Gameplay.Momentum;
using PWR.Gameplay.Ratings;

namespace PWR.Gameplay.Creative;

public enum CreativeCategory { FranchisePlayers, NextBigThings, HotProspects, TalkTheTalk, ShowStoppers, RingGenerals, WhosHot, WhosNot, HiddenGems }

public sealed record CreativeCandidate(
    int WorkerUid, string Name, string Picture, int? Age, int Gender, int Pronouns,
    bool Wrestler, bool Promo, bool FreeAgent, bool Willing, int? Push, int Alignment,
    decimal? Popularity, decimal? Momentum, IReadOnlyDictionary<string, decimal> Skills);

public sealed record CreativeContext(string Company, bool AlignmentDivide, decimal? Popularity,
    bool HasCreativeStaff = false, bool HasProducer = false, bool HasTrainer = false);

public sealed record CreativeAssessment(CreativeCandidate Worker, decimal Score, string Report);

/// <summary>Pure, deterministic assessments. No mutations, RNG, simulation or booking effects.</summary>
public static class CreativeAssessmentRules
{
    public const int MainEventer = 6;
    public static IReadOnlyList<string> PrimarySkills { get; } =
        Array.AsReadOnly(Enum.GetNames<PrimarySkill>());

    public static int? Age(DateTime? born, DateTime today)
    {
        if (born is null || born.Value.Date > today.Date) return null;
        int age = today.Year - born.Value.Year;
        if (born.Value.Date > today.Date.AddYears(-age)) age--;
        return age;
    }

    // Activity only: unrelated invalid legacy wage/pay fields do not make an employee a free agent.
    // Null means an unresolved employment record, which must block free-agent recommendations.
    public static bool? ActiveContract(int? kind, DateTime? begins, int? term, DateTime date)
    {
        if (begins is null || term is null || kind is not (1 or 2)) return null;
        if (begins.Value.Date > date.Date) return false;
        if (kind == 2 && term == -1) return true;
        if (term <= 0) return null;
        // Legacy finite handshake records have an explicitly stored term.
        try { return date.Date < begins.Value.Date.AddMonths(term.Value); }
        catch (ArgumentOutOfRangeException) { return null; }
    }

    private static decimal? Skill(CreativeCandidate w, string key) =>
        w.Skills.TryGetValue(key, out var value) && value is >= 0 and <= 100 ? value : null;

    private static (string Name, decimal Value)[] Disciplines(CreativeCandidate w) =>
        PrimarySkills.Select(s => (Name: s, Value: Skill(w, s)))
            .Where(s => s.Value.HasValue).Select(s => (s.Name, s.Value!.Value))
            .OrderByDescending(s => s.Value).ThenBy(s => s.Name, StringComparer.Ordinal).ToArray();

    private static decimal? Primary(CreativeCandidate w)
    {
        var skills = Disciplines(w);
        return skills.Length == PrimarySkills.Count ? skills[0].Value : null;
    }

    private static decimal? Weighted(params (decimal? Value, int Weight)[] terms) =>
        terms.Any(t => t.Value is null or < 0 or > 100) ? null :
            terms.Sum(t => t.Value!.Value * t.Weight) / 100m;

    public static decimal? Score(CreativeCategory category, CreativeCandidate w, CreativeContext c)
    {
        decimal? S(string key) => Skill(w, key);
        bool rosterWrestler = w.Wrestler && !w.FreeAgent;
        return category switch
        {
            CreativeCategory.FranchisePlayers when rosterWrestler && w.Push == MainEventer =>
                Weighted((w.Popularity, 100)),
            CreativeCategory.NextBigThings when rosterWrestler && w.Push is >= 1 and <= 7 && w.Push != MainEventer =>
                Weighted((S("StarQuality"), 40), (S("Charisma"), 30), (w.Popularity, 30)),
            CreativeCategory.HotProspects when rosterWrestler && w.Age is >= 0 and < 30 =>
                Weighted((Primary(w), 35), (S("Psychology"), 25), (S("StarQuality"), 25), (S("Charisma"), 15)),
            CreativeCategory.TalkTheTalk when !w.FreeAgent && w.Promo =>
                Weighted((S("Microphone"), 60), (S("Charisma"), 30), (S("StarQuality"), 10)),
            CreativeCategory.ShowStoppers when rosterWrestler =>
                Weighted((Primary(w), 50), (S("Psychology"), 30), (S("Selling"), 20)),
            CreativeCategory.RingGenerals when rosterWrestler =>
                Weighted((S("Psychology"), 50), (S("Basics"), 30), (S("Consistency"), 20)),
            CreativeCategory.WhosHot when rosterWrestler && w.Momentum > 50 => Weighted((w.Momentum, 100)),
            CreativeCategory.WhosNot when rosterWrestler && w.Momentum < 50 => Weighted((w.Momentum, 100)),
            CreativeCategory.HiddenGems when w.FreeAgent && w.Wrestler && w.Willing &&
                w.Popularity.HasValue && c.Popularity.HasValue && w.Popularity >= 0 && w.Popularity < c.Popularity =>
                Weighted((Primary(w), 30), (S("Psychology"), 25), (S("StarQuality"), 25), (S("Charisma"), 20)),
            _ => null
        };
    }

    public static IReadOnlyList<CreativeAssessment> Assess(CreativeCategory category, CreativeContext context,
        IEnumerable<CreativeCandidate> candidates)
    {
        var eligible = candidates.Select(w => (Worker: w, Score: Score(category, w, context)))
            .Where(x => x.Score.HasValue).Select(x => (x.Worker, Score: x.Score!.Value)).ToArray();
        var ranked = (category == CreativeCategory.WhosNot
            ? eligible.OrderBy(x => x.Score) : eligible.OrderByDescending(x => x.Score))
            .ThenBy(x => x.Worker.WorkerUid).DistinctBy(x => x.Worker.WorkerUid).ToArray();
        return ranked.Take(5).Select((x, i) => new CreativeAssessment(x.Worker, x.Score,
            Report(category, context, x.Worker, x.Score, i, ranked))).ToArray();
    }

    public static string Description(decimal score) =>
        MatchRatingRules.Description(MatchRatingRules.Display(score)).ToLowerInvariant();

    private static string DisciplineName(string field) => field switch
    {
        "Technical" => "technical wrestling", "Aerial" => "aerial wrestling", "Hardcore" => "hardcore wrestling",
        "Puroresu" => "puroresu", "Brawling" => "brawling", _ => "flashiness"
    };

    private static string Report(CreativeCategory category, CreativeContext c, CreativeCandidate w, decimal score,
        int index, (CreativeCandidate Worker, decimal Score)[] all)
    {
        string n = w.Name;
        string subject = w.Pronouns switch { 1 or 4 => "He", 2 or 5 => "She", _ => "They" };
        string possessive = w.Pronouns switch { 1 => "his", 2 => "her", _ => "their" };
        string has = subject == "They" ? "have" : "has";
        string isWord = subject == "They" ? "are" : "is";
        string age = w.Age is int a ? $", aged {a}," : "";
        string SkillText(string key, string label) => Skill(w, key) is decimal v ? $"{Description(v)} {label}" : "";
        string Traits(params (string Key, string Label)[] fields)
        {
            var list = fields.Select(f => SkillText(f.Key, f.Label)).Where(s => s.Length > 0).ToArray();
            return list.Length switch { 0 => "", 1 => list[0], 2 => string.Join(" and ", list),
                _ => string.Join(", ", list[..^1]) + " and " + list[^1] };
        }
        string star = Traits(("StarQuality", "star quality"), ("Charisma", "charisma"));
        string promo = Traits(("Microphone", "microphone skills"), ("Charisma", "charisma"), ("StarQuality", "star quality"));
        var disciplines = Disciplines(w);
        string primary = disciplines.Length == 0 ? "" : $"{Description(disciplines[0].Value)} {DisciplineName(disciplines[0].Name)}";
        string inRing = Traits(("Psychology", "psychology"), ("Selling", "selling"));
        string generals = Traits(("Psychology", "psychology"), ("Basics", "basics"), ("Consistency", "consistency"));
        string hot = WorkerMomentumRules.Label(WorkerMomentumRules.Classify(w.Momentum ?? 50)).ToLowerInvariant();
        bool highest = score == all[0].Score;
        bool tied = all.Count(x => x.Score == score) > 1;
        string position(string sole, string joint) => tied ? joint : sole;
        bool IsLeader(Func<CreativeCandidate, bool> match, out bool joint)
        {
            var peers = all.Where(x => match(x.Worker)).ToArray();
            joint = peers.Count(x => x.Score == score) > 1;
            return peers.Length > 0 && peers.Max(x => x.Score) == score;
        }
        bool strong = score >= 71; // Existing "Great" or better rating band, not a new classification.
        string attribution = c.HasCreativeStaff ? "The creative team's assessment identifies" : "Our assessment identifies";
        string technique = c.HasProducer ? "Our producers' assessment highlights" :
            c.HasTrainer ? "Our trainers' assessment highlights" : "Our assessment highlights";
        switch (category)
        {
            case CreativeCategory.FranchisePlayers:
            {
                var result = $"{n}{age} enjoys {Description(w.Popularity!.Value)} popularity throughout our home market.";
                if (star.Length > 0) result += $" {subject} {has} {star}.";
                if (highest) result += " " + position($"{n} is currently our biggest attraction and the face of the company.",
                    $"{n} shares the distinction of being our most popular Main Eventer.");
                if (c.AlignmentDivide && w.Alignment is 1 or 2 && IsLeader(x => x.Alignment == w.Alignment, out var alignmentTie))
                {
                    var role = w.Alignment == 1 ? "babyface" : "heel";
                    result += alignmentTie ? $" {n} shares the distinction of being our leading {role}." : $" {n} is our leading {role}.";
                }
                // Gender classifications explicitly identify men and women; no assumptions for other genders.
                bool male = w.Gender is 1 or 2 or 4, female = w.Gender is 5 or 6 or 8;
                if ((male || female) && IsLeader(x => male ? x.Gender is 1 or 2 or 4 : x.Gender is 5 or 6 or 8, out var genderTie))
                {
                    string division = male ? "men's" : "women's";
                    result += genderTie ? $" {n} is jointly our biggest attraction in the {division} division." : $" {n} is our biggest attraction in the {division} division.";
                }
                return result;
            }
            case CreativeCategory.NextBigThings:
                if (highest)
                    return $"{attribution} {n}{age} as {position("our strongest candidate", "one of our joint strongest candidates")} for future Franchise Player status. {subject} {has} {star}. With the right direction, {n} could become a major attraction for {c.Company}.";
                if (c.AlignmentDivide && w.Alignment is 1 or 2 && IsLeader(x => x.Alignment == w.Alignment, out _))
                    return $"{n} possesses {star}. With the right opportunities, {subject.ToLowerInvariant()} could become one of {c.Company}'s leading {(w.Alignment == 1 ? "babyfaces" : "heels")}.";
                return index % 2 == 0
                    ? $"{n}{age} possesses {star}. {possessive[..1].ToUpperInvariant() + possessive[1..]} {Description(w.Popularity!.Value)} popularity and commercial qualities make further creative development worth considering."
                    : $"{attribution} {n} as a possible future attraction. {subject} {has} {star}, with {Description(w.Popularity!.Value)} popularity in our market.";
            case CreativeCategory.HotProspects:
                if (highest) return $"{n} is {position("our highest rated young prospect", "one of our joint highest rated young prospects")}. At {w.Age} years old, {subject.ToLowerInvariant()} {has} {primary}, {SkillText("Psychology", "psychology")} and {star}.";
                if (Skill(w, "StarQuality") >= disciplines[0].Value && index % 2 == 0)
                    return $"At {w.Age} years old, {n} possesses {star}. These qualities could help {n} become a more recognisable star for {c.Company}.";
                return $"{technique} {n}'s {primary} and {SkillText("Psychology", "psychology")}. At {w.Age} years old, {subject.ToLowerInvariant()} also {has} {star}.";
            case CreativeCategory.TalkTheTalk:
                if (highest) return $"{n} is {position("our highest rated promo performer", "one of our joint highest rated promo performers")}. {subject} {has} {promo}.";
                if (!w.Wrestler) return $"{n} possesses {promo}. {subject} could be valuable when delivering promos on behalf of wrestlers with weaker microphone skills.";
                return index % 2 == 0 ? $"{n}'s promo assessment highlights {promo}." :
                    $"With {promo}, {n} is among our highest rated options for delivering promos.";
            case CreativeCategory.ShowStoppers:
                if (highest) return $"{n} is {position("our highest rated in ring performer", "one of our joint highest rated in ring performers")}. {subject} {has} {primary}, {inRing}.";
                if (disciplines.Length > 1 && disciplines[1].Value >= 71 && index % 2 == 0)
                    return $"{n} possesses {primary} and {Description(disciplines[1].Value)} {DisciplineName(disciplines[1].Name)}. {technique} the range of {possessive} abilities.";
                if (w.Push is >= 1 and < MainEventer && strong)
                    return $"Although {n} is not positioned among our main event talent, {subject.ToLowerInvariant()} {has} {primary}, {inRing}.";
                return $"{technique} {n}'s {primary}, {inRing}.";
            case CreativeCategory.RingGenerals:
                if (highest) return $"{n} is {position("our highest rated Ring General", "one of our joint highest rated Ring Generals")}. {subject} {has} {generals}.";
                if (w.Age is < 30 && strong) return $"At {w.Age} years old, {n} already possesses {generals}. {subject} could be valuable when guiding other developing talent.";
                if (strong && w.Push is >= 1 and < MainEventer)
                    return $"Although {n} is not positioned among our main event talent, {subject.ToLowerInvariant()} {has} {generals}. {subject} could be a dependable choice to lead a match.";
                return index % 2 == 0 ? $"{technique} {n}'s {generals}." : $"{n} possesses {generals}. {subject} {isWord} among our highest rated workers for guiding a match.";
            case CreativeCategory.WhosHot:
                if (highest) return $"{n} {position("currently has our highest momentum", "shares our highest momentum")}. {subject} {has} {hot} momentum heading into our upcoming shows.";
                return w.Push is >= 1 and < MainEventer
                    ? $"Despite not being positioned among our main event talent, {n} currently has {hot} momentum."
                    : $"{n} is currently experiencing {hot} momentum and ranks among our wrestlers with positive momentum.";
            case CreativeCategory.WhosNot:
                if (highest) return $"{n} {position("currently has our lowest momentum", "shares our lowest momentum")}. {subject} {has} {hot} momentum.";
                return w.Push == MainEventer ? $"Despite being one of our Main Eventers, {n} currently has {hot} momentum." : $"{n} is currently experiencing {hot} momentum.";
            case CreativeCategory.HiddenGems:
                if (highest) return $"Of the free agents available in our market, {n}{age} {position("ranks highest in our scouting assessment", "shares the highest rank in our scouting assessment")}. {subject} {has} {primary}, {SkillText("Psychology", "psychology")} and {star}. {n} could be worth considering.";
                if (w.Age is < 30 && index % 2 == 0)
                    return $"At {w.Age} years old, {n} is available on the free agent market. With {primary} and {star}, {n} could represent an interesting long term prospect.";
                return $"{n} is currently unsigned and possesses {primary}, {SkillText("Psychology", "psychology")} and {star}. {possessive[..1].ToUpperInvariant() + possessive[1..]} popularity is below our company's average across our home market.";
            default: throw new ArgumentOutOfRangeException(nameof(category));
        }
    }

    public static string Introduction(CreativeCategory category) => category switch
    {
        CreativeCategory.FranchisePlayers => "These are the wrestlers who currently represent the face of our company. They are our biggest attractions and the talent upon whom we can build our most important programmes.",
        CreativeCategory.NextBigThings => "These wrestlers possess the qualities necessary to become major stars. With the right creative direction and opportunities, they could become our future Franchise Players.",
        CreativeCategory.HotProspects => "These are the most promising young wrestlers on our roster. They possess the qualities necessary to become an important part of our company's future.",
        CreativeCategory.TalkTheTalk => "These individuals are our strongest promo performers. Their microphone skills, charisma and star quality make them particularly valuable when it comes to delivering promos.",
        CreativeCategory.ShowStoppers => "These are our most accomplished in ring performers. They possess the wrestling abilities necessary to deliver exceptional matches.",
        CreativeCategory.RingGenerals => "These wrestlers possess an exceptional understanding of how to structure and lead a match. They are particularly valuable when working with less experienced talent.",
        CreativeCategory.WhosHot => "These wrestlers currently have the strongest positive momentum within our company.",
        CreativeCategory.WhosNot => "These wrestlers are currently experiencing difficulties with their momentum.",
        CreativeCategory.HiddenGems => "Our scouting assessment has identified these unsigned wrestlers as potentially valuable additions to our roster. Their abilities suggest they may be capable of achieving more than their current popularity indicates.",
        _ => ""
    };

    public static string EmptyMessage(CreativeCategory category) => category switch
    {
        CreativeCategory.WhosHot => "None of our wrestlers currently qualify for the positive momentum assessment.",
        CreativeCategory.WhosNot => "None of our wrestlers currently qualify for the negative momentum assessment.",
        CreativeCategory.HiddenGems => "There are currently no available free agents who meet our scouting criteria.",
        _ => "There are currently no eligible workers with the required information for this assessment."
    };
}
