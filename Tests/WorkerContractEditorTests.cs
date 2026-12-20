using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using PWR.Database;
using PWR.ViewModels;

namespace PWR.Tests;

[TestClass]
public sealed class WorkerContractEditorTests
{
    [TestMethod]
    public void SelectionUsesExistingRecordValuesWithoutCreatingAnyDatabaseColumns()
    {
        var source = new WorkerSectionRow(7, new Dictionary<string, object?>
        {
            ["EmployerInitials"] = "DNA",
            ["EmploymentType"] = 2,
            ["StartDate"] = new DateTime(2010, 1, 1)
        }, "Contract 7");
        var entry = WorkerContractPresentation.Selection([source]).Single();
        Assert.AreSame(source, entry.Record);
        Assert.AreEqual("DNA", entry.Company);
        Assert.AreEqual("2", entry.ContractType);
        Assert.AreEqual("Not set", entry.EndDate);
        Assert.AreEqual("Not set", entry.Status);
        Assert.IsFalse(string.IsNullOrWhiteSpace(entry.StartDate));
    }

    [TestMethod]
    public void ContractPanelsPreserveEveryRuntimeEditableField()
    {
        WorkerGeneralField[] fields =
        [
            new("EmployerUID", "Employer"),
            new("Salary", "Salary"),
            new("StartDate", "Start Date"),
            new("ExpectedRole", "Expected Role"),
            new("Exclusive", "Exclusive"),
            new("Appearances", "Appearances"),
            new("RenewalOption", "Renewal Option"),
            new("ExistingCustomField", "Other Field")
        ];
        var panels = WorkerContractPresentation.Panels(fields);
        Assert.AreEqual(8, panels.Count);
        Assert.AreEqual("CONTRACT DETAILS", panels[0].Title);
        Assert.AreSame(fields[0], panels[0].Fields.Single());
        Assert.AreSame(fields[1], panels[1].Fields.Single());
        Assert.AreSame(fields[2], panels[2].Fields.Single());
        Assert.AreSame(fields[3], panels[3].Fields.Single());
        Assert.AreSame(fields[4], panels[4].Fields.Single());
        Assert.AreSame(fields[5], panels[5].Fields.Single());
        Assert.AreSame(fields[6], panels[6].Fields.Single());
        Assert.AreSame(fields[7], panels[7].Fields.Single());
        Assert.AreEqual(fields.Length, panels.Sum(panel => panel.Fields.Count));
    }

    [TestMethod]
    public void ContractSelectionAndEditorUseIndependentLayoutsAndExistingSaveCommands()
    {
        var folder = AppContext.BaseDirectory;
        var selection = File.ReadAllText(Path.Combine(folder, "WorkerContractSelectionView.xaml"));
        var editor = File.ReadAllText(Path.Combine(folder, "WorkerContractEditorView.xaml"));
        var shell = File.ReadAllText(Path.Combine(folder, "MainWindow.xaml"));

        StringAssert.Contains(selection, "ItemsSource=\"{Binding ContractOptions}\"");
        StringAssert.Contains(selection, "SelectedItem=\"{Binding SelectedContract, Mode=TwoWay}\"");
        StringAssert.Contains(selection, "ContractOpenCommand");
        StringAssert.Contains(selection, "ContractNewCommand");
        StringAssert.Contains(editor, "Command=\"{Binding SaveCommand}\"");
        StringAssert.Contains(editor, "Command=\"{Binding ContractSelectionCommand}\"");
        StringAssert.Contains(editor, "Style=\"{StaticResource PwrMenuButton}\"");
        StringAssert.Contains(selection, "Style=\"{StaticResource PwrMenuButton}\"");
        for (var index = 0; index < 8; index++)
            StringAssert.Contains(editor, $"ContractPanels[{index}].Fields");
        StringAssert.Contains(shell, "views:WorkerContractSelectionView");
        StringAssert.Contains(shell, "views:WorkerContractEditorView");
        StringAssert.Contains(shell, "ContractEditorOpen");
    }
}
