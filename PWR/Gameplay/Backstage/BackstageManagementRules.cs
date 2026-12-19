using PWR.Gameplay.Management;

namespace PWR.Gameplay.Backstage;

public enum AtmosphereClassification { Toxic,Terrible,VeryPoor,Poor,BelowAverage,Average,Good,VeryGood,Excellent,Exceptional }
public sealed record AtmosphereIncidentModifiers(decimal Positive,decimal Negative);
public sealed record AtmosphereView(string LockerRoomMorale,string Description,IReadOnlyList<InfluenceNotice> NotablePersonalities,
    IReadOnlyList<InfluenceNotice> NotableRelationships,IReadOnlyList<InfluenceNotice> NotableOtherFactors);
// 016D supplies the derived term once its shared service is available; not an expiring factor.
public sealed record HeadOfTalentRelationsInfluence(int CompanyUID,int WorkerUID,decimal Points,string Description);
public sealed record AtmosphereInput(int CompanyUID,DateOnly Date,BackstageView View,int? ScheduleUID,
    IReadOnlyList<BackstageWorker> Workers,IReadOnlyList<BackstageRelationship> Relationships,OtherFactorState Factors,BackstagePolicies Policies,
    IReadOnlyList<LockerRoomRoleEffect>? LockerRoomRoles=null,HeadOfTalentRelationsInfluence? TalentRelations=null,
    IReadOnlyList<SeniorStaffRoleEffect>? SeniorStaffRoles=null,IReadOnlyList<TravelArrangementEvidence>? TravelArrangements=null,MoraleOfficerEffect? MoraleOfficer=null);
public sealed record AtmosphereResult(int CompanyUID,decimal PersonalityTotal,decimal RelationshipTotal,decimal OtherFactorTotal,
    decimal PolicyTotal,decimal Rating,AtmosphereClassification Classification,AtmosphereIncidentModifiers IncidentModifiers,
    IReadOnlyList<PersonalityInfluence> Personalities,IReadOnlyList<RelationshipInfluence> Relationships,
    IReadOnlyList<OtherFactor> ActiveFactors,AtmosphereView Presentation);

public static class BackstageManagementRules
{
    public const decimal Neutral=55m;
    // TODO(PWR-SO-10): Bind actual role and completed-travel snapshots; 016G overlap resolver implemented.
    // TODO(PWR-LR-05): Populate authoritative derived appointment inputs; 016D resolver pending.
    // TODO(PWR-BS-13): Integrate recalculation on authoritative state change, saved game load, view selection and policy save.
    // TODO(PWR-BS-14): Implement future incident probability combination, individual personality/relationship/Behaviour effects,
    // individual Morale (only if separately approved), AI and Address the Locker Room/Inspire; not implemented here.
    public static AtmosphereClassification Classify(decimal rating)=>
        (AtmosphereClassification)Math.Max(0,(int)Math.Ceiling(BackstageInfluenceRules.Score(rating)/10m)-1);
    public static string ClassificationName(AtmosphereClassification classification)=>classification switch
    {
        AtmosphereClassification.VeryPoor=>"Very Poor",AtmosphereClassification.BelowAverage=>"Below Average",
        AtmosphereClassification.VeryGood=>"Very Good",
        _ when Enum.IsDefined(classification)=>classification.ToString(),
        _=>throw new ArgumentOutOfRangeException(nameof(classification))
    };
    public static string Description(AtmosphereClassification classification)=>classification switch
    {
        AtmosphereClassification.Toxic=>"Overwhelmingly negative backstage environment",
        AtmosphereClassification.Terrible=>"Far more negative incidents, far fewer positive incidents",
        AtmosphereClassification.VeryPoor=>"Significantly more negative incidents",
        AtmosphereClassification.Poor=>"More negative incidents, fewer positive incidents",
        AtmosphereClassification.BelowAverage=>"Slightly more negative incidents",
        AtmosphereClassification.Average=>"Normal backstage interactions",
        AtmosphereClassification.Good=>"More positive incidents, fewer negative incidents",
        AtmosphereClassification.VeryGood=>"Significantly more positive incidents, fewer negative incidents",
        AtmosphereClassification.Excellent=>"Far fewer negative incidents, far more positive incidents",
        AtmosphereClassification.Exceptional=>"Overwhelmingly positive backstage environment",
        _=>throw new ArgumentOutOfRangeException(nameof(classification))
    };
    public static AtmosphereIncidentModifiers IncidentModifiers(AtmosphereClassification classification)=>classification switch
    {
        AtmosphereClassification.Toxic=>new(-.90m,1m),
        AtmosphereClassification.Terrible=>new(-.75m,.75m),
        AtmosphereClassification.VeryPoor=>new(-.50m,.50m),
        AtmosphereClassification.Poor=>new(-.25m,.25m),
        AtmosphereClassification.BelowAverage=>new(-.10m,.10m),
        AtmosphereClassification.Average=>new(0m,0m),
        AtmosphereClassification.Good=>new(.25m,-.25m),
        AtmosphereClassification.VeryGood=>new(.50m,-.50m),
        AtmosphereClassification.Excellent=>new(.75m,-.75m),
        AtmosphereClassification.Exceptional=>new(1m,-.90m),
        _=>throw new ArgumentOutOfRangeException(nameof(classification))
    };
    // Standalone relative modifier only, not the final incident probability pipeline.
    // No arbitrary cap or combination order for future individual/policy/relationship/Behaviour factors.
    public static decimal AdjustIncidentProbability(decimal baseProbability,AtmosphereClassification classification,bool positive)
    {
        if(baseProbability is <0m or >1m)throw new ArgumentOutOfRangeException(nameof(baseProbability));
        var factors=IncidentModifiers(classification);
        return baseProbability*(1m+(positive?factors.Positive:factors.Negative));
    }
    public static AtmosphereResult Evaluate(AtmosphereInput input,Func<IReadOnlyList<OtherFactor>,IReadOnlySet<string>> repeatedFactorPolicy)
    {
        if(input.CompanyUID<=0||input.Policies.CompanyUID!=input.CompanyUID||input.Factors.CompanyUID!=input.CompanyUID||
            !Enum.IsDefined(input.View)||(input.View==BackstageView.TonightsAttendees&&input.ScheduleUID is not >0)||
            input.Workers.Any(w=>w.WorkerUID<=0||string.IsNullOrWhiteSpace(w.Name))||
            input.Workers.Select(w=>w.WorkerUID).Distinct().Count()!=input.Workers.Count)
            throw new ArgumentException("Use one authoritative company and applicable worker snapshot.");
        // Attendance must already be resolved against the associated actual show, including absence and temporary talent.
        // An attendee need not be a permanent roster member. View switching never modifies roster membership.
        var applicable=input.Workers.Where(w=>input.View==BackstageView.EntireRoster?w.InApplicableRoster:w.ActuallyAttending)
            .ToDictionary(w=>w.WorkerUID);
        var personalities=applicable.Values.Select(BackstageInfluenceRules.Personality).ToArray();
        decimal p=personalities.Sum(x=>x.Weighted);
        var relationships=BackstageInfluenceRules.Relationships(applicable,input.Relationships);
        decimal r=BackstageInfluenceRules.RelationshipTotal(relationships);
        var factors=BackstageFactorRules.ActiveFactors(input.Factors,input.Date,repeatedFactorPolicy);
        decimal o=factors.Sum(f=>f.Points),b=BackstagePolicyRules.Atmosphere(input.Policies);
        // 016G: gather raw direct terms before selection and signed diminishing returns.
        var seniorEffects=SeniorStaffAppointmentRules.CheckedEffects(input.CompanyUID,input.SeniorStaffRoles??Array.Empty<SeniorStaffRoleEffect>());
        var stooge=seniorEffects.SingleOrDefault(t=>t.Position==SeniorStaffPosition.Stooge);
        if(stooge is not null&&(input.MoraleOfficer?.WorkerUID==stooge.WorkerUID||input.TalentRelations?.WorkerUID==stooge.WorkerUID||
            (input.LockerRoomRoles??Array.Empty<LockerRoomRoleEffect>()).Any(t=>t.WorkerUID==stooge.WorkerUID)))
            throw new InvalidOperationException("Incompatible company appointment projections.");
        var included=applicable.Keys.ToHashSet();
        var raw=LockerRoomAppointmentRules.RawAtmosphere(input.CompanyUID,input.LockerRoomRoles??Array.Empty<LockerRoomRoleEffect>(),
            included,input.View).ToList();
        var relations=input.TalentRelations;
        if(relations is not null)
        {
            if(relations.CompanyUID!=input.CompanyUID||relations.WorkerUID<=0||string.IsNullOrWhiteSpace(relations.Description))
                throw new ArgumentException("Use current company Head of Talent Relations influence.");
            if(included.Contains(relations.WorkerUID))raw.Add(new(input.CompanyUID,relations.WorkerUID,
                DirectAtmosphereRole.HeadOfTalentRelations,relations.Points,relations.Description));
        }
        raw.AddRange(SeniorStaffOperationsRules.RawAtmosphere(input.CompanyUID,input.View,input.ScheduleUID,input.Policies,included,
            seniorEffects,input.TravelArrangements??Array.Empty<TravelArrangementEvidence>()));
        var officer=MoraleOfficerRules.RawAtmosphere(input.CompanyUID,input.View,included,input.MoraleOfficer);
        if(officer is not null)raw.Add(officer);
        var applied=AppointmentAtmosphereRules.Resolve(input.CompanyUID,raw);
        o+=applied.Sum(t=>t.Points);
        decimal rating=Math.Clamp(Neutral+p+r+o+b,0m,100m);
        var classification=Classify(rating);
        var other=factors.Select(f=>new InfluenceNotice(f.Points>0m,f.Description,Array.Empty<int>())).ToList();
        other.AddRange(applied.Select(t=>t.Notice));
        if(b!=0m)other.Add(new(b>0m,$"The backstage rules are having a {(b>0m?"positive":"negative")} effect on morale.",Array.Empty<int>()));
        var view=new AtmosphereView(ClassificationName(classification),Description(classification),
            Array.AsReadOnly(personalities.Where(x=>x.Notice is not null).Select(x=>x.Notice!).ToArray()),
            Array.AsReadOnly(relationships.Select(x=>x.Notice).ToArray()),other.AsReadOnly());
        return new(input.CompanyUID,p,r,o,b,rating,classification,IncidentModifiers(classification),
            Array.AsReadOnly(personalities),relationships,factors,view);
    }
}
