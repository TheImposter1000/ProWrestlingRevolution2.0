using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Editor;
using PWR.Gameplay.CompanySizes;
using PWR.ViewModels;
using PWR.Views;

namespace PWR.Tests;

[TestClass]
public sealed class WorkerHometownTests
{
    [TestMethod]
    public void AllSeventyTwoGameplayRegionsHaveBasedInOptionsAndHometowns()
    {
        var canonical = CompanySizeCalculator.HomeRegionNames;
        Assert.AreEqual(72, canonical.Count);
        var labels = WorkerEditorLookups.BasedIn
            .Select(option => option.Label).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var region in canonical)
            Assert.IsTrue(labels.Contains(region), "Missing a PWR region: " + region);
        Assert.AreEqual(83, WorkerEditorLookups.BasedIn.Count,
            "Includes 72 individual regions and 11 broad markets.");
        Assert.AreEqual(83, WorkerEditorLookups.HometownsByRegion.Count);
        foreach (var option in WorkerEditorLookups.BasedIn)
        {
            Assert.IsTrue(option.Code.HasValue);
            Assert.IsTrue(WorkerEditorLookups.GetHometownsForRegion(option.Code.Value).Count > 0,
                "Missing hometown choices for " + option.Label);
        }
        Assert.AreEqual(83, WorkerEditorLookups.BasedIn
            .Select(option => option.Code).Distinct().Count());
    }

    [TestMethod]
    public void OriginalRegionCodesArePreserved()
    {
        Assert.AreEqual("USA", WorkerEditorLookups.BasedIn.Single(x => x.Code == 1).Label);
        Assert.AreEqual("South West", WorkerEditorLookups.BasedIn.Single(x => x.Code == 16).Label);
        Assert.AreEqual("Western Australia", WorkerEditorLookups.BasedIn.Single(x => x.Code == 65).Label);
        Assert.AreEqual("Northern South America", WorkerEditorLookups.BasedIn.Single(x => x.Code == 66).Label);
        Assert.AreEqual("Western Asia", WorkerEditorLookups.BasedIn.Single(x => x.Code == 80).Label);
        Assert.AreEqual("Continental Asia", WorkerEditorLookups.BasedIn.Single(x => x.Code == 83).Label);
    }

    [TestMethod]
    public void RegionChangeReplacesHometownListAndClearsIncompatibleCity()
    {
        var based = new WorkerGeneralField("BasedIn", "Based In");
        based.Load((byte)16, typeof(byte));
        var hometown = new WorkerGeneralField("Hometown", "Hometown");
        hometown.Load("San Diego, CA", typeof(string));
        using var link = new WorkerHometownBinding(based, hometown);
        Assert.AreEqual(16, based.SelectedCode);
        Assert.IsTrue(hometown.Options.Contains("San Diego, CA"));
        Assert.AreEqual("San Diego, CA", hometown.Text);
        Assert.IsFalse(hometown.IsDirty);

        based.SelectedCode = 77;
        Assert.AreEqual("", hometown.Text);
        Assert.IsTrue(hometown.IsDirty);
        Assert.IsTrue(hometown.Options.Contains("Seoul, South Korea"));
        Assert.IsFalse(hometown.Options.Contains("San Diego, CA"));
    }

    [TestMethod]
    public void ExistingCustomHometownIsNotLostWhenOpeningWorker()
    {
        var based = new WorkerGeneralField("BasedIn", "Based In");
        based.Load((byte)16, typeof(byte));
        var hometown = new WorkerGeneralField("Hometown", "Hometown");
        hometown.Load("Custom California Town", typeof(string));
        using var link = new WorkerHometownBinding(based, hometown);
        Assert.AreEqual("Custom California Town", hometown.Text);
        Assert.IsTrue(hometown.Options.Contains("Custom California Town"));
        Assert.IsFalse(hometown.IsDirty);
    }

    [TestMethod]
    public void HometownValidInBothRegionsIsRetainedOnSwitch()
    {
        var based = new WorkerGeneralField("BasedIn", "Based In");
        based.Load((byte)1, typeof(byte));
        var hometown = new WorkerGeneralField("Hometown", "Hometown");
        hometown.Load("Los Angeles, CA", typeof(string));
        using var link = new WorkerHometownBinding(based, hometown);
        based.SelectedCode = 16;
        Assert.AreEqual("Los Angeles, CA", hometown.Text);
        Assert.IsFalse(hometown.IsDirty);
        Assert.IsTrue(hometown.Options.Contains("San Diego, CA"));
    }

    [TestMethod]
    public void DesignerUsesTheSameRegionDependentHometownLogic()
    {
        var preview = new WorkerGeneralDesignData();
        Assert.AreEqual(16, preview.Background[4].SelectedCode);
        Assert.AreEqual("San Diego, CA", preview.Background[5].Text);
        Assert.IsTrue(preview.Background[5].Options.Contains("Los Angeles, CA"));
        preview.Background[4].SelectedCode = 75;
        Assert.AreEqual("", preview.Background[5].Text);
        Assert.IsTrue(preview.Background[5].Options.Contains("Cape Town, South Africa"));
    }
}
