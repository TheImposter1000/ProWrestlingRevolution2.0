using System.Windows;
using PWR.Database;
using PWR.ViewModels;
using PWR.Views;

namespace PWR.Services;

public sealed class EditorDialogService(EditorDatabaseService databases,DiagnosticLog log)
{
    public EditorDatabase? CreateDatabase()
    {
        var model=new CreateDatabaseViewModel(databases,log);
        var dialog=new CreateDatabaseWindow(model){Owner=Application.Current.MainWindow};
        return dialog.ShowDialog()==true?model.CreatedDatabase:null;
    }
}
