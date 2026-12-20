using System.Windows.Input;
using System.Windows;
using PWR.Database;
using PWR.Services;
namespace PWR.ViewModels;
public sealed class MainViewModel : ViewModelBase
{
    private ViewModelBase _currentPage;
    public ViewModelBase CurrentPage
    {
        get => _currentPage;
        private set
        {
            if (Set(ref _currentPage, value))
            {
                IsEditorFrameworkVisible = value is EditorViewModel;
                IsWorkerPage = value is WorkerGeneralViewModel;
                IsFullScreenPage = value is EditorViewModel or WorkerGeneralViewModel;
            }
        }
    }
    private bool _isFullScreenPage;
    public bool IsFullScreenPage { get => _isFullScreenPage; private set => Set(ref _isFullScreenPage, value); }
    private bool _isWorkerPage;
    public bool IsWorkerPage { get => _isWorkerPage; private set => Set(ref _isWorkerPage, value); }
    private bool _isEditorFrameworkVisible;
    public bool IsEditorFrameworkVisible { get => _isEditorFrameworkVisible; private set => Set(ref _isEditorFrameworkVisible, value); }
    public ICommand HomeCommand { get; }
    public ICommand DatabaseCommand { get; }
    public ICommand EditorCommand { get; }
    public ICommand NewGameCommand { get; }
    public ICommand LoadGameCommand { get; }
    public ICommand OptionsCommand { get; }
    public ICommand SkinSelectorCommand { get; }
    public ICommand AchievementsCommand { get; }
    public ICommand CreditsCommand { get; }

    public MainViewModel(AccessDatabaseService database, FileDialogService dialogs, DiagnosticLog log, Action exit)
    {
        var diagnostics = new DatabaseViewModel(database, dialogs, log);
        HomeCommand = new RelayCommand(() => CurrentPage = _home);
        DatabaseCommand = new RelayCommand(() => CurrentPage = diagnostics);
        var editorDatabases = new EditorDatabaseService();
        var editorDialogs = new EditorDialogService(editorDatabases, log);
        var editor = new EditorViewModel(editorDialogs.CreateDatabase, HomeCommand, DatabaseCommand, editorDatabases, database, log);
        editor.OpenWorker = uid =>
        {
            if (editor.SelectedDatabase is null)
            {
                MessageBox.Show("Select an editor database before adding a worker.",
                    "Worker Editor", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            try
            {
                CurrentPage = new WorkerGeneralViewModel(
                    editor.SelectedDatabase.DefaultDatabasePath, uid,
                    () => CurrentPage = editor,
                    () =>
                    {
                        editor.RefreshWorkerRecords();
                        CurrentPage = editor;
                    });
            }
            catch (Exception ex)
            {
                log.Write("Unable to open worker editor", ex);
                editor.SetWorkerError(ex.Message);
                MessageBox.Show("The Worker General screen could not open.\n\n" + ex.Message,
                    "Worker Editor", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        };
        var newGame = new MenuPageViewModel("New Game", "New game initialization awaits the approved database mapping.", HomeCommand);
        var loadGame = new MenuPageViewModel("Load Game", "Save game loading has not yet been implemented.", HomeCommand);
        OptionsViewModel? options = null;
        var returnToOptions = new RelayCommand(() => CurrentPage = options!);
        var databaseSelector = new MenuPageViewModel("Database Selector", "Database selection awaits its approved interface and functionality.", returnToOptions);
        var skinSelector = new MenuPageViewModel("Skin Selector", "Skin selection awaits its approved interface and functionality.", returnToOptions);
        var achievements = new MenuPageViewModel("Achievements", "Achievements await their approved specifications.", returnToOptions);
        var credits = new MenuPageViewModel("Credits", "Credits await their approved content.", returnToOptions);
        NewGameCommand = new RelayCommand(() => CurrentPage = newGame);
        LoadGameCommand = new RelayCommand(() => CurrentPage = loadGame);
        OptionsCommand = returnToOptions;
        SkinSelectorCommand = new RelayCommand(() => CurrentPage = skinSelector);
        AchievementsCommand = new RelayCommand(() => CurrentPage = achievements);
        CreditsCommand = new RelayCommand(() => CurrentPage = credits);
        options = new OptionsViewModel(
            new RelayCommand(() => CurrentPage = databaseSelector),
            SkinSelectorCommand, AchievementsCommand, CreditsCommand, HomeCommand);
        EditorCommand = new RelayCommand(() =>
        {
            editor.RefreshDatabases();
            CurrentPage = editor;
        });
        _home = new HomeViewModel(
            NewGameCommand, LoadGameCommand, EditorCommand, OptionsCommand,
            new RelayCommand(exit));
        _currentPage = _home;
    }
    private readonly HomeViewModel _home;
}
