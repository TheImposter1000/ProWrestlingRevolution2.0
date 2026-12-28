using PWR.ViewModels;
using System.Windows;
using System.Windows.Input;

namespace PWR.Views;

public partial class DatabaseSelectorWindow : Window
{
    public DatabaseSelectorWindow(DatabaseSelectorViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.RequestClosePopup = result =>
        {
            DialogResult = result;
            Close();
        };
    }

    public static bool ShowSelector(Window? owner, DatabaseSelectorViewModel viewModel)
    {
        viewModel.Refresh();
        var window = new DatabaseSelectorWindow(viewModel);
        if (owner is not null)
            window.Owner = owner;
        return window.ShowDialog() == true;
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}