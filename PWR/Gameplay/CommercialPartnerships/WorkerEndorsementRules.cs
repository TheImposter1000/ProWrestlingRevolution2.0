using PWR.Gameplay.Alliances;
using PWR.Gameplay.Broadcasting;

namespace PWR.Gameplay.CommercialPartnerships;

public enum EndorsementSignificance : byte { Minor=0,Moderate=1,Significant=2,Major=3,Landmark=4 }
public enum EndorsementReach : byte { Regional=0,National=1,International=2,Worldwide=3 }
public enum EndorsementStatus : byte { Active=0,Expired=1,Terminated=2 }
// Domain classification only; verify existing Perception codes before persistence.
public enum WorldwidePerception { Unknown,Recognisable,WellKnown,Star,MajorStar }
public sealed record CommercialBrand(int UID,string Name,EndorsementSignificance Significance);
public sealed record EndorsementTerms(int PopularityIncrease,IReadOnlyList<int> DurationOptions);
public sealed record WorkerEndorsement(int UID,int WorkerUID,int BrandUID,EndorsementSignificance Significance,
    EndorsementReach GeographicalReach,DateOnly StartDate,DateOnly ExpiryDate,DateOnly? TerminationDate,
    EndorsementStatus Status,int PopularityIncrease,WorldwidePerception PreviousPerception,WorldwidePerception NewPerception);
public sealed record EndorsementRegion(int EndorsementUID,int RegionUID,decimal PreviousPopularity,decimal NewPopularity);
public sealed record EndorsementOpportunity(int BrandUID,EndorsementReach Reach,IReadOnlyList<int> RegionUIDs,int DurationMonths);
public sealed record EndorsementContext(int WorkerUID,DateOnly Date,WorldwidePerception Perception,
    IReadOnlyDictionary<int,decimal> Popularity,decimal StarQuality,decimal Charisma,
    IReadOnlyList<WorkerEndorsement> ActiveAgreements,IReadOnlyList<CommercialBrand> AvailableBrands);
public sealed record EndorsementNews(string Headline,string Body);
public sealed record EndorsementEmail(int CompanyUID,string Subject,string Body);
public sealed record EndorsementResult(WorkerEndorsement Agreement,IReadOnlyList<EndorsementRegion> Regions,
    IReadOnlyDictionary<int,decimal> Popularity,EndorsementNews News,IReadOnlyList<EndorsementEmail> Emails);

public static class WorkerEndorsementRules
{
    // TODO(PWR-WE-01): Verify proposed MDB tables, lookup codes, worker/region IDs, popularity precision and brand history references.
    // TODO(PWR-WE-02): Finalize automatic opportunity probabilities, significance rarity, personality/Attributes,
    // active agreement reduction, local-market reach and duration selection. No minimum Perception or cooldown.
    // TODO(PWR-WE-03): Connect approved independent Perception and existing Push without altering Push.
    // TODO(PWR-WE-04): Finalize geographical wording, current employers and actual capped-gain email wording.
    // TODO(PWR-WE-05): Finalize scandal termination criteria and date processing.
    // TODO(PWR-WE-06): Persist once-only popularity/Perception, agreement, regions, News and Mail atomically;
    // integrate Commercial Brands editor and Daily Simulation; Commercial Partnerships location/number remains pending.

    public static EndorsementTerms Terms(EndorsementSignificance significance)=>significance switch
    {
        EndorsementSignificance.Minor=>new(1,Array.AsReadOnly(new[]{3,6})),
        EndorsementSignificance.Moderate=>new(3,Array.AsReadOnly(new[]{6,12})),
        EndorsementSignificance.Significant=>new(5,Array.AsReadOnly(new[]{12,24})),
        EndorsementSignificance.Major=>new(10,Array.AsReadOnly(new[]{24,36})),
        EndorsementSignificance.Landmark=>new(15,Array.AsReadOnly(new[]{36,60})),
        _=>throw new ArgumentOutOfRangeException(nameof(significance))
    };

    public static bool ValidBrand(CommercialBrand brand)=>brand.UID>0&&!string.IsNullOrWhiteSpace(brand.Name)&&
        Enum.IsDefined(brand.Significance);

    public static bool Active(WorkerEndorsement agreement,DateOnly date)=>
        agreement.Status==EndorsementStatus.Active&&date>=agreement.StartDate&&date<agreement.ExpiryDate&&
        (!agreement.TerminationDate.HasValue||date<agreement.TerminationDate.Value);

    public static bool IsExclusive(EndorsementSignificance significance)=>
        significance is EndorsementSignificance.Major or EndorsementSignificance.Landmark;

    public static bool CanReceive(int workerUID,CommercialBrand brand,DateOnly date,IEnumerable<WorkerEndorsement> history)
    {
        if(workerUID<=0||!ValidBrand(brand))return false;
        return !history.Any(a=>a.WorkerUID==workerUID&&Active(a,date)&&
            (a.BrandUID==brand.UID||IsExclusive(a.Significance)&&IsExclusive(brand.Significance)));
    }

    public static WorldwidePerception ClassifyPerception(decimal average)
    {
        if(average is <0m or >100m)throw new ArgumentOutOfRangeException(nameof(average));
        return average switch {<20m=>WorldwidePerception.Unknown,<40m=>WorldwidePerception.Recognisable,
            <60m=>WorldwidePerception.WellKnown,<80m=>WorldwidePerception.Star,_=>WorldwidePerception.MajorStar};
    }

    private static void ValidatePopularity(IReadOnlyDictionary<int,decimal> popularity)
    {
        if(popularity.Count!=72||popularity.Keys.Any(id=>id<=0)||popularity.Values.Any(p=>p<0m||p>100m))
            throw new ArgumentException("Supply all 72 actual regional popularity values.");
    }

    public static WorldwidePerception Perception(IReadOnlyDictionary<int,decimal> popularity)
    {
        ValidatePopularity(popularity);
        return ClassifyPerception(popularity.Values.Average());
    }

    // Reuse the existing eleven-area/72-region geography validator; no new region IDs.
    public static bool ValidReach(EndorsementReach reach,IReadOnlyList<int> regions,
        IReadOnlyDictionary<AllianceArea,IReadOnlyList<int>> geography)
    {
        OwnedBroadcasterRules.ValidateGeography(geography);
        var world=geography.Values.SelectMany(x=>x).ToHashSet();
        var selected=regions.ToHashSet();
        if(selected.Count==0||selected.Count!=regions.Count||!selected.IsSubsetOf(world))return false;
        int touched=geography.Values.Count(area=>area.Any(selected.Contains));
        bool wholeAreas=geography.Values.All(area=>!area.Any(selected.Contains)||area.All(selected.Contains));
        return reach switch
        {
            EndorsementReach.Regional=>selected.Count==1,
            EndorsementReach.National=>touched==1&&wholeAreas,
            EndorsementReach.International=>touched>=2&&wholeAreas&&selected.Count<72,
            EndorsementReach.Worldwide=>selected.SetEquals(world),
            _=>false
        };
    }

    // Daily Simulation supplies the final evaluator, including personality, Attributes and randomness.
    // The context contains active agreements and available brands, allowing rare high-significance
    // deals and reduced opportunity probability without inventing fixed thresholds or cooldowns.
    public static EndorsementOpportunity? EvaluateOpportunity(int workerUID,DateOnly date,
        IReadOnlyDictionary<int,decimal> popularity,decimal starQuality,decimal charisma,
        IEnumerable<CommercialBrand> brands,IEnumerable<WorkerEndorsement> history,
        IReadOnlyDictionary<AllianceArea,IReadOnlyList<int>> geography,
        Func<EndorsementContext,EndorsementOpportunity?> evaluator)
    {
        ValidatePopularity(popularity);
        OwnedBroadcasterRules.ValidateGeography(geography);
        if(!popularity.Keys.ToHashSet().SetEquals(geography.Values.SelectMany(x=>x))||
            workerUID<=0||starQuality is <0m or >100m||charisma is <0m or >100m)
            throw new ArgumentException("Invalid worker opportunity context.");
        var rows=history.ToArray();
        var catalogue=brands.ToArray();
        if(catalogue.Any(b=>!ValidBrand(b))||catalogue.Select(b=>b.UID).Distinct().Count()!=catalogue.Length)
            throw new ArgumentException("Invalid commercial brand catalogue.");
        var active=Array.AsReadOnly(rows.Where(a=>a.WorkerUID==workerUID&&Active(a,date)).ToArray());
        var available=Array.AsReadOnly(catalogue.Where(b=>CanReceive(workerUID,b,date,rows)).ToArray());
        if(available.Count==0)return null;
        var context=new EndorsementContext(workerUID,date,Perception(popularity),
            new System.Collections.ObjectModel.ReadOnlyDictionary<int,decimal>(new Dictionary<int,decimal>(popularity)),
            starQuality,charisma,active,available);
        var offer=evaluator(context);
        if(offer is null)return null;
        var brand=available.SingleOrDefault(b=>b.UID==offer.BrandUID);
        if(brand is null||!Terms(brand.Significance).DurationOptions.Contains(offer.DurationMonths)||
            !ValidReach(offer.Reach,offer.RegionUIDs,geography))
            throw new InvalidOperationException("Opportunity violates endorsement rules.");
        return offer with {RegionUIDs=Array.AsReadOnly(offer.RegionUIDs.ToArray())};
    }

    public static string DurationText(int months)=>months switch
    {
        3=>"three months",6=>"six months",12=>"one year",24=>"two years",36=>"three years",60=>"five years",
        _=>throw new ArgumentOutOfRangeException(nameof(months))
    };
    public static string PerceptionName(WorldwidePerception perception)=>perception switch
    {
        WorldwidePerception.WellKnown=>"Well Known",WorldwidePerception.MajorStar=>"Major Star",
        WorldwidePerception.Unknown=>"Unknown",WorldwidePerception.Recognisable=>"Recognisable",
        WorldwidePerception.Star=>"Star",_=>throw new ArgumentOutOfRangeException(nameof(perception))
    };
    private static string JoinNames(IEnumerable<string> values)
    {
        var names=values.ToArray();
        return names.Length==1?names[0]:names.Length==2?$"{names[0]} and {names[1]}":
            string.Join(", ",names.Take(names.Length-1))+", and "+names[^1];
    }
    public static string MarketText(EndorsementReach reach,IReadOnlyList<int> regions,
        IReadOnlyDictionary<AllianceArea,IReadOnlyList<int>> geography,Func<int,string> regionName,
        Func<AllianceArea,string> areaName)
    {
        if(!ValidReach(reach,regions,geography))throw new ArgumentException("Invalid endorsement markets.");
        return reach switch
        {
            EndorsementReach.Regional=>$"in {regionName(regions[0])}",
            EndorsementReach.National or EndorsementReach.International=>
                "across all regions in "+JoinNames(geography.Where(p=>p.Value.Any(regions.Contains)).Select(p=>areaName(p.Key))),
            EndorsementReach.Worldwide=>"across all geographical regions",
            _=>throw new ArgumentOutOfRangeException(nameof(reach))
        };
    }

    // Automatic agreement start. No employment requirement, player acceptance, finances or Push input.
    // Persist returned agreement, changes, perception and communications in one transaction.
    public static EndorsementResult Begin(int uid,int workerUID,string workerName,CommercialBrand brand,
        EndorsementOpportunity opportunity,DateOnly date,IReadOnlyDictionary<int,decimal> popularity,
        IReadOnlyDictionary<AllianceArea,IReadOnlyList<int>> geography,IEnumerable<WorkerEndorsement> history,
        IEnumerable<int> currentEmployerUIDs,Func<int,string> regionName,Func<AllianceArea,string> areaName)
    {
        ValidatePopularity(popularity);
        var rows=history.ToArray();
        if(uid<=0||rows.Any(a=>a.UID==uid)||string.IsNullOrWhiteSpace(workerName)||
            opportunity.BrandUID!=brand.UID||!CanReceive(workerUID,brand,date,rows)||
            !Terms(brand.Significance).DurationOptions.Contains(opportunity.DurationMonths)||
            !ValidReach(opportunity.Reach,opportunity.RegionUIDs,geography)||
            !popularity.Keys.ToHashSet().SetEquals(geography.Values.SelectMany(x=>x)))
            throw new InvalidOperationException("Invalid or already processed endorsement.");
        var terms=Terms(brand.Significance);
        var previous=Perception(popularity);
        var updated=new Dictionary<int,decimal>(popularity);
        var regions=opportunity.RegionUIDs.Select(region=>
        {
            var before=updated[region];
            var after=Math.Min(100m,before+terms.PopularityIncrease);
            updated[region]=after;
            return new EndorsementRegion(uid,region,before,after);
        }).ToArray();
        var next=Perception(updated);
        var agreement=new WorkerEndorsement(uid,workerUID,brand.UID,brand.Significance,opportunity.Reach,date,
            date.AddMonths(opportunity.DurationMonths),null,EndorsementStatus.Active,terms.PopularityIncrease,previous,next);
        string duration=DurationText(opportunity.DurationMonths);
        string significance=brand.Significance.ToString().ToLowerInvariant();
        string market=MarketText(opportunity.Reach,opportunity.RegionUIDs,geography,regionName,areaName);
        var news=new EndorsementNews($"{workerName} Signs {brand.Name} Endorsement Deal",
            $"{workerName} has signed a {significance} endorsement agreement with {brand.Name} that will last {duration}.");
        // Use the fixed award amount when all markets receive it; acknowledge the cap otherwise.
        string gain=regions.All(r=>r.NewPopularity-r.PreviousPopularity==terms.PopularityIncrease)
            ?$"{workerName} has gained {terms.PopularityIncrease} popularity points {market}"
            :$"{workerName} has received a popularity increase of up to {terms.PopularityIncrease} points {market}, subject to the maximum popularity of 100";
        string advancement=next>previous?$", increasing their Perception from {PerceptionName(previous)} to {PerceptionName(next)}":"";
        string body=$"{workerName} has signed a {significance} endorsement agreement with {brand.Name}. The agreement lasts {duration}. {gain}{advancement}.";
        var emails=currentEmployerUIDs.Distinct().Select(company=>
        {
            if(company<=0)throw new ArgumentException("Invalid employer identity.");
            return new EndorsementEmail(company,news.Headline,body);
        }).ToArray();
        return new(agreement,Array.AsReadOnly(regions),
            new System.Collections.ObjectModel.ReadOnlyDictionary<int,decimal>(updated),news,Array.AsReadOnly(emails));
    }

    // Ordinary expiration and early termination only change status; they never reverse popularity
    // or create communications. No automatic renewal.
    public static WorkerEndorsement Expire(WorkerEndorsement agreement,DateOnly date)=>
        agreement.Status==EndorsementStatus.Active&&date>=agreement.ExpiryDate
            ?agreement with {Status=EndorsementStatus.Expired}:agreement;

    public static WorkerEndorsement Terminate(WorkerEndorsement agreement,DateOnly date,bool approvedScandalTermination)
    {
        var current=Expire(agreement,date);
        return approvedScandalTermination&&Active(current,date)
            ?current with {Status=EndorsementStatus.Terminated,TerminationDate=date}:current;
    }
}
