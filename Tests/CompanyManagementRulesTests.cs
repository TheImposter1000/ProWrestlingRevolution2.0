using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Booking;
using PWR.Gameplay.ChildCompanies;
using PWR.Gameplay.History;
using PWR.Gameplay.Management;

namespace PWR.Tests;
[TestClass]
public sealed class CompanyManagementRulesTests
{
    private static readonly DateOnly Date=new(2026,12,8);
    private static AcquisitionCompany Company(int uid,CompanySize size,bool active=true,int? parent=null,decimal prestige=85m)=>
        new(uid,size,prestige,active,parent,Date.AddYears(-10),Enumerable.Range(1,72).ToDictionary(i=>i,_=>10m));
    private static FinancialMonth[] Distress()=>Enumerable.Range(1,3).Select(i=>new FinancialMonth(new DateOnly(Date.Year,Date.Month,1).AddMonths(-i),true)).ToArray();
    [TestMethod]
    public void AcquisitionRequiresLargerBuyerAndConsecutiveDistress()
    {
        var buyer=Company(1,CompanySize.National);var target=Company(2,CompanySize.Regional);
        Assert.IsTrue(CompanyOwnershipRules.CanAttemptAcquisition(buyer,target,AcquisitionOutcome.OperateAsChildCompany,Date,Distress()));
        Assert.IsFalse(CompanyOwnershipRules.CanAttemptAcquisition(buyer,target,AcquisitionOutcome.AcquireAssets,Date,Distress().Take(2)));
        Assert.IsFalse(CompanyOwnershipRules.CanAttemptAcquisition(buyer,target with {ParentCompanyUID=3},AcquisitionOutcome.AcquireAssets,Date,Distress()));
        Assert.IsFalse(CompanyOwnershipRules.CanAttemptAcquisition(target,buyer,AcquisitionOutcome.AcquireAssets,Date,Distress()));
        Assert.AreEqual(5_000_000m,CompanyOwnershipRules.ChildAcquisitionCost(target));
        Assert.AreEqual(3,CompanyOwnershipRules.ReopeningSizes(CompanySize.National).Count);
        var closed=target with {Active=false};
        var acquired=CompanyOwnershipRules.Acquire(1,buyer,closed,AcquisitionOutcome.OperateAsChildCompany,Date,6_000_000m,
            true,true,Array.Empty<FinancialMonth>(),Array.Empty<TransferableAsset>(),_=>throw new InvalidOperationException(),
            new[]{buyer,closed},Array.Empty<AcquisitionRecord>(),CompanySize.Local,(_,_)=>Company(9,CompanySize.Local).Popularity);
        Assert.AreEqual(1_000_000m,acquired.FundsAfter);
        Assert.AreEqual(CompanySize.Local,acquired.Target.Size);
        Assert.AreEqual((int?)1,acquired.Target.ParentCompanyUID);
        Assert.AreEqual(target.FoundingDate,acquired.Target.FoundingDate);
    }
    [TestMethod]
    public void AssetValuationExcludesPreviouslySoldPropertyAndBrandingPrice()
    {
        var assets=new[]{new TransferableAsset(1,TransferableAssetType.Championship,2,true),
            new TransferableAsset(2,TransferableAssetType.Venue,3,true),
            new TransferableAsset(3,TransferableAssetType.BrandingRights,2,true)};
        Assert.AreEqual(5000m,CompanyOwnershipRules.AssetAcquisitionCost(2,assets,_=>5000m));
        Assert.AreEqual(2,CompanyOwnershipRules.RemainingAssets(2,assets).Count);
    }
    [TestMethod]
    public void PartnersAndEmergencyContributionsUseCompanyFundsWithoutPersonalBanking()
    {
        var state=new CompanyOwnershipState(1,OwnershipType.Lifetime,10,new[]{10},null,false);
        var partner=CompanyOwnershipRules.AdmitPartner(state,11,9,25,0m,true,true,true,3,CompanyOwnershipRules.ProposedContributionPercentage);
        Assert.AreEqual(250_000_000m,partner.Contribution);
        Assert.AreEqual(OwnershipType.Partnership,partner.Ownership.Type);
        Assert.AreEqual(2,partner.Ownership.Owners.Count);
        Assert.ThrowsExactly<InvalidOperationException>(()=>CompanyOwnershipRules.AdmitPartner(partner.Ownership,11,9,25,0m,
            true,true,true,3,CompanyOwnershipRules.ProposedContributionPercentage));
        var rescue=CompanyOwnershipRules.EmergencyContribution(partner.Ownership,-100m,true,_=>500m);
        Assert.AreEqual(400m,rescue.FundsAfter);
        Assert.ThrowsExactly<InvalidOperationException>(()=>CompanyOwnershipRules.EmergencyContribution(rescue.Ownership,-100m,true,_=>500m));
        Assert.IsFalse(CompanyOwnershipRules.CanDismissCEO(state with {Type=OwnershipType.CEO},true));
    }
    [TestMethod]
    public void BookingMeetingUsesEfficiencyAndEachShowPaysOnlyOnce()
    {
        var team=new BookingTeam(1,10,new[]{11,12,13});
        var skills=new Dictionary<int,decimal>{{10,96m},{11,91m},{12,85m},{13,94m}};
        var meeting=BookingTeamRules.CalculateMeeting(team,skills,(_,s)=>s,(_,s)=>s);
        Assert.AreEqual(366m,meeting.Contributions.Sum(c=>c.BookingSkill));
        Assert.AreEqual(384.30m,meeting.Generated);
        var show=AdvanceBookingRules.CreateOccurrence(1,1,1,Date,1);
        var first=BookingTeamRules.ProcessPreShow(new(1,0m,null),show,Date,180m,true,new HashSet<int>(),()=>meeting);
        Assert.AreEqual(60m,first.Required);
        Assert.AreEqual(324.30m,first.State.Balance);
        var second=BookingTeamRules.ProcessPreShow(first.State,show with {ScheduleUID=2},Date,180m,true,new HashSet<int>{1},()=>throw new InvalidOperationException());
        Assert.AreEqual(264.30m,second.State.Balance);
        Assert.IsFalse(BookingTeamRules.ProcessPreShow(second.State,show,Date,180m,true,new HashSet<int>{1,2},()=>throw new InvalidOperationException()).Applied);
        Assert.IsFalse(BookingTeamRules.ProcessPreShow(second.State,show with {ScheduleUID=3},Date,180m,false,new HashSet<int>(),()=>throw new InvalidOperationException()).Applied);
        Assert.AreEqual(.0375m,BookingTeamRules.ShortfallPenalty(60m,15m));
        Assert.AreEqual(.15m,BookingTeamRules.ShortfallPenalty(60m,60m));
    }
    [TestMethod]
    public void TeamChangesPreserveOtherEmploymentHistory()
    {
        var team=new BookingTeam(1,10,new[]{11});
        var original=new[]{new BusinessHistoryEntry(1,11,1,BusinessEmploymentType.Executive,Date.AddDays(-1),null),
            new BusinessHistoryEntry(2,11,1,BusinessEmploymentType.CreativeTeamMember,Date.AddDays(-1),null)};
        var result=BookingTeamRules.ChangeMembers(team,Array.Empty<int>(),_=>true,Date,_=>new[]{BusinessEmploymentType.Executive},original,
            ()=>throw new InvalidOperationException());
        Assert.IsNull(result.History.Single(r=>r.UID==1).EndDate);
        Assert.AreEqual((DateOnly?)Date,result.History.Single(r=>r.UID==2).EndDate);
        Assert.IsFalse(BookingTeamRules.ValidTeam(team with {Members=new[]{10}},_=>true));
        Assert.IsFalse(BookingTeamRules.ValidTeam(team with {Members=new[]{11,12,13,14,15,16}},_=>true));
    }
}
