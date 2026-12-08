using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Gameplay.History;

namespace PWR.Tests;

[TestClass]
public sealed class BusinessHistoryRulesTests
{
    private static readonly DateOnly Date=new(2026,12,8);
    private static BusinessHistoryEntry[] Empty()=>Array.Empty<BusinessHistoryEntry>();

    [TestMethod]
    public void PreservesAllSixEmploymentCodesAndLabels()
    {
        var types=Enum.GetValues<BusinessEmploymentType>();
        CollectionAssert.AreEqual(new byte[]{1,2,3,4,5,6},types.Select(t=>(byte)t).ToArray());
        CollectionAssert.AreEqual(new[]{"Owner","Head Booker","Owner and Head Booker","Executive","Creative Team Member","Talent Relations"},
            types.Select(BusinessHistoryRules.EmploymentName).ToArray());
    }

    [TestMethod]
    public void AppointmentCreatesOneRecordAndRepeatedProcessingDoesNotDuplicate()
    {
        var first=BusinessHistoryRules.ReconcilePositions(10,20,Date,new[]{BusinessEmploymentType.Executive},Empty(),()=>1);
        var entry=first.Started.Single();
        Assert.AreEqual((DateOnly?)Date,entry.StartDate);
        Assert.IsNull(entry.EndDate);
        Assert.AreEqual(1,first.History.Count);
        var repeat=BusinessHistoryRules.ReconcilePositions(10,20,Date.AddDays(1),new[]{BusinessEmploymentType.Executive},
            first.History,()=>throw new InvalidOperationException("Unchanged position must not allocate UID."));
        Assert.AreEqual(0,repeat.Started.Count);
        Assert.AreEqual(0,repeat.Ended.Count);
        Assert.AreEqual(entry,repeat.History.Single());
    }

    [TestMethod]
    public void CombinedPositionChangeEndsPriorTermAndPreservesOtherHistory()
    {
        var owner=new BusinessHistoryEntry(1,10,20,BusinessEmploymentType.Owner,Date.AddYears(-1),null);
        var otherCompany=new BusinessHistoryEntry(2,10,21,BusinessEmploymentType.CreativeTeamMember,Date.AddYears(-1),null);
        var otherWorker=new BusinessHistoryEntry(3,11,20,BusinessEmploymentType.TalentRelations,Date.AddYears(-1),null);
        var past=new BusinessHistoryEntry(4,10,20,BusinessEmploymentType.Executive,null,Date.AddYears(-2));
        var result=BusinessHistoryRules.ReconcilePositions(10,20,Date,
            new[]{BusinessEmploymentType.Owner,BusinessEmploymentType.HeadBooker},new[]{owner,otherCompany,otherWorker,past},()=>5);
        Assert.AreEqual(owner with {EndDate=Date},result.Ended.Single());
        Assert.AreEqual(BusinessEmploymentType.OwnerAndHeadBooker,result.Started.Single().EmploymentType);
        Assert.AreEqual((DateOnly?)Date,result.Started.Single().StartDate);
        Assert.AreEqual(otherCompany,result.History.Single(r=>r.UID==2));
        Assert.AreEqual(otherWorker,result.History.Single(r=>r.UID==3));
        Assert.AreEqual(past,result.History.Single(r=>r.UID==4));
        Assert.AreEqual(4,BusinessHistoryRules.WorkerHistory(10,result.History).Count);
    }

    [TestMethod]
    public void DepartureAndReappointmentRetainSeparateTerms()
    {
        var first=BusinessHistoryRules.ReconcilePositions(10,20,Date,new[]{BusinessEmploymentType.HeadBooker},Empty(),()=>1);
        var left=BusinessHistoryRules.ReconcilePositions(10,20,Date.AddMonths(1),Array.Empty<BusinessEmploymentType>(),
            first.History,()=>throw new InvalidOperationException());
        Assert.AreEqual((DateOnly?)Date.AddMonths(1),left.Ended.Single().EndDate);
        var returned=BusinessHistoryRules.ReconcilePositions(10,20,Date.AddMonths(2),new[]{BusinessEmploymentType.HeadBooker},left.History,()=>2);
        Assert.AreEqual(2,returned.History.Count);
        Assert.AreEqual(left.Ended.Single(),returned.History.Single(r=>r.UID==1));
        Assert.AreEqual((DateOnly?)Date.AddMonths(2),returned.Started.Single().StartDate);
    }

    [TestMethod]
    public void StartingHistoryPreservesUnknownDatesAndRejectsInvalidIdentity()
    {
        var old=new BusinessHistoryEntry(1,10,20,BusinessEmploymentType.Executive,null,Date.AddYears(-1));
        Assert.AreEqual(old,BusinessHistoryRules.PreserveStartingHistory(new[]{old}).Single());
        Assert.ThrowsExactly<ArgumentException>(()=>BusinessHistoryRules.PreserveStartingHistory(new[]{old,old}));
        Assert.ThrowsExactly<ArgumentException>(()=>BusinessHistoryRules.PreserveStartingHistory(new[]{old with {StartDate=Date}}));
        Assert.ThrowsExactly<InvalidOperationException>(()=>BusinessHistoryRules.ReconcilePositions(10,20,Date,
            new[]{BusinessEmploymentType.Owner},new[]{old},()=>1));
    }
}
