using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PWR.ViewModels;

namespace PWR.Views;

/// <summary>The selection stage of the worker contract editor.</summary>
public partial class WorkerContractSelectionView : UserControl
{
    public WorkerContractSelectionView() => InitializeComponent();

    private void ContractList_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is WorkerSectionViewModel model &&
            model.SelectedContract is not null &&
            model.ContractOpenCommand.CanExecute(null))
        {
            model.ContractOpenCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void Button_Click(object sender, RoutedEventArgs e)
    {

    }
}
