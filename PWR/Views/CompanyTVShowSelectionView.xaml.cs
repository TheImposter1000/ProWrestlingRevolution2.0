using System.Windows.Controls;
using System.Windows.Input;
using PWR.ViewModels;

namespace PWR.Views;

public partial class CompanyTVShowSelectionView : UserControl
{
    public CompanyTVShowSelectionView()
    {
        InitializeComponent();
    }

    private void TVShowList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is CompanyTVShowsViewModel vm && vm.HasSelection)
            vm.EditCommand.Execute(null);
    }
}