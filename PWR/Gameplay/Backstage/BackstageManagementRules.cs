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
    IReadOnlyList<SeniorStaffRoleEffect>? SeniorStaffRoles=null,IReadOnlyList<TravelArrangementEvidence>? TravelArrangements=null);
public sealed record AtmosphereResult(int CompanyUID,decimal PersonalityTotal,decimal RelationshipTotal,decimal OtherFactorTotal,
    decimal PolicyTotal,decimal Rating,AtmosphereClassification Classification,AtmosphereIncidentModifiers IncidentModifiers,
    IReadOnlyList<PersonalityInfluence> Personalities,IReadOnlyList<RelationshipInfluence> Relationships,
    IReadOnlyList<OtherFactor> ActiveFactors,AtmosphereView Presentation);

public static class BackstageManagementRules
{
    public const decimal Neutral=55m;
    // TODO(PWR-SO-10): Bind actual 016E role and completed-travel snapshots; resolve cross-section overlap.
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
    public static AtmosphereResult Evaluate(AtmosphereInput input,Func<IReadOnlyList<OtherFactor>,IReadOnlySet<string>> repeatedFactorPolicy,
        Func<IReadOnlyList<SeniorStaffAtmosphereTerm>,SeniorStaffAtmosphereTerm>? oppositeSignTie=null)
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
        // 016C and 016D derived appointment terms are separate from temporary factors;
        // the caller must not duplicate them inside Factors. Apply only the actual view membership.
        var roles=LockerRoomAppointmentRules.Atmosphere(input.CompanyUID,input.LockerRoomRoles??Array.Empty<LockerRoomRoleEffect>(),
            applicable.Keys.ToHashSet());
        o+=roles.Total;
        var relations=input.TalentRelations;
        if(relations is not null)
        {
            if(relations.CompanyUID!=input.CompanyUID||relations.WorkerUID<=0||string.IsNullOrWhiteSpace(relations.Description))
                throw new ArgumentException("Use current company Head of Talent Relations influence.");
            if(applicable.ContainsKey(relations.WorkerUID))o+=relations.Points;
        }
        var senior=SeniorStaffOperationsRules.Atmosphere(input.CompanyUID,input.View,input.ScheduleUID,input.Policies,
            applicable.Keys.ToHashSet(),input.SeniorStaffRoles??Array.Empty<SeniorStaffRoleEffect>(),
            input.TravelArrangements??Array.Empty<TravelArrangementEvidence>(),oppositeSignTie);
        // PWR-SO-10: 016E internal overlap is approved; cross-section nonzero overlaps are not.
        // Do not invent a combined policy or add an absent Travel Organiser to ordinary attendance.
        var otherAppointmentWorkers=roles.Notices.SelectMany(n=>n.WorkerUIDs).ToHashSet();
        if(relations is not null&&relations.Points!=0m&&applicable.ContainsKey(relations.WorkerUID))otherAppointmentWorkers.Add(relations.WorkerUID);
        if(senior.Terms.Any(t=>otherAppointmentWorkers.Contains(t.WorkerUID)))
            throw new InvalidOperationException("Cross-section appointment Atmosphere overlap requires approved policy.");
        o+=senior.Total;
        decimal rating=Math.Clamp(Neutral+p+r+o+b,0m,100m);
        var classification=Classify(rating);
        var other=factors.Select(f=>new InfluenceNotice(f.Points>0m,f.Description,Array.Empty<int>())).ToList();
        other.AddRange(roles.Notices);
        other.AddRange(senior.Terms.Select(t=>t.Notice));
        if(relations is not null&&relations.Points!=0m&&applicable.ContainsKey(relations.WorkerUID))
            other.Add(new(relations.Points>0m,relations.Description,new[]{relations.WorkerUID}));
        if(b!=0m)other.Add(new(b>0m,$"The backstage rules are having a {(b>0m?"positive":"negative")} effect on morale.",Array.Empty<int>()));
        var view=new AtmosphereView(ClassificationName(classification),Description(classification),
            Array.AsReadOnly(personalities.Where(x=>x.Notice is not null).Select(x=>x.Notice!).ToArray()),
            Array.AsReadOnly(relationships.Select(x=>x.Notice).ToArray()),other.AsReadOnly());
        return new(input.CompanyUID,p,r,o,b,rating,classification,IncidentModifiers(classification),
            Array.AsReadOnly(personalities),relationships,factors,view);
    }
}
