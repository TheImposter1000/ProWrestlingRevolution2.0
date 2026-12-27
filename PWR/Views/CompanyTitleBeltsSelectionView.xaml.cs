using System.Windows.Controls;
using System.Windows.Input;
using PWR.ViewModels;

namespace PWR.Views;

public partial class CompanyTitleBeltsSelectionView : UserControl
{
    public CompanyTitleBeltsSelectionView()
    {
        InitializeComponent();
    }

    private void TitleBeltList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is CompanyTitleBeltsViewModel vm && vm.HasSelection && vm.EditCommand.CanExecute(null))
            vm.EditCommand.Execute(null);
    }
}