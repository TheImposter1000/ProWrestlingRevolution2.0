using System.Windows;
using System.Windows.Controls;

namespace PWR.Views;

public partial class CompanyProductView : UserControl
{
    public CompanyProductView()
    {
        InitializeComponent();
    }

    private void CompanySections_Click(object sender, RoutedEventArgs e)
    {
        CompanySectionsPopup.IsOpen = !CompanySectionsPopup.IsOpen;
    }
}