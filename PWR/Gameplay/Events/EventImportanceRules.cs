using PWR.Gameplay.CompanyPopularity;

namespace PWR.Gameplay.Events;

public enum EventImportanceClass { Unestablished,Recognized,Established,Prestigious,Historic,Legendary }
public sealed record EventImportanceBenefits(decimal TicketDemand,decimal BroadcastDemand,decimal PopularityGrowth);
public sealed record EventImportanceChange(EventDefinition Event,decimal Requested,decimal Actual);
public static class EventImportanceRules
{
    // TODO(PWR-EV-04): supply approved whole-number final rating and pre-adjustment host regional popularity.
    public static EventImportanceClass Classify(decimal importance)=>importance switch
    {
        <0m or >100m=>throw new ArgumentOutOfRangeException(nameof(importance)),
        <20m=>EventImportanceClass.Unestablished,<40m=>EventImportanceClass.Recognized,
        <60m=>EventImportanceClass.Established,<80m=>EventImportanceClass.Prestigious,
        <95m=>EventImportanceClass.Historic,_=>EventImportanceClass.Legendary
    };
    public static EventImportanceBenefits Benefits(decimal importance)=>Classify(importance) switch
    {
        EventImportanceClass.Unestablished=>new(0m,0m,0m),EventImportanceClass.Recognized=>new(.05m,.05m,.02m),
        EventImportanceClass.Established=>new(.10m,.10m,.05m),EventImportanceClass.Prestigious=>new(.20m,.20m,.10m),
        EventImportanceClass.Historic=>new(.30m,.30m,.15m),EventImportanceClass.Legendary=>new(.40m,.40m,.20m),
        _=>throw new ArgumentOutOfRangeException(nameof(importance))
    };
    public static decimal PotentialGrowthMultiplier(EventClassification intent,decimal importance)=>
        CompanyPopularityRules.ShowMultiplier(CompanyPopularityRules.EventType(intent))*(1m+Benefits(importance).PopularityGrowth);
    public static decimal PositiveGrowth(decimal ordinary,decimal importance)
    {
        decimal bonus=Benefits(importance).PopularityGrowth;
        return ordinary>0m?ordinary*(1m+bonus):ordinary;
    }
    public static decimal RequestedChange(int finalRating,int hostPopularity)
    {
        if(finalRating is <0 or >100||hostPopularity is <0 or >100)throw new ArgumentOutOfRangeException(nameof(finalRating));
        return (finalRating-hostPopularity) switch
        {>=20=>4m,>=10=>3m,>=1=>2m,0=>1m,>=-9=>0m,>=-19=>-.50m,_=>-1m};
    }
    public static EventDefinition ReconcileYear(EventDefinition e,int year)
    {
        EventDefinitionRules.Preserve(e);
        if(year is <1 or >9999||e.ImportanceGrowthYear>year)throw new ArgumentException("Use the applicable current edition year.");
        return e.ImportanceGrowthYear==year?e:e with {ImportanceGrowthYear=year,ImportanceGrowthThisYear=0m};
    }
    // Pure calculation; the edition completion owner must supply its once-only receipt.
    public static EventImportanceChange Apply(EventDefinition e,int year,int finalRating,int hostPopularity)
    {
        e=ReconcileYear(e,year);
        decimal requested=RequestedChange(finalRating,hostPopularity);
        decimal actual=requested>0m?Math.Min(requested,Math.Min(4m-e.ImportanceGrowthThisYear,100m-e.Importance)):
            Math.Max(-e.Importance,requested);
        return new(e with {Importance=e.Importance+actual,
            ImportanceGrowthThisYear=e.ImportanceGrowthThisYear+Math.Max(0m,actual)},requested,actual);
    }
}
