using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using PWR.Database;
using PWR.Editor;
using PWR.ViewModels;

namespace PWR.Views;

/// <summary>
/// Visual Studio only. These placeholders are not an MDB schema and are never
/// used for gameplay or contract persistence.
/// </summary>
public sealed class WorkerContractsDesignData
{
    public bool Available => true;
    public string Status => "Designer preview. Open contracts are loaded from the selected database.";
    public IReadOnlyList<WorkerContractListItem> ContractOptions { get; }
    public WorkerContractListItem? SelectedContract { get; set; }
    public IReadOnlyList<WorkerContractPanel> ContractPanels { get; } = MakePanels();
    public IReadOnlyList<WorkerEditorNavigationItem> Navigation { get; } =
        WorkerSectionCatalog.Sections.Select(section =>
            new WorkerEditorNavigationItem(section.Key, section.Label,
                new RelayCommand(() => { }))).ToArray();

    public ICommand ContractOpenCommand { get; } = new RelayCommand(() => { });
    public ICommand ContractNewCommand { get; } = new RelayCommand(() => { });
    public ICommand ContractSelectionCommand { get; } = new RelayCommand(() => { });
    public ICommand ContractDeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });

    public WorkerContractsDesignData()
    {
        var previews = new[]
        {
            new WorkerSectionRow(1,
                new Dictionary<string, object?>
                {
                    ["CompanyName"] = "Example Company",
                    ["ContractType"] = "Example Agreement",
                    ["StartDate"] = new DateTime(2010, 1, 1),
                    ["EndDate"] = new DateTime(2012, 1, 1),
                    ["Status"] = "Example"
                }, "Preview 1"),
            new WorkerSectionRow(2,
                new Dictionary<string, object?>
                {
                    ["CompanyName"] = "Second Example",
                    ["ContractType"] = "Example Agreement",
                    ["StartDate"] = new DateTime(2010, 5, 1),
                    ["EndDate"] = new DateTime(2011, 5, 1),
                    ["Status"] = "Example"
                }, "Preview 2")
        };
        ContractOptions = WorkerContractPresentation.Selection(previews);
        SelectedContract = ContractOptions[0];
    }

    private static IReadOnlyList<WorkerContractPanel> MakePanels()
    {
        string[] titles =
        [
            "CONTRACT DETAILS", "FINANCIAL TERMS", "DATES & DURATION",
            "POSITION & EXPECTATIONS", "RESTRICTIONS", "APPEARANCES",
            "CONTRACT OPTIONS", "OTHER TERMS"
        ];
        int[] counts = [4, 10, 6, 6, 3, 4, 2, 4];
        return titles.Select((title, index) =>
            new WorkerContractPanel(title, Enumerable.Range(1, counts[index])
                .Select(n => Example("Preview" + index + "_" + n,
                    "Example Field " + n)).ToArray())).ToArray();
    }

    private static WorkerGeneralField Example(string column, string label)
    {
        var field = new WorkerGeneralField(column, label);
        field.Load("Sample value", typeof(string));
        return field;
    }
}
