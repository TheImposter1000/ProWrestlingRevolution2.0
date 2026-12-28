using PWR.ViewModels;
using System.Windows;
using System.Windows.Input;

namespace PWR.Views;

public partial class SkinSelectorWindow : Window
{
    public SkinSelectorWindow(SkinSelectorViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.RequestClosePopup = result =>
        {
            DialogResult = result;
            Close();
        };
    }

    public static bool ShowSelector(Window? owner, SkinSelectorViewModel viewModel)
    {
        viewModel.Refresh();
        var window = new SkinSelectorWindow(viewModel);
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