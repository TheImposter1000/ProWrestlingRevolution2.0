using System.Windows;
using System.Windows.Controls;

namespace PWR.Views;

public partial class CompanyPowerView : UserControl
{
    public CompanyPowerView()
    {
        InitializeComponent();
    }

    private void CompanySections_Click(object sender, RoutedEventArgs e)
    {
        CompanySectionsPopup.IsOpen = !CompanySectionsPopup.IsOpen;
    }
}