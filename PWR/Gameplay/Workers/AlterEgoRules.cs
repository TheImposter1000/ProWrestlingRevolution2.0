using PWR.Validation;
namespace PWR.Gameplay.Workers;

// Legacy editor uses In=1, All But In=2; null Company means No Restrictions.
public enum AlterEgoCompanyRestriction : byte { In=1, AllButIn=2 }
public sealed record WorkerPresentation(string Name,string ShortName,string Picture,string Biography,
    int? MoveSet,string Gimmick,byte GimmickBasis,byte? Mask);
public sealed record AlterEgo(int UID,string RecordName,int Worker,AlterEgoCompanyRestriction CompanyRestriction,
    int? Company,int Usage,WorkerPresentation Presentation,int MinAgeToUse,int MaxAgeToUse);
public sealed record ContractPresentation(int ContractUID,int WorkerUID,int CompanyUID,int? ActiveAlterEgoUID,
    WorkerPresentation Presentation);
public readonly record struct AlterEgoWeight(int? AlterEgoUID,int Weight);

public static class AlterEgoRules
{
    // TODO(PWR-AE-01): Verify tblAlternate and existing active contract presentation fields; preserve legacy codes.
    // TODO(PWR-AE-02): Connect roster creation/editing, per-contract presentation and historical name snapshots.
    // TODO(PWR-AE-03): Review all-zero company-specific pool and leap-day age convention at final review.
    public static int AgeOn(DateOnly birthDate,DateOnly gameDate)
    {
        if (gameDate<birthDate) throw new ArgumentOutOfRangeException(nameof(gameDate));
        int age=gameDate.Year-birthDate.Year;
        return gameDate<birthDate.AddYears(age)?age-1:age;
    }

    public static bool IsValid(AlterEgo ego) =>
        ego.UID>0 && ego.Worker>0 && Enum.IsDefined(ego.CompanyRestriction) &&
        ego.Usage is >=0 and <=100 && ego.MinAgeToUse is >=5 and <=100 &&
        ego.MaxAgeToUse>=ego.MinAgeToUse && ego.MaxAgeToUse<=100 &&
        !string.IsNullOrWhiteSpace(ego.Presentation.Name);

    public static bool Eligible(AlterEgo ego,int originalWorkerUID,int companyUID,int age) =>
        IsValid(ego) && ego.Worker==originalWorkerUID && age>=ego.MinAgeToUse && age<=ego.MaxAgeToUse &&
        (!ego.Company.HasValue || (ego.CompanyRestriction==AlterEgoCompanyRestriction.In
            ? ego.Company.Value==companyUID : ego.Company.Value!=companyUID));

    public static IReadOnlyList<AlterEgo> EligibleChoices(IEnumerable<AlterEgo> egos,int worker,int company,int age) =>
        Array.AsReadOnly(egos.Where(e=>Eligible(e,worker,company,age)).ToArray());

    public static IReadOnlyList<AlterEgoWeight> AiWeights(IEnumerable<AlterEgo> egos,int worker,int company,int age)
    {
        var eligible=EligibleChoices(egos,worker,company,age);
        if(eligible.Select(e=>e.UID).Distinct().Count()!=eligible.Count)
            throw new InvalidOperationException("Duplicate Alter Ego UID.");
        var specific=eligible.Where(e=>e.Company==company && e.CompanyRestriction==AlterEgoCompanyRestriction.In).ToArray();
        if(specific.Length>0)
        {
            var weights=specific.Where(e=>e.Usage>0).Select(e=>new AlterEgoWeight(e.UID,e.Usage)).ToList();
            if(specific.Length==1 && specific[0].Usage<100) weights.Add(new(null,100-specific[0].Usage));
            if(weights.Count==0) weights.Add(new(null,100));
            return weights.AsReadOnly();
        }
        return Array.AsReadOnly(eligible.Where(e=>e.Usage>0).Select(e=>new AlterEgoWeight(e.UID,e.Usage))
            .Append(new(null,50)).ToArray());
    }

    // Supplied random sample is uniform in [0,1). No random choice for player-controlled signings.
    public static int? SelectAtSigning(bool playerControlled,IEnumerable<AlterEgo> egos,
        int worker,int company,int age,double sample)
    {
        if(playerControlled) return null;
        if(!double.IsFinite(sample)||sample<0||sample>=1) throw new ArgumentOutOfRangeException(nameof(sample));
        var weights=AiWeights(egos,worker,company,age);
        double target=sample*weights.Sum(w=>(long)w.Weight);
        foreach(var weight in weights)
        {
            if(target<weight.Weight) return weight.AlterEgoUID;
            target-=weight.Weight;
        }
        return weights[^1].AlterEgoUID;
    }

    public static ContractPresentation Apply(ContractPresentation contract,AlterEgo ego,int age)
    {
        if(!Eligible(ego,contract.WorkerUID,contract.CompanyUID,age))
            throw new InvalidOperationException("Alter Ego is not eligible for this worker/company.");
        return contract with { ActiveAlterEgoUID=ego.UID,Presentation=ego.Presentation };
    }

    public static ContractPresentation RestoreDefault(ContractPresentation contract,WorkerPresentation defaultIdentity) =>
        contract with { ActiveAlterEgoUID=null,Presentation=defaultIdentity };

    // Save-local catalogue update. Does not modify default or system data, worker stats or active contracts.
    public static IReadOnlyList<AlterEgo> SaveDefinition(IEnumerable<AlterEgo> existing,AlterEgo definition)
    {
        DescriptiveTextRules.Validate(definition.Presentation.Biography,nameof(definition.Presentation.Biography));
        if(!IsValid(definition)) throw new ArgumentException("Invalid Alter Ego.",nameof(definition));
        var rows=existing.ToArray();
        if(rows.Select(e=>e.UID).Distinct().Count()!=rows.Length ||
            rows.Any(e=>e.UID==definition.UID && e.Worker!=definition.Worker))
            throw new InvalidOperationException("Invalid or conflicting Alter Ego identity.");
        return Array.AsReadOnly(rows.Where(e=>e.UID!=definition.UID).Append(definition).ToArray());
    }
}
