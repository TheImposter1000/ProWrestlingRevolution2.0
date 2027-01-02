using System;
using System.Collections.Generic;
using System.Data;
using System.Data.OleDb;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PWR.Gameplay.Creative;

namespace PWR.Services;

public sealed record InsiderStory(string Title, string Body, ImageSource? Portrait = null)
{
    public int Number { get; init; }
    public DateTime? PublishedDate { get; init; }
    public ImageSource? RelatedCompanyImage { get; init; }
    public string RelatedCompanyName { get; init; } = "";
    public int? RelatedCompanyUid { get; init; }
    public string PublishedText => PublishedDate?.ToString("dddd dd MMMM yyyy", CultureInfo.InvariantCulture) ?? "";
    public InsiderFeaturedWorker? FeaturedWorker { get; init; }
    public string HeadlineText => $"{Number}. {Title}";
}
public sealed record InsiderEra(DateTime? Date, int? ActiveWorkers, int? ActiveCompanies,
    int? RisingMarkets = null, int? FallingMarkets = null);
public sealed record InsiderFeaturedWorker(int WorkerUid, string Name, string Biography,
    IReadOnlyList<string> CompanyNames, IReadOnlyList<string> TitleNames, ImageSource? Portrait = null)
{
    public string ProfileText => string.Join("\n\n", new[]
    {
        CompanyNames.Count > 0 ? "Company affiliations: " + string.Join(", ", CompanyNames) : "",
        TitleNames.Count > 0 ? "Current championships: " + string.Join(", ", TitleNames) : "",
        string.IsNullOrWhiteSpace(Biography) ? "No biography recorded." : Biography
    }.Where(line => line.Length > 0));
}
// One record per completed show. Identity and date distinguish repeat editions in the results list.
public sealed record InsiderResult(string Name, DateTime? ShowDate = null, int? ShowHistoryUid = null);
public sealed record InsiderSnapshot(string DateText, IReadOnlyList<InsiderStory> Stories,
    IReadOnlyList<InsiderResult> Results)
{
    public string PictureFolder { get; init; } = "";
    public string? SourceSavePath { get; init; }
    public InsiderWebsiteArchive Archive { get; init; } = InsiderWebsiteArchive.Empty;
    public OfficeDashboardSnapshot Office { get; init; } = OfficeDashboardSnapshot.NoCompany();
    public CompanyDirectorySnapshot Companies { get; init; } = CompanyDirectorySnapshot.Empty;
}

/// <summary>Read-only news projection of verified save records and completed award snapshots.
/// No phase-code assumptions, award scoring, game advancement or database writes.</summary>
public static partial class InsiderNewsService
{
    internal sealed class Row : Dictionary<string, object?>
    {
        public Row() : base(StringComparer.OrdinalIgnoreCase) { }
    }

    public static InsiderSnapshot Load(string saveDatabasePath, string? databaseFolderName = null,
        IEnumerable<InsiderMidyearReport>? midyearReports = null, OfficeReadContext? officeContext = null,
        bool restorePlayerAssignment = false)
    {
        saveDatabasePath = SaveDatabase.ValidatePath(saveDatabasePath);
        using var connection = SaveDatabase.Open(saveDatabasePath, readOnly: true);
        var schema = connection.GetSchema("Tables").Rows.Cast<DataRow>()
            .Select(r => Convert.ToString(r["TABLE_NAME"]) ?? "")
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var tables = new Dictionary<string, List<Row>>(StringComparer.OrdinalIgnoreCase);
        List<Row> Read(string table)
        {
            if (tables.TryGetValue(table, out var existing)) return existing;
            var rows = new List<Row>();
            tables[table] = rows;
            if (!schema.Contains(table)) return rows;
            using var command = new OleDbCommand($"SELECT * FROM [{table}]", connection);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var row = new Row();
                for (int i = 0; i < reader.FieldCount; i++)
                    row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                rows.Add(row);
            }
            return rows;
        }

        // CurrentGameDate belongs to the copied save, not the active editor.
        // Its logical AM/PM phase is deliberately not inferred from this date.
        var clock = SaveDatabase.ReadClock(connection);
        var startDate = clock.StartDate;
        var date = clock.CurrentDate;

        var workers = Read("tblWorker");
        var companies = Read("tblCompany");
        var activeWorkers = workers.Count(r => Has(r, "Active") && Bool(r, "Active") && !Bool(r, "Deceased"));
        var workerCountKnown = schema.Contains("tblWorker") && (workers.Count == 0 || workers.All(r => Has(r, "Active")));
        var companyCountKnown = schema.Contains("tblCompany") && date.HasValue &&
            (companies.Count == 0 || companies.All(r => Has(r, "CompanyOpens") && Has(r, "CompanyClosed")));
        var activeCompanies = companies.Count(r => !Bool(r, "CompanyClosed") &&
            (Date(r, "CompanyOpens") is not DateTime opens || opens.Date <= date?.Date) &&
            (Date(r, "CompanyClosed") is not DateTime closes || closes.Date > date?.Date));
        // The industry article uses actual in-world conditions, not the database's
        // editor-facing name or a pasted metadata description.
        var markets = Read("tblGameAreaStatus")
            .Where(row => Bool(row, "ActiveArea") && Int(row, "WrestlingIndustry") is >= 1 and <= 100 &&
                (Value(row, "IndustryRising") is bool || Int(row, "IndustryRising") is 0 or 1 or -1))
            .ToArray();
        var risingMarkets = markets.Count(row => Bool(row, "IndustryRising"));
        var era = new InsiderEra(date,
            workerCountKnown ? activeWorkers : null, companyCountKnown ? activeCompanies : null,
            markets.Length > 0 ? risingMarkets : null,
            markets.Length > 0 ? markets.Length - risingMarkets : null);
        var pictureFolder = PicturePack.ReadConfiguredName(connection, save: true, sourceDatabaseName: databaseFolderName);
        var pictures = new PicturePack(pictureFolder);
        var workerCache = new Dictionary<int, InsiderFeaturedWorker?>();
        InsiderFeaturedWorker? FindWorker(int uid)
        {
            if (workerCache.TryGetValue(uid, out var cached)) return cached;
            var worker = workers.FirstOrDefault(row => Int(row, "WorkerUID") == uid);
            var name = Text(worker, "Name");
            if (worker is null || name.Length == 0) return workerCache[uid] = null;
            var bio = Read("tblWorkerBio").FirstOrDefault(row => Int(row, "WorkerUID") == uid);
            var employerIds = Read("tblContract")
                .Where(row => Int(row, "Employee") == uid &&
                    (Date(row, "ContractBegins") is not DateTime begins || date is null || begins.Date <= date.Value.Date))
                .Select(row => Int(row, "Employer")).Where(id => id is > 0).ToHashSet();
            var affiliations = companies.Where(row => employerIds.Contains(Int(row, "FedUID")))
                .Select(row => Text(row, "Name")).Where(value => value.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(value => value).ToArray();
            var titles = Read("tblTitleBelt")
                .Where(row => Int(row, "Status") == 1 &&
                    new[] { "Holder1", "Holder2", "Holder3" }.Any(key => Int(row, key) == uid))
                .Select(row => Text(row, "TitleName")).Where(value => value.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(value => value).ToArray();
            var picture = Text(worker, "Picture");
            var path = AvatarSelectionService.ResolveWorkerPicturePath(Path.GetFileName(picture), Path.GetFileName(pictureFolder));
            // A global news card has no user-company context. Use the worker's
            // single confirmed current employer; never assign an arbitrary logo
            // to a free agent or a worker contracted to several companies.
            var currentEmployers = date is DateTime today
                ? Read("tblContract").Where(row => Int(row, "Employee") == uid &&
                    CreativeAssessmentRules.ActiveContract(Int(row, "ContractType"), Date(row, "ContractBegins"),
                        Int(row, "ExpiresIn"), today) == true)
                    .Select(row => Int(row, "Employer")).OfType<int>().Where(id => id > 0).Distinct().ToArray()
                : [];
            var employer = currentEmployers.Length == 1
                ? companies.FirstOrDefault(row => Int(row, "FedUID") == currentEmployers[0]) : null;
            var initials = Text(employer, "Initals");
            if (initials.Length == 0) initials = Text(employer, "Initials");
            var backdrop = pictures.LoadBackdrop(initials, Text(employer, "Logo"));
            var portrait = GameplayArtwork.WorkerCard(LoadPortrait(path), backdrop);
            return workerCache[uid] = new InsiderFeaturedWorker(uid, name, Text(bio, "Profile"), affiliations, titles, portrait);
        }

        Row? FindRow(string table, string field, int uid) => uid > 0
            ? Read(table).FirstOrDefault(r => Int(r, field) == uid) : null;
        string WorkerName(int uid) => Text(FindRow("tblWorker", "WorkerUID", uid), "Name");
        string CompanyName(int uid) => Text(FindRow("tblCompany", "FedUID", uid), "Name");
        ImageSource? CompanyLogo(int uid) => CompanySelectionService.FindLogo(
            Text(FindRow("tblCompany", "FedUID", uid), "Logo"), pictureFolder);
        string EventName(int uid) => Text(FindRow("tblEvent", "UID", uid), "Name");

        var editions = Read("tblEndOfYearAwards")
            .Where(row => date is DateTime current && Int(row, "AwardsYear") is int year && year >= 1900 && year < current.Year)
            .Select(row =>
        {
            var year = Int(row, "AwardsYear") ?? 0;
            var awards = new List<InsiderAwardResult>();
            foreach (var (category, field) in WorkerAwards)
            {
                if (Int(row, field) is int uid && uid > 0 && FindWorker(uid) is { } worker)
                    awards.Add(new(category, $"worker:{uid}", worker.Name, worker.Portrait, worker));
            }
            foreach (var (category, first, second) in new[]
            {
                (InsiderAwardCategory.MaleTagTeam, "MaleTagTeam1", "MaleTagTeam2"),
                (InsiderAwardCategory.FemaleTagTeam, "FemaleTagTeam1", "FemaleTagTeam2")
            })
            {
                var a = Int(row, first) ?? 0; var b = Int(row, second) ?? 0;
                var nameA = WorkerName(a); var nameB = WorkerName(b);
                if (a > 0 && b > 0 && a != b && nameA.Length > 0 && nameB.Length > 0)
                    awards.Add(new(category, $"team:{Math.Min(a,b)}:{Math.Max(a,b)}", nameA + " and " + nameB));
            }
            foreach (var (category, field) in new[]
            {
                (InsiderAwardCategory.Company, "CompanyOfTheYear"),
                (InsiderAwardCategory.MostImprovedCompany, "MostImprovedCompany")
            })
            {
                var uid = Int(row, field) ?? 0;
                var name = CompanyName(uid);
                if (name.Length > 0) awards.Add(new InsiderAwardResult(category, $"company:{uid}", name, CompanyLogo(uid)) { CompanyUid = uid });
            }
            var cardCompany = Int(row, "CardOfTheYearCompany") ?? 0;
            var cardEvent = Int(row, "CardOfTheYearEvent") ?? 0;
            var cardName = EventName(cardEvent);
            var cardCompanyName = CompanyName(cardCompany);
            if (cardName.Length > 0 && cardCompanyName.Length > 0)
                awards.Add(new InsiderAwardResult(InsiderAwardCategory.Card, $"card:{year}:{cardCompany}:{cardEvent}",
                    $"{cardCompanyName}'s {cardName}", CompanyLogo(cardCompany)) { CompanyUid = cardCompany });

            var matchCompany = Int(row, "MatchOfTheYearCompany") ?? 0;
            var matchEvent = Int(row, "MatchOfTheYearCard") ?? 0;
            var competitors = Enumerable.Range(1, 6)
                .Select(i => (Uid: Int(row, $"MatchOfTheYearCompetitor{i}") ?? 0,
                    Side: Int(row, $"MatchOfTheYearTeam{i}") ?? 0))
                .Where(p => p.Uid > 0).ToArray();
            if (competitors.Length >= 2 && competitors.Select(p => p.Uid).Distinct().Count() == competitors.Length &&
                competitors.All(p => WorkerName(p.Uid).Length > 0) &&
                CompanyName(matchCompany).Length > 0 && EventName(matchEvent).Length > 0)
            {
                var matchup = competitors.All(p => p.Side is >= 1 and <= 6) &&
                    competitors.Select(p => p.Side).Distinct().Count() >= 2
                    ? string.Join(" vs. ", competitors.GroupBy(p => p.Side)
                        .Select(g => JoinNames(g.Select(p => WorkerName(p.Uid)).ToArray())))
                    : JoinNames(competitors.Select(p => WorkerName(p.Uid)).ToArray());
                var key = $"match:{year}:{matchCompany}:{matchEvent}:" +
                    string.Join(",", competitors.Select(p => $"{p.Uid}:{p.Side}"));
                awards.Add(new InsiderAwardResult(InsiderAwardCategory.Match, key,
                    $"{matchup} at {CompanyName(matchCompany)}'s {EventName(matchEvent)}", CompanyLogo(matchCompany)) { CompanyUid = matchCompany });
            }
            return new InsiderAwardEdition(year, awards);
        }).ToArray();

        // The exact three default articles remain on the starting date. Thereafter
        // derive news from stable dated records, so reloading cannot duplicate stories.
        var starter = BuildStartingStories(era, editions, startDate ?? date);
        IReadOnlyList<InsiderStory> stories = starter;
        if (startDate is DateTime start && date is DateTime current && current.Date > start.Date)
        {
            var articles = new List<InsiderDatedStory>();
            articles.AddRange(InsiderAwardNews.AnnualStories(start, current, editions));
            articles.AddRange(InsiderAwardNews.MidyearStories(start, current, midyearReports ?? []));
            void Add(DateTime? when, string origin, string title, string body,
                InsiderFeaturedWorker? worker = null, ImageSource? image = null,
                ImageSource? companyImage = null, string companyName = "", int? companyUid = null)
            {
                if (when is not DateTime day || day.Date < start.Date || day.Date > current.Date ||
                    string.IsNullOrWhiteSpace(origin) || string.IsNullOrWhiteSpace(body)) return;
                articles.Add(new(day.Date, origin, new InsiderStory(title, body, image ?? worker?.Portrait)
                    { FeaturedWorker = worker, RelatedCompanyImage = companyImage, RelatedCompanyName = companyName, RelatedCompanyUid = companyUid }));
            }

            bool InSave(DateTime? when) => when is DateTime day && day.Date >= start.Date && day.Date <= current.Date;

            foreach (var row in Read("tblShowHistory").Where(r => InSave(Date(r, "ShowDate"))))
            {
                if (Int(row, "UID") is not int uid || uid <= 0) continue;
                var name = Text(row, "ShowName");
                if (name.Length == 0) name = Text(row, "RecordName");
                if (name.Length == 0) continue;
                var company = Int(row, "FedUID") ?? 0;
                var promotion = CompanyName(company);
                var subject = promotion.Length > 0 ? $"{promotion}'s {name}" : name;
                var attendance = Int(row, "Attendance");
                var rating = Number(row, "OverallRating");
                var sellout = Bool(row, "SellOut");
                var body = $"{subject} has taken place.";
                if (attendance is > 0)
                    body += sellout ? $" A sold-out crowd of {attendance.Value:N0} attended the show."
                        : $" The event drew {attendance.Value:N0} fans.";
                else if (sellout) body += " The show was sold out.";
                if (rating is > 0 and <= 100) body += $" The show received an overall rating of {rating.Value:0.##}.";
                body += " Explore the results for the full show history.";
                Add(Date(row, "ShowDate"), $"show:{uid}", sellout ? $"{name} Sells Out" : $"{name} Results",
                    body, image: company > 0 ? CompanyLogo(company) : null, companyUid: company > 0 ? company : null);
            }

            foreach (var row in Read("tblContract").Where(r => InSave(Date(r, "ContractBegins"))))
            {
                if (Int(row, "Employee") is not int uid || uid <= 0 ||
                    Int(row, "Employer") is not int employer || employer <= 0 ||
                    Date(row, "ContractBegins") is not DateTime begins) continue;
                var company = CompanyName(employer);
                if (company.Length == 0 || FindWorker(uid) is not { } worker) continue;
                Add(begins, $"contract:{uid}:{employer}:{begins:yyyyMMdd}", $"New Contract for {worker.Name}",
                    $"{worker.Name} has begun a new contract with {company}. What will the next chapter of this partnership bring?", worker,
                    companyImage: CompanyLogo(employer), companyName: company, companyUid: employer);
            }

            foreach (var row in Read("tblTitleLineage").Where(r => InSave(Date(r, "ReignBegan"))))
            {
                if (Int(row, "Belt") is not int belt || belt <= 0 ||
                    Int(row, "OrderNumber") is not int order || order <= 0) continue;
                var beltRow = FindRow("tblTitleBelt", "UID", belt);
                var title = Text(beltRow, "TitleName");
                if (title.Length == 0) continue;
                var holders = Enumerable.Range(1, 3).Select(i =>
                {
                    var uid = Int(row, $"Holder{i}") ?? 0;
                    var name = Text(row, $"Holder{i}Name");
                    return (Uid: uid, Name: name.Length > 0 ? name : WorkerName(uid));
                }).Where(h => h.Uid > 0).ToArray();
                if (holders.Length == 0 || holders.Any(h => h.Name.Length == 0)) continue;
                var names = JoinNames(holders.Select(h => h.Name).ToArray());
                var featured = holders.Length == 1 ? FindWorker(holders[0].Uid) : null;
                Add(Date(row, "ReignBegan"), $"title:{belt}:{order}", $"{title}: New Reign",
                    $"{names} {(holders.Length == 1 ? "has" : "have")} begun a new reign as {title} champion{(holders.Length == 1 ? "" : "s")}. What comes next for the championship?", featured,
                    companyUid: Int(beltRow, "FedUID"));
            }

            foreach (var row in Read("tblInjuryHistory").Where(r => InSave(Date(r, "InjuryDate"))))
            {
                if (Int(row, "UID") is not int id || id <= 0 ||
                    Int(row, "WorkerUID") is not int uid || FindWorker(uid) is not { } worker) continue;
                var injury = Text(FindRow("tblInjury", "UID", Int(row, "InjuryUID") ?? 0), "InjuryName");
                if (injury.Length == 0) continue;
                Add(Date(row, "InjuryDate"), $"injury:{id}", $"Injury News: {worker.Name}",
                    $"{worker.Name} has suffered an injury ({injury}). PWR Insider will follow developments surrounding the wrestler's condition.", worker);
            }

            foreach (var row in companies.Where(r => InSave(Date(r, "CompanyOpens")) || InSave(Date(r, "CompanyClosed"))))
            {
                if (Int(row, "FedUID") is not int id || id <= 0) continue;
                var name = Text(row, "Name");
                if (name.Length == 0) continue;
                Add(Date(row, "CompanyOpens"), $"company-open:{id}", $"{name} Opens Its Doors",
                    $"{name} has opened for business. A new promotion has entered the wrestling landscape.", image: CompanyLogo(id), companyUid: id);
                // Only a real closure date is evidence of when a company closed.
                Add(Date(row, "CompanyClosed"), $"company-close:{id}", $"{name} Closes",
                    $"{name} has closed its doors, bringing its time in the professional wrestling industry to an end.", image: CompanyLogo(id), companyUid: id);
            }

            foreach (var row in workers.Where(r => InSave(Date(r, "Debut"))))
            {
                if (Int(row, "WorkerUID") is not int uid || uid <= 0 ||
                    FindWorker(uid) is not { } worker) continue;
                Add(Date(row, "Debut"), $"debut:{uid}", $"{worker.Name} Makes a Debut",
                    $"{worker.Name} has entered the professional wrestling industry. What will the future hold for this newcomer?", worker);
            }

            foreach (var table in new[] { "tblHallOfFame", "tblHallOfImmortals" })
            foreach (var row in Read(table).Where(r => InSave(Date(r, "Inducted"))))
            {
                if (Int(row, "UID") is not int id || id <= 0 || Int(row, "Status") is not (1 or 3)) continue;
                var type = Int(row, "Type");
                var featured = type == 1 ? FindWorker(Int(row, "Worker") ?? 0) : null;
                var name = type == 2 ? Text(FindRow("tblTagTeam", "UID", Int(row, "TagTeam") ?? 0), "Name")
                    : featured?.Name ?? "";
                var hall = table == "tblHallOfImmortals" ? "Hall of Immortals" :
                    CompanyName(Int(row, "FedUID") ?? 0) is { Length: > 0 } promotion ? $"{promotion} Hall of Fame" : "";
                if (name.Length == 0 || hall.Length == 0) continue;
                Add(Date(row, "Inducted"), $"{table}:{id}", $"{name}: {hall} Induction",
                    $"{name} {(type == 2 ? "have" : "has")} been inducted into the {hall}, recognising a contribution to professional wrestling.", featured,
                    companyUid: table == "tblHallOfFame" ? Int(row, "FedUID") : null);
            }

            foreach (var row in Read("tblOnThisDay"))
            {
                if (Int(row, "UID") is not int id || id <= 0 ||
                    Date(row, "HistoricalDate") is not DateTime historic || historic.Date >= current.Date ||
                    historic.Month != current.Month || historic.Day != current.Day) continue;
                var body = Text(row, "HistoricalText");
                if (body.Length == 0) continue;
                var title = Text(row, "RecordName");
                Add(current, $"anniversary:{id}:{current.Year}", title.Length > 0 ? $"On This Day: {title}" : "On This Day in Wrestling",
                    $"On this day in {historic.Year}: {body}");
            }
            stories = BuildFeed(starter, articles);
        }

        var results = CompletedShows(Read("tblShowHistory").Select(r =>
        {
            var name = Text(r, "ShowName");
            if (name.Length == 0) name = Text(r, "RecordName");
            return new InsiderResult(name, Date(r, "ShowDate"), Int(r, "UID"));
        }), date);
        var dateText = date?.ToString("dddd dd MMMM yyyy", CultureInfo.InvariantCulture) ?? "Game date unavailable";
        var archive = ReadWebsiteArchive(date, Read, editions, FindWorker, pictureFolder);
        // Load Game restores only existing tblPlayerInfo data. New Game still uses the
        // explicit starting choice passed by its selection page, including unemployment.
        OfficeAssignmentResolution? assignment = null;
        if (restorePlayerAssignment && officeContext is null)
        {
            assignment = OfficeDashboardProjection.ResolveSavedPlayer(
                Read("tblPlayerInfo").Select(r => new OfficeSavedPlayer(
                    Int(r, "WorkerUID"), Int(r, "CompanyUID"), Int(r, "Role"))).ToArray(),
                workers.Select(r => (Int(r, "WorkerUID"), Text(r, "Name"))),
                companies.Select(r => (Int(r, "FedUID"), Text(r, "Name"))));
            officeContext = assignment.Context;
        }
        return new InsiderSnapshot(dateText, stories, results)
        {
            SourceSavePath = saveDatabasePath,
            PictureFolder = pictureFolder,
            Archive = archive,
            Office = assignment is { Context: null }
                ? OfficeDashboardSnapshot.NoCompany(assignment.UnavailableReason)
                : ReadOfficeDashboard(officeContext, date, Read, archive, pictureFolder),
            Companies = ReadCompanyDirectory(date, Read, schema, stories, pictureFolder,
                officeContext?.CompanyUid, officeContext?.SinglePlayer == true ||
                    (restorePlayerAssignment && Read("tblPlayerInfo").Count == 1 &&
                     Int(Read("tblPlayerInfo")[0], "Role") == (int)SavedPlayerRole.Unemployed))
        };
    }

    // The same global worker fields used by the End of Year Awards editor.
    private static readonly (InsiderAwardCategory Category, string Field)[] WorkerAwards =
    [
        (InsiderAwardCategory.MaleWrestler, "MaleOverallWrestler"),
        (InsiderAwardCategory.FemaleWrestler, "FemaleOverallWrestler"),
        (InsiderAwardCategory.MaleYoungWrestler, "MaleYoungWrestler"),
        (InsiderAwardCategory.FemaleYoungWrestler, "FemaleYoungWrestler"),
        (InsiderAwardCategory.MaleVeteranWrestler, "MaleVeteranWrestler"),
        (InsiderAwardCategory.FemaleVeteranWrestler, "FemaleVeteranWrestler"),
        (InsiderAwardCategory.MaleIndependentWrestler, "MaleIndependentWrestler"),
        (InsiderAwardCategory.FemaleIndependentWrestler, "FemaleIndependentWrestler"),
        (InsiderAwardCategory.MaleManager, "MaleManager"),
        (InsiderAwardCategory.FemaleManager, "FemaleManager"),
        (InsiderAwardCategory.MalePlayByPlay, "MalePlayByPlay"),
        (InsiderAwardCategory.FemalePlayByPlay, "FemalePlayByPlay"),
        (InsiderAwardCategory.MaleColourCommentator, "MaleColourCommentator"),
        (InsiderAwardCategory.FemaleColourCommentator, "FemaleColourCommentator"),
        (InsiderAwardCategory.MaleReferee, "MaleReferee"),
        (InsiderAwardCategory.FemaleReferee, "FemaleReferee")
    ];

    public static IReadOnlyList<InsiderStory> BuildFeed(IReadOnlyList<InsiderStory> starter,
        IEnumerable<InsiderDatedStory> articles) => articles
            .OrderByDescending(article => article.Published)
            .ThenBy(article => article.Origin, StringComparer.Ordinal)
            .DistinctBy(article => article.Origin, StringComparer.Ordinal)
            .Select(article => article.Story with { PublishedDate = article.Published }).Concat(starter).ToArray();

    /// <summary>The three approved starter articles; no ranking generation or MDB writes.</summary>
    public static IReadOnlyList<InsiderStory> BuildStartingStories(InsiderEra era,
        IEnumerable<InsiderAwardEdition> editions, DateTime? awardDate = null)
    {
        var welcome = new InsiderStory("Your #1 Wrestling Resource",
            "Welcome to PWR Insider. From the biggest stories in professional wrestling to the latest results around the world, we're here to keep you up to date with the people and promotions shaping the industry.\n\nFollow our coverage of breaking news, major events, championship histories, the Power 500 and our Annual Awards.");

        var dateText = era.Date is DateTime date
            ? "As of " + date.ToString("MMMM yyyy", CultureInfo.InvariantCulture) + ", "
            : "Currently, ";
        var eraText = (era.ActiveWorkers, era.ActiveCompanies) switch
        {
            (int workers, int companies) => $"{dateText}professional wrestling has {workers:N0} active workers and {companies:N0} active promotions around the world.",
            (int workers, null) => $"{dateText}there are {workers:N0} active workers in professional wrestling.",
            (null, int companies) => $"{dateText}{companies:N0} promotions are active around the world.",
            _ => era.Date is DateTime currentDate
                ? $"PWR Insider takes a look at the wrestling landscape in {currentDate.ToString("MMMM yyyy", CultureInfo.InvariantCulture)}."
                : "PWR Insider takes a look at the state of professional wrestling around the world."
        };
        if (era.RisingMarkets is int rising && era.FallingMarkets is int falling)
        {
            if (rising > 0 && falling > 0)
                eraText += $"\n\nIndustry conditions are improving in {MarketCount(rising)}, while {MarketCount(falling)} {(falling == 1 ? "is" : "are")} experiencing a downturn.";
            else if (rising > 0)
                eraText += $"\n\nThe wrestling industry is gaining ground in {MarketCount(rising)}.";
            else if (falling > 0)
                eraText += $"\n\nThe industry faces declining conditions in {MarketCount(falling)}.";
        }
        var state = new InsiderStory("The State of the Wrestling Industry", eraText);

        return [welcome, state, InsiderAwardNews.StartingStory(awardDate ?? era.Date, editions)];
    }

    private static string MarketCount(int count) => count == 1 ? "one region" : $"{count:N0} regions";

    private static string JoinNames(IReadOnlyList<string> values) => values.Count switch
    {
        0 => "",
        1 => values[0],
        2 => values[0] + " and " + values[1],
        _ => string.Join(", ", values.Take(values.Count - 1)) + " and " + values[^1]
    };

    internal static ImageSource? LoadPortrait(string file)
    {
        if (string.IsNullOrWhiteSpace(file) || !File.Exists(file)) return null;
        try
        {
            using var stream = File.OpenRead(file);
            var image = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            image.Freeze();
            return image;
        }
        catch (IOException) { return null; }
        catch (NotSupportedException) { return null; }
        catch (FileFormatException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    // Keep every completed show occurrence in date order for the scrollable list.
    // Do not join match history, manufacture match summaries, or limit the list to three shows.
    public static IReadOnlyList<InsiderResult> CompletedShows(IEnumerable<InsiderResult> shows, DateTime? currentGameDate) =>
        shows.Where(show => !string.IsNullOrWhiteSpace(show.Name) &&
                            show.ShowDate is DateTime played &&
                            (currentGameDate is null || played.Date <= currentGameDate.Value.Date))
             .OrderByDescending(show => show.ShowDate)
             .ThenByDescending(show => show.ShowHistoryUid)
             .ToArray();

    private static bool Has(Row? row, string key) => row is not null && row.ContainsKey(key);
    private static object? Value(Row? row, string key) => row is not null && row.TryGetValue(key, out var value) ? value : null;
    private static string Text(Row? row, string key) => Convert.ToString(Value(row, key), CultureInfo.InvariantCulture)?.Trim() ?? "";
    private static int? Int(Row? row, string key) => int.TryParse(Text(row, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : null;
    private static double? Number(Row? row, string key) => double.TryParse(Text(row, key), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : null;
    private static DateTime? Date(Row? row, string key) => Value(row, key) is DateTime value && value.Year > 1900 ? value : null;
    private static bool Bool(Row? row, string key) => Value(row, key) is true || Int(row, key) is 1 or -1;
}
