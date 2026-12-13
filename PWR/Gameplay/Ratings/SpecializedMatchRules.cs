namespace PWR.Gameplay.Ratings;

public enum TwoOfThreeOutcome { WinnerTwoZero,WinnerTwoOneLostFirst,WinnerTwoOneWonFirst,DrawZeroZero,DrawOneOne }
public sealed record MatchFall(int Number,int WinningSide,ExactFinish Finish);
public sealed record FallResult(IReadOnlyList<MatchFall> Falls,IReadOnlyDictionary<int,int> Scores,int? WinningSide);
public sealed record EliminationParticipant(int WorkerUID,int Side,int EntryNumber,int EntrySeconds,int? EliminationSeconds,
    int? EliminationOrder,IReadOnlyList<int> EliminatedBy);
public sealed record EliminationInstructions(IReadOnlyDictionary<int,int> EntryNumbers,IReadOnlyDictionary<int,int> EliminationOrders,
    IReadOnlyDictionary<int,IReadOnlySet<int>> EliminatedBy,int? MostEliminationsUID,IReadOnlySet<int> FinalTwo,
    int? LongestSurvivorUID,IReadOnlySet<int> QuickEliminations,int? SoleSurvivorUID,IReadOnlySet<int> Survivors);
public sealed record EliminationRecord(int WorkerUID,int Side,int EntryNumber,int EntrySeconds,int? EliminationSeconds,
    int SurvivalSeconds,int? EliminationOrder,int FinalPlacement,int Eliminations,bool Survived,IReadOnlyList<int> EliminatedBy);
public sealed record EliminationResult(IReadOnlyList<EliminationRecord> Records,decimal ContradictionPenalty,
    IReadOnlyList<string> Reports);
public static class SpecializedMatchRules
{
    // TODO(PWR-MR-13): Reconcile fall generation, earlier permitted finishes, multi-side draw and fall duration rules.
    // TODO(PWR-MR-14): Finalize constrained elimination generation, simultaneous entries/side eliminations, timing,
    // shared credit and placement tie policy. Validate actual timeline before rating; no fabricated default generator.
    // TODO(PWR-MR-15): Connect historical records/aggregates, survivor and contradiction effects, actual outcome persistence.
    public static FallResult ValidateFalls(IReadOnlySet<int> sides,IReadOnlyList<MatchFall> falls,int? winningSide,
        IReadOnlySet<VictoryCondition> allowed,Func<MatchFall,bool> finishAllowed)
    {
        if(sides.Count<2||sides.Any(s=>s<=0)||winningSide.HasValue&&!sides.Contains(winningSide.Value)||
            falls.Where((f,i)=>f.Number!=i+1||!sides.Contains(f.WinningSide)||MatchBookingRules.IsDraw(f.Finish)||
                !Enum.IsDefined(f.Finish)||!finishAllowed(f)).Any()||allowed.Count==0)
            throw new InvalidOperationException("Invalid fall sequence.");
        var scores=sides.ToDictionary(s=>s,s=>falls.Count(f=>f.WinningSide==s));
        int max=scores.Values.Max();var leaders=scores.Where(p=>p.Value==max).Select(p=>p.Key).ToArray();
        if(winningSide.HasValue?(leaders.Length!=1||leaders[0]!=winningSide.Value):leaders.Length<2)
            throw new InvalidOperationException("Fall count contradicts official result.");
        return new(Array.AsReadOnly(falls.ToArray()),scores,winningSide);
    }
    public static FallResult MostFalls(IReadOnlySet<int> sides,int? winningSide,IReadOnlyDictionary<int,int> specifiedScores,
        IReadOnlySet<VictoryCondition> allowed,Func<IReadOnlyDictionary<int,int>,IReadOnlyList<MatchFall>> generate,
        Func<MatchFall,bool> finishAllowed)
    {
        if(specifiedScores.Any(p=>!sides.Contains(p.Key)||p.Value<0))throw new ArgumentException("Invalid specified score.");
        var result=ValidateFalls(sides,generate(specifiedScores),winningSide,allowed,finishAllowed);
        if(specifiedScores.Any(p=>result.Scores[p.Key]!=p.Value))throw new InvalidOperationException("Generated falls conflict with instructions.");
        return result;
    }
    public static FallResult TwoOfThree(int side1,int side2,int? winningSide,TwoOfThreeOutcome outcome,
        ExactFinish decidingFinish,IReadOnlySet<VictoryCondition> allowed,Func<int,ExactFinish> earlierFinish,
        Func<MatchFall,bool> finishAllowed)
    {
        if(side1<=0||side2<=0||side1==side2||!Enum.IsDefined(outcome)||
            winningSide.HasValue&&winningSide!=side1&&winningSide!=side2)throw new ArgumentException("Invalid two-side match.");
        bool draw=outcome is TwoOfThreeOutcome.DrawZeroZero or TwoOfThreeOutcome.DrawOneOne;
        if(draw==winningSide.HasValue||draw!=MatchBookingRules.IsDraw(decidingFinish))
            throw new InvalidOperationException("Invalid two out of three result.");
        int w=winningSide??side1,l=w==side1?side2:side1;
        int[] sequence=outcome switch
        {TwoOfThreeOutcome.WinnerTwoZero=>new[]{w,w},TwoOfThreeOutcome.WinnerTwoOneLostFirst=>new[]{l,w,w},
            TwoOfThreeOutcome.WinnerTwoOneWonFirst=>new[]{w,l,w},TwoOfThreeOutcome.DrawZeroZero=>Array.Empty<int>(),
            TwoOfThreeOutcome.DrawOneOne=>new[]{side1,side2},_=>throw new ArgumentOutOfRangeException(nameof(outcome))};
        var falls=sequence.Select((s,i)=>new MatchFall(i+1,s,!draw&&i==sequence.Length-1?decidingFinish:earlierFinish(s))).ToArray();
        return ValidateFalls(new HashSet<int>{side1,side2},falls,winningSide,allowed,finishAllowed);
    }
    public static decimal TwoOfThreeDominationPenalty(FallResult result,int dominantSide)=>
        !result.WinningSide.HasValue?.10m:result.WinningSide==dominantSide&&result.Scores.Values.Sum()==3?.05m:0m;

    public static IReadOnlyDictionary<int,int> CompleteEntryNumbers(IReadOnlySet<int> workers,IReadOnlyDictionary<int,int> specified,
        Func<IReadOnlyList<int>,IReadOnlyList<int>> orderRemaining)
    {
        if(workers.Any(w=>w<=0)||specified.Any(p=>!workers.Contains(p.Key)||p.Value<1||p.Value>workers.Count)||
            specified.Values.Distinct().Count()!=specified.Count)throw new ArgumentException("Invalid entry positions.");
        var remaining=workers.Where(w=>!specified.ContainsKey(w)).OrderBy(w=>w).ToArray();
        var ordered=orderRemaining(Array.AsReadOnly(remaining));
        if(ordered.Count!=remaining.Length||!remaining.ToHashSet().SetEquals(ordered))throw new InvalidOperationException("Invalid entry draw.");
        var numbers=Enumerable.Range(1,workers.Count).Except(specified.Values).ToArray();
        var result=specified.ToDictionary(p=>p.Key,p=>p.Value);
        for(int i=0;i<ordered.Count;i++)result.Add(ordered[i],numbers[i]);
        return result;
    }
    public static decimal EliminationDominationPenalty(int eliminationOrder,int participantCount)
    {
        if(participantCount<2||eliminationOrder<1||eliminationOrder>=participantCount)throw new ArgumentOutOfRangeException(nameof(eliminationOrder));
        decimal quarter=(decimal)eliminationOrder/participantCount;
        return quarter<=.25m?.15m:quarter<=.50m?.10m:quarter<=.75m?.05m:0m;
    }
    // Generator receives all instructions; no unapproved distributions for entry spacing, survival or attribution.
    public static EliminationResult GenerateElimination(IReadOnlyDictionary<int,int> sides,MatchRule rule,EntranceType entrance,
        int matchSeconds,int winningSide,EliminationInstructions notes,IReadOnlyDictionary<int,IndividualFocus> focus,
        Func<EliminationInstructions,IReadOnlyList<EliminationParticipant>> generator,Func<int,string> workerName)=>
        ValidateElimination(sides,rule,entrance,matchSeconds,winningSide,notes,focus,generator(notes),workerName);

    public static EliminationResult ValidateElimination(IReadOnlyDictionary<int,int> sides,MatchRule rule,EntranceType entrance,
        int matchSeconds,int winningSide,EliminationInstructions notes,IReadOnlyDictionary<int,IndividualFocus> focus,
        IReadOnlyList<EliminationParticipant> timeline,Func<int,string> workerName)
    {
        var ids=sides.Keys.ToHashSet();
        if(rule is not (MatchRule.Elimination or MatchRule.TotalElimination)||!Enum.IsDefined(entrance)||matchSeconds<=0||
            ids.Count<2||ids.Any(x=>x<=0)||sides.Values.Any(s=>s<=0)||!sides.Values.Contains(winningSide)||
            timeline.Count!=ids.Count||!ids.SetEquals(timeline.Select(t=>t.WorkerUID))||
            notes.EntryNumbers.Keys.Concat(notes.EliminationOrders.Keys).Concat(notes.EliminatedBy.Keys)
                .Concat(notes.FinalTwo).Concat(notes.QuickEliminations).Concat(notes.Survivors).Any(w=>!ids.Contains(w))||
            notes.SoleSurvivorUID.HasValue&&notes.Survivors.Count>0||
            (notes.SoleSurvivorUID.HasValue||notes.Survivors.Count>0)&&rule!=MatchRule.TotalElimination||
            entrance!=EntranceType.Timed&&(notes.EntryNumbers.Count>0||notes.LongestSurvivorUID.HasValue)||
            notes.FinalTwo.Count is not (0 or 2))
            throw new InvalidOperationException("Invalid elimination instructions.");
        var rows=timeline.ToDictionary(t=>t.WorkerUID);
        if(timeline.Any(t=>t.Side!=sides[t.WorkerUID]||t.EntryNumber<1||t.EntryNumber>ids.Count||t.EntrySeconds<0||
            t.EntrySeconds>=matchSeconds||entrance==EntranceType.Regular&&t.EntrySeconds!=0||
            t.EliminationSeconds.HasValue!=t.EliminationOrder.HasValue||
            t.EliminationSeconds.HasValue&&(t.EliminationSeconds<=t.EntrySeconds||t.EliminationSeconds>matchSeconds)||
            t.EliminatedBy.Distinct().Count()!=t.EliminatedBy.Count||t.EliminatedBy.Contains(t.WorkerUID)||
            !t.EliminationSeconds.HasValue&&t.EliminatedBy.Count>0))
            throw new InvalidOperationException("Invalid participation timeline.");
        if(timeline.Select(t=>t.EntryNumber).Distinct().Count()!=ids.Count||
            timeline.OrderBy(t=>t.EntryNumber).Zip(timeline.OrderBy(t=>t.EntryNumber).Skip(1),(a,b)=>a.EntrySeconds>b.EntrySeconds).Any(x=>x))
            throw new InvalidOperationException("Entry order contradicts entry time.");
        var eliminated=timeline.Where(t=>t.EliminationOrder.HasValue).OrderBy(t=>t.EliminationOrder).ToArray();
        var survivors=timeline.Where(t=>!t.EliminationOrder.HasValue).ToArray();
        if(survivors.Length==0||survivors.Any(t=>t.Side!=winningSide)||
            eliminated.Where((t,i)=>t.EliminationOrder!=i+1).Any()||
            eliminated.Zip(eliminated.Skip(1),(a,b)=>a.EliminationSeconds>b.EliminationSeconds).Any(x=>x)||
            notes.EntryNumbers.Any(p=>rows[p.Key].EntryNumber!=p.Value)||
            notes.EliminationOrders.Any(p=>rows[p.Key].EliminationOrder!=p.Value))
            throw new InvalidOperationException("Elimination order contradicts official result.");
        if(rule==MatchRule.Elimination&&timeline.GroupBy(t=>t.Side).Any(g=>g.Select(t=>t.EliminationSeconds).Distinct().Count()>1))
            throw new InvalidOperationException("Elimination removes an entire side together.");
        foreach(var e in eliminated)
        {
            foreach(int actor in e.EliminatedBy)
                if(!rows.TryGetValue(actor,out var a)||a.EntrySeconds>e.EliminationSeconds||
                    a.EliminationOrder.HasValue&&a.EliminationOrder<e.EliminationOrder)
                    throw new InvalidOperationException("Eliminator was not an active participant.");
            if(notes.EliminatedBy.TryGetValue(e.WorkerUID,out var required)&&!required.SetEquals(e.EliminatedBy))
                throw new InvalidOperationException("Responsible workers conflict with instructions.");
        }
        if(notes.EliminatedBy.Keys.Any(w=>!rows[w].EliminationSeconds.HasValue))
            throw new InvalidOperationException("Survivor cannot be eliminated.");
        var survivorIds=survivors.Select(t=>t.WorkerUID).ToHashSet();
        if(notes.SoleSurvivorUID.HasValue&&!survivorIds.SetEquals(new[]{notes.SoleSurvivorUID.Value})||
            notes.Survivors.Count>0&&!survivorIds.SetEquals(notes.Survivors))
            throw new InvalidOperationException("Survivors contradict instructions.");
        if(notes.FinalTwo.Count>0&&(survivors.Length!=1||eliminated.Length==0||
            !notes.FinalTwo.SetEquals(new[]{survivors[0].WorkerUID,eliminated[^1].WorkerUID})))
            throw new InvalidOperationException("Final two conflict with timeline.");
        int Duration(EliminationParticipant t)=>(t.EliminationSeconds??matchSeconds)-t.EntrySeconds;
        int Credits(int worker)=>eliminated.Count(e=>e.EliminatedBy.Contains(worker));
        if(notes.QuickEliminations.Any(w=>!rows[w].EliminationSeconds.HasValue||Duration(rows[w]) is <1 or >30)||
            notes.MostEliminationsUID is int most&&(!ids.Contains(most)||Credits(most)<timeline.Max(t=>Credits(t.WorkerUID)))||
            notes.LongestSurvivorUID is int longest&&(!ids.Contains(longest)||Duration(rows[longest])<timeline.Max(Duration)))
            throw new InvalidOperationException("Elimination records contradict instructions.");
        var records=timeline.Select(t=>new EliminationRecord(t.WorkerUID,t.Side,t.EntryNumber,t.EntrySeconds,t.EliminationSeconds,
            Duration(t),t.EliminationOrder,t.EliminationOrder.HasValue?ids.Count-t.EliminationOrder.Value+1:1,
            Credits(t.WorkerUID),!t.EliminationOrder.HasValue,Array.AsReadOnly(t.EliminatedBy.ToArray()))).ToArray();
        decimal penalty=0m;
        foreach(var r in records)
        {
            var f=focus.GetValueOrDefault(r.WorkerUID,new());
            if(f.Domination&&r.EliminationOrder.HasValue&&r.EliminationOrder.Value<ids.Count)
                penalty=Math.Max(penalty,EliminationDominationPenalty(r.EliminationOrder.Value,ids.Count));
            if(notes.QuickEliminations.Contains(r.WorkerUID))penalty=Math.Max(penalty,f.Domination?.15m:f.KeepStrong?.10m:0m);
            if(r.Survived&&survivors.Length==1&&rule==MatchRule.TotalElimination&&f.Burial)penalty=Math.Max(penalty,.15m);
        }
        var reports=new List<string>();
        if(notes.MostEliminationsUID is int m)reports.Add($"{workerName(m)} recorded the most eliminations with {Credits(m)}.");
        if(notes.LongestSurvivorUID is int l){int seconds=Duration(rows[l]);reports.Add($"{workerName(l)} was the longest survivor at {seconds/60}:{seconds%60:00}.");}
        return new(Array.AsReadOnly(records),penalty,reports.AsReadOnly());
    }
}
