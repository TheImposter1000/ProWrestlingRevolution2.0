using PWR.Gameplay.ChildCompanies;

namespace PWR.Gameplay.CompanySizes;

// Proposed persisted transition codes; reconcile with the actual Save schema.
public enum SizeTransitionStatus : byte { None=0,WarmingUp=1,CoolingDown=2 }
public sealed record CompanySizeState(int CompanyUID,CompanySize CurrentSize,int MaximumSizeCode,
    SizeTransitionStatus TransitionStatus,DateOnly? TransitionEndDate);
public sealed record CompanySizeAdjustments(int Prestige,int Momentum,int FanLoyalty,int WorkerMorale);
public sealed record CompanySizeChange(CompanySizeState State,CompanySize PreviousSize,CompanySize CalculatedSize,
    bool Changed,CompanySizeAdjustments Adjustments,string? NewsHeadline,string? NewsBody,string? PlayerEmail);
public sealed record CompanySizeMaximumResult(CompanySizeState State,bool Accepted,string? Message);
public sealed record CompanySizeView(CompanySize CurrentSize,CompanySize CalculatedSize,int MaximumSizeCode,
    string? HomeRegion,string Milestone,SizeTransitionStatus TransitionStatus,DateOnly? TransitionEndDate,
    int RemainingDays,string Explanation,IReadOnlyList<CompanySizeCalculator.CriteriaRow> Criteria);

public static class CompanySizeRules
{
    public const int StabilizationDays=90;
    public const string InvalidMaximumMessage="The Maximum Company Size cannot be lower than your current Company Size.";
    // TODO(PWR-CS-01): Verify existing size codes, actual popularity region keys, MaximumCompanySize and proposed Save transition fields.
    // TODO(PWR-CS-02): Finalize decline policy (one tier or multiple tiers after severe losses). No default selected.
    // TODO(PWR-CS-03): Integrate exact company adjustments and worker Morale scope/bounds through existing systems.
    // TODO(PWR-CS-04): Connect operational size to all business gates, minimum child/reopening popularity and Competitive Battles.
    // TODO(PWR-CS-05): Integrate daily processing, atomic save state/effects, existing editor/interface and News/Mail.

    // The shared CompanySize enum has zero-based domain ordinals; legacy storage uses 1 through 7.
    public static int Code(CompanySize size)=>Enum.IsDefined(size)?(int)size+1:
        throw new ArgumentOutOfRangeException(nameof(size));
    public static CompanySize FromCode(int code)=>code is >=1 and <=7?(CompanySize)(code-1):
        throw new ArgumentOutOfRangeException(nameof(code));
    public static string Milestone(CompanySize size)=>size switch
    {
        CompanySize.Local=>"Starting Out",CompanySize.Territorial=>"Laying the Foundation",
        CompanySize.Regional=>"Building a Fanbase",CompanySize.National=>"Secure and Expand",
        CompanySize.Continental=>"Continental Expansion",CompanySize.International=>"International Expansion",
        CompanySize.Global=>"Global Reach",_=>throw new ArgumentOutOfRangeException(nameof(size))
    };
    private static void ValidateMaximum(int code)
    {
        if(code is <0 or >7)throw new ArgumentOutOfRangeException(nameof(code));
    }
    public static CompanySizeState PreserveSaved(CompanySizeState state)
    {
        ValidateMaximum(state.MaximumSizeCode);
        if(state.CompanyUID<=0||!Enum.IsDefined(state.CurrentSize)||!Enum.IsDefined(state.TransitionStatus)||
            state.MaximumSizeCode!=0&&state.MaximumSizeCode<Code(state.CurrentSize)||
            (state.TransitionStatus==SizeTransitionStatus.None)==state.TransitionEndDate.HasValue)
            throw new ArgumentException("Invalid operational Company Size state.");
        return state;
    }
    // Starting size uses legacy qualifications and starting maximum, without a transition or adjustments.
    public static CompanySizeState Initialize(int companyUID,string? homeRegion,IReadOnlyDictionary<string,int>? popularity,
        int maximumSizeCode)
    {
        ValidateMaximum(maximumSizeCode);
        var size=CompanySizeCalculator.Calculate(homeRegion,popularity,maximumSizeCode);
        return PreserveSaved(new(companyUID,size,maximumSizeCode,SizeTransitionStatus.None,null));
    }
    public static bool Stabilizing(CompanySizeState state,DateOnly date)=>
        state.TransitionStatus!=SizeTransitionStatus.None&&state.TransitionEndDate.HasValue&&date<state.TransitionEndDate.Value;
    public static CompanySizeMaximumResult ChangeMaximum(CompanySizeState state,int proposedCode)
    {
        PreserveSaved(state);ValidateMaximum(proposedCode);
        if(proposedCode!=0&&proposedCode<Code(state.CurrentSize))
            return new(state,false,InvalidMaximumMessage);
        return new(state with {MaximumSizeCode=proposedCode},true,null);
    }
    public static bool MeetsMinimum(CompanySizeState state,CompanySize required)=>
        Code(PreserveSaved(state).CurrentSize)>=Code(required);
    public static CompanySizeAdjustments Adjustments(bool growth)=>growth?new(5,10,5,10):new(-5,-10,-5,-10);

    // Pure transition: persist the returned state, effects, and communications in one atomic transaction
    // against the original state. Re-evaluating the updated state during stabilization has no effects.
    // No popularity, asset, contract, skill or wage mutation is performed.
    public static CompanySizeChange Evaluate(CompanySizeState state,string? homeRegion,
        IReadOnlyDictionary<string,int>? popularity,DateOnly date,string companyName,bool playerControlled,
        bool newsEnabled,bool emailEnabled,Func<CompanySize,CompanySize,CompanySize> declinePolicy)
    {
        PreserveSaved(state);
        var calculated=CompanySizeCalculator.Calculate(homeRegion,popularity);
        var capped=state.MaximumSizeCode==0?calculated:FromCode(Math.Min(Code(calculated),state.MaximumSizeCode));
        var previous=state.CurrentSize;
        CompanySizeChange Unchanged()=>new(state,previous,calculated,false,new(0,0,0,0),null,null,null);
        if(Stabilizing(state,date))return Unchanged();
        if(state.TransitionStatus!=SizeTransitionStatus.None)
            state=state with {TransitionStatus=SizeTransitionStatus.None,TransitionEndDate=null};
        if(capped==previous)return Unchanged();
        bool growth=Code(capped)>Code(previous);
        CompanySize next=growth?FromCode(Code(previous)+1):declinePolicy(previous,capped);
        if(!growth&&(!Enum.IsDefined(next)||Code(next)>=Code(previous)||Code(next)<Code(capped)))
            throw new InvalidOperationException("Decline policy must select a lower size no lower than the calculated qualification.");
        var transition=growth?SizeTransitionStatus.WarmingUp:SizeTransitionStatus.CoolingDown;
        var end=date.AddDays(StabilizationDays);
        var updated=state with {CurrentSize=next,TransitionStatus=transition,TransitionEndDate=end};
        var status=growth?"Warming Up":"Cooling Down";
        var headline=$"{companyName} {(growth?"Grows":"Declines")} to {next} Size";
        var body=$"{companyName} has changed from {previous} to {next} size. A 90 day {status} period begins on {date:dd MMMM yyyy} and ends on {end:dd MMMM yyyy}.";
        return new(updated,previous,calculated,true,Adjustments(growth),newsEnabled?headline:null,newsEnabled?body:null,
            playerControlled&&emailEnabled?body:null);
    }
    public static CompanySizeView Describe(CompanySizeState state,string? homeRegion,
        IReadOnlyDictionary<string,int>? popularity,DateOnly date)
    {
        PreserveSaved(state);
        var calculated=CompanySizeCalculator.Calculate(homeRegion,popularity);
        bool locked=Stabilizing(state,date);
        var status=locked?state.TransitionStatus:SizeTransitionStatus.None;
        var end=locked?state.TransitionEndDate:null;
        string explanation=locked?
            $"The company is {(status==SizeTransitionStatus.WarmingUp?"Warming Up":"Cooling Down")} until {end:dd MMMM yyyy}. Its operational size cannot change during this period.":
            state.MaximumSizeCode!=0&&Code(calculated)>state.MaximumSizeCode?
                $"The company's Maximum Company Size limits growth to {FromCode(state.MaximumSizeCode)}.":
                calculated==state.CurrentSize?"The company satisfies its current size requirements.":
                Code(calculated)>Code(state.CurrentSize)?"The company qualifies for growth to its next classification.":
                "The company no longer satisfies its current size requirements.";
        return new(state.CurrentSize,calculated,state.MaximumSizeCode,CompanySizeCalculator.GetHomeRegionName(homeRegion),
            Milestone(state.CurrentSize),status,end,end.HasValue?end.Value.DayNumber-date.DayNumber:0,explanation,
            CompanySizeCalculator.GetCriteriaRows(homeRegion));
    }
}
