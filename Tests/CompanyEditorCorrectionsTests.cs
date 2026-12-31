using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Database;
using PWR.Editor;
using PWR.ViewModels;

namespace PWR.Tests;

[TestClass]
public class CompanyEditorCorrectionsTests
{
    [TestMethod]
    public void CompanyIsDefaultWithoutChangingSectionOrder()
    {
        var sections = EditorSectionCatalog.ForTables(["tblWorker","tblAlliance","tblCompany"]);
        Assert.AreEqual("tblCompany",EditorSectionCatalog.DefaultTable(sections));
        Assert.AreEqual("tblAlliance",sections[0].Table);
        Assert.AreEqual("tblWorker",EditorSectionCatalog.DefaultTable(EditorSectionCatalog.ForTables(["tblWorker"])));
        Assert.IsNull(EditorSectionCatalog.DefaultTable([]));
    }

    [TestMethod]
    public void CompanySearchMatchesStoredInitialsAndNameIgnoringCase()
    {
        var dna = new EditorRecord("Dynamic National Alliance",92) { Initials = "DNA" };
        Assert.IsTrue(dna.MatchesSearch(" dna "));
        Assert.IsTrue(dna.MatchesSearch("NA"));
        Assert.IsTrue(dna.MatchesSearch("dynamic national"));
        Assert.IsTrue(dna.MatchesSearch(""));
        Assert.IsFalse(dna.MatchesSearch("EWF"));
        Assert.IsFalse(new EditorRecord("Paxton Grey",2203).MatchesSearch("DNA"));
    }

    [TestMethod]
    public void ContractWorkerPickerJoinsEmployerAndDeduplicatesActualWorkerIds()
    {
        StringAssert.Contains(CompanyContractWorkerOptions.Query,"c.[Employer] = ?");
        StringAssert.Contains(CompanyContractWorkerOptions.Query,"c.[Employee] = w.[WorkerUID]");
        var candidates = CompanyContractWorkerOptions.Build([
            (2205,"Callum Skyes","Rory Haines"),
            (2203,"Paxton Grey","Paxton Grey"),
            (2205,"Callum Skyes","Rory Haines"),
            (2204,"","Colby Potter"),
            (0,"Invalid employee","")]);
        CollectionAssert.AreEqual(new[] { "None", "Callum Skyes", "Colby Potter", "Paxton Grey" },
            candidates.Select(o=>o.Label).ToArray());
        CollectionAssert.AreEqual(new int?[] {0,2205,2204,2203},candidates.Select(o=>o.Code).ToArray());
    }

    [TestMethod]
    public void ZeroReferenceUsesRealNoneAndUnknownCodesAreNotSelectable()
    {
        WorkerOption[] options = [new(0,"None"),new(2205,"Callum Skyes")];
        var field = new WorkerGeneralField("TheFace","Figurehead");
        field.Load(0,typeof(int),codedOptions:options);
        Assert.AreEqual("None",field.CodeOptions.Single(o=>o.Code==field.SelectedCode).Label);
        Assert.IsFalse(field.IsDirty);
        field.Load(8000,typeof(int),codedOptions:options);
        Assert.IsFalse(field.CodeOptions.Any(o=>o.Code==8000));
        Assert.AreEqual("8000",field.Text);
        Assert.IsFalse(field.IsDirty);
        field.SelectedCode = null; // unmatched ComboBox value does not clear the database ID
        Assert.AreEqual("8000",field.Text);
        Assert.IsFalse(field.IsDirty);
        field.SelectedCode=0;
        Assert.IsTrue(field.IsDirty);
        Assert.AreEqual("0",field.Text);

        var power = new CompanyPowerField("Owner","Owner",options,8000);
        Assert.IsFalse(power.Options.Any(o=>o.Code==8000));
        Assert.IsFalse(power.IsDirty);
        Assert.AreEqual(8000,power.SelectedCode);
        var editable = new CompanyEditableField("Announcer1","Announcer",CompanyFieldKind.CodedSelection,8000,options);
        Assert.IsFalse(editable.Options.Any(o=>o.Code==8000));
        Assert.AreEqual(8000,editable.ToDatabaseValue());
        Assert.IsFalse(editable.IsDirty);
    }

    [TestMethod]
    public void RefreshAfterContractEditRetainsManualSelectionWithoutAddingUncontractedWorker()
    {
        var field = new WorkerGeneralField("Heir","Heir");
        field.Load(2203,typeof(int),codedOptions:[new(0,"None"),new(2203,"Paxton Grey")]);
        field.UpdateCodeOptions([new WorkerOption(0,"None"),new WorkerOption(2205,"Callum Skyes")],preserveCurrent:true);
        Assert.IsFalse(field.CodeOptions.Any(o=>o.Code==2203));
        Assert.IsFalse(field.IsDirty);
        Assert.AreEqual("2203",field.Text);
        field.SelectedCode=2205;
        Assert.IsTrue(field.IsDirty);
    }
}
