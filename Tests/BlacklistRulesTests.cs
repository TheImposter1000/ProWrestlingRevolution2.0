using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Recruitment;

namespace PWR.Tests;

[TestClass]
public sealed class BlacklistRulesTests
{
    private static readonly DateOnly Date = new(2026,12,7);
    private static PlayerRecruitmentPreferences State() => new(Array.Empty<BlacklistEntry>(),new[]{10,20});
    private sealed record Worker(int OriginalUID,string AlterEgo,bool Contracted);

    [TestMethod]
    public void AddUsesOriginalUidAndGameDateAndRemovesShortlist()
    {
        var original = State();
        var added = BlacklistRules.Add(original,10,Date);
        Assert.AreEqual(new BlacklistEntry(10,Date),added.Blacklist.Single());
        Assert.IsFalse(added.IsShortlisted(10));
        Assert.IsTrue(added.IsShortlisted(20));
        Assert.IsTrue(original.IsShortlisted(10));
        Assert.AreSame(added,BlacklistRules.Add(added,10,Date.AddDays(7)));
        Assert.AreEqual(Date,added.Blacklist.Single().BlacklistDate);
        Assert.IsFalse(BlacklistRules.CanShortlist(added,10));
        Assert.AreSame(added,BlacklistRules.AddToShortlist(added,10));
    }

    [TestMethod]
    public void RemoveRestoresRecruitmentButDoesNotShortlist()
    {
        var added=BlacklistRules.Add(State(),10,Date);
        var removed=BlacklistRules.Remove(added,10);
        Assert.IsFalse(removed.IsBlacklisted(10));
        Assert.IsFalse(removed.IsShortlisted(10));
        Assert.IsTrue(BlacklistRules.AllowsWorker(removed,10,WorkerAccessContext.LocalHiring,true));
        Assert.AreSame(removed,BlacklistRules.Remove(removed,10));
        Assert.IsTrue(BlacklistRules.AddToShortlist(removed,10).IsShortlisted(10));
    }

    [TestMethod]
    public void OnlyPlayerRecruitmentContextsAreFiltered()
    {
        var state=BlacklistRules.Add(State(),10,Date);
        foreach(var context in Enum.GetValues<WorkerAccessContext>())
        {
            var filtered=context is WorkerAccessContext.CharactersSearch or WorkerAccessContext.TalentScout
                or WorkerAccessContext.LocalHiring or WorkerAccessContext.Shortlist;
            Assert.AreEqual(!filtered,BlacklistRules.AllowsWorker(state,10,context,true));
            Assert.IsTrue(BlacklistRules.AllowsWorker(state,20,context,true));
            Assert.IsTrue(BlacklistRules.AllowsWorker(state,10,context,false));
        }
    }

    [TestMethod]
    public void AlterEgoAndEmploymentDoNotBypassFilterOrChangeWorker()
    {
        var state=BlacklistRules.Add(State(),10,Date);
        var worker=new Worker(10,"New Alter Ego",true);
        var other=new Worker(20,"New Alter Ego",false);
        var workers=new[]{worker,other};
        var results=BlacklistRules.Filter(state,workers,w=>w.OriginalUID,WorkerAccessContext.CharactersSearch,true).ToArray();
        Assert.AreEqual(other,results.Single());
        Assert.AreEqual(2,BlacklistRules.Filter(state,workers,w=>w.OriginalUID,WorkerAccessContext.Booking,true).Count());
        Assert.AreEqual(2,BlacklistRules.Filter(state,workers,w=>w.OriginalUID,WorkerAccessContext.LocalHiring,false).Count());
        Assert.IsTrue(worker.Contracted);
        Assert.IsTrue(state.IsBlacklisted(worker.OriginalUID));
    }

    [TestMethod]
    public void LoadedStateRemainsPersonalAndEnforcesUniqueRecords()
    {
        var loaded=new PlayerRecruitmentPreferences(new[]{new BlacklistEntry(10,Date)},new[]{10,20});
        Assert.IsTrue(loaded.IsBlacklisted(10));
        Assert.IsFalse(loaded.IsShortlisted(10));
        Assert.IsTrue(loaded.IsShortlisted(20));
        Assert.ThrowsExactly<ArgumentException>(()=>new PlayerRecruitmentPreferences(
            new[]{new BlacklistEntry(10,Date),new BlacklistEntry(10,Date.AddDays(1))},Array.Empty<int>()));
        Assert.IsTrue(BlacklistRules.CanAccess(BlacklistGameplayPhase.AM));
        Assert.IsTrue(BlacklistRules.CanAccess(BlacklistGameplayPhase.PM));
    }

    [TestMethod]
    public void DisplayUsesCurrentWorkerDetailsWithoutChangingStoredDate()
    {
        var state=BlacklistRules.Add(State(),10,Date);
        var display=BlacklistRules.DisplayEntries(state,id=>new BlacklistWorkerDetails(id,"Worker","new.png","Employed"));
        Assert.AreEqual("new.png",display.Single().Worker!.Picture);
        Assert.AreEqual("Employed",display.Single().Worker!.EmploymentStatus);
        Assert.AreEqual(Date,display.Single().Entry.BlacklistDate);
        Assert.IsNull(BlacklistRules.DisplayEntries(state,_=>null).Single().Worker);
        Assert.AreEqual(1,state.Blacklist.Count);
    }
}
