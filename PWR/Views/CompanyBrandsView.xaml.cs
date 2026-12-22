using System.Windows;
using System.Windows.Controls;

namespace PWR.Views;

public partial class CompanyBrandsView : UserControl
{
    public CompanyBrandsView()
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