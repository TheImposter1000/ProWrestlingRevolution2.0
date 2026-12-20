using System.Windows;
using System.Windows.Controls;

namespace PWR.Views;

/// <summary>Dedicated 72-region Worker Popularity design.</summary>
public partial class WorkerPopularityView : UserControl
{
    public WorkerPopularityView() => InitializeComponent();
    
    private void WorkerSections_Click(object sender, RoutedEventArgs e) =>
        WorkerSectionsPopup.IsOpen = !WorkerSectionsPopup.IsOpen;
}
