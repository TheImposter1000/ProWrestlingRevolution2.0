using System.Windows;
using PWR.ViewModels;

namespace PWR.Views;

public partial class WorkerGeneralWindow : Window
{
    private readonly WorkerGeneralViewModel _model;

    public WorkerGeneralWindow(string databasePath, object? workerUid = null)
    {
        InitializeComponent();
        _model = new WorkerGeneralViewModel(databasePath, workerUid);
        DataContext = _model;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_model.TrySave()) DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
