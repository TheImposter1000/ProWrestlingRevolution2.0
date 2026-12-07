using System.Windows.Input;
using PWR.Database;
using PWR.Services;
namespace PWR.ViewModels;
public sealed class MainViewModel : ViewModelBase
{
    private ViewModelBase _currentPage;
    public ViewModelBase CurrentPage { get => _currentPage; private set => Set(ref _currentPage, value); }
    public ICommand HomeCommand { get; }
    public ICommand DatabaseCommand { get; }

    public MainViewModel(AccessDatabaseService database, FileDialogService dialogs, DiagnosticLog log)
    {
        var home = new HomeViewModel();
        var diagnostics = new DatabaseViewModel(database, dialogs, log);
        _currentPage = home;
        HomeCommand = new RelayCommand(() => CurrentPage = home);
        DatabaseCommand = new RelayCommand(() => CurrentPage = diagnostics);
    }
}
