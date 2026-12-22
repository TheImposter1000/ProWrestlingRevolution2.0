using System.Windows;
using System.Windows.Controls;

namespace PWR.Views;

public partial class CompanyHiringRulesView : UserControl // swap class name for Schedule / HiringRules / Production
{
    public CompanyHiringRulesView()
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