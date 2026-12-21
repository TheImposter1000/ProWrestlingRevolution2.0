using System.Windows.Controls;
using System.Windows.Input;
using PWR.ViewModels;

namespace PWR.Views;

public partial class WorkerAlterEgoSelectionView : UserControl
{
    public WorkerAlterEgoSelectionView() => InitializeComponent();

    private void AlterEgoList_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is WorkerSectionViewModel vm && vm.AlterEgoOpenCommand.CanExecute(null))
            vm.AlterEgoOpenCommand.Execute(null);
    }
}