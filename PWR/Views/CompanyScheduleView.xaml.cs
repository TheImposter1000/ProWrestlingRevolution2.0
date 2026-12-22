using System.Windows;
using System.Windows.Controls;

namespace PWR.Views;

public partial class CompanyScheduleView : UserControl // swap class name for Schedule / HiringRules / Production
{
    public CompanyScheduleView()
    {
        InitializeComponent();
    }

    private void CompanySections_Click(object sender, RoutedEventArgs e)
    {
        CompanySectionsPopup.PlacementTarget = CompanySectionsButton;
        CompanySectionsPopup.DataContext = DataContext;
        CompanySectionsPopup.IsOpen = !CompanySectionsPopup.IsOpen;
    }
}