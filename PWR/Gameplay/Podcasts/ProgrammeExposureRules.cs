using PWR.Gameplay.CommercialPartnerships;

namespace PWR.Gameplay.Podcasts;

// Shared exposure utility, not a shared podcast/event programme identity or management system.
public enum ProgrammeReception { Exceptional,Excellent,Good,Average,Poor,VeryPoor,Terrible }
public sealed record ProgrammeWorker(int WorkerUID,string Name,IReadOnlyDictionary<int,decimal> Popularity,
    bool Available,bool ContractRestrictionsAllow,bool Contracted,decimal AppearancePayment);
public sealed record ProgrammeExposure(int WorkerUID,decimal NominalGain,
    IReadOnlyDictionary<int,decimal> UpdatedPopularity,WorldwidePerception PreviousPerception,WorldwidePerception NewPerception);
public sealed record VerifiedDiscussionTopic(int UID,string PublicSummary);

public static class ProgrammeExposureRules
{
    // TODO(PWR-PC-07): Finalize minimal podcast gains, reception and advertising policy.
    // TODO(PWR-ES-03): Finalize supplementary exposure, reception and factual topic eligibility.
    public static ProgrammeExposure Apply(ProgrammeWorker worker,decimal gain,IReadOnlySet<int> world)
    {
        if(world.Count!=72||!world.SetEquals(worker.Popularity.Keys)||gain<0m||gain>100m)
            throw new ArgumentException("Invalid worldwide exposure.");
        var previous=WorkerEndorsementRules.Perception(worker.Popularity);
        var updated=worker.Popularity.ToDictionary(p=>p.Key,p=>Math.Min(100m,p.Value+gain));
        return new(worker.WorkerUID,gain,new System.Collections.ObjectModel.ReadOnlyDictionary<int,decimal>(updated),
            previous,WorkerEndorsementRules.Perception(updated));
    }
    public static string ReceptionText(ProgrammeReception reception)=>reception switch
    {
        ProgrammeReception.Exceptional=>"overwhelmingly positive",ProgrammeReception.Excellent=>"extremely positive",
        ProgrammeReception.Good=>"generally positive",ProgrammeReception.Average=>"mixed",
        ProgrammeReception.Poor=>"generally negative",ProgrammeReception.VeryPoor=>"extremely negative",
        ProgrammeReception.Terrible=>"overwhelmingly negative",_=>throw new ArgumentOutOfRangeException(nameof(reception))
    };
    // Generator selects only actual supplied public facts. No unverified free-form generated claims.
    public static string Discussion(IEnumerable<VerifiedDiscussionTopic> facts,Func<IReadOnlyList<VerifiedDiscussionTopic>,IEnumerable<int>> select)
    {
        var rows=facts.ToDictionary(f=>f.UID);
        var selected=select(Array.AsReadOnly(rows.Values.ToArray())).Distinct().ToArray();
        if(selected.Any(id=>!rows.ContainsKey(id)))throw new InvalidOperationException("Unverified topic.");
        return string.Join(" ",selected.Select(id=>rows[id].PublicSummary));
    }
    public static string ExposureText(ProgrammeExposure e,string name)
    {
        var gain=e.NominalGain;
        if(gain==0m)return "";
        string advance=e.NewPerception>e.PreviousPerception?
            $", increasing their Perception from {WorkerEndorsementRules.PerceptionName(e.PreviousPerception)} to {WorkerEndorsementRules.PerceptionName(e.NewPerception)}":"";
        return $" {name} gained up to {gain:0.####} popularity points across all geographical regions{advance}.";
    }
}
