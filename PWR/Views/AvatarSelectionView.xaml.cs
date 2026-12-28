using System.Windows;
using System.Windows.Controls;

namespace PWR.Views;

public partial class AvatarSelectionView : UserControl
{
    public AvatarSelectionView()
    {
        InitializeComponent();
    }

    private void SearchButton_Click(object sender, RoutedEventArgs e)
    {
        WorkerSearchBox.Focus();
        WorkerSearchBox.SelectAll();
    }

    private void Button_Click(object sender, RoutedEventArgs e)
    {

    }
}