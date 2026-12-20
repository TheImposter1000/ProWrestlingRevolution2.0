using System.Windows;
using System.Windows.Controls;

namespace PWR.Views;

/// <summary>Worker contract fields, shown only after choosing a record or New.</summary>
public partial class WorkerContractEditorView : UserControl
{
    public WorkerContractEditorView() => InitializeComponent();

    private void WorkerSections_Click(object sender, RoutedEventArgs e) =>
        WorkerSectionsPopup.IsOpen = !WorkerSectionsPopup.IsOpen;
}
