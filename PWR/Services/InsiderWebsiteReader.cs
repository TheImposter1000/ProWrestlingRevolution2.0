using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace PWR.Services;

public static partial class InsiderNewsService
{
    private static InsiderWebsiteArchive ReadWebsiteArchive(DateTime? date, Func<string, List<Row>> read,
        IReadOnlyList<InsiderAwardEdition> editions, Func<int, InsiderFeaturedWorker?> worker, string pictureFolder)
    {
        if (date is not DateTime current) return InsiderWebsiteArchive.Empty;
        Row? Find(string table, string key, int id) => id > 0 ? read(table).FirstOrDefault(r => Int(r, key) == id) : null;
        string Company(int id) => Text(Find("tblCompany", "FedUID", id), "Name");
        string WorkerName(int id) => Text(Find("tblWorker", "WorkerUID", id), "Name");
        bool Past(DateTime? d) => d is DateTime day && day.Date <= current.Date;
        string ShowName(Row row)
        {
            var name = Text(row, "ShowName");
            return name.Length > 0 ? name : Text(row, "RecordName");
        }

        // Rankings need names and identities, not thousands of eagerly decoded portraits.
        var rankedWorkers = read("tblWorker").Where(r => Int(r, "WorkerUID") is > 0 && Text(r, "Name").Length > 0)
            .GroupBy(r => Int(r, "WorkerUID")!.Value).Where(g => g.Count() == 1)
            .ToDictionary(g => g.Key, g => g.Single());
        var rankings = InsiderWebsiteProjection.Rankings(read("tblPower500")
            .Where(r => Int(r, "RankingYear") is int y && y >= 1900 && y < current.Year &&
                Int(r, "RankingPosition") is >= 1 and <= 500 && Int(r, "WorkerUID") is int id && rankedWorkers.ContainsKey(id))
            .Select(r =>
            {
                var id = Int(r, "WorkerUID")!.Value;
                var source = rankedWorkers[id];
                var name = Text(source, "Name");
                var photo = AvatarSelectionService.ResolveWorkerPicturePath(System.IO.Path.GetFileName(Text(source, "Picture")), pictureFolder);
                return new InsiderRankedWorker(Int(r, "RankingYear")!.Value, Int(r, "RankingPosition")!.Value,
                    new InsiderFeaturedWorker(id, name, "", [], []), photo);
            }), date);
        var shows = read("tblShowHistory").Where(r => Int(r, "UID") is > 0 && Past(Date(r, "ShowDate")))
            .GroupBy(r => Int(r, "UID")!.Value).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.Single());
        var participants = read("tblMatchHistoryCompetitors").Where(r => Int(r, "MatchHistory") is > 0)
            .ToLookup(r => Int(r, "MatchHistory")!.Value);
        var matches = new List<InsiderHistoricalMatch>();
        foreach (var row in read("tblMatchHistory"))
        {
            if (Int(row, "UID") is not int uid || uid <= 0 ||
                Int(row, "ShowHistory") is not int showId || !shows.TryGetValue(showId, out var show) ||
                Date(show, "ShowDate") is not DateTime played) continue;
            var people = participants[uid].Where(p => Int(p, "Worker") is > 0)
                .Select(p => new InsiderMatchParticipant(Int(p, "Worker")!.Value, Int(p, "Side") ?? 0)).Distinct().ToArray();
            var label = Text(row, "RecordName");
            if (label.Length == 0)
            {
                var names = participants[uid].Select(p => Text(p, "WorkerName") is { Length: > 0 } n ? n : WorkerName(Int(p, "Worker") ?? 0))
                    .Where(n => n.Length > 0).Distinct().ToArray();
                label = names.Length > 0 ? JoinNames(names) : "Recorded match";
            }
            matches.Add(new(uid, played.Date, label, ShowName(show), Number(row, "MatchRating"),
                Int(row, "MatchResult"), Int(row, "WinningSide"), people));
        }

        var halls = new List<InsiderHallEntry>();
        foreach (var table in new[] { "tblHallOfFame", "tblHallOfImmortals" })
        foreach (var row in read(table))
        {
            if (Int(row, "UID") is not int uid || uid <= 0 || Int(row, "Status") is not (1 or 3) ||
                Date(row, "Inducted") is not DateTime inducted || !Past(inducted)) continue;
            var isImmortal = table == "tblHallOfImmortals";
            var isTag = Int(row, "Type") == 2;
            if (Int(row, "Type") is not (1 or 2)) continue;
            var team = isTag ? Find("tblTagTeam", "UID", Int(row, "TagTeam") ?? 0) : null;
            var first = worker(isTag ? Int(team, "Partner1") ?? 0 : Int(row, "Worker") ?? 0);
            var second = isTag ? worker(Int(team, "Partner2") ?? 0) : null;
            var name = isTag ? Text(team, "Name") : first?.Name ?? "";
            if (name.Length == 0) continue;
            var company = Company(Int(row, "FedUID") ?? 0);
            var hall = isImmortal ? "Hall of Immortals" : company.Length > 0 ? company + " Hall of Fame" : "Hall of Fame";
            var honors = new List<string>();
            foreach (var field in HallHonorFields)
            {
                if (Int(row, field.Key) is int count && count > 0)
                    honors.Add($"{field.Label}: {count}");
                else if (Value(row, field.Key) is true) honors.Add(field.Label);
            }
            halls.Add(new(uid, name, hall, inducted, isImmortal, isTag, first, second, honors));
        }

        var scheduled = new List<InsiderArchiveRow>();
        var seenSchedule = new HashSet<(int Company, int Event, int Television, DateTime Date)>();
        foreach (var row in read("tblDailyShowSchedule"))
        {
            if (Date(row, "ScheduledDate") is not DateTime day || day.Date < current.Date) continue;
            var company = Int(row, "CompanyUID") ?? 0;
            var eventUid = Int(row, "EventUID") ?? 0;
            var tvUid = Int(row, "TVShowUID") ?? 0;
            var evt = Find("tblEvent", "UID", eventUid);
            var tv = Find("tblTVShow", "UID", tvUid);
            var name = Text(evt ?? tv, "Name");
            if (name.Length == 0) continue;
            var type = eventUid > 0 && tvUid > 0 ? "Television special" : eventUid > 0 ? "Event" : "Television";
            var companyName = Company(company);
            if (company <= 0) company = Int(evt ?? tv, "FedUID") ?? Int(evt ?? tv, "Company") ?? 0;
            if (companyName.Length == 0) companyName = Company(company);
            if (Int(row, "EventNight") is int night && night > 1) name += $" (Night {night})";
            // Source schedule is authoritative; do not synthesize dates or guess unresolved status codes.
            scheduled.Add(new(name, companyName.Length > 0 ? $"{companyName}  •  {type}" : type, day.Date)
                { CompanyUid = company, IsEvent = eventUid > 0, IsTelevision = tvUid > 0 });
            seenSchedule.Add((company, eventUid, tvUid, day.Date));
        }
        // Starting data may carry an explicit next occurrence but not yet have a daily schedule.
        // Use only an actual saved next date on an active event, never extrapolate recurrence.
        foreach (var row in read("tblEvent"))
        {
            if (Int(row, "UID") is not int uid || uid <= 0 || Int(row, "Status") != 1 ||
                Date(row, "NextScheduled") is not DateTime day || day.Date < current.Date ||
                seenSchedule.Any(k => k.Event == uid && k.Date == day.Date)) continue;
            var name = Text(row, "Name");
            if (name.Length == 0) continue;
            var companyUid = Int(row, "FedUID") ?? Int(row, "Company") ?? 0;
            var company = Company(companyUid);
            scheduled.Add(new(name, company.Length > 0 ? $"{company}  •  Event" : "Event", day.Date)
                { CompanyUid = companyUid, IsEvent = true });
        }

        var anniversaries = new List<InsiderAnniversary>();
        void Anniversary(InsiderAnniversaryCategory category, DateTime? when, string name, string detail)
        {
            if (when is DateTime historical && name.Length > 0 &&
                InsiderWebsiteProjection.Anniversary(historical, current))
                anniversaries.Add(new(category, name, detail, historical.Date));
        }
        foreach (var row in read("tblWorker"))
        {
            var name = Text(row, "Name");
            var death = Date(row, "Death");
            if (Date(row, "Born") is DateTime born && born.Date < current.Date &&
                (death is null ? !Bool(row, "Deceased") && !Bool(row, "Dead") : death.Value.Date > current.Date))
                Anniversary(InsiderAnniversaryCategory.Birthdays, born, name,
                    $"Turns {current.Year - born.Year} today (Born {born:dd MMMM yyyy})");
            if (death is DateTime died)
                Anniversary(InsiderAnniversaryCategory.Deaths, died, name, $"Passed away on {died:dd MMMM yyyy}");
        }
        foreach (var row in read("tblTitleLineage"))
        {
            var title = Text(Find("tblTitleBelt", "UID", Int(row, "Belt") ?? 0), "TitleName");
            var names = Enumerable.Range(1, 3).Select(i => Text(row, $"Holder{i}Name") is { Length: > 0 } n
                ? n : WorkerName(Int(row, $"Holder{i}") ?? 0)).Where(n => n.Length > 0).ToArray();
            if (names.Length == 0) continue;
            Anniversary(InsiderAnniversaryCategory.TitleChanges, Date(row, "ReignBegan"), title,
                $"{JoinNames(names)} began a championship reign.");
        }
        foreach (var show in shows.Values)
        {
            if (Int(show, "ShowType") != 1) continue;
            // Prefer the occurrence's archived classification if available.
            // Older history records only link the event definition; use its recorded intent then.
            var intent = Int(show, "Intent") ?? Int(Find("tblEvent", "UID", Int(show, "ShowUID") ?? 0), "Intent");
            if (intent is not (3 or 4)) continue; // approved Major / Flagship
            var rating = Number(show, "OverallRating");
            Anniversary(InsiderAnniversaryCategory.MajorEvents, Date(show, "ShowDate"), ShowName(show),
                $"{(intent == 3 ? "Major" : "Flagship")} event" + (rating is > 0 and <= 100 ? $"  •  Rating {rating:0.##}" : ""));
        }
        foreach (var match in matches.Where(m => m.Rating is >= 95 and <= 100))
            Anniversary(InsiderAnniversaryCategory.LegendaryMatches, match.Date, match.Name, $"{match.Show}  •  Match rating {match.RatingText}");
        foreach (var company in read("tblCompany"))
        {
            var name = Text(company, "Name");
            Anniversary(InsiderAnniversaryCategory.CompanyOpenings, Date(company, "CompanyOpens"), name, "Opened its doors");
            Anniversary(InsiderAnniversaryCategory.CompanyClosures, Date(company, "CompanyClosed"), name, "Closed its doors");
        }
        return new(current, InsiderWebsiteProjection.AwardEditions(editions, date), rankings, matches,
            halls.OrderBy(h => h.Name).ThenBy(h => h.Inducted).ToArray(),
            scheduled.OrderBy(r => r.Date).ThenBy(r => r.Name).ToArray(),
            anniversaries.OrderByDescending(a => a.Date).ThenBy(a => a.Name).ToArray())
        {
            PopularWorkers = ReadPopularWorkers(current, read, pictureFolder),
            CompanyRankings = ReadCompanyRankings(read, pictureFolder)
        };
    }

    // Values are the editor's recorded credentials, not invented career statistics.
    private static readonly (string Key, string Label)[] HallHonorFields =
    [
        ("MajorChampion", "Major Champion"), ("MinorChampion", "Minor Champion"), ("EpicChampion", "Epic Champion"),
        ("Headliner", "Headliner"), ("ShowStealer", "Show Stealer"), ("SegmentStealer", "Segment Stealer"),
        ("Figurehead", "Figurehead"), ("KeyManager", "Key Manager"), ("KeyBroadcaster", "Key Broadcaster"),
        ("KeyReferee", "Key Referee"), ("KeyProducer", "Key Producer"), ("KeyOwner", "Key Owner"),
        ("KeyBooker", "Key Booker"), ("YearOfGlory", "Year of Glory"), ("CompanyLongevity", "Company Longevity"),
        ("ExceptionalPerformer", "Exceptional Performer"), ("NationalIcon", "National Icon"), ("GlobalIcon", "Global Icon"),
        ("CareerLongevity", "Career Longevity"), ("ChampionshipManager", "Championship Manager"),
        ("LegendaryManager", "Legendary Manager"), ("MainEventManager", "Main Event Manager"),
        ("MainEventPersonality", "Main Event Personality"), ("LegendaryBroadcast", "Legendary Broadcast"),
        ("VoiceOfTheMainEvent", "Voice of the Main Event"), ("LegendaryOfficial", "Legendary Official"),
        ("MainEventOfficial", "Main Event Official"), ("LegendaryProducer", "Legendary Producer"),
        ("MainEventProducer", "Main Event Producer"), ("IndustryLeader", "Industry Leader"),
        ("NationalExpansion", "National Expansion"), ("EmpireBuilder", "Empire Builder"),
        ("LegendaryPromotion", "Legendary Promotion"), ("LegendaryBooker", "Legendary Booker"),
        ("PerfectShow", "Perfect Show"), ("MatchArchitect", "Match Architect"), ("CreativeDominance", "Creative Dominance")
    ];
}
