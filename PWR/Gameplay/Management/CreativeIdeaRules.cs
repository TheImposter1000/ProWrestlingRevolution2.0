using PWR.Gameplay.Assistant;

namespace PWR.Gameplay.Management;

public enum CreativeIdeaType : byte { CreativeFinish=1,AngleIdea=2,GimmickIdea=3,StorylineIdea=4,CharacterIdea=5 }
public enum CreativeSuccessRating { ExtremelyRisky,VeryRisky,ABigGamble,ABitOfAGamble,LikelyToSucceed,ASafeBet,ANearCertainty }
public enum CreativeIdeaOutcome { Success,Failure }
public sealed record CreativeIdea(int UID,int CompanyUID,string Name,CreativeIdeaType Type,int Success,int Restriction,DateOnly Expires);
public sealed record CreativeIdeaPurchase(CreativeEnergyState State,CreativeIdea Draft);
public sealed record CreativeActionKey(int CompanyUID,CreativeIdeaType Type,int ActionUID);
public sealed record CreativeIdeaAssignment(int IdeaUID,CreativeActionKey Action);
public sealed record CreativeAction(CreativeActionKey Key,IReadOnlyList<int> ParticipantUIDs,int? WinnerUID,int? TargetWorkerUID);
public sealed record CreativeDeployment(CreativeIdea Idea,CreativeActionKey Action,CreativeIdeaOutcome? Outcome,bool Consumed);
public sealed record CreativeIdeaDisplay(int UID,string Name,CreativeIdeaType Type,string SuccessRating,int Restriction,DateOnly Expires,bool Assigned);

public static class CreativeIdeaRules
{
    // TODO(PWR-CI2-01): Reconcile tblIdea, proposed codes, AutoNumber, CE precision and pending action UID mapping.
    // TODO(PWR-CI2-02): Approve provisional interpolation/clamping, within-band draw and expiration boundary.
    // TODO(PWR-CI2-03): Finalize eligible restriction pools, generated name policy, discard/empty pool safeguards.
    // TODO(PWR-CI2-04): Finalize worker-generated idea frequency, creative Attributes, relevant skill weights and AI deployment.
    // TODO(PWR-CI2-05): Finalize actual positive/negative modifiers for each target system and reporting.
    // TODO(PWR-CI2-06): Integrate draft purchase/accept/discard, assignment, execution, expiration, Assistant and atomic consumption.

    public static decimal Cost(CreativeIdeaType type)=>type switch
    {
        CreativeIdeaType.CreativeFinish or CreativeIdeaType.GimmickIdea=>50m,
        CreativeIdeaType.AngleIdea or CreativeIdeaType.StorylineIdea or CreativeIdeaType.CharacterIdea=>40m,
        _=>throw new ArgumentOutOfRangeException(nameof(type))
    };
    public static CreativeSuccessRating Rating(int success)
    {
        if(success is <0 or >100)throw new ArgumentOutOfRangeException(nameof(success));
        return success switch {<=24=>CreativeSuccessRating.ExtremelyRisky,<=39=>CreativeSuccessRating.VeryRisky,
            <=49=>CreativeSuccessRating.ABigGamble,<=69=>CreativeSuccessRating.ABitOfAGamble,
            <=79=>CreativeSuccessRating.LikelyToSucceed,<=89=>CreativeSuccessRating.ASafeBet,_=>CreativeSuccessRating.ANearCertainty};
    }
    public static string RatingName(CreativeSuccessRating rating)=>rating switch
    {
        CreativeSuccessRating.ExtremelyRisky=>"Extremely Risky",CreativeSuccessRating.VeryRisky=>"Very Risky",
        CreativeSuccessRating.ABigGamble=>"A Big Gamble",CreativeSuccessRating.ABitOfAGamble=>"A Bit Of A Gamble",
        CreativeSuccessRating.LikelyToSucceed=>"Likely To Succeed",CreativeSuccessRating.ASafeBet=>"A Safe Bet",
        CreativeSuccessRating.ANearCertainty=>"A Near Certainty",_=>throw new ArgumentOutOfRangeException(nameof(rating))
    };
    private static readonly decimal[] Skill30={12,12,11,30,14,13,8};
    private static readonly decimal[] Skill50={10,10,10,30,15,15,10};
    private static readonly decimal[] Skill90={6,6,8,30,17,19,14};
    private static readonly (int Min,int Max)[] Bands={(0,24),(25,39),(40,49),(50,69),(70,79),(80,89),(90,100)};
    private static readonly int[] ExpirationDays={30,60,90,120,150,180};
    private static readonly decimal[] ExpirationWeights={15,25,25,15,10,10};

    // Explicitly provisional interpolation policy, supplied by generation caller.
    public static IReadOnlyList<decimal> ProposedWeights(decimal skill)
    {
        if(skill is <0m or >100m)throw new ArgumentOutOfRangeException(nameof(skill));
        if(skill<=30m)return Array.AsReadOnly(Skill30.ToArray());
        if(skill>=90m)return Array.AsReadOnly(Skill90.ToArray());
        var low=skill<=50m?Skill30:Skill50;var high=skill<=50m?Skill50:Skill90;
        decimal ratio=skill<=50m?(skill-30m)/20m:(skill-50m)/40m;
        return Array.AsReadOnly(low.Select((v,i)=>v+(high[i]-v)*ratio).ToArray());
    }
    public static decimal AverageBookingSkill(BookingTeam team,IReadOnlyDictionary<int,decimal> skills)
    {
        var workers=BookingTeamRules.Participants(team);
        if(workers.Count==0||workers.Count>6||workers.Distinct().Count()!=workers.Count||
            workers.Any(w=>skills[w] is <0m or >100m))throw new InvalidOperationException("Invalid booking skill inputs.");
        return workers.Average(w=>skills[w]);
    }
    // Rolls are independent uniform values in [0,100). Random source supplied by simulation.
    private static decimal CheckedRoll(Func<decimal> roll)
    {
        decimal value=roll();
        if(value<0m||value>=100m)throw new ArgumentOutOfRangeException(nameof(roll));
        return value;
    }
    private static int Pick(IReadOnlyList<decimal> weights,Func<decimal> roll)
    {
        if(weights.Count==0||weights.Any(w=>w<0m)||weights.Sum()!=100m)
            throw new ArgumentException("Probability weights must total 100.");
        decimal value=CheckedRoll(roll),sum=0m;
        for(int i=0;i<weights.Count;i++){sum+=weights[i];if(value<sum)return i;}
        throw new InvalidOperationException("Invalid probability selection.");
    }
    private static int GenerateSuccess(decimal skill,Func<decimal,IReadOnlyList<decimal>> weights,
        Func<decimal> roll,Func<int,int,int> inclusiveDraw)
    {
        var probabilities=weights(skill);
        if(probabilities.Count!=Bands.Length)throw new ArgumentException("Seven success bands required.");
        var band=Bands[Pick(probabilities,roll)];
        int success=inclusiveDraw(band.Min,band.Max);
        if(success<band.Min||success>band.Max)throw new InvalidOperationException("Success draw outside selected band.");
        return success;
    }
    public static bool Available(CreativeIdea idea,DateOnly date)=>date<=idea.Expires;
    public static bool ValidName(string name)=>!string.IsNullOrWhiteSpace(name)&&name.Length<=50;
    private static void ValidateNew(int uid,int company,string name,IEnumerable<CreativeIdea> stored)
    {
        if(uid<=0||company<=0||!ValidName(name)||stored.Any(i=>i.UID==uid||
            i.CompanyUID==company&&string.Equals(i.Name,name,StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Invalid or duplicate creative idea.");
    }
    private static CreativeIdea Generate(int uid,int company,string name,CreativeIdeaType type,decimal skill,int restriction,
        DateOnly date,Func<decimal,IReadOnlyList<decimal>> weights,Func<decimal> roll,Func<int,int,int> inclusiveDraw)
    {
        _=Cost(type);
        if(skill is <0m or >100m||restriction<0)throw new ArgumentException("Invalid creative idea properties.");
        return new(uid,company,name,type,GenerateSuccess(skill,weights,roll,inclusiveDraw),restriction,
            date.AddDays(ExpirationDays[Pick(ExpirationWeights,roll)]));
    }
    // Purchase charges once and creates a draft. Accept/rename/discard must use that same paid draft.
    public static CreativeIdeaPurchase Purchase(CreativeEnergyState state,int uid,string name,CreativeIdeaType type,
        decimal averageSkill,DateOnly date,IEnumerable<CreativeIdea> stored,IReadOnlyList<int> eligibleRestrictedWorkers,
        Func<decimal,IReadOnlyList<decimal>> weights,Func<decimal> roll,Func<int,int,int> inclusiveDraw)
    {
        ValidateNew(uid,state.CompanyUID,name,stored);
        decimal cost=Cost(type);
        if(state.Balance<cost)throw new InvalidOperationException("Insufficient Creative Energy.");
        if(eligibleRestrictedWorkers.Any(w=>w<=0)||eligibleRestrictedWorkers.Distinct().Count()!=eligibleRestrictedWorkers.Count)
            throw new ArgumentException("Invalid restriction pool.");
        int restricted=0;
        if(CheckedRoll(roll)>=70m)
        {
            if(eligibleRestrictedWorkers.Count==0)throw new InvalidOperationException("Resolve empty restriction pool before purchase.");
            int index=inclusiveDraw(0,eligibleRestrictedWorkers.Count-1);
            if(index<0||index>=eligibleRestrictedWorkers.Count)throw new InvalidOperationException("Invalid restriction draw.");
            restricted=eligibleRestrictedWorkers[index];
        }
        var idea=Generate(uid,state.CompanyUID,name,type,averageSkill,restricted,date,weights,roll,inclusiveDraw);
        return new(state with {Balance=state.Balance-cost},idea);
    }
    // 023: quality revision for supported idea types; frequency and success conversion unchanged.
    // TODO(PWR-GI-15): Match Idea is not an existing type; do not reinterpret Creative Finish or Character Idea.
    public static decimal WorkerIdeaQuality(CreativeIdeaType type,decimal experience,decimal psychology)
    {
        if(experience is <0m or >100m||psychology is <0m or >100m)throw new ArgumentOutOfRangeException();
        return type switch
        {
            CreativeIdeaType.GimmickIdea=>.60m*experience+.40m*psychology,
            CreativeIdeaType.AngleIdea or CreativeIdeaType.StorylineIdea=>.60m*psychology+.40m*experience,
            _=>throw new InvalidOperationException("No revised quality formula approved for this idea type.")
        };
    }
    public static CreativeIdea GenerateWorkerIdea(int uid,int company,int worker,string name,CreativeIdeaType type,
        decimal experience,decimal psychology,bool contracted,bool approvedCreativeAttributeOpportunity,DateOnly date,IEnumerable<CreativeIdea> stored,
        Func<decimal,IReadOnlyList<decimal>> weights,Func<decimal> roll,Func<int,int,int> inclusiveDraw)
    {
        if(worker<=0||!contracted||!approvedCreativeAttributeOpportunity)throw new InvalidOperationException("No worker idea opportunity.");
        ValidateNew(uid,company,name,stored);
        return Generate(uid,company,name,type,WorkerIdeaQuality(type,experience,psychology),worker,date,weights,roll,inclusiveDraw);
    }
    public static CreativeIdea GenerateWorkerIdea(int uid,int company,int worker,string name,CreativeIdeaType type,
        decimal relevantSkill,bool contracted,bool approvedCreativeAttributeOpportunity,DateOnly date,IEnumerable<CreativeIdea> stored,
        Func<decimal,IReadOnlyList<decimal>> weights,Func<decimal> roll,Func<int,int,int> inclusiveDraw)
    {
        if(type is CreativeIdeaType.GimmickIdea or CreativeIdeaType.AngleIdea or CreativeIdeaType.StorylineIdea)
            throw new InvalidOperationException("Supply Experience and Psychology for this worker-generated idea.");
        if(worker<=0||!contracted||!approvedCreativeAttributeOpportunity)throw new InvalidOperationException("No worker idea opportunity.");
        ValidateNew(uid,company,name,stored);
        return Generate(uid,company,name,type,relevantSkill,worker,date,weights,roll,inclusiveDraw);
    }
    public static CreativeIdea Rename(CreativeIdea idea,string name,IEnumerable<CreativeIdea> stored)
    {
        if(!ValidName(name)||stored.Any(i=>i.UID!=idea.UID&&i.CompanyUID==idea.CompanyUID&&
            string.Equals(i.Name,name,StringComparison.OrdinalIgnoreCase)))throw new ArgumentException("Duplicate or invalid name.");
        return idea with {Name=name};
    }
    public static IReadOnlyList<CreativeIdea> Expire(IEnumerable<CreativeIdea> stored,DateOnly date)=>
        Array.AsReadOnly(stored.Where(i=>Available(i,date)).ToArray());
    public static IReadOnlyList<CreativeIdea> Accept(CreativeIdea draft,DateOnly date,IEnumerable<CreativeIdea> stored)
    {
        var rows=stored.ToArray();ValidateNew(draft.UID,draft.CompanyUID,draft.Name,rows);
        if(!Available(draft,date)||draft.Restriction<0)throw new InvalidOperationException("Idea unavailable.");
        _=Rating(draft.Success);_=Cost(draft.Type);
        return Array.AsReadOnly(rows.Append(draft).ToArray());
    }
    public static IReadOnlyList<CreativeIdea> Discard(int uid,int company,IEnumerable<CreativeIdea> stored)=>
        Array.AsReadOnly(stored.Where(i=>i.UID!=uid||i.CompanyUID!=company).ToArray());
    public static CreativeIdeaDisplay Display(CreativeIdea idea,IEnumerable<CreativeIdeaAssignment> assignments)=>
        new(idea.UID,idea.Name,idea.Type,RatingName(Rating(idea.Success)),idea.Restriction,idea.Expires,assignments.Any(a=>a.IdeaUID==idea.UID));
    public static AssistantCandidate? ExpiryNotice(CreativeIdea idea,DateOnly date,bool important)=>
        AssistantRules.CreativeExpiry(idea.UID,idea.Name,idea.Expires,date,false,important);

    public static bool RestrictionMet(CreativeIdea idea,CreativeAction action)=>idea.Restriction==0||
        (idea.Type switch
        {
            CreativeIdeaType.CreativeFinish=>action.WinnerUID==idea.Restriction,
            CreativeIdeaType.AngleIdea or CreativeIdeaType.StorylineIdea=>action.ParticipantUIDs.Contains(idea.Restriction),
            CreativeIdeaType.GimmickIdea or CreativeIdeaType.CharacterIdea=>action.TargetWorkerUID==idea.Restriction,
            _=>false
        });
    public static CreativeIdeaAssignment Assign(CreativeIdea idea,CreativeAction action,DateOnly date,
        IEnumerable<CreativeIdea> stored,IEnumerable<CreativeIdeaAssignment> assignments)
    {
        if(!stored.Any(i=>i==idea)||!Available(idea,date)||action.Key.ActionUID<=0||action.Key.CompanyUID!=idea.CompanyUID||
            action.Key.Type!=idea.Type||!RestrictionMet(idea,action)||
            assignments.Any(a=>a.IdeaUID==idea.UID||a.Action==action.Key))
            throw new InvalidOperationException("Idea cannot be assigned.");
        return new(idea.UID,action.Key);
    }
    public static IReadOnlyList<CreativeIdeaAssignment> CancelAssignment(CreativeActionKey action,IEnumerable<CreativeIdeaAssignment> assignments)=>
        Array.AsReadOnly(assignments.Where(a=>a.Action!=action).ToArray());
    // Execution uses the current stored collection and actual action, not its original planned details.
    // Returned consumption and effect must be committed together; both success and failure consume.
    public static CreativeDeployment Execute(CreativeIdea idea,CreativeIdeaAssignment assignment,CreativeAction actual,
        DateOnly date,IEnumerable<CreativeIdea> stored,Func<decimal> roll)
    {
        if(!stored.Any(i=>i==idea)||assignment.IdeaUID!=idea.UID||assignment.Action!=actual.Key||
            actual.Key.CompanyUID!=idea.CompanyUID||actual.Key.Type!=idea.Type||!Available(idea,date))
            throw new InvalidOperationException("Idea is no longer deployable.");
        if(!RestrictionMet(idea,actual))return new(idea,actual.Key,null,false);
        _=Rating(idea.Success);
        var outcome=CheckedRoll(roll)<idea.Success?CreativeIdeaOutcome.Success:CreativeIdeaOutcome.Failure;
        return new(idea,actual.Key,outcome,true);
    }
}
