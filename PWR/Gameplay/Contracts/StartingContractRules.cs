using System.IO;
using PWR.Gameplay.CommercialPartnerships;
using PWR.Gameplay.Momentum;

namespace PWR.Gameplay.Contracts;

public sealed record StartingTurn(int Code, DateOnly Date);

/// <summary>Editor automatic/random codes are resolved once, into independent saves.</summary>
public static class StartingContractRules
{
    private static readonly (int Code,int Weight)[] Durations =
        [(3,50),(6,150),(9,100),(12,300),(18,100),(24,150),(36,80),(48,30),
         (60,20),(72,10),(84,4),(96,3),(108,2),(120,1)];
    private static readonly (int Code,int Weight)[] Turns =
        [(1,10),(2,25),(3,30),(4,20),(5,10),(6,3),(7,2)];
    private static readonly (int Code,int Weight)[] Momentum =
        [(1,1),(2,2),(3,4),(4,8),(5,15),(6,40),(7,15),(8,8),(9,5),(10,2)];

    private static int Pick(IEnumerable<(int Code,int Weight)> options, Random random)
    {
        var available = options.ToArray();
        var total = available.Sum(o=>o.Weight);
        if (total <= 0) throw new InvalidDataException("No eligible starting classification.");
        var draw = random.Next(total);
        foreach (var option in available)
        {
            if (draw < option.Weight) return option.Code;
            draw -= option.Weight;
        }
        throw new InvalidOperationException("Invalid weighted draw.");
    }

    public static int WrittenDuration(DateOnly begins, DateOnly start, Random random) =>
        Pick(Durations.Where(o=>begins.AddMonths(o.Code)>start),random);

    public static int AutomaticPush(decimal worker, decimal company)
    {
        if (worker is <0m or >100m || company is <0m or >100m)
            throw new InvalidDataException("Home-region popularity must be between zero and 100.");
        return (worker-company) switch { >=10m=>6, >=5m=>5, >-5m=>4, >-15m=>3, >-25m=>2, _=>1 };
    }

    public static int RandomMomentum(Random random) => Pick(Momentum,random);
    public static decimal MomentumScore(int code) => WorkerMomentumRules.StartingScore((MomentumClass)(code-1));
    public static int RandomGimmickRating(Random random) => random.Next(1,7);
    public static int RandomGimmickStatus(Random random) => random.Next(1,5);

    public static int AutomaticMerchandiseCut(IEnumerable<decimal> regionalPopularity)
    {
        var values = regionalPopularity.ToArray();
        if (values.Length!=72 || values.Any(p=>p is <0m or >100m))
            throw new InvalidDataException("Worldwide perception requires all 72 regional popularity values.");
        return WorkerEndorsementRules.ClassifyPerception(values.Average()) switch
        {
            WorldwidePerception.Unknown=>5, WorldwidePerception.Recognisable=>10,
            WorldwidePerception.WellKnown=>20, WorldwidePerception.Star=>30,
            WorldwidePerception.MajorStar=>40, _=>throw new InvalidOperationException("Unknown worldwide perception.")
        };
    }

    public static int TurnCode(DateOnly date, DateOnly turn) =>
        turn>date ? throw new InvalidDataException("Last turn cannot be in the future.")
        : turn<=date.AddYears(-5)?7 : turn<=date.AddYears(-4)?6
        : turn<=date.AddYears(-3)?5 : turn<=date.AddYears(-2)?4
        : turn<=date.AddYears(-1)?3 : turn<date.AddMonths(-3)?2 : 1;

    private static (DateOnly First,DateOnly Last) TurnRange(int code, DateOnly date, DateOnly? debut)
    {
        var (first,last) = code switch
        {
            1=>(date.AddMonths(-3),date),
            2=>(date.AddYears(-1).AddDays(1),date.AddMonths(-3).AddDays(-1)),
            _=>(date.AddYears(-code+1).AddDays(1),date.AddYears(-code+2))
        };
        return (debut is DateOnly d && d>first?d:first,last);
    }

    // Prefer the most recent feasible manually configured classification. One career-wide
    // date is shared by every employer; a contract's start is not a career boundary.
    public static StartingTurn? CareerTurn(DateOnly date, DateOnly? debut, IEnumerable<int> configured, Random random)
    {
        var possible = Turns.Where(o=>
        {
            var (first,last)=TurnRange(o.Code,date,debut);
            return first<=last;
        }).ToArray();
        if (possible.Length==0) return null;
        var manual = configured.Where(code=>possible.Any(o=>o.Code==code)).OrderBy(code=>code).FirstOrDefault();
        var code = manual!=0?manual:Pick(possible,random);
        var (first,last)=TurnRange(code,date,debut);
        return new(code,first.AddDays(random.Next(last.DayNumber-first.DayNumber+1)));
    }
}
