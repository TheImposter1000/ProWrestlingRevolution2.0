using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PWR.ViewModels;

namespace PWR.Views;

public partial class GameShellView : UserControl
{
    public GameShellView()
    {
        InitializeComponent();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape && DataContext is GameShellViewModel vm)
            {
                vm.BackCommand.Execute(null);
                e.Handled = true;
            }
        };
    }
    private void Minimize_Click(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is Window window) window.WindowState = WindowState.Minimized;
    }
    private void Close_Click(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is Window window && MessageBox.Show(window, "Exit PWR?", "Pro Wrestling Revolution",
            MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            window.Close();
    }
    private void DragArea_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) Window.GetWindow(this)?.DragMove();
    }
}
