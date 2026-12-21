using System.Windows.Controls;
using System.Windows.Input;
using PWR.ViewModels;

namespace PWR.Views;

public partial class WorkerAlterEgosView : UserControl
{
    public WorkerAlterEgosView() => InitializeComponent();

    private void Portrait_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount != 2 || DataContext is not WorkerSectionViewModel model)
            return;

        var command = model.SelectPortraitCommand;
        if (!command.CanExecute(null)) return;

        command.Execute(null);
        e.Handled = true;
    }

    private void TextBox_TextChanged(object sender, TextChangedEventArgs e)
    {

    }
}
