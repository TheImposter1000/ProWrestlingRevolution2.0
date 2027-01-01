using System.Collections.ObjectModel;
using System.Globalization;
using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.Decisions;
using PWR.Services;
using Category = PWR.Services.InsiderAwardCategory;

namespace PWR.Gameplay.Awards;

public sealed record AwardPresentation(string Name, string? Appearance);
public sealed record CompanyAwardProgram(int CompanyUid, DateOnly Activated,
    IReadOnlyDictionary<Category, AwardPresentation> Configuration)
{
    public int InauguralYear => Activated.Year;
}
public sealed record AwardPurchasePlan(CompanyAwardProgram Program, decimal Fee, decimal FundsAfter);

public static class CompanyAwardInvestmentRules
{
    // TODO(PWR-EYA-04): bind to actual investment/finance transactions and current operational company size;
    // AI purchase policy must come from existing investment logic, not an invented probability.
    public static decimal Cost(CompanySize size) => size switch
    {
        CompanySize.Local => 5_000m, CompanySize.Territorial => 12_500m, CompanySize.Regional => 25_000m,
        CompanySize.National => 50_000m, CompanySize.Continental => 100_000m, CompanySize.International => 175_000m,
        CompanySize.Global => 250_000m, _ => throw new ArgumentOutOfRangeException(nameof(size))
    };
    public static bool CanPurchase(int companyUid, CompanySize size, decimal funds, CompanyAwardProgram? existing) =>
        companyUid > 0 && existing is null && funds >= Cost(size);
    private static IReadOnlyDictionary<Category, AwardPresentation> CopyConfiguration(
        IReadOnlyDictionary<Category, AwardPresentation> configuration)
    {
        if (configuration.Keys.Any(c => !AnnualAwardRules.CompanyCategories.Contains(c)))
            throw new ArgumentException("Only the existing 18 Company Award categories may be customized.");
        return new ReadOnlyDictionary<Category, AwardPresentation>(configuration.ToDictionary(k => k.Key, k =>
        {
            var p = k.Value;
            if (p is null) throw new ArgumentException("Use a valid award presentation.");
            return new AwardPresentation(p.Name?.Trim() ?? "", string.IsNullOrWhiteSpace(p.Appearance) ? null : p.Appearance);
        }));
    }

    public static AwardPresentation Presentation(CompanyAwardProgram? program, Category category)
    {
        if (program is not null && !AnnualAwardRules.CompanyCategories.Contains(category))
            throw new ArgumentException("Not a Company Award category.");
        string standard = InsiderAwardNews.Name(category);
        if (program is null || !program.Configuration.TryGetValue(category, out var custom)) return new(standard, null);
        return new(string.IsNullOrWhiteSpace(custom.Name) ? standard : custom.Name, custom.Appearance);
    }

    // This is an atomic transaction plan, not a write. A cancelled purchase returns no effect.
    // Call with the current authoritative size, funds, and existing program from the same transaction.
    public static AwardPurchasePlan? Purchase(int companyUid, CompanySize size, decimal funds,
        CompanyAwardProgram? existing, DateOnly date, IReadOnlyDictionary<Category, AwardPresentation> configuration,
        bool confirmed)
    {
        if (!confirmed) return null;
        if (!CanPurchase(companyUid, size, funds, existing))
            throw new InvalidOperationException("Award program already established, invalid company, or insufficient funds.");
        var config = CopyConfiguration(configuration);
        decimal fee = Cost(size);
        return new(new(companyUid, date, config), fee, funds - fee);
    }

    // Explicit starting activation can be restored without purchasing or charging a fee.
    public static CompanyAwardProgram Restore(int companyUid, DateOnly activation,
        IReadOnlyDictionary<Category, AwardPresentation> configuration)
    {
        if (companyUid <= 0) throw new ArgumentOutOfRangeException(nameof(companyUid));
        return new(companyUid, activation, CopyConfiguration(configuration));
    }

    public static CompanyAwardProgram Configure(CompanyAwardProgram program, IReadOnlyDictionary<Category, AwardPresentation> configuration) =>
        Restore(program.CompanyUid, program.Activated, configuration);
    public static bool HistoryAccessible(CompanyAwardProgram? program) => program is not null;
    public const string LockedMessage = "Access Denied";
}

public readonly record struct AwardEditionKey(int Year, int? CompanyUid);
public sealed record AwardOutcome(Category Category, AwardPresentation Presentation, AwardNominee? Winner)
{
    public bool NoWinner => Winner is null;
}
public sealed record FinalizedAwardEdition(AwardEditionKey Key, IReadOnlyList<AwardOutcome> Outcomes);
public sealed record FrozenAwardCategory(Category Category, AwardPresentation Presentation, IReadOnlyList<AwardNominee> Nominees);
public sealed record PendingCompanyAwards(AwardEditionKey Key, IReadOnlyList<FrozenAwardCategory> Categories)
{
    public bool RequiresSelection => Categories.Any(c => c.Nominees.Count > 0);
}
public sealed record AnnualAwardBatch(
    AwardPeriod Period, IReadOnlyList<FinalizedAwardEdition> Finalized,
    IReadOnlyList<PendingCompanyAwards> Pending, IReadOnlyList<string> Diagnostics);

public sealed record CompanyAwardCompletion(DecisionSourceKey Decision, FinalizedAwardEdition Edition);

public static class AnnualAwardWorkflow
{
    // TODO(PWR-EYA-01): source-owned durable history/decision identities and isolated save persistence.
    // TODO(PWR-EYA-03): archive actual performances, roles, historical company sizes, team membership and popularity windows.
    // TODO(PWR-EYA-05): bind actual advancement boundary, source decision navigation, news/mail and UI.
    public static DecisionSourceKey DecisionKey(AwardEditionKey key)
    {
        if (key.CompanyUid is not > 0 || key.Year < 1) throw new ArgumentException("A Company Awards decision requires a company and year.");
        return new("CompanyAwards", $"{key.CompanyUid.Value.ToString(CultureInfo.InvariantCulture)}:{key.Year.ToString(CultureInfo.InvariantCulture)}");
    }

    public static DecisionCandidate Decision(PendingCompanyAwards pending)
    {
        ValidatePending(pending);
        return new(DecisionKey(pending.Key), null, pending.Key.CompanyUid, DecisionWorkflow.Exceptional,
            true, true, pending.RequiresSelection, $"Annual Company Awards ({pending.Key.Year})",
            "Select the winners of each eligible Company Award before continuing.",
            "Select Award Winners");
    }

    private static AwardNominee Freeze(AwardNominee nominee)
    {
        var subject = nominee.Subject with
        {
            Participants = nominee.Subject.Participants is null ? null : Array.AsReadOnly(nominee.Subject.Participants.ToArray())
        };
        return nominee with { Subject = subject };
    }
    private static FrozenAwardCategory FreezeCategory(Category category, AwardPresentation presentation, AwardRanking ranking)
    {
        if (!ranking.EvidenceComplete)
            throw new InvalidOperationException($"Cannot finalize {category} from unverified historical evidence.");
        return new(category, presentation, Array.AsReadOnly(ranking.Candidates.Take(5).Select(Freeze).ToArray()));
    }

    private static void ValidatePending(PendingCompanyAwards pending)
    {
        _ = DecisionKey(pending.Key);
        if (pending.Categories.Count != AnnualAwardRules.CompanyCategories.Count ||
            !pending.Categories.Select(c => c.Category).ToHashSet().SetEquals(AnnualAwardRules.CompanyCategories) ||
            pending.Categories.Any(c => c.Nominees.Count > 5 ||
                c.Nominees.Select(n => n.Subject.Key).Distinct(StringComparer.Ordinal).Count() != c.Nominees.Count))
            throw new InvalidOperationException("Invalid frozen nomination pool.");
    }

    private static FinalizedAwardEdition Auto(AwardEditionKey key, IEnumerable<FrozenAwardCategory> categories) =>
        new(key, Array.AsReadOnly(categories.Select(c => new AwardOutcome(c.Category, c.Presentation, c.Nominees.FirstOrDefault())).ToArray()));

    // Called at the approved calendar boundary. The source passes immutable existing
    // edition keys (including canonical starting rows) and already-frozen decisions;
    // retry never recreates them. Persist the whole returned plan atomically before
    // entering the January 1 AM management phase; caller supplies real evidence.
    public static AnnualAwardBatch Plan(AwardPeriod period, AwardEvidence evidence,
        IEnumerable<CompanyAwardProgram> programs, IReadOnlySet<int> playerControlledCompanies,
        IReadOnlySet<AwardEditionKey> existingFinalized, IReadOnlyList<PendingCompanyAwards> existingPending,
        AwardTieResolver? unresolvedTie = null)
    {
        var completed = new List<FinalizedAwardEdition>();
        var pending = new List<PendingCompanyAwards>();
        var notes = new List<string>();
        var pendingKeys = existingPending.Select(p => p.Key).ToHashSet();
        if (pendingKeys.Count != existingPending.Count || pendingKeys.Overlaps(existingFinalized))
            throw new InvalidOperationException("Reconcile conflicting annual decision and history records before processing.");
        foreach (var p in existingPending) ValidatePending(p);

        FrozenAwardCategory Evaluate(Category c, int? company, CompanyAwardProgram? program)
        {
            var rank = AnnualAwardRules.Rank(c, period, company, evidence, unresolvedTie);
            notes.AddRange(rank.Diagnostics);
            return FreezeCategory(c, CompanyAwardInvestmentRules.Presentation(program, c), rank);
        }

        var worldKey = new AwardEditionKey(period.Year, null);
        if (!existingFinalized.Contains(worldKey))
            completed.Add(Auto(worldKey, AnnualAwardRules.WorldwideCategories.Select(c => Evaluate(c, null, null))));

        // Activation is per company, not player. A company that invests at any time in
        // the assessed year receives the entire eligible year, not only post-purchase results.
        foreach (var program in programs.GroupBy(p => p.CompanyUid).Select(g => g.Single()).OrderBy(p => p.CompanyUid))
        {
            if (program.CompanyUid <= 0 || program.Configuration.Keys.Any(c => !AnnualAwardRules.CompanyCategories.Contains(c)))
                throw new InvalidOperationException("Invalid company awards program.");
            var key = new AwardEditionKey(period.Year, program.CompanyUid);
            if (program.InauguralYear > period.Year || existingFinalized.Contains(key) || pendingKeys.Contains(key)) continue;
            var frozen = new PendingCompanyAwards(key, Array.AsReadOnly(AnnualAwardRules.CompanyCategories
                .Select(c => Evaluate(c, program.CompanyUid, program)).ToArray()));
            ValidatePending(frozen);
            // AI picks first, or resolves No Winner. No unnecessary empty player decision.
            if (!playerControlledCompanies.Contains(program.CompanyUid) || !frozen.RequiresSelection)
                completed.Add(Auto(key, frozen.Categories));
            else pending.Add(frozen);
        }
        return new(period, Array.AsReadOnly(completed.ToArray()), Array.AsReadOnly(pending.ToArray()),
            Array.AsReadOnly(notes.Distinct().ToArray()));
    }

    // No live mutations: this validates the complete decision against the frozen pool,
    // then returns the history edition and the existing source decision key. Persistence
    // must commit BOTH in one transaction and leave the original pending on failure.
    public static CompanyAwardCompletion Confirm(PendingCompanyAwards pending, DecisionPlayerScope player,
        SavedPlayerRole role, IReadOnlyDictionary<Category, string> selected,
        IReadOnlySet<AwardEditionKey> alreadyFinalized)
    {
        ValidatePending(pending);
        var source = Decision(pending);
        if (role is not (SavedPlayerRole.Owner or SavedPlayerRole.HeadBooker) || !DecisionRules.IsActionable(player, source))
            throw new InvalidOperationException("Only the authorized owner or head booker can resolve this pending decision.");
        if (alreadyFinalized.Contains(pending.Key))
            throw new InvalidOperationException("This awards edition has already been finalized.");
        var required = pending.Categories.Where(c => c.Nominees.Count > 0).ToArray();
        if (selected.Count != required.Length || !selected.Keys.ToHashSet().SetEquals(required.Select(c => c.Category)))
            throw new InvalidOperationException("Select exactly one nominee in every nonempty category.");
        var outcomes = pending.Categories.Select(c =>
        {
            var winner = c.Nominees.Count == 0 ? null : c.Nominees.SingleOrDefault(n => n.Subject.Key == selected[c.Category])
                ?? throw new InvalidOperationException($"The selected winner is not in the frozen nomination pool for {c.Category}.");
            // Empty categories require no selection. History snapshots never refer to current configuration.
            return new AwardOutcome(c.Category, c.Presentation, winner is null ? null : Freeze(winner));
        }).ToArray();
        return new(source.Key, new(pending.Key, Array.AsReadOnly(outcomes)));
    }

    // Project finalized worldwide winners to the existing Insider News/Annual Awards model.
    // No Winner stays in finalized history, not a fictitious news subject.
    public static InsiderAwardEdition ToInsiderEdition(FinalizedAwardEdition edition)
    {
        if (edition.Key.CompanyUid.HasValue) throw new ArgumentException("Company Awards are not Worldwide news editions.");
        return new(edition.Key.Year, Array.AsReadOnly(edition.Outcomes.Where(o => o.Winner is not null)
            .Select(o => new InsiderAwardResult(o.Category, o.Winner!.Subject.Key, o.Winner.Subject.Name)
                { CompanyUid = o.Winner.Subject.CompanyUid }).ToArray()));
    }
}
