using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Alliances;
using PWR.Gameplay.Broadcasting;
using PWR.Gameplay.ChildCompanies;
namespace PWR.Tests;

[TestClass]
public sealed class OwnedBroadcastingRulesTests
{
    private static readonly DateOnly Date=new(2026,12,1);
    private static IReadOnlyDictionary<AllianceArea,IReadOnlyList<int>> Geography()
    {
        int start=1;var result=new Dictionary<AllianceArea,IReadOnlyList<int>>();
        foreach(var area in Enum.GetValues<AllianceArea>())
        {
            int count=OwnedBroadcasterRules.RegionCount(area);
            result[area]=Enumerable.Range(start,count).ToArray();start+=count;
        }
        return result;
    }
    private static OwnedBroadcaster Create(BroadcastType type)
    {
        var proposed=new BroadcasterDefinition(1,"Network","","",null,3,BroadcasterSize.Big,type,
            BroadcastStyle.WrestlingExclusive,WrestlingStance.HighlyPro,BroadcastRisk.Medium,
            null,null,BroadcastClosureType.HardClose,new(CompanySize.Local,null,0,0,null,0,0,0,0,0),
            new Dictionary<int,int>());
        return OwnedBroadcasterRules.Establish(proposed,CompanySize.National,Date,10000000m,
            new Dictionary<AllianceArea,CoverageLevel>{{AllianceArea.Canada,CoverageLevel.Tiny}},
            Geography(),type==BroadcastType.InternetSubscription?SubscriptionPrice.Standard:null,_=>BroadcasterSize.Big).Broadcaster;
    }
    [TestMethod]
    public void CoverageIsCategoricalAndAreaWide()
    {
        var geo=Geography();var b=Create(BroadcastType.InternetPublic);
        Assert.AreEqual(72,b.Definition.RegionalCoverage.Count);
        Assert.AreEqual(7,b.Definition.RegionalCoverage.Count(p=>p.Value==1));
        var changed=OwnedBroadcasterRules.ChangeCoverage(b,AllianceArea.Canada,CoverageLevel.VerySmall,Date,1000000m,geo);
        Assert.AreEqual(500000m,changed.FundsAfter);
        Assert.IsTrue(geo[AllianceArea.Canada].All(id=>changed.Broadcaster.Definition.RegionalCoverage[id]==2));
        var reduced=OwnedBroadcasterRules.ChangeCoverage(changed.Broadcaster,AllianceArea.Canada,CoverageLevel.None,Date,500000m,geo);
        Assert.AreEqual(500000m,reduced.FundsAfter);
        Assert.IsFalse(OwnedBroadcasterRules.CanEstablish(CompanySize.Regional));
        var resized=OwnedBroadcasterRules.SyncSize(b,CompanySize.Local,_=>BroadcasterSize.Tiny);
        Assert.AreEqual(BroadcasterSize.Tiny,resized.Definition.Size);
        Assert.AreEqual(b.Definition.RegionalCoverage,resized.Definition.RegionalCoverage);
    }
    [TestMethod]
    public void SubscriptionBillingAppliesPendingPriceOnce()
    {
        var b=Create(BroadcastType.InternetSubscription);
        b=OwnedBroadcasterRules.SchedulePrice(b,SubscriptionPrice.Premium,Date.AddDays(5));
        var first=OwnedBroadcasterRules.BillSubscription(b,Date,Array.Empty<RegionalSubscribers>(),(_,_,_,_)=>(10,0));
        Assert.AreEqual(70L,first.Active);
        Assert.AreEqual(699.30m,first.Revenue);
        var old=first.Regions.Select(r=>new RegionalSubscribers(r.Region,r.Active)).ToArray();
        var repeat=OwnedBroadcasterRules.BillSubscription(first.Broadcaster,Date,old,(_,_,_,_)=>throw new InvalidOperationException());
        Assert.IsFalse(repeat.Applied);
        var next=OwnedBroadcasterRules.BillSubscription(first.Broadcaster,Date.AddMonths(1),old,(_,_,_,_)=>(0,1));
        Assert.AreEqual(63L,next.Active);
        Assert.AreEqual(14.99m,next.Price);
        Assert.ThrowsExactly<InvalidOperationException>(()=>OwnedBroadcasterRules.SelectEventPrice(b,1,PpvPrice.Standard,Date));
        Assert.AreEqual(-100m,OwnedBroadcasterRules.Finance(BroadcastType.InternetPublic,0,0,0,100,0,0).NetProfit);
    }
    private static OriginalEpisode Episode(int id)=>new(id,id,"Episode "+id,"",new[]{10},null,EpisodeStatus.Planned);
    [TestMethod]
    public void SubscriptionProductionDoesNotAutomaticallyRelease()
    {
        var b=Create(BroadcastType.InternetSubscription);
        var p=OriginalProgrammingRules.CreateProgramme(b,1,"Series","",OriginalProgrammingType.Documentary,ProductionFormat.RecurringSeries,new[]{10},Date);
        var season=OriginalProgrammingRules.CreateSeason(p,b,1,ProductionMethod.FullSeason,new[]{Episode(1),Episode(2)});
        season=OriginalProgrammingRules.StartProduction(season,b,Date,new[]{1,2},1000m);
        season=OriginalProgrammingRules.CompleteProduction(season,b,Date.AddDays(5),new[]{1,2});
        Assert.IsTrue(season.Episodes.All(e=>e.Status==EpisodeStatus.ReadyForRelease));
        Assert.IsFalse(OriginalProgrammingRules.CanRenew(p,season));
        Assert.AreEqual(0,OriginalProgrammingRules.OnDemandCatalogue(b,season.Episodes,Date.AddDays(5)).Count);
        season=OriginalProgrammingRules.ScheduleSubscription(season,b,ReleaseStrategy.FullSeason,new[]{1,2},Date.AddDays(5),Date.AddDays(6));
        foreach(var e in season.Episodes.ToArray())
        {
            var release=OriginalProgrammingRules.Release(p,e,b,Date.AddDays(6),e.UID,false,80,100,0,new HashSet<int>());
            Assert.AreEqual(1,release.FeaturedWorkerUIDs.Count);
            season=OriginalProgrammingRules.ApplyRelease(season,release);
        }
        Assert.IsTrue(OriginalProgrammingRules.CanRenew(p,season));
        Assert.AreEqual(2,OriginalProgrammingRules.OnDemandCatalogue(b,season.Episodes,Date.AddDays(6)).Count);
    }
    [TestMethod]
    public void CommercialReleasesWeeklyAndRerunsRequireSelection()
    {
        var b=Create(BroadcastType.InternetCommercial);
        var p=OriginalProgrammingRules.CreateProgramme(b,1,"Series","",OriginalProgrammingType.InterviewShow,ProductionFormat.LimitedSeries,new[]{10},Date);
        Assert.IsFalse(OriginalProgrammingRules.SupportsMethod(b.Definition.Type,ProductionMethod.Individual));
        var season=OriginalProgrammingRules.CreateSeason(p,b,1,ProductionMethod.FullSeason,new[]{Episode(1),Episode(2)});
        season=OriginalProgrammingRules.StartProduction(season,b,Date,new[]{1,2},1000m);
        season=OriginalProgrammingRules.CompleteProduction(season,b,Date.AddDays(2),new[]{1,2});
        Assert.AreEqual(Date.AddDays(9),season.Episodes[1].ScheduledRelease);
        var e=OriginalProgrammingRules.Release(p,season.Episodes[0],b,Date.AddDays(2),1,false,70,100,20,new HashSet<int>()).Episode;
        var rotation=OriginalProgrammingRules.SetRotation(b,p,new[]{e},true,Date.AddDays(3));
        Assert.IsTrue(OriginalProgrammingRules.Rerun(b,rotation,p,e,Date.AddDays(4),2,50,10).IsRerun);
        Assert.ThrowsExactly<InvalidOperationException>(()=>OriginalProgrammingRules.Rerun(b,rotation with {Active=false},p,e,Date.AddDays(4),2,50,10));
    }
    [TestMethod]
    public void LibrariesPreserveOriginalIdentityAndRights()
    {
        var b=Create(BroadcastType.InternetSubscription);
        var l=WrestlingLibraryRules.OriginalLibrary(1,10,Date,Array.Empty<WrestlingLibrary>());
        var purchase=WrestlingLibraryRules.Purchase(l,3,Date,true,100m,1000m);
        Assert.AreEqual(10,purchase.Library.OriginalCompanyUID);
        Assert.AreEqual(900m,purchase.FundsAfter);
        Assert.IsFalse(WrestlingLibraryRules.CanPurchase(purchase.Library,4,true));
        Assert.AreEqual(1,WrestlingLibraryRules.Available(b,new[]{purchase.Library},new HashSet<int>{3},Array.Empty<LibraryAgreement>(),Date).Count);
        var a=new LibraryAgreement(1,1,10,3,Date,Date.AddMonths(1),100,100,true,true);
        Assert.IsTrue(WrestlingLibraryRules.CanLicense(l,a,true,Array.Empty<LibraryAgreement>()));
        Assert.IsFalse(WrestlingLibraryRules.CanLicense(l,a with {UID=2,LicenseeCompanyUID=4},true,new[]{a}));
        Assert.IsTrue(WrestlingLibraryRules.HasRights(l,new HashSet<int>{3},new[]{a},Date));
        Assert.IsFalse(WrestlingLibraryRules.HasRights(l,new HashSet<int>{3},new[]{a},a.ExpiryDate));
        Assert.AreEqual(100m,WrestlingLibraryRules.Value(new(20,5,Array.Empty<decimal>(),Array.Empty<int>()),(_,_)=>100m,_=>0m));
        Assert.AreEqual(100m,WrestlingLibraryRules.CatalogueValue(new[]{l,l},_=>100m));
    }
    [TestMethod]
    public void BroadcasterProfileAndProgrammeEpisodeDescriptionUseSharedLimit()
    {
        var text=new string('a',5000);
        var b=Create(BroadcastType.InternetSubscription);
        var proposed=b.Definition with {Profile=text};
        var coverage=new Dictionary<AllianceArea,CoverageLevel>{{AllianceArea.Canada,CoverageLevel.Tiny}};
        Assert.AreEqual(text,OwnedBroadcasterRules.Establish(proposed,CompanySize.National,Date,10000000m,
            coverage,Geography(),SubscriptionPrice.Standard,_=>BroadcasterSize.Big).Broadcaster.Definition.Profile);
        Assert.ThrowsExactly<ArgumentException>(()=>OwnedBroadcasterRules.Establish(proposed with {Profile=text+"!"},CompanySize.National,Date,10000000m,
            coverage,Geography(),SubscriptionPrice.Standard,_=>BroadcasterSize.Big));
        var p=OriginalProgrammingRules.CreateProgramme(b,1,"Series",text,OriginalProgrammingType.Documentary,ProductionFormat.RecurringSeries,new[]{10},Date);
        Assert.AreEqual(text,p.Description);
        Assert.ThrowsExactly<ArgumentException>(()=>OriginalProgrammingRules.CreateProgramme(b,2,"Series",text+"!",OriginalProgrammingType.Documentary,ProductionFormat.RecurringSeries,new[]{10},Date));
        var ep=Episode(1) with {Description=text};
        Assert.AreEqual(text,OriginalProgrammingRules.CreateSeason(p,b,1,ProductionMethod.FullSeason,new[]{ep}).Episodes.Single().Description);
        Assert.ThrowsExactly<ArgumentException>(()=>OriginalProgrammingRules.CreateSeason(p,b,2,ProductionMethod.FullSeason,new[]{ep with {Description=text+"!"}}));
    }
}
