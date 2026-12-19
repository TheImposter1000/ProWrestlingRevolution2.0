using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Preferences;
using PWR.Booking;
using PWR.Gameplay.Management;
using PWR.Gameplay.Backstage;
using PWR.Gameplay.Morale;
using PWR.Gameplay.Momentum;

namespace PWR.Tests;
[TestClass]
public sealed class PlayerPreferenceRulesTests
{
    private static readonly PresentationPreferences Verified=new(true,false,true,false,true); // test fixture, not approved defaults
    private static PreferenceSettings Defaults()=>PlayerPreferenceRules.NewGame(Verified);
    private static PlayerPreferenceContext Context(PreferenceSettings settings)=>PlayerPreferenceRules.ForManagement(new(1,settings),15);
    [TestMethod]
    public void ApprovedCatalogueAndNewGameDefaults()
    {
        Assert.AreEqual(25,Enum.GetValues<PlayerPreference>().Length);
        Assert.AreEqual(20,PlayerPreferenceRules.Gameplay.Count);
        Assert.AreEqual(5,PlayerPreferenceRules.Presentation.Count);
        Assert.IsTrue(PlayerPreferenceRules.Gameplay.All(p=>PlayerPreferenceRules.Selected(Defaults(),p)));
        Assert.AreEqual(Verified,Defaults().Presentation);
        Assert.IsFalse(Enum.GetNames<PlayerPreference>().Contains("RandomBackstageIncidents"));
        Assert.IsFalse(Enum.GetNames<PlayerPreference>().Contains("DisplayGeneratedWorkers"));
    }
    [TestMethod]
    public void ScopeAndNeutralValuesPreserveOtherCompanies()
    {
        var p=Context(Defaults() with {Morale=false,Momentum=false,StorylineHeatEffects=false,CrowdManagement=false,BackstageAtmosphere=false});
        Assert.AreEqual(55m,PlayerPreferenceRules.EffectiveMorale(p,15,20m));
        Assert.AreEqual(20m,PlayerPreferenceRules.EffectiveMorale(p,16,20m));
        Assert.AreEqual(50m,PlayerPreferenceRules.EffectiveStorylineHeat(p,15,90m));
        Assert.AreEqual(50m,PlayerPreferenceRules.EffectiveCrowdHeat(p,15,90m));
        Assert.AreEqual(1m,PlayerPreferenceRules.MomentumPopularityFactor(p,15,1.2m));
        Assert.AreEqual(1.2m,PlayerPreferenceRules.MomentumPopularityFactor(p,16,1.2m));
        var atmosphere=new AtmosphereIncidentModifiers(-.5m,.5m);
        Assert.AreEqual(new AtmosphereIncidentModifiers(0m,0m),PlayerPreferenceRules.Atmosphere(p,15,atmosphere));
        Assert.AreEqual(atmosphere,PlayerPreferenceRules.Atmosphere(p,16,atmosphere));
    }
    [TestMethod]
    public void CurrentSaveAndFutureDefaultsAreIndependent()
    {
        var original=new PlayerPreferenceState(1,Defaults());
        var selected=original.Settings with {Morale=false,Presentation=Verified with {OveruseWarnings=true}};
        var saved=PlayerPreferenceRules.SavePreferences(original,selected);
        Assert.IsTrue(original.Settings.Morale);Assert.IsFalse(saved.Settings.Morale);
        Assert.IsTrue(PlayerPreferenceRules.NewGame(Verified).Morale);
        var future=PlayerPreferenceRules.UseAsDefaultSettings(saved.Settings);
        Assert.IsFalse(PlayerPreferenceRules.NewGame(Verified,future).Morale);
        Assert.IsTrue(original.Settings.Morale);
        Assert.IsTrue(PlayerPreferenceRules.Visible(saved,PlayerPreference.OveruseWarnings));
        Assert.IsTrue(PlayerPreferenceRules.Enabled(Context(saved.Settings),15,PlayerPreference.OverusePenalties));
    }
    [TestMethod]
    public void AnnouncementBonusesAndPenaltiesAreIndependent()
    {
        var p=Context(Defaults() with {AdvanceBookingBonuses=false});
        Assert.AreEqual(new AdvanceBookingEffects(false,true,true),AdvanceBookingRules.Effects(p,15,true,false));
        var q=Context(Defaults() with {AdvanceBookingPenalties=false});
        Assert.AreEqual(new AdvanceBookingEffects(true,false,false),AdvanceBookingRules.Effects(q,15,true,false));
        Assert.AreEqual(new AdvanceBookingEffects(true,true,true),AdvanceBookingRules.Effects(q,16,true,false));
        Assert.AreEqual(new AdvanceBookingEffects(false,false,false),AdvanceBookingRules.Effects(q,15,false,false));
    }
    [TestMethod]
    public void DisabledCreativeRequirementPreservesBalanceAndIdeaCost()
    {
        var date=new DateOnly(2026,4,10);
        var state=new CreativeEnergyState(15,100m,date);
        var show=AdvanceBookingRules.CreateOccurrence(5,15,1,date,8);
        var result=BookingTeamRules.ProcessPreShow(state,show,date,120m,true,new HashSet<int>(),
            ()=>throw new InvalidOperationException("Already met today."),Context(Defaults() with {CreativeEnergyRequirements=false}));
        Assert.AreEqual(0m,result.Required);Assert.AreEqual(0m,result.Spent);
        Assert.AreEqual(0m,result.PenaltyFraction);Assert.AreEqual(100m,result.State.Balance);
        Assert.AreEqual(50m,CreativeIdeaRules.Cost(CreativeIdeaType.CreativeFinish));
    }
    [TestMethod]
    public void MoraleAndMomentumSnapshotsKeepActualState()
    {
        var date=new DateOnly(2026,4,10);
        var morale=new MoraleSnapshot(15,date,true,new Dictionary<int,decimal>{{7,20m}});
        var disabled=Context(Defaults() with {Morale=false,Momentum=false});
        var effective=PlayerPreferenceRules.Morale(disabled,15,morale)!;
        Assert.AreEqual(55m,effective.For(7));Assert.AreEqual(20m,effective.Values[7]);
        Assert.AreEqual(20m,morale.For(7));
        var momentum=new MomentumSnapshot(15,new Dictionary<int,WorkerMomentumState>(),true);
        var effectiveMomentum=PlayerPreferenceRules.Momentum(disabled,15,momentum)!;
        Assert.AreEqual(0m,effectiveMomentum.Crowd(7));Assert.AreEqual(1m,effectiveMomentum.Popularity(7,1m));
        Assert.IsTrue(momentum.Enabled);
    }
}
