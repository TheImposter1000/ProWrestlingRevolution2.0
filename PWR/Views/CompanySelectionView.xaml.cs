using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PWR.ViewModels;

namespace PWR.Views;

public partial class CompanySelectionView : UserControl
{
    public CompanySelectionView()
    {
        InitializeComponent();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && DataContext is CompanySelectionViewModel vm)
            {
                vm.BackCommand.Execute(null);
                e.Handled = true;
            }
        };
    }

    private void SearchFooter_Click(object sender, RoutedEventArgs e) => CompanyFilter.Focus();
}
