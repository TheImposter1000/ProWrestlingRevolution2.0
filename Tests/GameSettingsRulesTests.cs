using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.GameSettings;
using PWR.Gameplay.Broadcasting;
using PWR.Simulation;

namespace PWR.Tests;
[TestClass]
public sealed class GameSettingsRulesTests
{
    [TestMethod]
    public void ApprovedDefaultsAndSeparateFrequencyLookups()
    {
        var s=GameSettingsRules.NewGame(1,"Default");
        Assert.AreEqual(26,typeof(WorldGameSettings).GetProperties().Length);
        Assert.AreEqual(OccurrenceFrequency.Normal,s.World.InjuryFrequency);
        Assert.AreEqual(OccurrenceFrequency.Normal,s.World.RandomEventFrequency);
        Assert.AreEqual(RandomDeathFrequency.Normal,s.World.DeathFrequency);
        Assert.AreEqual(RestrictedAreas.Partial,s.World.Restrictions);
        Assert.IsTrue(s.Player.AutoSave);Assert.IsTrue(s.World.StopForMail);Assert.IsFalse(s.World.ReturnToOffice);
        Assert.IsFalse(s.World.BoomBust);Assert.IsFalse(s.World.PictureRequirement);
        Assert.IsTrue(s.World.NewWorkerHighlights);Assert.IsTrue(s.World.AnnualBackup);
        Assert.AreEqual(5,Enum.GetValues<OccurrenceFrequency>().Length);Assert.AreEqual(4,Enum.GetValues<RandomDeathFrequency>().Length);
        Assert.ThrowsExactly<ArgumentException>(()=>GameSettingsRules.Validate(s.World with {DeathFrequency=(RandomDeathFrequency)4}));
        Assert.ThrowsExactly<ArgumentException>(()=>GameSettingsRules.Validate(s.World with {Restrictions=(RestrictedAreas)3}));
    }
    [TestMethod]
    public void IndependentSourceGatesAndPreservation()
    {
        var s=new WorldGameSettings("Default",InjuryFrequency:OccurrenceFrequency.None,RandomEventFrequency:OccurrenceFrequency.None,
            DeathFrequency:RandomDeathFrequency.None,OrganicWorkerGeneration:false,Graduation:false,NewWorkerHighlights:false,
            CompanyRankingEffects:false,OrganicBiographies:false);
        Assert.IsFalse(GameSettingsRules.AllowsNewInjury(s));Assert.IsFalse(GameSettingsRules.AllowsRandomWorldEvent(s));
        Assert.IsFalse(GameSettingsRules.AllowsRandomDeath(s));
        Assert.IsFalse(GameSettingsRules.AllowsGeneration(s,GenerationSource.OrganicWorker));
        Assert.IsTrue(GameSettingsRules.AllowsGeneration(s,GenerationSource.Regeneration));
        Assert.IsFalse(GameSettingsRules.AllowsGeneration(s,GenerationSource.GeneratedGraduate));
        Assert.IsTrue(GameSettingsRules.AllowsGeneration(s,GenerationSource.PredefinedEntrant));
        Assert.IsTrue(GameSettingsRules.PictureAllowsIntroduction(s,true,false));
        Assert.IsFalse(GameSettingsRules.PictureAllowsIntroduction(s with {PictureRequirement=true},true,false));
        Assert.IsFalse(GameSettingsRules.AllowsNewWorkerHighlight(s,true,false));
        Assert.IsFalse(GameSettingsRules.AllowsNewWorkerHighlight(s with {NewWorkerHighlights=true},true,true));
        Assert.IsTrue(GameSettingsRules.AllowsNewWorkerHighlight(s with {NewWorkerHighlights=true},true,false));
        Assert.AreEqual(0m,GameSettingsRules.RankingEffect(s,.1m));
    }
    [TestMethod]
    public void BroadcastConversionOnlyAndPositiveUnits()
    {
        var audience=new BroadcastAudience(1500000,1000000);
        var s=new WorldGameSettings("Default");
        Assert.AreEqual(new BroadcastDisplayRatings(2m,2m),GameSettingsRules.DisplayRatings(s,audience));
        Assert.AreEqual(new BroadcastDisplayRatings(3m,4m),GameSettingsRules.DisplayRatings(s with {TV_Rating_Unit=500000,PPV_Rating_Unit=250000},audience));
        Assert.AreEqual(1500000L,audience.Viewers);Assert.AreEqual((long?)1000000L,audience.PayPerViewPurchases);
        Assert.IsNull(GameSettingsRules.DisplayRatings(s,new BroadcastAudience(1,null)).PayPerViewRating);
        Assert.ThrowsExactly<ArgumentException>(()=>GameSettingsRules.DisplayRatings(s with {TV_Rating_Unit=0},audience));
    }
    [TestMethod]
    public void SaveAndDefaultOperationsAreSeparateAndPicturesRevalidated()
    {
        var original=GameSettingsRules.NewGame(1,"Original");
        var selected=original with {World=original.World with {StopForMail=false},Player=original.Player with {AutoSave=false}};
        var saved=GameSettingsRules.SaveSettings(original,selected);
        Assert.IsTrue(original.World.StopForMail);Assert.IsTrue(original.Player.AutoSave);
        Assert.IsTrue(GameSettingsRules.NewGame(2,"Other").World.StopForMail);
        var defaults=GameSettingsRules.SetAsDefault(saved);
        var next=GameSettingsRules.NewGame(2,"Other",defaults,_=>false);
        Assert.AreEqual(2,next.Player.PlayerUID);Assert.IsFalse(next.Player.AutoSave);Assert.IsFalse(next.World.StopForMail);
        Assert.AreEqual("Other",next.World.PictureFolder);
        Assert.AreEqual("Original",GameSettingsRules.NewGame(2,"Other",defaults,_=>true).World.PictureFolder);
        Assert.ThrowsExactly<InvalidOperationException>(()=>GameSettingsRules.SaveSettings(original,next));
    }
    [TestMethod]
    public void VisualAndBiographyRules()
    {
        var s=new WorldGameSettings("Default");
        Assert.AreEqual(BackdropFallback.DefaultBackdrop,GameSettingsRules.MissingBackdrop(s));
        Assert.AreEqual(BackdropFallback.AssociatedLogo,GameSettingsRules.MissingBackdrop(s with {DefaultBackdrop=false}));
        Assert.AreEqual(BackdropFallback.Hidden,GameSettingsRules.MissingBackdrop(s with {BackgroundLogos=false}));
        Assert.IsTrue(GameSettingsRules.AllowsOrganicBiography(s,true,false));
        Assert.IsFalse(GameSettingsRules.AllowsOrganicBiography(s,true,true));
        Assert.IsFalse(GameSettingsRules.AllowsOrganicBiography(s,false,false));
        Assert.AreEqual(5000,GameSettingsRules.ValidateGeneratedBiography(new string('a',5000)).Length);
        Assert.ThrowsExactly<ArgumentException>(()=>GameSettingsRules.ValidateGeneratedBiography(new string('a',5001)));
    }
    [TestMethod]
    public void SafeCompletedBoundaryRequests()
    {
        var start=new DateOnly(2026,1,1);var pm=new GameClock(new DateOnly(2026,12,31),start,GamePhase.PM);
        var am=new GameClock(new DateOnly(2027,1,1),start,GamePhase.AM);
        Assert.AreEqual(new CompletedBoundarySaveRequest(am,false,2027),GameSettingsRules.CompletedBoundary(pm,am,false,true));
        Assert.AreEqual(new CompletedBoundarySaveRequest(am,true,null),GameSettingsRules.CompletedBoundary(pm,am,true,false));
        Assert.ThrowsExactly<InvalidOperationException>(()=>GameSettingsRules.CompletedBoundary(pm,am with {Phase=GamePhase.PM},true,true));
    }
}
