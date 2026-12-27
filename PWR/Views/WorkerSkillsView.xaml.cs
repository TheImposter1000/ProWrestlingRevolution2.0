using System.Windows;
using System.Windows.Controls;

namespace PWR.Views;

public partial class WorkerSkillsView : UserControl
{
    public WorkerSkillsView()
    {
        InitializeComponent();
    }

    private void WorkerSections_Click(object sender, RoutedEventArgs e)
    {
        WorkerSectionsPopup.IsOpen = !WorkerSectionsPopup.IsOpen;
    }
}