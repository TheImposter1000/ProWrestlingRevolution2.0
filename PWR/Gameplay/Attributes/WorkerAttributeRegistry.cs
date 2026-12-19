using PWR.Gameplay.Workers;
namespace PWR.Gameplay.Attributes;

public enum AttributeCategory : byte { Personality=1,Performance=2,Addictions=3,Other=4 }
public sealed record AttributeDefinition(int AttributeUID,string Name,AttributeCategory Category,string Description,string GameplayRule,string DescriptionProvenance)
{
    public bool Primary=>AttributeUID is >=1 and <=29;
}
public sealed record AttributeAssignment(int UID,int WorkerUID,int AttributeUID,bool Hidden,bool Permanent);
public sealed record AssignmentChange(bool Accepted,IReadOnlyList<AttributeAssignment> Assignments,IReadOnlyList<int> RemovedUIDs,string? Reason);
public sealed record AttributeIssue(int AssignmentUID,string Reason);
public sealed record VisibleAttribute(string Name,string Description);
public static class WorkerAttributeRegistry
{
    private static readonly IReadOnlyDictionary<int,AttributeDefinition> data=
        new System.Collections.ObjectModel.ReadOnlyDictionary<int,AttributeDefinition>(OfficialAttributeData.Definitions().ToDictionary(x=>x.AttributeUID));
    private static readonly HashSet<(int,int)> conflicts=BuildPairs();
    private static HashSet<(int,int)> BuildPairs()
    {
        int[][] groups={Enumerable.Range(1,29).ToArray(),new[]{31,32},
            new[]{35,36},
            new[]{37,39},
            new[]{44,68},
            new[]{45,46,47},
            new[]{53,54},
            new[]{54,55},
            new[]{58,62},
            new[]{76,78},
            new[]{130,131},
            new[]{446,447},
            new[]{448,476},
            new[]{63,64,65,67},
            new[]{65,66},
            new[]{66,69},
            new[]{81,84},
            new[]{83,87},
            new[]{92,428},
            new[]{100,101},
            new[]{99,102},
            new[]{103,104},
            new[]{105,106},
            new[]{109,110},
            new[]{113,479},
            new[]{27,479},
            new[]{118,119},
            new[]{123,128},
            new[]{125,123},
            new[]{473,474},
            new[]{139,140,141,142},
            new[]{145,155},
            new[]{146,156},
            new[]{147,157},
            new[]{148,158},
            new[]{149,159},
            new[]{150,160},
            new[]{151,161},
            new[]{152,162},
            new[]{153,163},
            new[]{154,164},
            new[]{166,169},
            new[]{183,184,185,186},
            new[]{218,219},
            new[]{220,221},
            new[]{221,222},
            new[]{223,228},
            new[]{442,443},
            new[]{456,457},
            new[]{487,488},
            new[]{187,188,189,190},
            new[]{193,195},
            new[]{194,196},
            new[]{465,466},
            new[]{199,200,201,202,203},
            new[]{204,81},
            new[]{205,208},
            new[]{206,207},
            new[]{211,214},
            new[]{215,216},
            new[]{254,499},
            new[]{263,264},
            new[]{264,499},
            new[]{274,275,276},
            new[]{277,278,279},
            new[]{280,281,282},
            new[]{283,284,285},
            new[]{286,287,288},
            new[]{289,290,291},
            new[]{292,275},
            new[]{292,276},
            new[]{292,278},
            new[]{292,279},
            new[]{292,281},
            new[]{292,282},
            new[]{292,284},
            new[]{292,285},
            new[]{292,287},
            new[]{292,288},
            new[]{292,290},
            new[]{292,291},
            new[]{293,278},
            new[]{293,279},
            new[]{294,281},
            new[]{294,282},
            new[]{294,284},
            new[]{294,285},
            new[]{295,287},
            new[]{295,288},
            new[]{296,275},
            new[]{296,276},
            new[]{298,299,300,301},
            new[]{302,306},
            new[]{303,306},
            new[]{311,306},
            new[]{304,307},
            new[]{305,307},
            new[]{312,313},
            new[]{312,318},
            new[]{314,315},
            new[]{314,323},
            new[]{316,317},
            new[]{316,324},
            new[]{319,320},
            new[]{325,326},
            new[]{329,334},
            new[]{343,344},
            new[]{345,346},
            new[]{348,349},
            new[]{351,352},
            new[]{355,365},
            new[]{356,357},
            new[]{363,364},
            new[]{366,367},
            new[]{432,433},
            new[]{439,485},
            new[]{373,374},
            new[]{376,380},
            new[]{377,378},
            new[]{422,437},
            new[]{423,438},
            new[]{426,427},
            new[]{97,383},
            new[]{97,385},
            new[]{384,385},
            new[]{388,389},
            new[]{392,393},
            new[]{393,394},
            new[]{405,406},
            new[]{408,409},
            new[]{415,416},
            new[]{417,418},
            new[]{435,436}};
        var result=new HashSet<(int,int)>();
        foreach(var group in groups)for(int i=0;i<group.Length;i++)for(int j=i+1;j<group.Length;j++)
            result.Add((Math.Min(group[i],group[j]),Math.Max(group[i],group[j])));
        return result;
    }
    public static IReadOnlyDictionary<int,AttributeDefinition> Definitions=>data;
    public static AttributeDefinition Get(int uid)=>data.TryGetValue(uid,out var d)?d:throw new ArgumentOutOfRangeException(nameof(uid));
    public static bool Incompatible(int a,int b){_=Get(a);_=Get(b);return conflicts.Contains((Math.Min(a,b),Math.Max(a,b)));}
    public static IReadOnlyList<AttributeDefinition> Search(AttributeCategory? category=null,string? name=null)=>
        Array.AsReadOnly(data.Values.Where(d=>(!category.HasValue||d.Category==category)&&
            (string.IsNullOrWhiteSpace(name)||d.Name.Contains(name,StringComparison.OrdinalIgnoreCase)))
            .OrderBy(d=>d.Name,StringComparer.OrdinalIgnoreCase).ToArray());
    // Legacy import aliases only. Keep the stable Attribute UIDs and expose Producer names in the active catalogue.
    private static readonly IReadOnlyDictionary<string,int> legacyProducerNames=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase)
    {
        ["Agent Of The Old School"]=240,
        ["Agent Of Tag Teams"]=241,
        ["Agent Of Rumbles"]=242,
        ["Agent Of Epics"]=243,
        ["Agent Of Stories"]=244,
        ["Agent Of Chaos"]=245,
        ["Agent Of Comedy"]=246,
        ["Agent Of Stunt Shows"]=247,
        ["Agent Of Technique"]=248,
        ["Agent Of Spectacles"]=249,
        ["Agent Of Squashes"]=250,
        ["Agent Of Stipulations"]=251,
        ["Agent Of Development"]=252,
        ["Agent Of Drama"]=253,
        ["Future Road Agent"]=401
    };
    public static int? LegacyByName(string verifiedName)
    {
        string name=verifiedName.Trim();
        var current=data.Values.SingleOrDefault(d=>string.Equals(d.Name,name,StringComparison.OrdinalIgnoreCase));
        if(current is not null)return current.AttributeUID;
        return legacyProducerNames.TryGetValue(name,out int uid)?uid:null;
    }
    public static PrimaryPersonality? Personality(IEnumerable<AttributeAssignment> worker,bool visibleOnly=false)
    {
        var primary=worker.Where(a=>Get(a.AttributeUID).Primary).SingleOrDefault();
        if(primary is null||visibleOnly&&primary.Hidden)return null;
        // Explicit mapping through verified semantic names, not enum ordinal.
        return Enum.Parse<PrimaryPersonality>(Get(primary.AttributeUID).Name.Replace(" ",""),true);
    }
    public static IReadOnlyList<VisibleAttribute> Profile(IEnumerable<AttributeAssignment> worker)=>
        Array.AsReadOnly(worker.Where(a=>!a.Hidden).Select(a=>Get(a.AttributeUID)).OrderBy(d=>d.Name,StringComparer.OrdinalIgnoreCase)
        .Select(d=>new VisibleAttribute(d.Name,d.Description)).ToArray());
}
public static class AttributeAssignmentRules
{
    // TODO(PWR-AT-01): Physical schema and verified legacy mapping; invalid-save recovery requires approval.
    // TODO(PWR-AT-02): Actual editor/profile bindings, atomic writes, runtime effects and lifecycle reconciliation.
    public static IReadOnlyList<AttributeIssue> Validate(IReadOnlyList<AttributeAssignment> rows,IReadOnlySet<int> workers)
    {
        var issues=new List<AttributeIssue>();
        foreach(var a in rows)
        {
            if(a.UID<=0||rows.Count(x=>x.UID==a.UID)>1)issues.Add(new(a.UID,"Invalid or duplicate assignment UID."));
            if(a.WorkerUID<=0||!workers.Contains(a.WorkerUID))issues.Add(new(a.UID,"Invalid worker."));
            if(!WorkerAttributeRegistry.Definitions.ContainsKey(a.AttributeUID))issues.Add(new(a.UID,"Invalid AttributeUID."));
        }
        foreach(var g in rows.GroupBy(a=>a.WorkerUID))
        {
            var a=g.Where(x=>WorkerAttributeRegistry.Definitions.ContainsKey(x.AttributeUID)).ToArray();
            for(int i=0;i<a.Length;i++)for(int j=i+1;j<a.Length;j++)
                if(a[i].AttributeUID==a[j].AttributeUID||WorkerAttributeRegistry.Incompatible(a[i].AttributeUID,a[j].AttributeUID))
                    issues.Add(new(a[j].UID,"Duplicate or incompatible assignment; explicit correction required."));
        }
        return issues.AsReadOnly();
    }
    public static AssignmentChange Assign(IReadOnlyList<AttributeAssignment> rows,AttributeAssignment added,
        IReadOnlySet<int> workers,bool editor,Func<AttributeAssignment,bool> naturalEligibility)
    {
        _=WorkerAttributeRegistry.Get(added.AttributeUID);
        if(!workers.Contains(added.WorkerUID)||added.WorkerUID<=0||added.UID<=0)throw new ArgumentException("Invalid assignment.");
        var existing=rows.Where(a=>a.WorkerUID==added.WorkerUID).ToArray();
        if(existing.Any(a=>a.AttributeUID==added.AttributeUID))return new(false,rows,Array.Empty<int>(),"Already assigned.");
        if(rows.Any(a=>a.UID==added.UID))throw new ArgumentException("Duplicate assignment UID.");
        if(!editor&&!naturalEligibility(added))return new(false,rows,Array.Empty<int>(),"Not eligible.");
        var remove=existing.Where(a=>WorkerAttributeRegistry.Incompatible(a.AttributeUID,added.AttributeUID)).ToArray();
        if(!editor&&remove.Any(a=>a.Permanent))return new(false,rows,Array.Empty<int>(),"Permanent conflict.");
        var removed=remove.Select(a=>a.UID).ToHashSet();
        var next=rows.Where(a=>!removed.Contains(a.UID)).Append(added).ToArray();
        if(Validate(next,workers).Count>0)throw new InvalidOperationException("Correct invalid assignments before committing.");
        return new(true,Array.AsReadOnly(next),Array.AsReadOnly(removed.ToArray()),null);
    }
    public static AssignmentChange Remove(IReadOnlyList<AttributeAssignment> rows,int uid,bool editor)
    {
        var a=rows.SingleOrDefault(x=>x.UID==uid);
        if(a is null||a.Permanent&&!editor)return new(false,rows,Array.Empty<int>(),"Absent or permanent.");
        return new(true,Array.AsReadOnly(rows.Where(x=>x.UID!=uid).ToArray()),new[]{uid},null);
    }
    public static IReadOnlyList<AttributeAssignment> EditFlags(IReadOnlyList<AttributeAssignment> rows,int uid,bool hidden,bool permanent)
    {
        if(rows.Count(a=>a.UID==uid)!=1)throw new ArgumentException("Unknown or duplicate assignment.");
        return Array.AsReadOnly(rows.Select(a=>a.UID==uid?a with {Hidden=hidden,Permanent=permanent}:a).ToArray());
    }
}
