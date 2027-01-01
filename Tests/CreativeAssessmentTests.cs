using System.Data;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Creative;
using PWR.Services;
using PWR.ViewModels;

namespace PWR.Tests;

[TestClass]
public sealed class CreativeAssessmentTests
{
    private static readonly CreativeContext Company = new("DNA", true, 50m);
    private static CreativeCandidate Worker(int uid = 1, int? age = 29, int? push = 5,
        decimal? popularity = 40m, decimal? momentum = 51m, bool free = false, bool wrestler = true,
        bool promo = true, bool willing = true, int alignment = 1, int gender = 1)
    {
        var skills = CreativeAssessmentRules.PrimarySkills.ToDictionary(x => x, _ => 10m);
        skills["Technical"] = 90m; skills["Psychology"] = 80m;
        skills["StarQuality"] = 70m; skills["Charisma"] = 60m;
        skills["Microphone"] = 50m; skills["Selling"] = 40m;
        skills["Basics"] = 30m; skills["Consistency"] = 20m;
        return new(uid, $"Worker {uid}", "", age, gender, 3, wrestler, promo, free, willing, push,
            alignment, popularity, momentum, skills);
    }

    [TestMethod]
    public void AllApprovedWeightsAndEligibility()
    {
        var w = Worker();
        Assert.AreEqual(58m, CreativeAssessmentRules.Score(CreativeCategory.NextBigThings, w, Company));
        Assert.AreEqual(78m, CreativeAssessmentRules.Score(CreativeCategory.HotProspects, w, Company));
        Assert.AreEqual(55m, CreativeAssessmentRules.Score(CreativeCategory.TalkTheTalk, w, Company));
        Assert.AreEqual(77m, CreativeAssessmentRules.Score(CreativeCategory.ShowStoppers, w, Company));
        Assert.AreEqual(53m, CreativeAssessmentRules.Score(CreativeCategory.RingGenerals, w, Company));
        Assert.AreEqual(51m, CreativeAssessmentRules.Score(CreativeCategory.WhosHot, w, Company));
        Assert.AreEqual(49m, CreativeAssessmentRules.Score(CreativeCategory.WhosNot, w with { Momentum = 49 }, Company));
        Assert.AreEqual(76.5m, CreativeAssessmentRules.Score(CreativeCategory.HiddenGems, w with { FreeAgent = true }, Company));
        Assert.AreEqual(40m, CreativeAssessmentRules.Score(CreativeCategory.FranchisePlayers, w with { Push = 6 }, Company));
        Assert.IsNull(CreativeAssessmentRules.Score(CreativeCategory.FranchisePlayers, w, Company));
        Assert.IsNull(CreativeAssessmentRules.Score(CreativeCategory.NextBigThings, w with { Push = 6 }, Company));
        Assert.IsNotNull(CreativeAssessmentRules.Score(CreativeCategory.NextBigThings, w with { Age = 58 }, Company));
        Assert.IsNotNull(CreativeAssessmentRules.Score(CreativeCategory.HotProspects, w with { Push = 6 }, Company));
        Assert.IsNull(CreativeAssessmentRules.Score(CreativeCategory.HotProspects, w with { Age = 30 }, Company));
        Assert.IsNull(CreativeAssessmentRules.Score(CreativeCategory.HotProspects, w with { Age = null }, Company));
        Assert.IsNotNull(CreativeAssessmentRules.Score(CreativeCategory.TalkTheTalk, w with { Wrestler = false }, Company));
        Assert.IsNull(CreativeAssessmentRules.Score(CreativeCategory.ShowStoppers, w with { Wrestler = false }, Company));
    }

    [TestMethod]
    public void BirthdayCutoffAndEmploymentDates()
    {
        var born = new DateTime(1980, 1, 2);
        Assert.AreEqual(29, CreativeAssessmentRules.Age(born, new(2010, 1, 1)));
        Assert.AreEqual(30, CreativeAssessmentRules.Age(born, new(2010, 1, 2)));
        Assert.IsNull(CreativeAssessmentRules.Age(null, new(2010, 1, 1)));
        var start = new DateTime(2010, 1, 1);
        Assert.AreEqual(true, CreativeAssessmentRules.ActiveContract(1, start, 12, start.AddMonths(11)));
        Assert.AreEqual(false, CreativeAssessmentRules.ActiveContract(1, start, 12, start.AddMonths(12)));
        Assert.AreEqual(true, CreativeAssessmentRules.ActiveContract(2, start, -1, start.AddYears(5)));
        Assert.AreEqual(false, CreativeAssessmentRules.ActiveContract(2, start, -1, start.AddDays(-1)));
        Assert.IsNull(CreativeAssessmentRules.ActiveContract(1, start, 0, start));
    }

    [TestMethod]
    public void RankingTiesAndStableWording()
    {
        var workers = Enumerable.Range(1, 7).Reverse().Select(i => Worker(i, push: 6)).ToArray();
        var a = CreativeAssessmentRules.Assess(CreativeCategory.FranchisePlayers, Company, workers);
        var b = CreativeAssessmentRules.Assess(CreativeCategory.FranchisePlayers, Company, workers.Reverse());
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, a.Select(x => x.Worker.WorkerUid).ToArray());
        CollectionAssert.AreEqual(a.Select(x => x.Report).ToArray(), b.Select(x => x.Report).ToArray());
        Assert.IsTrue(a.All(x => x.Report.Contains("shares the distinction") && x.Report.Contains("leading babyface")));
        var disabled = CreativeAssessmentRules.Assess(CreativeCategory.FranchisePlayers, Company with { AlignmentDivide = false }, workers);
        Assert.IsFalse(disabled.Any(x => x.Report.Contains("babyface") || x.Report.Contains("heel")));
        Assert.AreEqual(1, CreativeAssessmentRules.Assess(CreativeCategory.RingGenerals, Company, new[] { workers[0] }).Count);
        Assert.AreEqual(1, CreativeAssessmentRules.Assess(CreativeCategory.HotProspects, Company, new[] { workers[0] }).Count);
    }

    [TestMethod]
    public void MomentumFiftyExcludedAndColdAscending()
    {
        var workers = new[] { Worker(1, momentum: 49), Worker(2, momentum: 50), Worker(3, momentum: 51), Worker(4, momentum: 2), Worker(5, momentum: 99) };
        CollectionAssert.AreEqual(new[] { 5, 3 }, CreativeAssessmentRules.Assess(CreativeCategory.WhosHot, Company, workers).Select(x => x.Worker.WorkerUid).ToArray());
        CollectionAssert.AreEqual(new[] { 4, 1 }, CreativeAssessmentRules.Assess(CreativeCategory.WhosNot, Company, workers).Select(x => x.Worker.WorkerUid).ToArray());
        Assert.IsNull(CreativeAssessmentRules.Score(CreativeCategory.WhosNot, Worker(momentum: null), Company));
    }

    [TestMethod]
    public void HiddenGemsStrictGateAndRefresh()
    {
        var w = Worker(free: true);
        Assert.IsNotNull(CreativeAssessmentRules.Score(CreativeCategory.HiddenGems, w, Company));
        Assert.IsNull(CreativeAssessmentRules.Score(CreativeCategory.HiddenGems, w with { FreeAgent = false }, Company));
        Assert.IsNull(CreativeAssessmentRules.Score(CreativeCategory.HiddenGems, w with { Willing = false }, Company));
        Assert.IsNull(CreativeAssessmentRules.Score(CreativeCategory.HiddenGems, w with { Popularity = 50 }, Company));
        Assert.IsNull(CreativeAssessmentRules.Score(CreativeCategory.HiddenGems, w with { Popularity = null }, Company));
        Assert.IsNull(CreativeAssessmentRules.Score(CreativeCategory.HiddenGems, w, Company with { Popularity = null }));
        var missing = w with { Skills = new Dictionary<string, decimal>() };
        Assert.IsNull(CreativeAssessmentRules.Score(CreativeCategory.HiddenGems, missing, Company));
        Assert.AreEqual(0, CreativeAssessmentRules.Assess(CreativeCategory.HiddenGems, Company, new[] { w with { FreeAgent = false } }).Count);
    }

    [TestMethod]
    public void ReadAdapterHonorsAreaAndIndependentEmployerMomentum()
    {
        // A table fixture exercises the actual save mapping without ACE or editing any MDB.
        var tables = new Dictionary<string, DataTable>();
        DataTable Make(string name, params string[] columns)
        {
            var t = new DataTable(name);
            foreach (var c in columns) t.Columns.Add(c, typeof(object));
            tables.Add(name, t); return t;
        }
        Make("tblCompany", "FedUID", "Name", "Based_In").Rows.Add(1, "DNA", 16);
        Make("tblCompanyProduct", "FedUID", "FaceHeelDivide").Rows.Add(1, true);
        var popCols = Enumerable.Range(1, 72).Select(x => "Over" + x).ToArray();
        var companyPopularity = Make("tblCompanyPopularity", new[] { "FedUID" }.Concat(popCols).ToArray());
        var workerPopularity = Make("tblWorkerPopularity", new[] { "WorkerUID" }.Concat(popCols).ToArray());
        void Popularity(DataTable table, int id, int local, int other)
        {
            var row = table.NewRow(); row[0] = id;
            for (int i = 1; i <= 72; i++) row[i] = i <= 11 ? local : other;
            table.Rows.Add(row);
        }
        Popularity(companyPopularity, 1, 50, 5);
        var people = Make("tblWorker", "WorkerUID", "Name", "Active", "Wrestler", "USA", "Born", "Gender", "Pronouns");
        var skills = Make("tblWorkerSkills", new[] { "WorkerUID" }.Concat(Worker().Skills.Keys).ToArray());
        for (int i = 1; i <= 5; i++)
        {
            people.Rows.Add(i, "Worker " + i, true, true, true, new DateTime(1980, 1, 2), 1, 1);
            Popularity(workerPopularity, i, 25, 100);
            var row = skills.NewRow(); row[0] = i;
            foreach (var pair in Worker().Skills) row[pair.Key] = pair.Value;
            skills.Rows.Add(row);
        }
        var contracts = Make("tblContract", "UID", "Employee", "Employer", "ContractType", "ContractBegins", "ExpiresIn",
            "Wrestler", "Push", "RosterUsage", "LongTermMomentum", "Momentum", "LastTurn", "GimmickStatus");
        var start = new DateTime(2010, 1, 1);
        contracts.Rows.Add(1, 1, 1, 1, start, 12, true, 6, 0, 51, 7, 1, 1);
        contracts.Rows.Add(2, 1, 2, 2, start, -1, true, 6, 0, 1, 1, 1, 1);
        contracts.Rows.Add(3, 2, 2, 2, start, -1, true, 5, 0, 55, 6, 1, 1);
        contracts.Rows.Add(4, 3, 2, 1, start, 12, true, 5, 0, 55, 6, 1, 1);
        contracts.Rows.Add(5, 4, 2, 1, start, 0, true, 5, 0, 55, 6, 1, 1);
        IReadOnlyList<DataRow> Rows(string n) => tables.TryGetValue(n, out var t) ? t.Rows.Cast<DataRow>().ToArray() : [];
        var (context, candidates) = CreativeSaveReader.Read(1, start, Rows);
        Assert.AreEqual(50m, context.Popularity);
        Assert.AreEqual(25m, candidates.Single(x => x.WorkerUid == 1).Popularity);
        Assert.AreEqual(51m, candidates.Single(x => x.WorkerUid == 1).Momentum);
        CollectionAssert.AreEqual(new[] { 5 }, CreativeAssessmentRules.Assess(CreativeCategory.HiddenGems, context, candidates).Select(x => x.Worker.WorkerUid).ToArray());
        contracts.Rows.Add(6, 5, 2, 2, start, -1, true, 5, 0, 55, 6, 1, 1);
        var (updated, next) = CreativeSaveReader.Read(1, start, Rows);
        Assert.AreEqual(0, CreativeAssessmentRules.Assess(CreativeCategory.HiddenGems, updated, next).Count);
        Assert.AreEqual(6, contracts.Rows.Count);
        Assert.AreEqual(51, contracts.Rows[0]["LongTermMomentum"]);
    }
    [TestMethod]
    public void OwnersHeadBookersAndPlayerAvatarsNeverAppearInAnyCreativeCategory()
    {
        var tables = new Dictionary<string, DataTable>();
        DataTable Make(string name, params string[] cols)
        {
            var table = new DataTable(name);
            foreach (var col in cols) table.Columns.Add(col, typeof(object));
            tables.Add(name, table);
            return table;
        }
        var start = new DateTime(2010, 1, 1);
        var companies = Make("tblCompany", "FedUID", "Name", "Based_In", "CompanyOpens", "CompanyClosed");
        companies.Rows.Add(1, "DNA", 16, start, DBNull.Value);
        companies.Rows.Add(2, "Other company", 16, start, DBNull.Value);
        companies.Rows.Add(3, "Closed company", 16, start.AddYears(-5), start.AddDays(-1));
        var power = Make("tblCompanyPower", "FedUID", "Owner", "HeadBooker");
        power.Rows.Add(1, 1, 2);
        power.Rows.Add(2, 5, 9);
        power.Rows.Add(3, 6, 0);
        // Saved player assignment works even when the worker is not flagged as a custom avatar.
        Make("tblPlayerInfo", "UID", "WorkerUID", "CompanyUID", "Role").Rows.Add(1, 3, 1, 1);
        var people = Make("tblWorker", "WorkerUID", "Name", "Active", "Wrestler", "USA", "Born", "Gender", "Pronouns", "User");
        var contracts = Make("tblContract", "UID", "Employee", "Employer", "ContractType", "ContractBegins", "ExpiresIn",
            "Wrestler", "Push", "RosterUsage", "LongTermMomentum");
        var skillKeys = Worker().Skills.Keys.ToArray();
        var skills = Make("tblWorkerSkills", new[] { "WorkerUID" }.Concat(skillKeys).ToArray());
        var popKeys = Enumerable.Range(1, 72).Select(x => "Over" + x).ToArray();
        var pop = Make("tblWorkerPopularity", new[] { "WorkerUID" }.Concat(popKeys).ToArray());
        var companyPop = Make("tblCompanyPopularity", new[] { "FedUID" }.Concat(popKeys).ToArray());
        companyPop.Rows.Add(new object[] { 1 }.Concat(Enumerable.Repeat<object>(50, 72)).ToArray());

        for (int id = 1; id <= 10; id++)
        {
            people.Rows.Add(id, $"Worker {id}", true, true, true, start.AddYears(-25), 1, 1, id == 4);
            // Give excluded workers strong ratings so their absence cannot be explained by score.
            skills.Rows.Add(new object[] { id }.Concat(Enumerable.Repeat<object>(90, skillKeys.Length)).ToArray());
            pop.Rows.Add(new object[] { id }.Concat(Enumerable.Repeat<object>(25, 72)).ToArray());
            if (id is 1 or 2 or 3 or 4 or 7 or 10)
                contracts.Rows.Add(id, id, 1, 1, start, 12, true, id is 2 or 10 ? 5 : 6, 0, id is 2 or 10 ? 20 : 90);
        }
        IReadOnlyList<DataRow> Rows(string n) => tables.TryGetValue(n, out var t) ? t.Rows.Cast<DataRow>().ToArray() : [];
        var (context, candidates) = CreativeSaveReader.Read(1, start, Rows);
        CollectionAssert.AreEquivalent(new[] { 6, 7, 8, 10 }, candidates.Select(x => x.WorkerUid).ToArray());
        Assert.IsTrue(context.HasCreativeStaff, "The head booker remains staff for report attribution.");
        var meeting = OfficeCreativeService.BuildCreativeMeeting(1, start, Rows);
        var viewModel = new OfficeCreativeViewModel(meeting);
        CollectionAssert.AreEqual(Enum.GetValues<CreativeCategory>(), viewModel.Categories.Select(c => c.Kind).ToArray());
        foreach (var category in Enum.GetValues<CreativeCategory>())
        {
            var results = CreativeAssessmentRules.Assess(category, context, candidates);
            Assert.IsTrue(results.Count > 0, $"The fixture must contain a regular eligible worker for {category}.");
            Assert.IsFalse(results.Any(r => r.Worker.WorkerUid is 1 or 2 or 3 or 4 or 5 or 9),
                $"A management/player identity reached {category}.");
            var selected = viewModel.Categories.Single(c => c.Kind == category);
            viewModel.SelectedCategory = selected;
            CollectionAssert.AreEqual(results.Select(r => r.Worker.WorkerUid).ToArray(),
                selected.Workers.Select(w => w.WorkerUid).ToArray());
            CollectionAssert.AreEqual(results.Select(r => r.Report).ToArray(),
                viewModel.Entries.Select(e => e.Blurb).ToArray());
            Assert.AreEqual(CreativeAssessmentRules.Introduction(category), viewModel.CategoryDescription);
        }
        CollectionAssert.AreEquivalent(new[] { 6, 8 }, CreativeAssessmentRules.Assess(CreativeCategory.HiddenGems, context, candidates)
            .Select(x => x.Worker.WorkerUid).ToArray());
    }

    [TestMethod]
    public void OfficeCreativeMeetingUsesApprovedCategoriesReportsAndEmptyMessages()
    {
        var candidates = new[] { Worker(1, push: 5, momentum: 50), Worker(2, push: 5, momentum: 50) };
        var vm = new OfficeCreativeViewModel(OfficeCreativeService.BuildCreativeMeeting(Company, candidates));
        CollectionAssert.AreEqual(new[] { "FRANCHISE PLAYERS", "NEXT BIG THINGS", "HOT PROSPECTS",
            "TALK THE TALK", "SHOW STOPPERS", "RING GENERALS", "WHO'S HOT", "WHO'S NOT", "HIDDEN GEMS" },
            vm.Categories.Select(c => c.Label).ToArray());
        Assert.AreEqual(CreativeCategory.FranchisePlayers, vm.SelectedCategory!.Kind);
        Assert.AreEqual(0, vm.Entries.Count, "Non-main-eventers must not be presented as franchise players.");
        foreach (var category in vm.Categories)
        {
            vm.SelectedCategory = category;
            var expected = CreativeAssessmentRules.Assess(category.Kind, Company, candidates);
            Assert.AreEqual(expected.Count, vm.Entries.Count);
            CollectionAssert.AreEqual(expected.Select(x => x.Report).ToArray(), vm.Entries.Select(x => x.Blurb).ToArray());
            Assert.AreEqual(CreativeAssessmentRules.Introduction(category.Kind) +
                (expected.Count == 0 ? "\n" + CreativeAssessmentRules.EmptyMessage(category.Kind) : ""),
                vm.CategoryDescription);
            CollectionAssert.AreEqual(Enumerable.Range(1, expected.Count).ToArray(), vm.Entries.Select(x => x.Rank).ToArray());
        }
    }

}
