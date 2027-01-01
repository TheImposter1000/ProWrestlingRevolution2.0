using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Awards;
using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.Decisions;
using PWR.Services;
using PWR.Simulation;
using C = PWR.Services.InsiderAwardCategory;
using R = PWR.Gameplay.Awards.AwardPerformanceRole;

namespace PWR.Tests;

[TestClass]
public sealed class AnnualAwardRulesTests
{
    private static readonly DateOnly Start = new(2010, 1, 1);
    private static readonly AwardPeriod Period = AwardPeriod.ForYear(Start, 2010);
    private static AwardWorker Worker(int id, int year = 1980, int gender = 1) => new(id, $"Worker {id}", gender, new(year, 12, 31));
    private static AwardShow Show(int id, int? company = 1, decimal? rating = 80, DateOnly? date = null)
        => new(id, company, company is null, date ?? Start.AddDays(id), $"Show {id}", $"Company {company}", id + 1000, rating);
    private static AwardPerformance Perf(int id, decimal? rating, R role = R.Wrestler, int? side = 1)
        => new(id, $"Original {id}", role, rating, side);
    private static AwardMatch Match(int id, int show, decimal? rating, CompanySize? size, params AwardPerformance[] performances)
        => new(id, show, 7, $"Match {id}", rating, size, performances);
    private static AwardEvidence Evidence(AwardWorker[]? workers = null, AwardShow[]? shows = null,
        AwardMatch[]? matches = null, AwardAngle[]? angles = null, AwardTeamTenure[]? teams = null,
        AwardPopularityWindow[]? popularity = null, AwardCompany[]? companies = null, IReadOnlySet<C>? coverage = null)
        => new(workers ?? [], companies ?? [new(1, "Company 1"), new(2, "Company 2")], shows ?? [], matches ?? [],
            angles ?? [], teams ?? [], popularity ?? [], coverage ?? AnnualAwardRules.WorldwideCategories.ToHashSet());
    private static AwardRanking Rank(C category, AwardEvidence evidence, int? company = null)
        => AnnualAwardRules.Rank(category, Period, company, evidence, AnnualAwardRules.StableUidTieOrder);
    private static IReadOnlyDictionary<C, AwardPresentation> Config(string name = "Superstar")
        => new Dictionary<C, AwardPresentation> { [C.MaleWrestler] = new(name, "trophy.png") };

    [TestMethod]
    public void ExistingCategoriesAndPhysicalAwardFieldsArePreserved()
    {
        Assert.AreEqual(22, AnnualAwardRules.WorldwideCategories.Count);
        Assert.AreEqual(18, AnnualAwardRules.CompanyCategories.Count);
        CollectionAssert.AreEquivalent(new[] { C.MaleIndependentWrestler, C.FemaleIndependentWrestler, C.Company, C.MostImprovedCompany },
            AnnualAwardRules.WorldwideCategories.Except(AnnualAwardRules.CompanyCategories).ToArray());
        var worldwide = AnnualAwardRules.WorldwideCategories.SelectMany(c => AwardHistoryMappings.ExistingFields(c, false)).ToArray();
        var company = AnnualAwardRules.CompanyCategories.SelectMany(c => AwardHistoryMappings.ExistingFields(c, true)).ToArray();
        Assert.AreEqual(39, worldwide.Length);
        Assert.AreEqual(33, company.Length);
        Assert.AreEqual(worldwide.Length, worldwide.Distinct().Count());
        Assert.AreEqual(company.Length, company.Distinct().Count());
        CollectionAssert.Contains(worldwide, "MatchOfTheYearCompetitor6");
        CollectionAssert.Contains(company, "MatchOfTheYearTeam6");
        Assert.ThrowsExactly<ArgumentException>(() => AwardHistoryMappings.ExistingFields(C.Company, true));
    }

    [TestMethod]
    public void RolloverUsesActualCalendarAndPartialFirstYear()
    {
        var start = new DateOnly(2010, 7, 1);
        Assert.AreEqual(new AwardPeriod(start, new(2010, 12, 31)),
            AwardPeriod.AtRollover(new(new(2010, 12, 31), start, GamePhase.PM), new(new(2011, 1, 1), start, GamePhase.AM)));
        Assert.AreEqual(new AwardPeriod(new(2011, 1, 1), new(2011, 12, 31)), AwardPeriod.ForYear(start, 2011));
        Assert.IsNull(AwardPeriod.AtRollover(new(new(2010, 7, 1), start, GamePhase.PM), new(new(2010, 7, 2), start, GamePhase.AM)));
        Assert.ThrowsExactly<ArgumentException>(() => AwardPeriod.AtRollover(new(new(2010, 12, 31), start, GamePhase.AM), new(new(2011, 1, 1), start, GamePhase.AM)));
        var evidence = Evidence([Worker(1)], [Show(1, date: start.AddDays(-1)), Show(2, date: start)], 
            Enumerable.Range(1, 10).Select(i => Match(i, i == 1 ? 1 : 2, 100, CompanySize.Local, Perf(1, 90))).ToArray());
        Assert.AreEqual(0, AnnualAwardRules.Rank(C.MaleWrestler, AwardPeriod.ForYear(start, 2010), null, evidence).Candidates.Count);
    }

    [TestMethod]
    public void WrestlerAveragesAgeGenderAndCompanyScopeUseActualMatches()
    {
        var workers = new[] {Worker(1, 1986), Worker(2, 1985), Worker(3, 1970), Worker(4, 1971), Worker(5, 1988, 5), Worker(6), Worker(7)};
        var shows = Enumerable.Range(1, 11).Select(i => Show(i, i == 11 ? 2 : 1)).ToArray();
        var matches = shows.Select(s => Match(s.Uid, s.Uid, 99, CompanySize.Global,
            new[] { Perf(1, 82.46m), Perf(2, 80), Perf(3, 78), Perf(4, 79), Perf(5, 91), Perf(6, 82.46m), Perf(7, 100) }
            .Where(p => p.WorkerUid != 6 || s.Uid <= 10).Where(p => p.WorkerUid != 7 || s.Uid <= 9).ToArray())).ToArray();
        var e = Evidence(workers, shows, matches);
        var ranked = Rank(C.MaleWrestler, e).Candidates;
        CollectionAssert.AreEqual(new[] {1, 6, 2, 4, 3}, ranked.Select(n => n.Subject.Uid).ToArray());
        Assert.AreEqual(82.46m, ranked[0].Score);
        Assert.AreEqual(11, ranked[0].QualifyingCount);
        Assert.AreEqual("Original 1", ranked[0].Subject.Name);
        Assert.AreEqual(1, Rank(C.MaleYoungWrestler, e).Candidates.Single().Subject.Uid);
        Assert.AreEqual(3, Rank(C.MaleVeteranWrestler, e).Candidates.Single().Subject.Uid);
        Assert.AreEqual(5, Rank(C.FemaleYoungWrestler, e).Candidates.Single().Subject.Uid);
        Assert.AreEqual(0, Rank(C.MaleWrestler, e, 2).Candidates.Count);
        Assert.AreEqual(10, Rank(C.MaleWrestler, e, 1).Candidates.First().QualifyingCount);
    }

    [TestMethod]
    public void TeamRequiresActualRecognizedSameSidePairAndPreservesDisbandedIdentity()
    {
        var shows = Enumerable.Range(1, 12).Select(i => Show(i)).ToArray();
        var matches = shows.Select(s => Match(s.Uid, s.Uid, 99, CompanySize.National,
            Perf(1, 82), Perf(2, 78, side: s.Uid <= 10 ? 1 : 2), Perf(3, 98))).ToArray();
        var e = Evidence([Worker(1), Worker(2), Worker(3)], shows, matches, teams:
            [new(42, "Disbanded Team", 1, 2, Start, Start.AddDays(11)), new(50, "Different Pair", 1, 3, Start.AddDays(5), null)]);
        var winner = Rank(C.MaleTagTeam, e).Candidates.Single();
        Assert.AreEqual(42, winner.Subject.Uid);
        Assert.AreEqual("Disbanded Team", winner.Subject.Name);
        Assert.AreEqual(80m, winner.Score);
        Assert.AreEqual(10, winner.QualifyingCount);
        CollectionAssert.AreEqual(new[] {1, 2}, winner.Subject.Participants!.Select(p => p.WorkerUid).ToArray());
    }

    [TestMethod]
    public void IndependentUsesHistoricalSizeAndExcludesLargeCompanyPerformances()
    {
        var sizes = new CompanySize?[] {CompanySize.Local, CompanySize.Territorial, CompanySize.Regional, CompanySize.National,
            CompanySize.Continental, CompanySize.International, CompanySize.Global, null};
        var shows = Enumerable.Range(1, 17).Select(i => Show(i, i >= 16 ? null : 1)).ToArray();
        var matches = shows.Select(s => Match(s.Uid, s.Uid, 100, s.Uid >= 16 ? null : sizes[(s.Uid - 1) % 8],
            Perf(1, s.Uid >= 16 || (s.Uid - 1) % 8 <= 2 ? 60m : 100m))).ToArray();
        // Six small-company matches plus two indie shows is below threshold.
        Assert.AreEqual(0, Rank(C.MaleIndependentWrestler, Evidence([Worker(1)], shows, matches)).Candidates.Count);
        var extraShows = new[] {Show(18, null), Show(19, 1)};
        var extraMatches = new[] {Match(18, 18, 100, null, Perf(1, 60)), Match(19, 19, 100, CompanySize.Regional, Perf(1, 60))};
        var e = Evidence([Worker(1)], shows.Concat(extraShows).ToArray(), matches.Concat(extraMatches).ToArray());
        var winner = Rank(C.MaleIndependentWrestler, e).Candidates.Single();
        Assert.AreEqual(10, winner.QualifyingCount);
        Assert.AreEqual(60m, winner.Score);
        Assert.ThrowsExactly<ArgumentException>(() => Rank(C.MaleIndependentWrestler, e, 1));
    }

    [TestMethod]
    public void StaffUseRecordedRolesAndManagerAnglesWithoutRelaxingMatchThreshold()
    {
        var shows = Enumerable.Range(1, 10).Select(i => Show(i)).ToArray();
        var matches = shows.Select(s => Match(s.Uid, s.Uid, 100, CompanySize.Local,
            new[] {Perf(1, 60, R.Manager), Perf(2, 99, R.Manager), Perf(3, 80, R.PlayByPlay), Perf(3, 70, R.ColourCommentator), Perf(4, 85, R.Referee)}
            .Where(p => p.WorkerUid != 2 || s.Uid < 10).ToArray())).ToArray();
        var e = Evidence([Worker(1), Worker(2), Worker(3), Worker(4)], shows, matches,
            [new(1, 1, [Perf(1, 96, R.Manager), Perf(2, 100, R.Manager)]), new(2, 1, [Perf(1, 100, R.Wrestler)])]);
        Assert.AreEqual(696m / 11, Rank(C.MaleManager, e).Candidates.Single().Score);
        Assert.AreEqual(80m, Rank(C.MalePlayByPlay, e).Candidates.Single().Score);
        Assert.AreEqual(70m, Rank(C.MaleColourCommentator, e).Candidates.Single().Score);
        Assert.AreEqual(85m, Rank(C.MaleReferee, e).Candidates.Single().Score);
    }

    [TestMethod]
    public void MatchAndCardUseFinalRatingsWithApprovedSecondaryScores()
    {
        var shows = new[] {Show(1, 1, 90), Show(2, null, 90)};
        var e = Evidence([Worker(1), Worker(2)], shows,
            [Match(1, 1, 95, CompanySize.Global, Perf(1, 70), Perf(2, 80), Perf(9, 100, R.Referee)),
             Match(2, 2, 95, null, Perf(1, 84), Perf(2, 86)),
             Match(3, 1, 70, CompanySize.Global, Perf(1, 100))]);
        var match = Rank(C.Match, e).Candidates.First();
        Assert.AreEqual(2, match.Subject.Uid);
        Assert.AreEqual(95m, match.Score);
        Assert.AreEqual(85m, match.SecondaryScore!.Value);
        Assert.AreEqual(2, match.Subject.Participants!.Count);
        Assert.AreEqual(2, Rank(C.Card, e).Candidates.First().Subject.Uid);
        Assert.AreEqual(1, Rank(C.Match, e, 1).Candidates.First().Subject.Uid);
        Assert.AreEqual("Show 2", match.Subject.ShowName);
        Assert.AreEqual(2, match.Subject.ShowHistoryUid!.Value);
    }

    [TestMethod]
    public void CompanyAverageAndNetGrowthAreIndependentWithExact72RegionBaselines()
    {
        var shows = Enumerable.Range(1, 29).Select(i => Show(i, i <= 10 ? 1 : i <= 20 ? 2 : 3, i <= 10 ? 90 : 80)).ToArray();
        var beginning = Enumerable.Range(1, 72).ToDictionary(i => i, _ => 20m);
        var closing = beginning.ToDictionary(p => p.Key, p => p.Value);
        closing[1] = 68.5m; closing[2] = 17.5m;
        var snap = AwardPopularityBaselineRules.Capture(1, Period.Start, beginning);
        var end = AwardPopularityBaselineRules.Capture(1, Period.End, closing);
        beginning[1] = 99;
        var window = AwardPopularityBaselineRules.Window(Period, snap, end);
        var e = Evidence(shows: shows, popularity: [window], companies: [new(1, "One"), new(2, "Two"), new(3, "Three")]);
        Assert.AreEqual(90m, Rank(C.Company, e).Candidates.First().Score);
        Assert.AreEqual(2, Rank(C.Company, e).Candidates.Count);
        var growth = Rank(C.MostImprovedCompany, e);
        Assert.AreEqual(46m, growth.Candidates.Single().Score);
        Assert.IsTrue(growth.Diagnostics.Any(n => n.Contains("Company 2")));
        Assert.ThrowsExactly<ArgumentException>(() => AwardPopularityBaselineRules.Window(Period, snap with { Date = Start.AddDays(1) }, end));
        Assert.ThrowsExactly<ArgumentException>(() => AwardPopularityBaselineRules.Capture(1, Period.Start, new Dictionary<int, decimal>()));
        Assert.AreEqual(0, Rank(C.MostImprovedCompany, e with { Popularity = [window with { Closing = window.Beginning }] }).Candidates.Count);
    }

    [TestMethod]
    public void IncompleteEvidenceAndResidualTiesAreNotInvented()
    {
        var e = Evidence(shows: [Show(1), Show(2)], coverage: new HashSet<C> {C.Card});
        Assert.IsFalse(Rank(C.MaleWrestler, e).EvidenceComplete);
        Assert.ThrowsExactly<InvalidOperationException>(() => AnnualAwardRules.Rank(C.Card, Period, null, e));
        Assert.AreEqual(1, Rank(C.Card, e).Candidates.First().Subject.Uid);
        Assert.ThrowsExactly<InvalidOperationException>(() => AnnualAwardWorkflow.Plan(Period, e, [], new HashSet<int>(),
            new HashSet<AwardEditionKey>(), [], AnnualAwardRules.StableUidTieOrder));
    }

    [TestMethod]
    public void InvestmentCostsCancellationFundsAndPermanentConfiguration()
    {
        CollectionAssert.AreEqual(new[] {5000m,12500m,25000m,50000m,100000m,175000m,250000m},
            Enum.GetValues<CompanySize>().Select(CompanyAwardInvestmentRules.Cost).ToArray());
        Assert.IsFalse(CompanyAwardInvestmentRules.HistoryAccessible(null));
        Assert.IsNull(CompanyAwardInvestmentRules.Purchase(1, CompanySize.Regional, 50000m, null, Start, Config(), false));
        Assert.ThrowsExactly<InvalidOperationException>(() => CompanyAwardInvestmentRules.Purchase(1, CompanySize.Regional, 24999m, null, Start, Config(), true));
        var purchase = CompanyAwardInvestmentRules.Purchase(1, CompanySize.Regional, 50000m, null, Start.AddMonths(9), Config(), true)!;
        Assert.AreEqual(25000m, purchase.FundsAfter);
        Assert.AreEqual(25000m, purchase.Fee);
        Assert.AreEqual(2010, purchase.Program.InauguralYear);
        Assert.IsTrue(CompanyAwardInvestmentRules.HistoryAccessible(purchase.Program));
        Assert.IsFalse(CompanyAwardInvestmentRules.CanPurchase(1, CompanySize.Global, 999999m, purchase.Program));
        var updated = CompanyAwardInvestmentRules.Configure(purchase.Program, Config("New name"));
        Assert.AreEqual(purchase.Program.Activated, updated.Activated);
        Assert.AreEqual("Superstar", CompanyAwardInvestmentRules.Presentation(purchase.Program, C.MaleWrestler).Name);
        Assert.AreEqual("New name", CompanyAwardInvestmentRules.Presentation(updated, C.MaleWrestler).Name);
        Assert.AreEqual(InsiderAwardNews.Name(C.Card), CompanyAwardInvestmentRules.Presentation(updated, C.Card).Name);
    }

    [TestMethod]
    public void AnnualWorkflowFreezesFiveNomineesAndRequiresWholeAuthorizedDecision()
    {
        var shows = Enumerable.Range(1, 20).Select(i => Show(i, i <= 10 ? 1 : 2, 80 + i)).ToArray();
        var matches = shows.Select(s => Match(s.Uid, s.Uid, 60 + s.Uid, CompanySize.Regional,
            Enumerable.Range(1, 6).Select(id => Perf(id, 95 - id)).ToArray())).ToArray();
        var e = Evidence(Enumerable.Range(1, 6).Select(i => Worker(i)).ToArray(), shows, matches);
        var active = CompanyAwardInvestmentRules.Restore(1, Start.AddMonths(9), Config());
        var ai = CompanyAwardInvestmentRules.Restore(2, Start, Config());
        var later = CompanyAwardInvestmentRules.Restore(3, Start.AddYears(1), Config());
        var empty = CompanyAwardInvestmentRules.Restore(4, Start, Config());
        var player = new DecisionPlayerScope(12, new HashSet<int> { 1, 4 });
        var batch = AnnualAwardWorkflow.Plan(Period, e, [active, ai, later, empty], player.ControlledCompanyUIDs,
            new HashSet<AwardEditionKey>(), [], AnnualAwardRules.StableUidTieOrder);
        Assert.AreEqual(3, batch.Finalized.Count);
        Assert.AreEqual(22, batch.Finalized.Single(x => x.Key.CompanyUid is null).Outcomes.Count);
        Assert.AreEqual(1, batch.Finalized.Single(x => x.Key.CompanyUid == 2).Outcomes.Single(o => o.Category == C.MaleWrestler).Winner!.Subject.Uid);
        Assert.IsTrue(batch.Finalized.Single(x => x.Key.CompanyUid == 4).Outcomes.All(o => o.NoWinner));
        Assert.IsFalse(batch.Finalized.Any(x => x.Key.CompanyUid == 3));
        var pending = batch.Pending.Single();
        Assert.AreEqual(18, pending.Categories.Count);
        var nominees = pending.Categories.Single(c => c.Category == C.MaleWrestler).Nominees;
        CollectionAssert.AreEqual(new[] {1, 2, 3, 4, 5}, nominees.Select(n => n.Subject.Uid).ToArray());
        Assert.IsFalse(DecisionRules.CanAdvance(player, [AnnualAwardWorkflow.Decision(pending)], true));
        var selected = pending.Categories.Where(c => c.Nominees.Count > 0).ToDictionary(c => c.Category, c => c.Nominees.Last().Subject.Key);
        var already = batch.Finalized.Select(x => x.Key).ToHashSet();
        Assert.ThrowsExactly<InvalidOperationException>(() => AnnualAwardWorkflow.Confirm(pending, player, SavedPlayerRole.Owner, new Dictionary<C, string>(), already));
        Assert.ThrowsExactly<InvalidOperationException>(() => AnnualAwardWorkflow.Confirm(pending, player, SavedPlayerRole.Unemployed, selected, already));
        Assert.ThrowsExactly<InvalidOperationException>(() => AnnualAwardWorkflow.Confirm(pending, new(12, new HashSet<int> {2}), SavedPlayerRole.Owner, selected, already));
        var invalid = selected.ToDictionary(p => p.Key, p => p.Value);
        invalid[C.MaleWrestler] = "worker:6";
        Assert.ThrowsExactly<InvalidOperationException>(() => AnnualAwardWorkflow.Confirm(pending, player, SavedPlayerRole.Owner, invalid, already));
        var revised = CompanyAwardInvestmentRules.Configure(active, Config("Changed"));
        var retry = AnnualAwardWorkflow.Plan(Period, Evidence(coverage: new HashSet<C>()), [revised, ai, later, empty], player.ControlledCompanyUIDs,
            already, [pending]);
        Assert.AreEqual(0, retry.Finalized.Count);
        Assert.AreEqual(0, retry.Pending.Count);
        var completion = AnnualAwardWorkflow.Confirm(pending, player, SavedPlayerRole.HeadBooker, selected, already);
        Assert.AreEqual(18, completion.Edition.Outcomes.Count);
        var outcome = completion.Edition.Outcomes.Single(o => o.Category == C.MaleWrestler);
        Assert.AreEqual(5, outcome.Winner!.Subject.Uid);
        Assert.AreEqual("Superstar", outcome.Presentation.Name);
        Assert.AreEqual("trophy.png", outcome.Presentation.Appearance);
        Assert.IsTrue(completion.Edition.Outcomes.Single(o => o.Category == C.FemaleWrestler).NoWinner);
        Assert.AreEqual(AnnualAwardWorkflow.DecisionKey(pending.Key), completion.Decision);
        already.Add(completion.Edition.Key);
        Assert.ThrowsExactly<InvalidOperationException>(() => AnnualAwardWorkflow.Confirm(pending, player, SavedPlayerRole.Owner, selected, already));
        Assert.IsTrue(DecisionRules.CanAdvance(player, [], true));
        var news = AnnualAwardWorkflow.ToInsiderEdition(batch.Finalized.Single(x => x.Key.CompanyUid is null));
        Assert.AreEqual(2010, news.Year);
        Assert.IsTrue(news.Awards.Any(a => a.Category == C.MaleWrestler));
        Assert.IsFalse(news.Awards.Any(a => a.Category == C.FemaleWrestler));
    }
}
