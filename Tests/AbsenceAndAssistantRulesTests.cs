using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.Workers;
using PWR.Gameplay.Assistant;

namespace PWR.Tests;

[TestClass]
public sealed class AbsenceAndAssistantRulesTests
{
    private static readonly DateOnly Date=new(2026,12,7);
    private static readonly RecoveryHealth Health=new(80m,90m,70m,90m);
    private static WorkerAbsence Absence(int id,int days,bool injury=true)=>WorkerAbsenceRules.Create(id,10,
        new(injury?1:2,injury?"Injury":"Leave",injury),days,Health);

    [TestMethod]
    public void AbsencesResolveOnceAndApplyOnlyInjuryRecovery()
    {
        var rows=new[]{Absence(1,1),Absence(2,1,false),Absence(3,3,false)};
        var day=WorkerAbsenceRules.ProcessDay(rows,Date,Date.AddDays(1),r=>r==1);
        Assert.AreEqual(2,day.Resolved.Count);
        Assert.AreEqual(1,day.InjuryRecoveries.Count);
        Assert.AreEqual(2,day.Active.Single().DaysLeft);
        var repeated=WorkerAbsenceRules.ProcessDay(day.Active,day.ProcessedThrough,Date.AddDays(1),r=>r==1);
        Assert.AreEqual(2,repeated.Active.Single().DaysLeft);
        Assert.AreEqual(0,repeated.InjuryRecoveries.Count);
        Assert.AreEqual(WorkerAvailability.Unavailable,WorkerAbsenceRules.EffectiveAvailability(10,day.Active,
            _=>WorkerAvailability.Unavailable,Array.Empty<WorkerAvailability>()));
        Assert.AreEqual(10,WorkerAbsenceRules.InitialReasons.Count);
    }

    [TestMethod]
    public void SurgeryAndBookingRestrictions()
    {
        Assert.IsFalse(WorkerAbsenceRules.CanAuthorizeSurgery(Absence(1,20),true,true));
        Assert.IsTrue(WorkerAbsenceRules.CanAuthorizeSurgery(Absence(1,21),true,true));
        Assert.IsFalse(WorkerAbsenceRules.CanAuthorizeSurgery(Absence(1,21,false),false,true));
        var surgery=WorkerAbsenceRules.AuthorizeSurgery(Absence(1,21),true,true,true,true,SurgeryOutcome.Successful,14,Health);
        Assert.AreEqual(14,surgery.DaysLeft);
        Assert.IsTrue(surgery.Surgery);
        Assert.IsFalse(WorkerAbsenceRules.CanAuthorizeSurgery(surgery,true,true));
        Assert.IsTrue(WorkerAbsenceRules.CanBook(WorkerAvailability.NonphysicalOnly,true));
        Assert.IsFalse(WorkerAbsenceRules.CanBook(WorkerAvailability.NonphysicalOnly,false));
        Assert.IsFalse(WorkerAbsenceRules.CanBook(WorkerAvailability.Unavailable,true));
        var notices=WorkerAbsenceRules.Notices(Date,new[]{Absence(1,7),Absence(2,8)},new[]{Absence(3,1)},
            new[]{new ScheduledAbsence(4,10,Date.AddDays(7))});
        Assert.AreEqual(3,notices.Count);
        Assert.IsTrue(notices.Any(n=>n.Kind==AbsenceNoticeKind.ReturningToday));
    }

    [TestMethod]
    public void AssistantWindowsAndIndependentSeasonConditions()
    {
        Assert.AreEqual(11,Enum.GetValues<AssistantCategory>().Length);
        Assert.AreEqual(32,Enum.GetValues<AssistantKind>().Length);
        foreach(var kind in Enum.GetValues<AssistantKind>()) _=AssistantRules.CategoryFor(kind);
        Assert.IsNull(AssistantRules.ContractExpiry(1,"Worker",Date.AddDays(31),Date,false));
        Assert.AreEqual(AssistantKind.ContractRenewal,AssistantRules.ContractExpiry(1,"Worker",Date.AddDays(30),Date,false)!.Kind);
        Assert.AreEqual(AssistantKind.ContractTomorrow,AssistantRules.ContractExpiry(1,"Worker",Date.AddDays(1),Date,false)!.Kind);
        Assert.IsNull(AssistantRules.Absence(1,"Worker",Date.AddDays(8),Date,false,"injury",false));
        Assert.AreEqual(AssistantKind.ReturningToday,AssistantRules.Absence(1,"Worker",Date,Date,false,"injury",false)!.Kind);
        Assert.AreEqual(2,AssistantRules.SeasonFinale(1,false,2,"Finale",Date.AddDays(5)).Count);
        Assert.AreEqual(0,AssistantRules.Titles(1,"Title",false,true,Date.AddDays(-40),Date,false).Count);
        Assert.AreEqual(1,AssistantRules.Titles(1,"Title",true,false,Date.AddDays(-31),Date,false).Count);
        Assert.IsNull(AssistantRules.CreativeExpiry(1,"Idea",Date,Date,true,false));
        Assert.IsTrue(AssistantRules.Morale(1,"Worker",true,true)!.Important);
    }

    [TestMethod]
    public void AssistantRefreshUpdatesAndRemovesRatherThanDuplicates()
    {
        int next=0;
        (int,string) Map(AssistantCategory c)=>((int)c,c.ToString()); // synthetic test mapping only
        var first=AssistantRules.Refresh(Array.Empty<ActiveAssistantNotification>(),
            new[]{AssistantRules.ContractExpiry(1,"Worker",Date.AddDays(2),Date,false)!},Date,Map,()=>++next);
        var row=first.Current.Single().Row;
        var tomorrow=AssistantRules.ContractExpiry(1,"Worker",Date.AddDays(2),Date.AddDays(1),false)!;
        var updated=AssistantRules.Refresh(first.Current,new[]{tomorrow,tomorrow},Date.AddDays(1),Map,()=>++next);
        Assert.AreEqual(1,updated.Current.Count);
        Assert.AreEqual(row.UID,updated.Current.Single().Row.UID);
        Assert.AreEqual(Date,updated.Current.Single().Row.NotificationDate);
        Assert.IsTrue(updated.Current.Single().Row.NotificationText.Contains("tomorrow"));
        var removed=AssistantRules.Refresh(updated.Current,Array.Empty<AssistantCandidate>(),Date.AddDays(3),Map,()=>++next);
        Assert.AreEqual(0,removed.Current.Count);
        Assert.AreEqual(row.UID,removed.RemovedUIDs.Single());
    }
}
