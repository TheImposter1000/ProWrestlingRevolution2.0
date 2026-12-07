using System.Windows;
using System.Windows.Threading;
using PWR.Services;
using PWR.ViewModels;
using PWR.Views;
using PWR.Database;

namespace PWR;

public partial class App : Application
{
    private readonly DiagnosticLog _log = new();

    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += HandleUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            _log.Write("Unhandled runtime error", args.ExceptionObject as Exception);
        base.OnStartup(e);
        try
        {
            _log.Write("Application starting");
            MainWindow = new MainWindow
            {
                DataContext = new MainViewModel(new AccessDatabaseService(), new FileDialogService(), _log, () => Shutdown())
            };
            MainWindow.Show();
        }
        catch (Exception ex)
        {
            ReportFatal(ex);
        }
    }

    private void HandleUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        ReportFatal(e.Exception);
    }

    private void ReportFatal(Exception ex)
    {
        _log.Write("Fatal application error", ex);
        MessageBox.Show("PWR could not continue. Diagnostic log location: " + _log.DirectoryPath,
            "Pro Wrestling Revolution", MessageBoxButton.OK, MessageBoxImage.Error);
        Shutdown(1);
    }
}
