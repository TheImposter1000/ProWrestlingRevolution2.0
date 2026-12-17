using PWR.Gameplay.Backstage;

namespace PWR.Gameplay.Management;

// Ordered by approved same-sign tie priority. These are logical identities, not database codes.
public enum DirectAtmosphereRole { HeadOfTalentRelations,MoraleOfficer,LockerRoomLeader,ChiefEnforcer,SeniorRoadAgent,SeniorReferee,TravelOrganiser }
public sealed record DirectAppointmentTerm(int CompanyUID,int WorkerUID,DirectAtmosphereRole Role,decimal Points,string Description)
{
    public InfluenceNotice Notice=>new(Points>0m,Description,new[]{WorkerUID});
}
public static class AppointmentAtmosphereRules
{
    // TODO(PWR-SO-10): Bind the actual company roster/show and completed-arrangement evidence.
    // 016G now resolves raw cross-role overlap; no remaining design decision for direct terms.
    public static IReadOnlyList<DirectAppointmentTerm> Resolve(int company,IEnumerable<DirectAppointmentTerm> raw)
    {
        var rows=raw.ToArray();
        if(company<=0||rows.Any(t=>t.CompanyUID!=company||t.WorkerUID<=0||!Enum.IsDefined(t.Role)||string.IsNullOrWhiteSpace(t.Description))||
            rows.Select(t=>(t.WorkerUID,t.Role)).Distinct().Count()!=rows.Length)
            throw new ArgumentException("Use one raw applicable term per actual company appointment.");
        foreach(var role in Enum.GetValues<DirectAtmosphereRole>())
        {
            int capacity=role==DirectAtmosphereRole.LockerRoomLeader?5:role==DirectAtmosphereRole.ChiefEnforcer?3:1;
            if(rows.Count(t=>t.Role==role)>capacity)throw new ArgumentException("Appointment capacity exceeded.");
        }
        var retained=rows.Where(t=>t.Points!=0m).GroupBy(t=>t.WorkerUID)
            .Select(g=>g.OrderByDescending(t=>Math.Abs(t.Points)).ThenBy(t=>t.Points>0m?1:0).ThenBy(t=>t.Role).First()).ToArray();
        var result=new List<DirectAppointmentTerm>();
        result.AddRange(retained.Where(t=>t.Role is not (DirectAtmosphereRole.LockerRoomLeader or DirectAtmosphereRole.ChiefEnforcer)));
        foreach(var role in new[]{DirectAtmosphereRole.LockerRoomLeader,DirectAtmosphereRole.ChiefEnforcer})
        {
            var weights=role==DirectAtmosphereRole.LockerRoomLeader?new[]{1m,.75m,.50m,.25m,.10m}:new[]{1m,.50m,.25m};
            foreach(int sign in new[]{1,-1})
            {
                var ranked=retained.Where(t=>t.Role==role&&Math.Sign(t.Points)==sign)
                    .OrderByDescending(t=>Math.Abs(t.Points)).ThenBy(t=>t.WorkerUID).ToArray();
                result.AddRange(ranked.Select((t,i)=>t with {Points=t.Points*weights[i]}));
            }
        }
        return result.AsReadOnly();
    }
}
