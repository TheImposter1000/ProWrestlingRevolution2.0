using System.Windows;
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

    private void CompanySections_Click(object sender, RoutedEventArgs e)
    {
        CompanySectionsPopup.IsOpen = !CompanySectionsPopup.IsOpen;
    }

    private void BeltListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is CompanyTitleBeltsViewModel vm && vm.HasSelection)
            vm.EditSelectedCommand.Execute(null);
    }
}