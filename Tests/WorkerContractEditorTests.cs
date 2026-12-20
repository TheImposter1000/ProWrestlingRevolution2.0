using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Database;
using PWR.Editor;
using PWR.ViewModels;
using PWR.Views;

namespace PWR.Tests;

[TestClass]
public sealed class WorkerContractEditorTests
{
    [TestMethod]
    public void ContractSelectionUsesActualPwrColumnNamesAndEmployerReferences()
    {
        var source = new WorkerSectionRow(7, new Dictionary<string, object?>
        {
            ["Employee"] = 55,
            ["Employer"] = 8,
            ["ContractType"] = (byte)1,
            ["ContractBegins"] = new DateTime(2010, 1, 1),
            ["ExpiresIn"] = -1
        }, "Contract 7");
        var entry = WorkerContractPresentation.Selection([source],
            [new WorkerOption(8, "Dynamic National Alliance")]).Single();
        Assert.AreSame(source, entry.Record);
        Assert.AreEqual("Dynamic National Alliance", entry.Company);
        Assert.AreEqual("Type 1", entry.ContractType);
        Assert.IsTrue(entry.StartDate.Contains("2010"));
        Assert.AreEqual("Ongoing", entry.EndDate);
    }

    [TestMethod]
    public void AllFiftyOneContractColumnsHaveAnExplicitPlaceOrManagedIdentity()
    {
        var layout = WorkerContractPresentation.Layout;
        Assert.AreEqual(8, layout.Count);
        var columns = layout.SelectMany(section => section.Columns).ToArray();
        Assert.AreEqual(49, columns.Length);
        Assert.AreEqual(49, columns.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.IsFalse(columns.Contains("UID"));
        Assert.IsFalse(columns.Contains("Employee"));
        var fullSchema = new[] { "UID", "Employee" }.Concat(columns).ToArray();
        Assert.AreEqual(51, fullSchema.Length);
        Assert.IsFalse(fullSchema.Contains("Morale"));
        Assert.AreEqual("CONTRACT DETAILS", layout[0].Title);
        Assert.AreEqual("ROSTER ASSIGNMENTS", layout[1].Title);
        Assert.AreEqual("FINANCIAL TERMS", layout[2].Title);
        Assert.AreEqual("GIMMICK & PRESENTATION", layout[3].Title);
        Assert.AreEqual("WORKER ROLES", layout[4].Title);
        Assert.AreEqual("CONTRACTUAL CLAUSES", layout[5].Title);
        Assert.AreEqual("WORKER IDENTITY", layout[6].Title);
        Assert.AreEqual("BIOGRAPHY", layout[7].Title);
        Assert.IsTrue(columns.Contains("GimmickStatus"));
        Assert.IsTrue(columns.Contains("ExpiresIn"));
        Assert.IsTrue(columns.Contains("TravelCover"));
        Assert.IsTrue(columns.Contains("BonusType"));
    }

    [TestMethod]
    public void ContractPanelsUseFixedFieldsNotSubstringClassification()
    {
        WorkerGeneralField[] fields =
        [
            new("Employer", "Company"),
            new("Wage", "Wage"),
            new("ContractBegins", "Contract Begins"),
            new("Push", "Push"),
            new("Exclusive", "Exclusive"),
            new("Gimmick", "Gimmick"),
            new("Wrestler", "Wrestler"),
            new("Biography", "Biography"),
            new("UnknownField", "An unexpected custom field")
        ];
        var panels = WorkerContractPresentation.Panels(fields);
        Assert.AreEqual(8, panels.Count);
        CollectionAssert.AreEqual(new[] { "Employer", "ContractBegins", "Exclusive" },
            panels[0].Fields.Select(entry => entry.Column).ToArray());
        Assert.AreSame(fields[3], panels[1].Fields.Single());
        Assert.AreSame(fields[1], panels[2].Fields.Single());
        Assert.AreSame(fields[5], panels[3].Fields.Single());
        Assert.AreSame(fields[6], panels[4].Fields.Single());
        Assert.AreSame(fields[7], panels[7].Fields.Single());
        CollectionAssert.AreEqual(new[] { "UnknownField" },
            WorkerContractPresentation.UnmappedColumns(fields).ToArray());
    }

    [TestMethod]
    public void ContractDesignerContainsRealFieldsInsteadOfExampleNumbers()
    {
        var design = new WorkerContractsDesignData();
        Assert.AreEqual(8, design.ContractPanels.Count);
        Assert.AreEqual(49, design.ContractPanels.Sum(panel => panel.Fields.Count));
        Assert.AreEqual(8, design.ContractPanels[4].Fields.Count);
        Assert.IsTrue(design.ContractPanels[4].Fields.All(field => field.IsBoolean));
        Assert.AreEqual("Biography", design.ContractPanels[7].Fields.Single().Column);
        Assert.AreEqual("Dynamic National Alliance", design.ContractCompanyName);
    }

    [TestMethod]
    public void SelectionAndEditorUseSharedButtonsAndRealEightPanelFields()
    {
        var folder = AppContext.BaseDirectory;
        var selection = File.ReadAllText(Path.Combine(folder, "WorkerContractSelectionView.xaml"));
        var editor = File.ReadAllText(Path.Combine(folder, "WorkerContractEditorView.xaml"));
        var shell = File.ReadAllText(Path.Combine(folder, "MainWindow.xaml"));
        StringAssert.Contains(selection, "ItemsSource=\"{Binding ContractOptions}\"");
        StringAssert.Contains(selection, "ContractOpenCommand");
        StringAssert.Contains(selection, "ContractNewCommand");
        StringAssert.Contains(editor, "Command=\"{Binding SaveCommand}\"");
        StringAssert.Contains(editor, "Command=\"{Binding ContractSelectionCommand}\"");
        StringAssert.Contains(editor, "ContractCompanyLogo");
        StringAssert.Contains(editor, "ContractBiographyField");
        StringAssert.Contains(editor, "ContractRoleFlag");
        StringAssert.Contains(editor, "ContractUnmappedFields");
        StringAssert.Contains(editor, "Style=\"{StaticResource PwrMenuButton}\"");
        StringAssert.Contains(selection, "Style=\"{StaticResource PwrMenuButton}\"");
        for (var index = 0; index < 8; index++)
            StringAssert.Contains(editor, $"ContractPanels[{index}].Fields");
        StringAssert.Contains(shell, "views:WorkerContractSelectionView");
        StringAssert.Contains(shell, "views:WorkerContractEditorView");
        StringAssert.Contains(shell, "ContractEditorOpen");
    }
}
