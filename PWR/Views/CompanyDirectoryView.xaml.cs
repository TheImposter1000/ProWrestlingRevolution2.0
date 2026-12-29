using System.Windows.Controls;

namespace PWR.Views;

public partial class CompanyDirectoryView : UserControl
{
    public CompanyDirectoryView()
    {
        InitializeComponent();
    }

    private void CompanyList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox list && list.SelectedItem is object item)
            list.ScrollIntoView(item);
    }
}
