using System.Windows.Controls;
using System.Windows.Input;
using PWR.ViewModels;

namespace PWR.Views;

public partial class CompanyEventSelectionView : UserControl
{
    public CompanyEventSelectionView()
    {
        InitializeComponent();
    }

    private void EventList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is CompanyEventsViewModel vm && vm.HasSelection)
            vm.EditCommand.Execute(null);
    }
}