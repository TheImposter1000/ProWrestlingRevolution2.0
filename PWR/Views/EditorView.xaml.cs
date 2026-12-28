using System;
using System.Windows;
using System.Windows.Controls;
using PWR.Services;
using PWR.ViewModels;

namespace PWR.Views;

public partial class EditorView : UserControl
{
    public EditorView() => InitializeComponent();

    private void EditorWorkspace_Loaded(object sender, RoutedEventArgs e)
    {
    }

    private void DataCheck_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not EditorViewModel editor || editor.SelectedDatabase is not { } selected)
        {
            PwrMessageBox.ShowMessage("Select an editor database first.", "Data Check");
            return;
        }

        try
        {
            var window = new DataCheckWindow(selected.Name, selected.DefaultDatabasePath)
            {
                Owner = Window.GetWindow(this)
            };
            window.ShowDialog();
        }
        catch (Exception ex)
        {
            new DiagnosticLog().Write("Unable to open Data Check", ex);
            PwrMessageBox.ShowError(ex.Message, "Data Check");
        }
    }
}