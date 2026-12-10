namespace PWR.Gameplay.CompanyRelationships;

// Domain enums unless explicitly numbered by the specification. Never persist ordinal action codes without reconciliation.
public enum CompanyOpinionClass : byte { ExtremelyNegative=1,VeryNegative,Negative,QuiteNegative,MildlyNegative,Neutral,MildlyPositive,QuitePositive,Positive,VeryPositive,ExtremelyPositive }
public enum RelationshipAction { Friendly,WithdrawFriendly,Hostile,EndHostility,SisterCompanies,DeclareWar,Peace,
    NoStealing,EndNoStealing,TalentTrading,EndTalentTrading,ExcursionAgreement,EndExcursionAgreement,
    DevelopmentalAgreement,EndDevelopmentalAgreement,CompleteTalentTrade,CompleteExcursion,PermanentTransfer,CashBoost,ThirdPartyReaction,Recovery }
public enum RelationshipProposalType { SisterCompanies,Peace,NoStealing,TalentTrading,Excursion,Developmental,TalentTrade,TalentOffer,TalentSwap,Extension,PermanentTransfer }
public sealed record CompanyRelationship(int UID,string RecordName,int Company1,int Company2,int Company1Opinion=0,int Company2Opinion=0,
    bool Company1OwnsCompany2=false,bool Company2OwnsCompany1=false,bool Company1Friendly=false,bool Company2Friendly=false,
    bool Company1DeclaredWar=false,bool Company2DeclaredWar=false,bool Company1Hostile=false,bool Company2Hostile=false,
    bool NoStealing=false,bool Company1AcceptExcursions=false,bool Company2AcceptExcursions=false,
    bool Company1AcceptDevelopmentals=false,bool Company2AcceptDevelopmentals=false,bool SisterCompanies=false,bool TalentTrading=false);
public sealed record RelationshipHistoryEntry(int UID,int RelationshipUID,int InitiatingCompanyUID,int ReceivingCompanyUID,
    RelationshipAction ActionType,DateOnly ActionDate,int PreviousOpinion,int NewOpinion,decimal FinancialAmount,int? RelatedActionUID);
public sealed record RelationshipChange(IReadOnlyList<CompanyRelationship> Relationships,IReadOnlyList<RelationshipHistoryEntry> Entries);
public sealed record RejectedRelationshipProposal(int ProposerUID,int RecipientUID,RelationshipProposalType Type,DateOnly RejectedDate);
public sealed record RelationshipProposal(int DecisionUID,int ProposerUID,int RecipientUID,RelationshipProposalType Type,DateOnly ProposalDate);
public sealed record CashBoostResult(RelationshipChange Change,decimal SendingFunds,decimal ReceivingFunds);
public sealed record RelationshipNotice(int RecipientUID,string Subject,string Body,bool Public);
public sealed record RecruitmentPermission(bool Allowed,IReadOnlyList<int> EmployersToLeave,string? Reason);

public static class CompanyRelationshipRules
{
    // TODO(PWR-CR-01): Reconcile legacy fields, signed Save opinions, starting codes and proposed midpoint initialization.
    // TODO(PWR-CR-02): Reconcile history/action IDs, recovery checkpoint, cooldown persistence and shared decisions.
    // TODO(PWR-CR-03): Resolve sister positivity vs fixed adjustments, war/peace obligations and cooperative agreements during war.
    // TODO(PWR-CR-04): Finalize organic AI decisions, third-party opinions and public/private communications.
    // TODO(PWR-CR-05): Finalize Cash Boost significance and atomic finance integration.
    // TODO(PWR-CR-06): Integrate recruitment restrictions, existing shared employment and No Signing migration.
    public static CompanyOpinionClass Classify(int opinion)
    {
        if(opinion is <-100 or >100)throw new ArgumentOutOfRangeException(nameof(opinion));
        return opinion switch {<=-81=>CompanyOpinionClass.ExtremelyNegative,<=-61=>CompanyOpinionClass.VeryNegative,
            <=-41=>CompanyOpinionClass.Negative,<=-21=>CompanyOpinionClass.QuiteNegative,<0=>CompanyOpinionClass.MildlyNegative,
            0=>CompanyOpinionClass.Neutral,<=20=>CompanyOpinionClass.MildlyPositive,<=40=>CompanyOpinionClass.QuitePositive,
            <=60=>CompanyOpinionClass.Positive,<=80=>CompanyOpinionClass.VeryPositive,_=>CompanyOpinionClass.ExtremelyPositive};
    }
    public static int ProposedStartingOpinion(CompanyOpinionClass classification)=>
        Enum.IsDefined(classification)?((int)classification-6)*20+(classification<CompanyOpinionClass.Neutral?10:classification>CompanyOpinionClass.Neutral?-10:0):
        throw new ArgumentOutOfRangeException(nameof(classification));
    public static int AdjustOpinion(int current,int delta)=>(int)Math.Clamp((long)current+delta,-100L,100L);
    private static (int,int) Key(int a,int b)=>(Math.Min(a,b),Math.Max(a,b));
    private static bool First(CompanyRelationship r,int company)=>company==r.Company1?true:
        company==r.Company2?false:throw new ArgumentException("Company not in relationship.");
    public static int Other(CompanyRelationship r,int company)=>First(r,company)?r.Company2:r.Company1;
    public static int Opinion(CompanyRelationship r,int company)=>First(r,company)?r.Company1Opinion:r.Company2Opinion;
    public static bool Friendly(CompanyRelationship r,int company)=>First(r,company)?r.Company1Friendly:r.Company2Friendly;
    public static bool Hostile(CompanyRelationship r,int company)=>First(r,company)?r.Company1Hostile:r.Company2Hostile;
    public static bool DeclaredWar(CompanyRelationship r,int company)=>First(r,company)?r.Company1DeclaredWar:r.Company2DeclaredWar;
    public static bool AtWar(CompanyRelationship r)=>r.Company1DeclaredWar||r.Company2DeclaredWar;
    public static bool MutualWar(CompanyRelationship r)=>r.Company1DeclaredWar&&r.Company2DeclaredWar;
    public static bool AcceptsExcursions(CompanyRelationship r,int receiving)=>First(r,receiving)?r.Company1AcceptExcursions:r.Company2AcceptExcursions;
    public static bool AcceptsDevelopmentals(CompanyRelationship r,int receiving)=>First(r,receiving)?r.Company1AcceptDevelopmentals:r.Company2AcceptDevelopmentals;
    public static bool Ally(CompanyRelationship r,int company)=>r.SisterCompanies||Friendly(r,company);
    public static bool Enemy(CompanyRelationship r,int company)=>AtWar(r)||Hostile(r,company);

    public static IReadOnlyList<CompanyRelationship> Validate(IEnumerable<CompanyRelationship> relationships,IReadOnlySet<int> companies)
    {
        var rows=relationships.ToArray();
        if(rows.Any(r=>r.UID<=0||r.Company1<=0||r.Company2<=0||r.Company1==r.Company2||
            !companies.Contains(r.Company1)||!companies.Contains(r.Company2)||
            r.Company1Opinion is <-100 or >100||r.Company2Opinion is <-100 or >100||
            r.Company1OwnsCompany2&&r.Company2OwnsCompany1||
            r.SisterCompanies&&(AtWar(r)||r.Company1Hostile||r.Company2Hostile))||
            rows.Select(r=>r.UID).Distinct().Count()!=rows.Length||
            rows.Select(r=>Key(r.Company1,r.Company2)).Distinct().Count()!=rows.Length)
            throw new ArgumentException("Invalid or duplicate company relationship.");
        if(!ValidDevelopmentalNetwork(rows))throw new ArgumentException("Conflicting developmental agreements.");
        return Array.AsReadOnly(rows);
    }
    public static CompanyRelationship? Find(IEnumerable<CompanyRelationship> rows,int a,int b)=>
        rows.SingleOrDefault(r=>Key(r.Company1,r.Company2)==Key(a,b));
    public static int OpinionOf(IEnumerable<CompanyRelationship> rows,int from,int towards)=>
        Find(rows,from,towards) is {} relationship?Opinion(relationship,from):0;
    public static CompanyRelationship Initialize(CompanyRelationship editor,CompanyOpinionClass first,CompanyOpinionClass second,
        Func<CompanyOpinionClass,int> initialization)
    {
        int a=initialization(first),b=initialization(second);
        if(Classify(a)!=first||Classify(b)!=second)throw new InvalidOperationException("Starting opinion outside editor classification.");
        return editor with {Company1Opinion=a,Company2Opinion=b};
    }
    private static CompanyRelationship SetOpinion(CompanyRelationship r,int company,int value)=>
        First(r,company)?r with {Company1Opinion=value}:r with {Company2Opinion=value};
    private static CompanyRelationship Attitude(CompanyRelationship r,int company,RelationshipAction action)=>
        (First(r,company),action) switch
        {
            (true,RelationshipAction.Friendly)=>r with {Company1Friendly=true},
            (false,RelationshipAction.Friendly)=>r with {Company2Friendly=true},
            (true,RelationshipAction.WithdrawFriendly)=>r with {Company1Friendly=false},
            (false,RelationshipAction.WithdrawFriendly)=>r with {Company2Friendly=false},
            (true,RelationshipAction.Hostile)=>r with {Company1Hostile=true},
            (false,RelationshipAction.Hostile)=>r with {Company2Hostile=true},
            (true,RelationshipAction.EndHostility)=>r with {Company1Hostile=false},
            (false,RelationshipAction.EndHostility)=>r with {Company2Hostile=false},
            (true,RelationshipAction.DeclareWar)=>r with {Company1DeclaredWar=true},
            (false,RelationshipAction.DeclareWar)=>r with {Company2DeclaredWar=true},
            _=>throw new ArgumentOutOfRangeException(nameof(action))
        };
    private static CompanyRelationship ReceivingAgreement(CompanyRelationship r,int recipient,bool excursion,bool active)=>
        (First(r,recipient),excursion) switch
        {
            (true,true)=>r with {Company1AcceptExcursions=active},
            (false,true)=>r with {Company2AcceptExcursions=active},
            (true,false)=>r with {Company1AcceptDevelopmentals=active},
            _=>r with {Company2AcceptDevelopmentals=active}
        };
    public static bool ValidDevelopmentalNetwork(IEnumerable<CompanyRelationship> rows)
    {
        var edges=rows.SelectMany(r=>new[]{(From:r.Company2,To:r.Company1,Active:r.Company1AcceptDevelopmentals),
            (From:r.Company1,To:r.Company2,Active:r.Company2AcceptDevelopmentals)}).Where(e=>e.Active).ToArray();
        return edges.GroupBy(e=>e.To).All(g=>g.Count()==1)&&!edges.Any(e=>edges.Any(o=>o.From==e.To));
    }
    public static int Baseline(RelationshipAction action)=>action switch
    {
        RelationshipAction.SisterCompanies=>50,
        RelationshipAction.Friendly or RelationshipAction.NoStealing or RelationshipAction.TalentTrading=>10,
        RelationshipAction.ExcursionAgreement=>15,RelationshipAction.DevelopmentalAgreement or RelationshipAction.Peace=>20,
        RelationshipAction.CompleteTalentTrade=>2,RelationshipAction.CompleteExcursion or RelationshipAction.PermanentTransfer=>5,
        RelationshipAction.WithdrawFriendly or RelationshipAction.EndNoStealing or RelationshipAction.EndTalentTrading=>-10,
        RelationshipAction.EndExcursionAgreement=>-15,RelationshipAction.EndDevelopmentalAgreement or RelationshipAction.Hostile=>-20,
        RelationshipAction.DeclareWar=>-35,_=>throw new InvalidOperationException("No approved fixed adjustment.")
    };
    public static bool MutualAction(RelationshipAction action)=>action is RelationshipAction.SisterCompanies or RelationshipAction.Peace or
        RelationshipAction.NoStealing or RelationshipAction.TalentTrading or RelationshipAction.ExcursionAgreement or
        RelationshipAction.DevelopmentalAgreement or RelationshipAction.CompleteTalentTrade or RelationshipAction.CompleteExcursion or RelationshipAction.PermanentTransfer;
    // actionUID identifies the accepted decision or other completed action. Persist all rows and the
    // existing action completion marker together. All war propagation is calculated before returning.
    public static RelationshipChange Apply(int actionUID,int actor,int recipient,RelationshipAction action,DateOnly date,
        IEnumerable<CompanyRelationship> relationships,IReadOnlySet<int> companies,IReadOnlySet<int> processedActions,
        bool mutuallyAccepted,bool actorIsPlayer,bool peaceObligationsApproved,bool cooperationAllowed,
        Func<int> allocateRelationshipUID,Func<int> allocateHistoryUID,Func<int>? endHostilityAdjustment=null,
        int? receivingPermissionCompany=null)
    {
        var rows=Validate(relationships,companies).ToDictionary(r=>Key(r.Company1,r.Company2));
        if(actionUID<=0||actor==recipient||!companies.Contains(actor)||!companies.Contains(recipient)||
            processedActions.Contains(actionUID)||!Enum.IsDefined(action)||MutualAction(action)&&!mutuallyAccepted||
            action==RelationshipAction.SisterCompanies&&!actorIsPlayer)
            throw new InvalidOperationException("Relationship action is not authorized or already processed.");
        var entries=new List<RelationshipHistoryEntry>();var used=rows.Values.Select(r=>r.UID).ToHashSet();var historyIDs=new HashSet<int>();
        CompanyRelationship Get(int a,int b)
        {
            var key=Key(a,b);
            if(rows.TryGetValue(key,out var current))return current;
            int uid=allocateRelationshipUID();
            if(uid<=0||!used.Add(uid))throw new InvalidOperationException("Duplicate relationship identity.");
            return new(uid,$"{key.Item1} / {key.Item2}",key.Item1,key.Item2);
        }
        CompanyRelationship ChangeOpinion(CompanyRelationship r,int initiator,int receiver,int delta,RelationshipAction kind)
        {
            int previous=Opinion(r,receiver),next=AdjustOpinion(previous,delta),uid=allocateHistoryUID();
            if(uid<=0||!historyIDs.Add(uid))throw new InvalidOperationException("Invalid history identity.");
            entries.Add(new(uid,r.UID,initiator,receiver,kind,date,previous,next,0m,actionUID));
            return SetOpinion(r,receiver,next);
        }
        if(action==RelationshipAction.DeclareWar)
        {
            var queue=new Queue<(int Actor,int Recipient)>();queue.Enqueue((actor,recipient));
            var seen=new HashSet<(int,int)>();
            while(queue.Count>0)
            {
                var (a,b)=queue.Dequeue();
                if(!seen.Add((a,b)))continue;
                var r=Get(a,b);
                if(r.SisterCompanies)throw new InvalidOperationException("Sister Company obligations would create a contradictory war.");
                if(DeclaredWar(r,a))
                {
                    if(a==actor&&b==recipient)throw new InvalidOperationException("War already declared.");
                    continue;
                }
                r=ChangeOpinion(Attitude(r,a,action),a,b,Baseline(action),action);
                rows[Key(a,b)]=r;
                foreach(var ally in rows.Values.Where(x=>x.SisterCompanies&&(x.Company1==b||x.Company2==b)).Select(x=>Other(x,b)).ToArray())
                    if(ally!=a)queue.Enqueue((ally,a));
            }
        }
        else
        {
            var r=Get(actor,recipient);
            int receiving=receivingPermissionCompany??recipient;
            if(receiving!=actor&&receiving!=recipient)throw new ArgumentException("Invalid receiving company.");
            bool establishing=action is RelationshipAction.SisterCompanies or RelationshipAction.NoStealing or RelationshipAction.TalentTrading or
                RelationshipAction.ExcursionAgreement or RelationshipAction.DevelopmentalAgreement;
            if(establishing&&AtWar(r)&&!cooperationAllowed)throw new InvalidOperationException("Cooperation is not authorized during this war.");
            r=action switch
            {
                RelationshipAction.Friendly when !Friendly(r,actor)=>Attitude(r,actor,action),
                RelationshipAction.WithdrawFriendly when Friendly(r,actor)=>Attitude(r,actor,action),
                RelationshipAction.Hostile when !Hostile(r,actor)&&!r.SisterCompanies=>Attitude(r,actor,action),
                RelationshipAction.EndHostility when Hostile(r,actor)=>Attitude(r,actor,action),
                RelationshipAction.SisterCompanies when !r.SisterCompanies&&!AtWar(r)&&!r.Company1Hostile&&!r.Company2Hostile=>r with {SisterCompanies=true},
                RelationshipAction.Peace when AtWar(r)&&peaceObligationsApproved=>r with {Company1DeclaredWar=false,Company2DeclaredWar=false},
                RelationshipAction.NoStealing when !r.NoStealing=>r with {NoStealing=true},
                RelationshipAction.EndNoStealing when r.NoStealing=>r with {NoStealing=false},
                RelationshipAction.TalentTrading when !r.TalentTrading=>r with {TalentTrading=true},
                RelationshipAction.EndTalentTrading when r.TalentTrading=>r with {TalentTrading=false},
                RelationshipAction.ExcursionAgreement when !AcceptsExcursions(r,receiving)=>ReceivingAgreement(r,receiving,true,true),
                RelationshipAction.EndExcursionAgreement when AcceptsExcursions(r,receiving)=>ReceivingAgreement(r,receiving,true,false),
                RelationshipAction.DevelopmentalAgreement when !AcceptsDevelopmentals(r,receiving)=>ReceivingAgreement(r,receiving,false,true),
                // Called at effective termination after notice by the assignment service; opinion timing pending.
                RelationshipAction.EndDevelopmentalAgreement when AcceptsDevelopmentals(r,receiving)=>ReceivingAgreement(r,receiving,false,false),
                RelationshipAction.CompleteTalentTrade or RelationshipAction.CompleteExcursion or RelationshipAction.PermanentTransfer=>r,
                _=>throw new InvalidOperationException("Relationship action is unavailable.")
            };
            int delta=action==RelationshipAction.EndHostility?(endHostilityAdjustment??throw new InvalidOperationException("End-hostility adjustment pending."))():Baseline(action);
            r=ChangeOpinion(r,actor,recipient,delta,action);
            if(MutualAction(action))r=ChangeOpinion(r,recipient,actor,delta,action);
            rows[Key(actor,recipient)]=r;
        }
        return new(Validate(rows.Values,companies),entries.AsReadOnly());
    }
    // Recovery month is a completed calendar month. Caller derives meaningful interaction from actual history.
    public static CompanyRelationship RecoverMonth(CompanyRelationship r,DateOnly month,DateOnly? lastProcessedMonth,bool meaningfulInteraction)
    {
        if(month.Day!=1)throw new ArgumentException("Supply the calendar month start.");
        if(lastProcessedMonth.HasValue&&lastProcessedMonth.Value>=month||meaningfulInteraction||AtWar(r)||r.SisterCompanies)return r;
        return r with {Company1Opinion=r.Company1Opinion-Math.Sign(r.Company1Opinion),Company2Opinion=r.Company2Opinion-Math.Sign(r.Company2Opinion)};
    }
    public static bool CanPropose(int actor,int recipient,RelationshipProposalType type,DateOnly date,IEnumerable<RejectedRelationshipProposal> rejected)=>
        actor>0&&recipient>0&&actor!=recipient&&Enum.IsDefined(type)&&!rejected.Any(r=>r.ProposerUID==actor&&r.RecipientUID==recipient&&
            r.Type==type&&date<r.RejectedDate.AddDays(30));
    public static RelationshipProposal Propose(int decisionUID,int actor,int recipient,RelationshipProposalType type,DateOnly date,
        bool actorIsPlayer,IEnumerable<RejectedRelationshipProposal> rejected)
    {
        if(decisionUID<=0||!CanPropose(actor,recipient,type,date,rejected)||type==RelationshipProposalType.SisterCompanies&&!actorIsPlayer)
            throw new InvalidOperationException("Proposal unavailable or in rejection cooldown.");
        return new(decisionUID,actor,recipient,type,date);
    }
    public static RejectedRelationshipProposal Reject(RelationshipProposal proposal,DateOnly date)
    {
        if(date<proposal.ProposalDate)throw new ArgumentOutOfRangeException(nameof(date));
        return new(proposal.ProposerUID,proposal.RecipientUID,proposal.Type,date);
    }
    public static bool TradingAccess(CompanyRelationship? relationship,bool sharedTradingAlliance)=>relationship?.TalentTrading==true||sharedTradingAlliance;
    public static RecruitmentPermission Recruitment(int hiringCompany,IEnumerable<int> currentEmployers,IEnumerable<CompanyRelationship> relationships,
        bool renewal,bool authorizedTransfer,Func<int,bool> canLeaveExistingEmployer)
    {
        if(authorizedTransfer)return new(true,Array.Empty<int>(),null);
        var employers=currentEmployers.Distinct().ToArray();
        var rivals=employers.Where(c=>c!=hiringCompany).Select(c=>(Company:c,Relationship:Find(relationships,hiringCompany,c))).ToArray();
        if(renewal&&employers.Contains(hiringCompany))
            return new(true,Array.Empty<int>(),null); // Existing shared war employment is a Contracts dependency.
        if(rivals.Any(r=>r.Relationship?.NoStealing==true))return new(false,Array.Empty<int>(),"No Stealing Agreement prohibits new negotiations.");
        var leave=rivals.Where(r=>r.Relationship is {} relation&&AtWar(relation)).Select(r=>r.Company).ToArray();
        return leave.All(canLeaveExistingEmployer)?new(true,Array.AsReadOnly(leave),null):
            new(false,Array.AsReadOnly(leave),"Existing contract prevents leaving a company at war.");
    }
    public static CashBoostResult CashBoost(int actionUID,CompanyRelationship relationship,int sender,decimal amount,decimal senderFunds,
        decimal receiverFunds,DateOnly date,IReadOnlySet<int> processed,Func<decimal,int> opinionIncrease,Func<int> allocateHistoryUID)
    {
        if(actionUID<=0||processed.Contains(actionUID)||amount<=0m||amount>senderFunds)
            throw new InvalidOperationException("Cash Boost is unaffordable or already processed.");
        int recipient=Other(relationship,sender),previous=Opinion(relationship,recipient),delta=opinionIncrease(amount),uid=allocateHistoryUID();
        if(delta<0||uid<=0)throw new InvalidOperationException("Invalid contribution effect.");
        int next=AdjustOpinion(previous,delta);
        var change=new RelationshipChange(Array.AsReadOnly(new[]{SetOpinion(relationship,recipient,next)}),
            Array.AsReadOnly(new[]{new RelationshipHistoryEntry(uid,relationship.UID,sender,recipient,RelationshipAction.CashBoost,date,previous,next,amount,actionUID)}));
        return new(change,senderFunds-amount,receiverFunds+amount);
    }
    // Only a supplied context-specific reaction; no universal multiplier and no automatic neutral reaction.
    public static RelationshipHistoryEntry? ThirdPartyReaction(int uid,int originalActionUID,CompanyRelationship relation,int reactingCompany,
        DateOnly date,bool meaningfulExistingConnection,Func<int> evaluate)
    {
        if(!meaningfulExistingConnection)return null;
        if(uid<=0||originalActionUID<=0)throw new ArgumentException("Invalid reaction identity.");
        int before=Opinion(relation,reactingCompany);
        return new(uid,relation.UID,Other(relation,reactingCompany),reactingCompany,RelationshipAction.ThirdPartyReaction,date,before,AdjustOpinion(before,evaluate()),0m,originalActionUID);
    }
    public static IReadOnlyList<RelationshipNotice> Notifications(RelationshipHistoryEntry entry,string actor,string recipient,
        bool newsEnabled,bool emailEnabled,bool significant)
    {
        if(entry.ActionType is RelationshipAction.Recovery or RelationshipAction.ThirdPartyReaction)return Array.Empty<RelationshipNotice>();
        var subject=$"{actor}: {entry.ActionType}";
        var body=$"{actor} has completed the relationship action {entry.ActionType} involving {recipient}.";
        var result=new List<RelationshipNotice>();
        if(newsEnabled&&significant)result.Add(new(0,subject,body,true));
        if(emailEnabled)result.Add(new(entry.ReceivingCompanyUID,subject,body,false));
        return result.AsReadOnly();
    }
}
