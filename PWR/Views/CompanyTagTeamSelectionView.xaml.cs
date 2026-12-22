using System.Windows.Controls;
using System.Windows.Input;
using PWR.ViewModels;

namespace PWR.Views;

public partial class CompanyTagTeamSelectionView : UserControl
{
    public CompanyTagTeamSelectionView()
    {
        InitializeComponent();
    }

    private void TagTeamList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is CompanyTagTeamsViewModel vm && vm.HasSelection)
            vm.EditCommand.Execute(null);
    }
}