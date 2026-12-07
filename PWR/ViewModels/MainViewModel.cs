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
    public ICommand EditorCommand { get; }

    public MainViewModel(AccessDatabaseService database, FileDialogService dialogs, DiagnosticLog log, Action exit)
    {
        var diagnostics = new DatabaseViewModel(database, dialogs, log);
        HomeCommand = new RelayCommand(() => CurrentPage = _home);
        DatabaseCommand = new RelayCommand(() => CurrentPage = diagnostics);
        var editor = new MenuPageViewModel("Editor", "The editor interface has not yet been implemented.", HomeCommand, DatabaseCommand);
        var newGame = new MenuPageViewModel("New Game", "New game initialization awaits the approved database mapping.", HomeCommand);
        var loadGame = new MenuPageViewModel("Load Game", "Save game loading has not yet been implemented.", HomeCommand);
        var options = new MenuPageViewModel("Options", "Game options await their approved specifications.", HomeCommand);
        EditorCommand = new RelayCommand(() => CurrentPage = editor);
        _home = new HomeViewModel(
            new RelayCommand(() => CurrentPage = newGame),
            new RelayCommand(() => CurrentPage = loadGame),
            EditorCommand,
            new RelayCommand(() => CurrentPage = options),
            new RelayCommand(exit));
        _currentPage = _home;
    }
    private readonly HomeViewModel _home;
}
