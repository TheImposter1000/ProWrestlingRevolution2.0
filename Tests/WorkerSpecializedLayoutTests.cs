using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Editor;
using PWR.ViewModels;
using PWR.Views;

namespace PWR.Tests;

[TestClass]
public sealed class WorkerSpecializedLayoutTests
{
    [TestMethod]
    public void SkillsPageMapsAllFortyOneApprovedFieldsExactlyOnce()
    {
        var fields = WorkerSpecializedLayouts.SkillColumns;
        Assert.AreEqual(41, fields.Count);
        Assert.AreEqual(41, fields.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.IsTrue(fields.Contains("ScoutingRefereeing"));
        Assert.IsTrue(fields.Contains("PotentialRefereeing"));
        Assert.IsTrue(fields.Contains("PotentialPrimary"));
        Assert.IsTrue(fields.Contains("Announcing"));
        Assert.IsTrue(fields.Contains("ColorCommentary"));
        var designer = new WorkerSkillsDesignData();
        Assert.AreEqual(41, designer.FieldMap.Count);
        Assert.IsTrue(designer.FieldMap["Brawling"].IsNumber);
        Assert.IsTrue(designer.FieldMap["PotentialPrimary"].IsCodedSelection);
        Assert.IsTrue(designer.FieldMap["ScoutingRefereeing"].IsCodedSelection);
    }

    [TestMethod]
    public void PopularityPageAlwaysBindsSeventyTwoExistingOverColumns()
    {
        var columns = WorkerSpecializedLayouts.PopularityColumns;
        Assert.AreEqual(72, columns.Count);
        Assert.AreEqual("Over1", columns[0]);
        Assert.AreEqual("Over72", columns[71]);
        Assert.AreEqual(72, columns.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.IsTrue(WorkerSpecializedLayouts.HasCompletePopularitySchema(columns));
        Assert.IsFalse(WorkerSpecializedLayouts.HasCompletePopularitySchema(columns.Take(71)));
        var designer = new WorkerPopularityDesignData();
        Assert.AreEqual(72, designer.FieldMap.Count);
        Assert.AreEqual("Over72", designer.FieldMap["Over72"].Column);
    }

    [TestMethod]
    public void CompanyPopularityRestoresBothSizeActionsOnlyForCompanies()
    {
        var xaml = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "WorkerPopularityView.xaml"));
        XNamespace presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XNamespace names = "http://schemas.microsoft.com/winfx/2006/xaml";

        foreach (var (name, label, command) in new[]
        {
            ("CompanySizeButton", "Company Size", "ViewSizeCriteriaCommand"),
            ("CalculateSizeButton", "Calculate Size", "CalculateSizeCommand")
        })
        {
            var button = xaml.Descendants(presentation + "Button")
                .Single(b => (string?)b.Attribute(names + "Name") == name);
            Assert.AreEqual(label, (string?)button.Attribute("Content"));
            Assert.AreEqual("{Binding " + command + "}", (string?)button.Attribute("Command"));
            Assert.AreEqual("{Binding Available}", (string?)button.Attribute("IsEnabled"));
            Assert.AreEqual("{Binding ShowCompanySizeActions, Converter={StaticResource CompanySizeVisibility}, FallbackValue=Collapsed}",
                (string?)button.Attribute("Visibility"));
            Assert.AreEqual("{StaticResource PwrBoxButton}", (string?)button.Attribute("Style"));
        }
        Assert.IsTrue(xaml.Descendants(presentation + "BooleanToVisibilityConverter")
            .Any(c => (string?)c.Attribute(names + "Key") == "CompanySizeVisibility"));
    }

    [TestMethod]
    public void RegionalLabelsAgreeWithBasedInCodesAndNeverChangeSaveFieldNames()
    {
        var regions = WorkerSpecializedLayouts.PopularityRegions;
        Assert.AreEqual(72, regions.Count);
        for (int index = 0; index < regions.Count; index++)
        {
            var region = regions[index];
            Assert.AreEqual("Over" + (index + 1), region.Column);
            Assert.AreEqual(DatabaseClassificationCatalog.WorkerProfile.BasedIn.Single(x => x.Code == index + 9).Label,
                region.Region);
        }
        Assert.AreEqual("Great Lakes", regions[0].Region);
        Assert.AreEqual("Western Asia", regions[71].Region);
        Assert.AreEqual(11, regions.Select(x => x.Area).Distinct().Count());
    }

    [TestMethod]
    public void BrunsonHeadersAndSharedButtonsUseTheirNativeFontWeight()
    {
        XNamespace presentation = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
        XNamespace xamlNamespace = "http://schemas.microsoft.com/winfx/2006/xaml";
        XElement FindStyle(XDocument doc, string key) => doc.Descendants(presentation + "Style")
            .Single(style => (string?)style.Attribute(xamlNamespace + "Key") == key);
        string? SetterValue(XElement style, string property) =>
            (string?)style.Elements(presentation + "Setter")
                .Single(setter => (string?)setter.Attribute("Property") == property).Attribute("Value");

        var shared = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "PwrStyles.xaml"));
        foreach (string name in new[] { "PageTitle", "PwrButtonBase", "PwrBoxButton", "PwrMenuButton" })
        {
            var style = FindStyle(shared, name);
            Assert.AreEqual("{StaticResource HeaderFont}", SetterValue(style, "FontFamily"));
            Assert.AreEqual("Normal", SetterValue(style, "FontWeight"), name);
        }

        foreach (string view in new[] { "WorkerSkillsView.xaml", "WorkerPopularityView.xaml" })
        {
            var doc = XDocument.Load(Path.Combine(AppContext.BaseDirectory, view));
            Assert.AreEqual("Normal", SetterValue(FindStyle(doc, "PanelHeader"), "FontWeight"), view);
            Assert.AreEqual("Normal", SetterValue(FindStyle(doc, "CrimsonActionButton"), "FontWeight"), view);
        }

        var skills = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "WorkerSkillsView.xaml"));
        Assert.AreEqual("SemiBold", SetterValue(FindStyle(skills, "SkillLabel"), "FontWeight"),
            "Keep the existing Archivo field label weight.");
    }

    [TestMethod]
    public void DedicatedWorkerScreensRestoreAllNavigationButtons()
    {
        var skills = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "WorkerSkillsView.xaml"));
        var popularity = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "WorkerPopularityView.xaml"));

        foreach (var xaml in new[] { skills, popularity })
        {
            StringAssert.Contains(xaml, "WORKER SECTIONS");
            StringAssert.Contains(xaml, "ItemsSource=\"{Binding Navigation}\"");
            StringAssert.Contains(xaml, "Style=\"{StaticResource PwrWorkerButton}\"");
            StringAssert.Contains(xaml, "Click=\"WorkerSections_Click\"");
            StringAssert.Contains(xaml, "WorkerSectionsPopup");
            StringAssert.Contains(xaml, "Content=\"BACK\"");
        }

        Assert.AreEqual(8, WorkerSectionCatalog.Sections.Count);
        Assert.AreEqual(8, new WorkerSkillsDesignData().Navigation.Count);
        Assert.AreEqual(8, new WorkerPopularityDesignData().Navigation.Count);
    }

    [TestMethod]
    public void BothSpecializedXamlFilesContainAllEditableFieldBindings()
    {
        var skills = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "WorkerSkillsView.xaml"));
        var popularity = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "WorkerPopularityView.xaml"));
        var shell = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "MainWindow.xaml"));
        foreach (var field in WorkerSpecializedLayouts.SkillColumns)
            StringAssert.Contains(skills, "FieldMap[" + field + "]");
        foreach (var field in WorkerSpecializedLayouts.PopularityColumns)
            StringAssert.Contains(popularity, "FieldMap[" + field + "]");
        StringAssert.Contains(shell, "views:WorkerSkillsView");
        StringAssert.Contains(shell, "views:WorkerPopularityView");
        StringAssert.Contains(skills, "Content=\"SAVE\"");
        StringAssert.Contains(popularity, "Content=\"SAVE\"");
    }
}
