using System.Windows;
using System.Windows.Controls;

namespace PWR.Views;

public partial class WorkerAttributesView : UserControl
{
    public WorkerAttributesView()
    {
        InitializeComponent();
    }

    private void WorkerSections_Click(object sender, RoutedEventArgs e)
    {
        WorkerSectionsPopup.IsOpen = !WorkerSectionsPopup.IsOpen;
    }
}