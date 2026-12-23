using PWR.Database;
using PWR.Editor;
using PWR.Services;
using System;
using System.Windows;
using System.Windows.Input;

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
                IsWorkerPage = value is WorkerGeneralViewModel or WorkerSectionViewModel
                    or CompanyGeneralViewModel or CompanyPowerViewModel
                    or CompanyProductViewModel or CompanyEventsViewModel
                    or CompanyTVShowsViewModel or CompanyTagTeamsViewModel
                    or CompanyStablesViewModel;
                IsFullScreenPage = value is EditorViewModel or WorkerGeneralViewModel or WorkerSectionViewModel
                    or CompanyGeneralViewModel or CompanyPowerViewModel
                    or CompanyProductViewModel or CompanyEventsViewModel
                    or CompanyTVShowsViewModel or CompanyTagTeamsViewModel
                    or CompanyStablesViewModel;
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
                var databasePath = editor.SelectedDatabase.DefaultDatabasePath;
                var general = new WorkerGeneralViewModel(
                    databasePath, uid,
                    () => CurrentPage = editor,
                    () =>
                    {
                        editor.RefreshWorkerRecords();
                        CurrentPage = editor;
                    });
                void OpenWorkerSection(string sectionKey)
                {
                    if (general.WorkerUid is not object workerKey) return;
                    try
                    {
                        var section = new WorkerSectionViewModel(
                            databasePath, workerKey, sectionKey,
                            () => CurrentPage = general);
                        section.NavigateSection = OpenWorkerSection;
                        CurrentPage = section;
                    }
                    catch (Exception ex)
                    {
                        log.Write("Unable to open worker section " + sectionKey, ex);
                        editor.SetWorkerError(ex.Message);
                        MessageBox.Show(ex.Message, "Worker Editor", MessageBoxButton.OK,
                            MessageBoxImage.Error);
                    }
                }
                general.NavigateSection = OpenWorkerSection;
                CurrentPage = general;
            }
            catch (Exception ex)
            {
                log.Write("Unable to open worker editor", ex);
                editor.SetWorkerError(ex.Message);
                MessageBox.Show("The Worker General screen could not open.\n\n" + ex.Message,
                    "Worker Editor", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        };

        editor.OpenCompany = uid =>
        {
            if (editor.SelectedDatabase is null)
            {
                MessageBox.Show("Select an editor database before adding a company.",
                    "Company Editor", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            try
            {
                var databasePath = editor.SelectedDatabase.DefaultDatabasePath;
                var general = new CompanyGeneralViewModel(
                    databasePath, uid,
                    () => CurrentPage = editor,
                    () =>
                    {
                        editor.RefreshCompanyRecords();
                        CurrentPage = editor;
                    });
                void OpenCompanySection(string sectionKey)
                {
                    if (general.CompanyUid is not object companyKey) return;
                    try
                    {
                        switch (sectionKey.ToLowerInvariant())
                        {
                            case "power":
                                var power = new CompanyPowerViewModel(databasePath, companyKey, () => CurrentPage = general);
                                power.NavigateSection = OpenCompanySection;
                                CurrentPage = power;
                                return;

                            case "product":
                                var product = new CompanyProductViewModel(databasePath, companyKey, () => CurrentPage = general);
                                product.NavigateSection = OpenCompanySection;
                                CurrentPage = product;
                                return;

                            case "events":
                                var events = new CompanyEventsViewModel(databasePath, companyKey, () => CurrentPage = general);
                                events.NavigateSection = OpenCompanySection;
                                CurrentPage = events;
                                return;

                            case "tvshows":
                                var tvShows = new CompanyTVShowsViewModel(databasePath, companyKey, () => CurrentPage = general);
                                tvShows.NavigateSection = OpenCompanySection;
                                CurrentPage = tvShows;
                                return;

                            case "tagteams":
                                var tagTeams = new CompanyTagTeamsViewModel(databasePath, companyKey, () => CurrentPage = general);
                                tagTeams.NavigateSection = OpenCompanySection;
                                CurrentPage = tagTeams;
                                return;

                            case "stables":
                                var stables = new CompanyStablesViewModel(databasePath, companyKey, () => CurrentPage = general);
                                stables.NavigateSection = OpenCompanySection;
                                CurrentPage = stables;
                                return;

                            case "titlebelts":
                            case "titles":
                            case "belts":
                                var titleBelts = new CompanyTitleBeltsViewModel(databasePath, companyKey, () => CurrentPage = general);
                                titleBelts.NavigateSection = OpenCompanySection;
                                CurrentPage = titleBelts;
                                return;

                            case "brands":
                                var brands = new CompanyBrandsViewModel(databasePath, companyKey, () => CurrentPage = general);
                                brands.NavigateSection = OpenCompanySection;
                                CurrentPage = brands;
                                return;

                            case "divisions":
                                var divisions = new CompanyDivisionsViewModel(databasePath, companyKey, () => CurrentPage = general);
                                divisions.NavigateSection = OpenCompanySection;
                                CurrentPage = divisions;
                                return;

                            case "schedule":
                                var schedule = new CompanyScheduleViewModel(databasePath, companyKey, () => CurrentPage = general);
                                schedule.NavigateSection = OpenCompanySection;
                                CurrentPage = schedule;
                                return;

                            case "hiring":
                            case "hiringrules":
                            case "hiring_rules":
                                var hiring = new CompanyHiringRulesViewModel(databasePath, companyKey, () => CurrentPage = general);
                                hiring.NavigateSection = OpenCompanySection;
                                CurrentPage = hiring;
                                return;

                            case "production":
                            case "deptproduction":
                                var production = new CompanyProductionViewModel(databasePath, companyKey, () => CurrentPage = general);
                                production.NavigateSection = OpenCompanySection;
                                CurrentPage = production;
                                return;

                            case "titlelineage":
                            case "lineage":
                                var lineage = new CompanyTitleLineageViewModel(databasePath, companyKey, null, () => CurrentPage = general);
                                lineage.NavigateSection = OpenCompanySection;
                                CurrentPage = lineage;
                                return;

                            case "contracts":
                            case "popularity":
                                var contracts = new WorkerSectionViewModel(
                                    databasePath, companyKey, sectionKey,
                                    () => CurrentPage = general,
                                    companyMode: true);
                                contracts.NavigateSection = OpenCompanySection;
                                CurrentPage = contracts;
                                return;

                            default:
                                MessageBox.Show($"The Company {CompanySectionCatalog.Find(sectionKey).Label} screen is next on the build list.",
                                    "Company Editor", MessageBoxButton.OK, MessageBoxImage.Information);
                                return;
                        }
                    }
                    catch (Exception ex)
                    {
                        log.Write("Unable to open company section " + sectionKey, ex);
                        editor.SetWorkerError(ex.Message);
                        MessageBox.Show(ex.Message, "Company Editor", MessageBoxButton.OK,
                            MessageBoxImage.Error);
                    }
                }
                general.NavigateSection = OpenCompanySection;
                CurrentPage = general;
            }
            catch (Exception ex)
            {
                log.Write("Unable to open company editor", ex);
                editor.SetWorkerError(ex.Message);
                MessageBox.Show("The Company General screen could not open.\n\n" + ex.Message,
                    "Company Editor", MessageBoxButton.OK, MessageBoxImage.Error);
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