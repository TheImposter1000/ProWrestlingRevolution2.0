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
        var editorDialogs = new EditorDialogService(new EditorDatabaseService(), log);
        var editor = new EditorViewModel(editorDialogs.CreateDatabase, HomeCommand, DatabaseCommand);
        var newGame = new MenuPageViewModel("New Game", "New game initialization awaits the approved database mapping.", HomeCommand);
        var loadGame = new MenuPageViewModel("Load Game", "Save game loading has not yet been implemented.", HomeCommand);
        OptionsViewModel? options = null;
        var returnToOptions = new RelayCommand(() => CurrentPage = options!);
        var databaseSelector = new MenuPageViewModel("Database Selector", "Database selection awaits its approved interface and functionality.", returnToOptions);
        var skinSelector = new MenuPageViewModel("Skin Selector", "Skin selection awaits its approved interface and functionality.", returnToOptions);
        var achievements = new MenuPageViewModel("Achievements", "Achievements await their approved specifications.", returnToOptions);
        var credits = new MenuPageViewModel("Credits", "Credits await their approved content.", returnToOptions);
        options = new OptionsViewModel(
            new RelayCommand(() => CurrentPage = databaseSelector),
            new RelayCommand(() => CurrentPage = skinSelector),
            new RelayCommand(() => CurrentPage = achievements),
            new RelayCommand(() => CurrentPage = credits),
            HomeCommand);
        EditorCommand = new RelayCommand(() => CurrentPage = editor);
        _home = new HomeViewModel(
            new RelayCommand(() => CurrentPage = newGame),
            new RelayCommand(() => CurrentPage = loadGame),
            EditorCommand,
            returnToOptions,
            new RelayCommand(exit));
        _currentPage = _home;
    }
    private readonly HomeViewModel _home;
}
