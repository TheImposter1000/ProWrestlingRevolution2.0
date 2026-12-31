using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PWR.ViewModels;

namespace PWR.Views;

/// <summary>Worker contract fields, shown only after choosing a record or New.</summary>
public partial class WorkerContractEditorView : UserControl
{
    public WorkerContractEditorView() => InitializeComponent();

    private void ContractPicture_Click(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not WorkerSectionViewModel model || !model.CanPickContractPicture) return;
        model.ChooseContractPicture();
        e.Handled = true;
    }

    private void WorkerSections_Click(object sender, RoutedEventArgs e) =>
        WorkerSectionsPopup.IsOpen = !WorkerSectionsPopup.IsOpen;
}
