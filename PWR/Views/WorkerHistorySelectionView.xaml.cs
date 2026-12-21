using System.Windows.Controls;
using System.Windows.Input;
using PWR.ViewModels;

namespace PWR.Views;

public partial class WorkerHistorySelectionView : UserControl
{
    public WorkerHistorySelectionView()
    {
        InitializeComponent();
    }

    private void HistoryList_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is WorkerSectionViewModel vm && vm.HistoryOpenCommand.CanExecute(null))
            vm.HistoryOpenCommand.Execute(null);
    }
}