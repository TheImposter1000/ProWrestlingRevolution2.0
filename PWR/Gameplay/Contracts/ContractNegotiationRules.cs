namespace PWR.Gameplay.Contracts;

public sealed record InterestFactors(decimal Perception = 0, decimal CompanySize = 0,
    decimal WorkerRelationshipPercent = 0, decimal CompanyRelationship = 0,
    decimal WorkerAttributes = 0, decimal Morale = 0, decimal MarketValue = 0,
    decimal Age = 0, decimal Roster = 0, decimal Opportunities = 0);

public sealed record NegotiationTuning(decimal Acceptance = 65, decimal Counteroffer = 40,
    decimal Rejection = 20, decimal FatiguePerUnacceptableOffer = 5, int MinimumDays = 3, int MaximumDays = 7,
    decimal IndieHeroExclusivePenalty = 20);
public enum OfferResponse { Pending, Accepted, Counteroffer, Rejected, Withdrawn }
public sealed record OfferEvaluation(OfferResponse Response, decimal Score, string Feedback);

public static class ContractNegotiationRules
{
    public static decimal Interest(InterestFactors f) => Math.Clamp(
        (50m + Math.Clamp(f.Perception,-15,15) + Math.Clamp(f.CompanySize,-15,15)
        + Math.Clamp(f.CompanyRelationship,-10,10) + f.WorkerAttributes + Math.Clamp(f.Morale,-20,20)
        + Math.Clamp(f.MarketValue,-30,30) + Math.Clamp(f.Age,-10,10)
        + Math.Clamp(f.Roster,-15,15) + Math.Clamp(f.Opportunities,-20,20))
        * (1m + Math.Clamp(f.WorkerRelationshipPercent,-25,25) / 100m), 0m, 100m);

    public static string Classification(decimal score) => Math.Clamp(decimal.Round(score,0,MidpointRounding.AwayFromZero),0,100) switch
    {
        <= 10 => "Is completely uninterested", <= 25 => "Is very uninterested",
        <= 40 => "Is reluctant", <= 60 => "Is open to negotiations",
        <= 75 => "Is interested", <= 90 => "Is very interested", _ => "Is extremely interested"
    };
    public static decimal OfferValue(decimal wage, decimal demand) =>
        demand <= 0 ? 0m : Math.Clamp(30m * (wage / demand - 1m), -30m, 30m);
    public static int ConsiderationDays(Random rng, bool leverage, bool decisive, NegotiationTuning? tuning = null)
    {
        tuning ??= new();
        var days = rng.Next(tuning.MinimumDays, tuning.MaximumDays + 1);
        return Math.Max(1, (int)Math.Round(days * (leverage ? 1.5 : 1) * (decisive ? .5 : 1), MidpointRounding.AwayFromZero));
    }
    public static bool MayApproach(DateOnly date, DateOnly? withdrawalDate) =>
        withdrawalDate is null || date >= withdrawalDate.Value.AddDays(30);

    // Eligibility is provided by the authoritative company/worker/assignment source, before scoring.
    // Provisional numerical tuning; the score is never exposed in the player UI.
    public static OfferEvaluation Evaluate(ContractTerms terms, decimal demand, InterestFactors factors,
        int unacceptableOffers, bool eligible, bool indieHero, decimal? superiorRivalScore = null,
        NegotiationTuning? tuning = null)
    {
        tuning ??= new();
        if (!eligible) return new(OfferResponse.Rejected, 0m, "The agreement is not currently permitted.");
        ContractRules.Validate(terms);
        var attributes = factors.WorkerAttributes - (indieHero && terms.Exclusive ? tuning.IndieHeroExclusivePenalty : 0m);
        var score = Math.Clamp(Interest(factors with { MarketValue = OfferValue(terms.Wage,demand),
            WorkerAttributes = attributes }) - Math.Max(0, unacceptableOffers) * tuning.FatiguePerUnacceptableOffer, 0m, 100m);
        if (score < tuning.Rejection && unacceptableOffers > 0)
            return new(OfferResponse.Withdrawn, score, "The worker has withdrawn from negotiations.");
        if (superiorRivalScore is decimal rival && rival > score && score >= tuning.Acceptance)
            return new(OfferResponse.Counteroffer, score, "The offer is acceptable, but another company has made a better offer.");
        if (score >= tuning.Acceptance)
            return new(OfferResponse.Accepted, score, "The worker accepts the offer.");
        if (score >= tuning.Counteroffer)
            return new(OfferResponse.Counteroffer, score, terms.Wage < demand ? "The worker wants a better base wage." : "The worker wants improved terms.");
        return new(OfferResponse.Rejected, score, "The worker is not willing to accept these terms.");
    }
}
