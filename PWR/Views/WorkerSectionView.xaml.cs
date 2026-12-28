using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Input;
using PWR.Database;
using PWR.Editor;
using PWR.ViewModels;

namespace PWR.Views;

/// <summary>
/// Worker subsection UI. Navigation and persistence are owned by the view model.
/// </summary>
public partial class WorkerSectionView : UserControl
{
    public WorkerSectionView() => InitializeComponent();
}

// Visual Studio-only preview. It never connects to or edits an MDB.
public sealed class WorkerSectionDesignData
{
    public string Header => "WORKER SKILLS";
    public string Description => "Preview of PWR's worker skill categories and approved rating controls.";
    public string Status => "Sample design data. Real workers load from the selected database.";
    public bool Available => true;
    public bool MultipleRecords => true;
    public bool CanDelete => true;
    public IReadOnlyList<WorkerEditorNavigationItem> Navigation { get; } =
        WorkerSectionCatalog.Sections.Select(item =>
            new WorkerEditorNavigationItem(item.Key, item.Label, new RelayCommand(() => { })))
            .ToArray();
    public IReadOnlyList<WorkerSectionRow> Records { get; } =
    [
        new(1, new Dictionary<string, object?>(), "Sample Worker Skills"),
        new(2, new Dictionary<string, object?>(), "Second Record")
    ];
    public WorkerSectionRow? SelectedRecord { get; set; }
    public WorkerSectionDesignData() => SelectedRecord = Records[0];
    public IReadOnlyList<WorkerGeneralField> Fields { get; } = MakeFields();
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand AddCommand { get; } = new RelayCommand(() => { });
    public ICommand DeleteCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });
    public ICommand RefreshCommand { get; } = new RelayCommand(() => { });

    private static IReadOnlyList<WorkerGeneralField> MakeFields()
    {
        var brawling = new WorkerGeneralField("Brawling", "Brawling");
        brawling.Load(75, typeof(int));
        var psychology = new WorkerGeneralField("Psychology", "Psychology");
        psychology.Load(65, typeof(int));
        var safety = new WorkerGeneralField("Safety", "Safety");
        safety.Load(80, typeof(int));
        var potential = new WorkerGeneralField("PotentialPrimary", "Potential Primary");
        potential.Load(5, typeof(byte), codedOptions: DatabaseClassificationCatalog.WorkerDevelopment.Skills
            .Values.First(item => item.Column == "PotentialPrimary").Options
            .Select(item => new WorkerOption(item.Code, item.Label)).ToArray());
        var enabled = new WorkerGeneralField("CanWrestle", "Can Wrestle", true);
        enabled.Load(true, typeof(bool));
        return [brawling, psychology, safety, potential, enabled];
    }
}
