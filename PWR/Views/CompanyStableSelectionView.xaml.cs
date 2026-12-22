using System.Windows.Controls;
using System.Windows.Input;
using PWR.ViewModels;

namespace PWR.Views;

public partial class CompanyStableSelectionView : UserControl
{
    public CompanyStableSelectionView()
    {
        InitializeComponent();
    }

    private void StableList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is CompanyStablesViewModel vm && vm.HasSelection)
            vm.EditCommand.Execute(null);
    }
}