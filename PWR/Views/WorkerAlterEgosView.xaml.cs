using System.ComponentModel;
using System.Windows.Controls;
using System.Windows.Input;
using PWR.ViewModels;

namespace PWR.Views;

public partial class WorkerAlterEgosView : UserControl
{
    public WorkerAlterEgosView() => InitializeComponent();

    private void Portrait_Click(object sender, MouseButtonEventArgs e)
    {
        // The Visual Studio designer is for positioning controls. The file picker
        // is a runtime action, exactly as in Worker General.
        if (DesignerProperties.GetIsInDesignMode(this)
            || DataContext is not WorkerSectionViewModel model)
            return;

        var command = model.SelectPortraitCommand;
        if (!command.CanExecute(null)) return;

        e.Handled = true;
        command.Execute(null);
    }

    private void TextBox_TextChanged(object sender, TextChangedEventArgs e)
    {

    }
}
