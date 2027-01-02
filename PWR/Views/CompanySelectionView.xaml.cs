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
        Loaded += (_, _) =>
        {
            // The selected company can be well below the first visible list row.
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new System.Action(() =>
            {
                if (CompanyList.SelectedItem is { } company) CompanyList.ScrollIntoView(company);
            }));
        };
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
