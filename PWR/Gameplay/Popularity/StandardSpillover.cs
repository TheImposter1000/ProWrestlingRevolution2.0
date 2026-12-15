using PWR.Gameplay.CompanySizes;
using PWR.Gameplay.CompanyPopularity;

namespace PWR.Gameplay.Popularity;

// Shared approved directional minima; never Company Size expansion adjacency.
public sealed record SpilloverLink(string Destination,decimal Rate);
public static class StandardSpillover
{
    // TODO(PWR-WP-05): Floor rounding, remainder reconciliation, initialization and propagation between cycles.
    public static IReadOnlyDictionary<string,IReadOnlyList<SpilloverLink>> Map {get;}=Build();
    private static IReadOnlyDictionary<string,IReadOnlyList<SpilloverLink>> Build()
    {
        var rows=new Dictionary<string,IReadOnlyList<SpilloverLink>>(StringComparer.Ordinal)
        {
            ["America/Great Lakes"]=Array.AsReadOnly(new SpilloverLink[]{new("America/Tri State",0.4m),new("America/Mid Atlantic",0.4m),new("America/Mid West",0.4m),new("Canada/Ontario",0.3m),new("America/South East",0.2m)}),
            ["America/Mid Atlantic"]=Array.AsReadOnly(new SpilloverLink[]{new("America/South East",0.4m),new("America/Great Lakes",0.4m),new("America/Tri State",0.4m)}),
            ["America/Mid South"]=Array.AsReadOnly(new SpilloverLink[]{new("America/Mid West",0.4m),new("America/South West",0.4m),new("America/South East",0.4m),new("Mexico/Noreste",0.3m),new("Mexico/Noroccidente",0.3m),new("America/North West",0.2m)}),
            ["America/Mid West"]=Array.AsReadOnly(new SpilloverLink[]{new("America/North West",0.4m),new("America/Mid South",0.4m),new("America/Great Lakes",0.4m),new("America/South East",0.2m),new("Canada/Manitoba",0.2m),new("Canada/Saskatchewan",0.2m),new("Canada/Ontario",0.2m)}),
            ["America/New England"]=Array.AsReadOnly(new SpilloverLink[]{new("America/Tri State",0.4m)}),
            ["America/North West"]=Array.AsReadOnly(new SpilloverLink[]{new("America/Mid West",0.4m),new("America/South West",0.3m),new("Canada/British Columbia",0.3m),new("Canada/Alberta",0.3m),new("America/Mid South",0.2m)}),
            ["America/South East"]=Array.AsReadOnly(new SpilloverLink[]{new("America/Mid Atlantic",0.4m),new("America/Mid South",0.4m),new("America/Great Lakes",0.2m),new("America/Mid West",0.2m)}),
            ["America/South West"]=Array.AsReadOnly(new SpilloverLink[]{new("America/Mid South",0.4m),new("America/North West",0.3m),new("Mexico/Noreste",0.3m),new("Mexico/Noroccidente",0.3m)}),
            ["America/Tri State"]=Array.AsReadOnly(new SpilloverLink[]{new("America/New England",0.4m),new("America/Mid Atlantic",0.4m),new("America/Great Lakes",0.4m),new("Canada/Ontario",0.2m),new("Canada/Quebec",0.2m)}),
            ["America/Puerto Rico"]=Array.AsReadOnly(new SpilloverLink[]{}),
            ["America/Hawaii"]=Array.AsReadOnly(new SpilloverLink[]{}),
            ["Canada/Alberta"]=Array.AsReadOnly(new SpilloverLink[]{new("Canada/Saskatchewan",0.4m),new("Canada/British Columbia",0.4m),new("America/North West",0.3m)}),
            ["Canada/British Columbia"]=Array.AsReadOnly(new SpilloverLink[]{new("Canada/Alberta",0.4m),new("America/North West",0.3m)}),
            ["Canada/Manitoba"]=Array.AsReadOnly(new SpilloverLink[]{new("Canada/Saskatchewan",0.4m),new("Canada/Ontario",0.4m),new("America/Mid West",0.2m)}),
            ["Canada/Ontario"]=Array.AsReadOnly(new SpilloverLink[]{new("Canada/Quebec",0.4m),new("Canada/Manitoba",0.4m),new("America/Great Lakes",0.3m),new("America/Tri State",0.2m),new("America/Mid West",0.2m)}),
            ["Canada/Quebec"]=Array.AsReadOnly(new SpilloverLink[]{new("Canada/The Maritimes",0.4m),new("Canada/Ontario",0.4m),new("America/Tri State",0.2m)}),
            ["Canada/Saskatchewan"]=Array.AsReadOnly(new SpilloverLink[]{new("Canada/Alberta",0.4m),new("Canada/Manitoba",0.4m),new("America/Mid West",0.2m)}),
            ["Canada/The Maritimes"]=Array.AsReadOnly(new SpilloverLink[]{new("Canada/Quebec",0.4m)}),
            ["Mexico/Centro"]=Array.AsReadOnly(new SpilloverLink[]{new("Mexico/Noreste",0.6m),new("Mexico/Noroccidente",0.6m),new("Mexico/Sureste",0.6m),new("Mexico/Sur",0.6m),new("Mexico/Occidente",0.6m),new("America/Mid South",0.3m),new("America/South West",0.3m)}),
            ["Mexico/Noreste"]=Array.AsReadOnly(new SpilloverLink[]{new("Mexico/Noroccidente",0.4m),new("Mexico/Centro",0.4m),new("Mexico/Occidente",0.4m),new("America/Mid South",0.3m),new("America/South West",0.3m)}),
            ["Mexico/Noroccidente"]=Array.AsReadOnly(new SpilloverLink[]{new("Mexico/Noreste",0.4m),new("Mexico/Centro",0.4m),new("Mexico/Occidente",0.4m),new("America/Mid South",0.3m),new("America/South West",0.3m)}),
            ["Mexico/Occidente"]=Array.AsReadOnly(new SpilloverLink[]{new("Mexico/Noreste",0.4m),new("Mexico/Noroccidente",0.4m),new("Mexico/Centro",0.4m)}),
            ["Mexico/Sur"]=Array.AsReadOnly(new SpilloverLink[]{new("Mexico/Sureste",0.4m),new("Mexico/Centro",0.4m)}),
            ["Mexico/Sureste"]=Array.AsReadOnly(new SpilloverLink[]{new("Mexico/Sur",0.4m),new("Mexico/Centro",0.4m)}),
            ["British Isles/Midlands"]=Array.AsReadOnly(new SpilloverLink[]{new("British Isles/Northern England",0.4m),new("British Isles/Southern England",0.4m),new("British Isles/Wales",0.4m)}),
            ["British Isles/Northern England"]=Array.AsReadOnly(new SpilloverLink[]{new("British Isles/Midlands",0.4m),new("British Isles/Wales",0.4m),new("British Isles/Scotland",0.2m)}),
            ["British Isles/Southern England"]=Array.AsReadOnly(new SpilloverLink[]{new("British Isles/Midlands",0.4m),new("British Isles/Wales",0.4m)}),
            ["British Isles/Scotland"]=Array.AsReadOnly(new SpilloverLink[]{new("British Isles/Northern England",0.2m),new("British Isles/Ireland",0.2m)}),
            ["British Isles/Ireland"]=Array.AsReadOnly(new SpilloverLink[]{new("British Isles/Scotland",0.2m),new("British Isles/Wales",0.1m)}),
            ["British Isles/Wales"]=Array.AsReadOnly(new SpilloverLink[]{new("British Isles/Midlands",0.4m),new("British Isles/Southern England",0.4m),new("British Isles/Northern England",0.4m),new("British Isles/Ireland",0.1m)}),
            ["Japan/Chubu"]=Array.AsReadOnly(new SpilloverLink[]{new("Japan/Tohoku",0.4m),new("Japan/Kansai",0.4m),new("Japan/Kanto",0.4m),new("Japan/Chugoku",0.4m)}),
            ["Japan/Chugoku"]=Array.AsReadOnly(new SpilloverLink[]{new("Japan/Shikoku",0.4m),new("Japan/Kyushu",0.4m),new("Japan/Kansai",0.4m),new("Japan/Chubu",0.4m)}),
            ["Japan/Hokkaido"]=Array.AsReadOnly(new SpilloverLink[]{new("Japan/Tohoku",0.4m)}),
            ["Japan/Kansai"]=Array.AsReadOnly(new SpilloverLink[]{new("Japan/Chugoku",0.4m),new("Japan/Chubu",0.4m),new("Japan/Shikoku",0.4m),new("Japan/Kyushu",0.4m)}),
            ["Japan/Kanto"]=Array.AsReadOnly(new SpilloverLink[]{new("Japan/Tohoku",0.4m),new("Japan/Chubu",0.4m)}),
            ["Japan/Kyushu"]=Array.AsReadOnly(new SpilloverLink[]{new("Japan/Chugoku",0.4m),new("Japan/Shikoku",0.4m)}),
            ["Japan/Shikoku"]=Array.AsReadOnly(new SpilloverLink[]{new("Japan/Kyushu",0.4m),new("Japan/Chugoku",0.4m),new("Japan/Kansai",0.4m)}),
            ["Japan/Tohoku"]=Array.AsReadOnly(new SpilloverLink[]{new("Japan/Hokkaido",0.4m),new("Japan/Chubu",0.4m),new("Japan/Kanto",0.4m)}),
            ["Europe/Central Europe"]=Array.AsReadOnly(new SpilloverLink[]{new("Europe/Western Europe",0.2m),new("Europe/Southern Europe",0.2m),new("Europe/Northern Europe",0.15m),new("Europe/Iberia",0.1m),new("Europe/Eastern-Central Europe",0.1m)}),
            ["Europe/Eastern Europe"]=Array.AsReadOnly(new SpilloverLink[]{new("Europe/Eastern-Central Europe",0.2m)}),
            ["Europe/Eastern-Central Europe"]=Array.AsReadOnly(new SpilloverLink[]{new("Europe/Eastern Europe",0.2m),new("Europe/Central Europe",0.1m)}),
            ["Europe/Iberia"]=Array.AsReadOnly(new SpilloverLink[]{new("Europe/Western Europe",0.2m),new("Europe/Southern Mediterranean",0.2m),new("Europe/Central Europe",0.1m)}),
            ["Europe/Northern Europe"]=Array.AsReadOnly(new SpilloverLink[]{new("Europe/Central Europe",0.15m)}),
            ["Europe/Southern Europe"]=Array.AsReadOnly(new SpilloverLink[]{new("Europe/Central Europe",0.2m),new("Europe/Southern Mediterranean",0.1m)}),
            ["Europe/Southern Mediterranean"]=Array.AsReadOnly(new SpilloverLink[]{new("Europe/Western Europe",0.2m),new("Europe/Iberia",0.2m),new("Europe/Southern Europe",0.1m)}),
            ["Europe/Western Europe"]=Array.AsReadOnly(new SpilloverLink[]{new("Europe/Iberia",0.2m),new("Europe/Southern Mediterranean",0.2m),new("Europe/Central Europe",0.2m),new("Europe/Northern Europe",0.2m)}),
            ["Oceania/New South Wales"]=Array.AsReadOnly(new SpilloverLink[]{new("Oceania/Queensland",0.4m),new("Oceania/Victoria",0.4m),new("Oceania/South Australia",0.2m)}),
            ["Oceania/Queensland"]=Array.AsReadOnly(new SpilloverLink[]{new("Oceania/New South Wales",0.4m),new("Oceania/Victoria",0.4m),new("Oceania/South Australia",0.2m)}),
            ["Oceania/South Australia"]=Array.AsReadOnly(new SpilloverLink[]{new("Oceania/New South Wales",0.2m),new("Oceania/Queensland",0.2m),new("Oceania/Victoria",0.2m)}),
            ["Oceania/Victoria"]=Array.AsReadOnly(new SpilloverLink[]{new("Oceania/New South Wales",0.4m),new("Oceania/Queensland",0.4m),new("Oceania/South Australia",0.2m)}),
            ["Oceania/Western Australia"]=Array.AsReadOnly(new SpilloverLink[]{}),
            ["Oceania/Tasmania"]=Array.AsReadOnly(new SpilloverLink[]{}),
            ["Oceania/New Zealand"]=Array.AsReadOnly(new SpilloverLink[]{}),
            ["India/Northern India"]=Array.AsReadOnly(new SpilloverLink[]{new("India/Eastern India",0.25m),new("India/Southern India",0.25m),new("India/Western India",0.25m)}),
            ["India/Eastern India"]=Array.AsReadOnly(new SpilloverLink[]{new("India/Northern India",0.25m),new("India/Southern India",0.25m),new("India/Western India",0.25m)}),
            ["India/Southern India"]=Array.AsReadOnly(new SpilloverLink[]{new("India/Northern India",0.25m),new("India/Eastern India",0.25m),new("India/Western India",0.25m)}),
            ["India/Western India"]=Array.AsReadOnly(new SpilloverLink[]{new("India/Northern India",0.25m),new("India/Eastern India",0.25m),new("India/Southern India",0.25m)}),
            ["South America/Northern South America"]=Array.AsReadOnly(new SpilloverLink[]{new("South America/Andean Region",0.3m),new("South America/Other South America",0.2m),new("South America/Brazil",0.1m)}),
            ["South America/Andean Region"]=Array.AsReadOnly(new SpilloverLink[]{new("South America/Northern South America",0.3m),new("South America/Southern Cone",0.3m),new("South America/Brazil",0.1m)}),
            ["South America/Brazil"]=Array.AsReadOnly(new SpilloverLink[]{new("South America/Southern Cone",0.2m),new("South America/Andean Region",0.1m),new("South America/Northern South America",0.1m)}),
            ["South America/Southern Cone"]=Array.AsReadOnly(new SpilloverLink[]{new("South America/Andean Region",0.3m),new("South America/Brazil",0.2m)}),
            ["South America/Other South America"]=Array.AsReadOnly(new SpilloverLink[]{new("South America/Northern South America",0.2m),new("South America/Brazil",0.1m)}),
            ["Africa/North Africa"]=Array.AsReadOnly(new SpilloverLink[]{new("Africa/West Africa",0.15m),new("Asia/Western Asia",0.15m)}),
            ["Africa/West Africa"]=Array.AsReadOnly(new SpilloverLink[]{new("Africa/Central Africa",0.2m),new("Africa/North Africa",0.15m)}),
            ["Africa/Central Africa"]=Array.AsReadOnly(new SpilloverLink[]{new("Africa/West Africa",0.2m),new("Africa/East Africa",0.2m),new("Africa/Southern Africa",0.1m)}),
            ["Africa/East Africa"]=Array.AsReadOnly(new SpilloverLink[]{new("Africa/Central Africa",0.2m),new("Africa/Southern Africa",0.2m)}),
            ["Africa/Southern Africa"]=Array.AsReadOnly(new SpilloverLink[]{new("Africa/East Africa",0.2m),new("Africa/Central Africa",0.1m)}),
            ["Asia/China"]=Array.AsReadOnly(new SpilloverLink[]{new("Asia/Korea",0.2m),new("Asia/Southeast Asia",0.2m),new("Asia/Central Asia",0.1m)}),
            ["Asia/Korea"]=Array.AsReadOnly(new SpilloverLink[]{new("Asia/China",0.2m),new("Japan/Kyushu",0.1m),new("Japan/Chugoku",0.1m)}),
            ["Asia/Southeast Asia"]=Array.AsReadOnly(new SpilloverLink[]{new("Asia/China",0.2m),new("India/Eastern India",0.1m),new("India/Southern India",0.1m)}),
            ["Asia/Central Asia"]=Array.AsReadOnly(new SpilloverLink[]{new("Asia/Western Asia",0.2m),new("Asia/China",0.1m),new("India/Northern India",0.1m)}),
            ["Asia/Western Asia"]=Array.AsReadOnly(new SpilloverLink[]{new("Asia/Central Asia",0.15m),new("Africa/North Africa",0.15m),new("India/Western India",0.1m)}),
        };
        if(!rows.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(CompanySizeCalculator.RegionKeys)||
            rows.Values.Sum(x=>x.Count)!=207||rows.Any(x=>x.Value.Any(e=>e.Destination==x.Key||!rows.ContainsKey(e.Destination)||e.Rate is <=0m or >1m)||
                x.Value.Select(e=>e.Destination).Distinct(StringComparer.Ordinal).Count()!=x.Value.Count))
            throw new InvalidOperationException("Invalid canonical Spillover map.");
        return new System.Collections.ObjectModel.ReadOnlyDictionary<string,IReadOnlyList<SpilloverLink>>(rows);
    }
    public static void ValidateGeography(IReadOnlyDictionary<int,string> geography)
    {
        if(geography.Count!=72||geography.Keys.Any(x=>x<=0)||!Map.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(geography.Values))
            throw new ArgumentException("Use authoritative 72-region mapping.");
    }
    // The source snapshot is supplied by the owning pipeline; no recursion or recurring award.
    public static IReadOnlyDictionary<int,decimal> Floors(IReadOnlyDictionary<int,int> source,IReadOnlyDictionary<int,string> geography,
        decimal relativeModifier=0m)
    {
        ValidateGeography(geography);
        if(!source.Keys.ToHashSet().SetEquals(geography.Keys)||source.Values.Any(x=>x is <0 or >100)||relativeModifier<-1m)
            throw new ArgumentException("Invalid floor snapshot or modifier.");
        var reverse=geography.ToDictionary(x=>x.Value,x=>x.Key,StringComparer.Ordinal);
        var floors=geography.Keys.ToDictionary(x=>x,_=>0m);
        foreach(var (id,value) in source)
        foreach(var link in Map[geography[id]])
        {
            int target=reverse[link.Destination];
            decimal floor=value*Math.Clamp(link.Rate*(1m+relativeModifier),0m,1m);
            floors[target]=Math.Max(floors[target],floor);
        }
        return new System.Collections.ObjectModel.ReadOnlyDictionary<int,decimal>(floors);
    }
    // Explicit unresolved integer conversion; do not silently round a fractional floor.
    public static int WholeFloor(decimal floor,Func<decimal,int> fractionalRounding)
    {
        if(floor is <0m or >100m)throw new ArgumentOutOfRangeException(nameof(floor));
        int result=decimal.Truncate(floor)==floor?(int)floor:fractionalRounding(floor);
        if(result<decimal.Floor(floor)||result>decimal.Ceiling(floor))throw new InvalidOperationException("Invalid floor rounding.");
        return result;
    }
    public static IReadOnlyDictionary<int,int> CompanyFloors(IReadOnlyList<RegionalCompanyPopularity> regions,
        IReadOnlyDictionary<int,string> geography,Func<decimal,int> fractionalRounding)=>
        Floors(regions.ToDictionary(r=>r.RegionUID,r=>r.Popularity),geography).ToDictionary(x=>x.Key,x=>WholeFloor(x.Value,fractionalRounding));
}
