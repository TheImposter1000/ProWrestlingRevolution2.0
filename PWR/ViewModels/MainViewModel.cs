using PWR.Database;
using PWR.Editor;
using PWR.Services;
using PWR.Views;
using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Globalization;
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
                    or WorkerNameEditorViewModel or ShowNameEditorViewModel
                    or StableNameEditorViewModel or TagTeamNameEditorViewModel
                    or TitleNameEditorViewModel or StartAwayEditorViewModel
                    or StartInjuryEditorViewModel or StartingMoraleEditorViewModel
                    or StartStorylineEditorViewModel or TagTeamExperienceEditorViewModel
                    or AllianceEditorViewModel or AllianceMembershipEditorViewModel
                    or CommercialBrandEditorViewModel or CompanyRelationshipEditorViewModel
                    or HallOfFameEditorViewModel or HallOfImmortalsEditorViewModel
                    or EndOfYearAwardsEditorViewModel or EndOfYearCompanyAwardsEditorViewModel
                    or BroadcasterEditorViewModel or RegionalCoverageEditorViewModel
                    or BroadcastingAgreementEditorViewModel or PodcastEditorViewModel
                    or NarrativeEditorViewModel
                    or ChemistryEditorViewModel or CommentaryExperienceEditorViewModel
                    or ExcursionEditorViewModel or GraduateEditorViewModel
                    or ScandalEditorViewModel or PodcastAgreementEditorViewModel
                    or InjuryHistoryEditorViewModel or MediaGroupEditorViewModel
                    or CompanySponsorshipEditorViewModel or WorkerRelationshipEditorViewModel
                    or TrainingFacilityEditorViewModel or VenuesAndLocationsEditorViewModel or MatchTypeEditorViewModel or FreePictureEditorViewModel or ShowHistoryEditorViewModel or Power500EditorViewModel or OnThisDayEditorViewModel or TributeShowEditorViewModel or WrestlingMoveEditorViewModel or MoveSetEditorViewModel or InjuryEditorViewModel or MaskHairHistoryEditorViewModel or GimmickIdeaEditorViewModel
                    or CompanyGeneralViewModel or CompanyPowerViewModel
                    or CompanyProductViewModel or CompanyEventsViewModel
                    or CompanyTVShowsViewModel or CompanyTagTeamsViewModel
                    or CompanyStablesViewModel or CompanyTitleBeltsViewModel
                    or CompanyTitleLineageViewModel or CompanyBrandsViewModel
                    or CompanyDivisionsViewModel or CompanyScheduleViewModel
                    or CompanyHiringRulesViewModel or CompanyProductionViewModel
                    or CompanyEstimatedRosterViewModel;
                IsFullScreenPage = value is EditorViewModel or DatabaseDetailsViewModel or DatabaseSelectorViewModel or SkinSelectorViewModel or AchievementsViewModel or AvatarSelectionViewModel or CompanySelectionViewModel or GameShellViewModel or LoadGameViewModel || IsWorkerPage;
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
    public ICommand DatabaseSelectorPopupCommand { get; }
    public ICommand SkinSelectorPopupCommand { get; }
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

        editor.OpenDatabaseDetails = () =>
        {
            if (editor.SelectedDatabase is not { } selected)
            {
                PwrMessageBox.ShowMessage("Select an editor database first.", "Database Details");
                return;
            }
            try
            {
                CurrentPage = new DatabaseDetailsViewModel(selected.DefaultDatabasePath,
                    () => CurrentPage = editor,
                    () => editor.RefreshCurrentSectionRecords());
            }
            catch (Exception ex)
            {
                log.Write("Unable to open Database Details", ex);
                PwrMessageBox.ShowError(ex.Message, "Database Details");
            }
        };

        editor.OpenWorker = uid =>
        {
            if (editor.SelectedDatabase is null)
            {
                PwrMessageBox.ShowMessage("Select an editor database before adding a worker.", "Worker Editor");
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
                        PwrMessageBox.ShowError(ex.Message, "Worker Editor");
                    }
                }
                general.NavigateSection = OpenWorkerSection;
                CurrentPage = general;
            }
            catch (Exception ex)
            {
                log.Write("Unable to open worker editor", ex);
                editor.SetWorkerError(ex.Message);
                PwrMessageBox.ShowError("The Worker General screen could not open.\n\n" + ex.Message, "Worker Editor");
            }
        };

        editor.OpenCompany = uid =>
        {
            if (editor.SelectedDatabase is null)
            {
                PwrMessageBox.ShowMessage("Select an editor database before adding a company.", "Company Editor");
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
                void ReturnToCompanyGeneral()
                {
                    try { general.RefreshContractedWorkers(); }
                    catch (Exception ex) { log.Write("Unable to refresh contracted company workers", ex); }
                    CurrentPage = general;
                }
                void OpenCompanySection(string sectionKey)
                {
                    if (general.CompanyUid is not object companyKey) return;
                    try
                    {
                        switch (sectionKey.ToLowerInvariant())
                        {
                            case "power":
                                var power = new CompanyPowerViewModel(databasePath, companyKey, ReturnToCompanyGeneral);
                                power.NavigateSection = OpenCompanySection;
                                CurrentPage = power;
                                return;

                            case "product":
                                var product = new CompanyProductViewModel(databasePath, companyKey, ReturnToCompanyGeneral);
                                product.NavigateSection = OpenCompanySection;
                                CurrentPage = product;
                                return;

                            case "events":
                                var events = new CompanyEventsViewModel(databasePath, companyKey, ReturnToCompanyGeneral);
                                events.NavigateSection = OpenCompanySection;
                                CurrentPage = events;
                                return;

                            case "tvshows":
                                var tvShows = new CompanyTVShowsViewModel(databasePath, companyKey, ReturnToCompanyGeneral);
                                tvShows.NavigateSection = OpenCompanySection;
                                CurrentPage = tvShows;
                                return;

                            case "tagteams":
                                var tagTeams = new CompanyTagTeamsViewModel(databasePath, companyKey, ReturnToCompanyGeneral);
                                tagTeams.NavigateSection = OpenCompanySection;
                                CurrentPage = tagTeams;
                                return;

                            case "stables":
                                var stables = new CompanyStablesViewModel(databasePath, companyKey, ReturnToCompanyGeneral);
                                stables.NavigateSection = OpenCompanySection;
                                CurrentPage = stables;
                                return;

                            case "titlebelts":
                            case "titles":
                            case "belts":
                                var titleBelts = new CompanyTitleBeltsViewModel(databasePath, companyKey, ReturnToCompanyGeneral);
                                titleBelts.NavigateSection = OpenCompanySection;
                                titleBelts.OpenLineage = beltUid =>
                                    CurrentPage = new CompanyTitleLineageViewModel(databasePath, companyKey, beltUid, () => CurrentPage = titleBelts);
                                CurrentPage = titleBelts;
                                return;

                            case "brands":
                                var brands = new CompanyBrandsViewModel(databasePath, companyKey, ReturnToCompanyGeneral);
                                brands.NavigateSection = OpenCompanySection;
                                CurrentPage = brands;
                                return;

                            case "divisions":
                                var divisions = new CompanyDivisionsViewModel(databasePath, companyKey, ReturnToCompanyGeneral);
                                divisions.NavigateSection = OpenCompanySection;
                                CurrentPage = divisions;
                                return;

                            case "schedule":
                                var schedule = new CompanyScheduleViewModel(databasePath, companyKey, ReturnToCompanyGeneral);
                                schedule.NavigateSection = OpenCompanySection;
                                CurrentPage = schedule;
                                return;

                            case "hiring":
                            case "hiringrules":
                            case "hiring_rules":
                                var hiring = new CompanyHiringRulesViewModel(databasePath, companyKey, ReturnToCompanyGeneral);
                                hiring.NavigateSection = OpenCompanySection;
                                CurrentPage = hiring;
                                return;

                            case "production":
                            case "deptproduction":
                                var production = new CompanyProductionViewModel(databasePath, companyKey, ReturnToCompanyGeneral);
                                production.NavigateSection = OpenCompanySection;
                                CurrentPage = production;
                                return;

                            case "estimatedroster":
                            case "estimated_roster":
                            case "roster":
                                CurrentPage = new CompanyEstimatedRosterViewModel(databasePath, companyKey, ReturnToCompanyGeneral);
                                return;

                            case "titlelineage":
                            case "lineage":
                                CurrentPage = new CompanyTitleLineageViewModel(databasePath, companyKey, null, ReturnToCompanyGeneral);
                                return;

                            case "contracts":
                            case "popularity":
                                var contracts = new WorkerSectionViewModel(
                                    databasePath, companyKey, sectionKey,
                                    ReturnToCompanyGeneral,
                                    companyMode: true);
                                contracts.NavigateSection = OpenCompanySection;
                                CurrentPage = contracts;
                                return;

                            default:
                                PwrMessageBox.ShowMessage($"The Company {CompanySectionCatalog.Find(sectionKey).Label} screen is next on the build list.", "Company Editor");
                                return;
                        }
                    }
                    catch (Exception ex)
                    {
                        log.Write("Unable to open company section " + sectionKey, ex);
                        editor.SetWorkerError(ex.Message);
                        PwrMessageBox.ShowError(ex.Message, "Company Editor");
                    }
                }
                general.NavigateSection = OpenCompanySection;
                CurrentPage = general;
            }
            catch (Exception ex)
            {
                log.Write("Unable to open company editor", ex);
                editor.SetWorkerError(ex.Message);
                PwrMessageBox.ShowError("The Company General screen could not open.\n\n" + ex.Message, "Company Editor");
            }
        };

        editor.OpenSectionRecord = (tableName, recordKey) =>
        {
            if (editor.SelectedDatabase is null)
            {
                PwrMessageBox.ShowMessage("Select an editor database first.", "Database Editor");
                return;
            }

            var databasePath = editor.SelectedDatabase.DefaultDatabasePath;
            void ReturnToEditor()
            {
                editor.RefreshCurrentSectionRecords();
                CurrentPage = editor;
            }

            try
            {
                switch (tableName.ToLowerInvariant())
                {
                    case "tblgeneratename":
                        {
                            CurrentPage = new WorkerNameEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblgenerateshow":
                        {
                            CurrentPage = new ShowNameEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblgeneratestable":
                        {
                            CurrentPage = new StableNameEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblgenerateteam":
                        {
                            CurrentPage = new TagTeamNameEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblgeneratetitle":
                        {
                            CurrentPage = new TitleNameEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblstartaway":
                        {
                            CurrentPage = new StartAwayEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblstartinjury":
                        {
                            CurrentPage = new StartInjuryEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblstartingmorale":
                        {
                            CurrentPage = new StartingMoraleEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblstartstoryline":
                        {
                            CurrentPage = new StartStorylineEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tbltagteamexperience":
                        {
                            CurrentPage = new TagTeamExperienceEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblalliance":
                        {
                            CurrentPage = new AllianceEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblalliancemembership":
                        {
                            CurrentPage = new AllianceMembershipEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblcommercialbrand":
                        {
                            CurrentPage = new CommercialBrandEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblcompanyrelationship":
                        {
                            CurrentPage = new CompanyRelationshipEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblhalloffame":
                        {
                            CurrentPage = new HallOfFameEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblhallofimmortals":
                        {
                            CurrentPage = new HallOfImmortalsEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblendofyearawards":
                        {
                            CurrentPage = new EndOfYearAwardsEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblendofyearcompanyawards":
                        {
                            CurrentPage = new EndOfYearCompanyAwardsEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblbroadcaster":
                        {
                            var broadcasterVm = new BroadcasterEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            broadcasterVm.OpenRegionalCoverage = owner =>
                            {
                                CurrentPage = new RegionalCoverageEditorViewModel(
                                    owner.Name,
                                    owner.GetCoverageSnapshot(),
                                    updated =>
                                    {
                                        owner.ApplyCoverageSnapshot(updated);
                                        CurrentPage = owner;
                                    },
                                    () => CurrentPage = owner);
                            };
                            CurrentPage = broadcasterVm;
                            return;
                        }

                    case "tblbroadcastingagreement":
                        {
                            CurrentPage = new BroadcastingAgreementEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblpodcast":
                        {
                            CurrentPage = new PodcastEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblnarrative":
                        {
                            CurrentPage = new NarrativeEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblchemistry":
                        {
                            CurrentPage = new ChemistryEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblcommentaryexperience":
                        {
                            CurrentPage = new CommentaryExperienceEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblexcursion":
                        {
                            CurrentPage = new ExcursionEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblgraduate":
                        {
                            CurrentPage = new GraduateEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblscandal":
                        {
                            CurrentPage = new ScandalEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblpodcastagreement":
                        {
                            CurrentPage = new PodcastAgreementEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblinjuryhistory":
                        {
                            CurrentPage = new InjuryHistoryEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblmediagroup":
                        {
                            CurrentPage = new MediaGroupEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblcompanysponsorship":
                        {
                            CurrentPage = new CompanySponsorshipEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblworkerrelationship":
                        {
                            CurrentPage = new WorkerRelationshipEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tbltrainingfacility":
                        {
                            CurrentPage = new TrainingFacilityEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblvenuesandlocations":
                        {
                            CurrentPage = new VenuesAndLocationsEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblmatchtype":
                        {
                            CurrentPage = new MatchTypeEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblfreepics":
                        {
                            CurrentPage = new FreePictureEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblshowhistory":
                        {
                            CurrentPage = new ShowHistoryEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblpower500":
                        {
                            CurrentPage = new Power500EditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblonthisday":
                        {
                            CurrentPage = new OnThisDayEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tbltribute":
                        {
                            CurrentPage = new TributeShowEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblwrestlingmove":
                        {
                            CurrentPage = new WrestlingMoveEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblmoveset":
                        {
                            CurrentPage = new MoveSetEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblinjury":
                        {
                            CurrentPage = new InjuryEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblmaskhairhistory":
                        {
                            CurrentPage = new MaskHairHistoryEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tblgimmick":
                        {
                            CurrentPage = new GimmickIdeaEditorViewModel(databasePath, recordKey, ReturnToEditor);
                            return;
                        }

                    case "tbltitlelineage":
                        {
                            int? beltUid = null;
                            string? recordName = null;
                            if (recordKey is string composite)
                            {
                                var sep = composite.IndexOf('|');
                                if (sep > 0)
                                {
                                    if (int.TryParse(composite[..sep], NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed > 0)
                                        beltUid = parsed;
                                    recordName = composite[(sep + 1)..];
                                }
                            }

                            var lineage = new CompanyTitleLineageViewModel(databasePath, companyUid: null, beltUid, ReturnToEditor);
                            if (!string.IsNullOrWhiteSpace(recordName))
                                lineage.SelectRecordName(recordName);
                            CurrentPage = lineage;
                            return;
                        }

                    case "tblevent":
                        {
                            var companyUid = ResolveOwnerCompanyUid(databasePath, "tblEvent", "FedUID", recordKey, allowZero: false);
                            if (companyUid is null)
                            {
                                PwrMessageBox.ShowMessage("Create at least one Company before adding an Event.", "Events");
                                return;
                            }
                            var vm = new CompanyEventsViewModel(databasePath, companyUid, ReturnToEditor);
                            vm.OpenSolo(recordKey);
                            CurrentPage = vm;
                            return;
                        }

                    case "tbltvshow":
                        {
                            var companyUid = ResolveOwnerCompanyUid(databasePath, "tblTVShow", "FedUID", recordKey, allowZero: false);
                            if (companyUid is null)
                            {
                                PwrMessageBox.ShowMessage("Create at least one Company before adding a TV Show.", "TV Shows");
                                return;
                            }
                            var vm = new CompanyTVShowsViewModel(databasePath, companyUid, ReturnToEditor);
                            vm.OpenSolo(recordKey);
                            CurrentPage = vm;
                            return;
                        }

                    case "tbltagteam":
                        {
                            var companyUid = ResolveOwnerCompanyUid(databasePath, "tblTagTeam", "FedUID", recordKey, allowZero: true) ?? 0;
                            var vm = new CompanyTagTeamsViewModel(databasePath, companyUid, ReturnToEditor);
                            vm.OpenSolo(recordKey);
                            CurrentPage = vm;
                            return;
                        }

                    case "tblstable":
                        {
                            var companyUid = ResolveOwnerCompanyUid(databasePath, "tblStable", "FedUID", recordKey, allowZero: true) ?? 0;
                            var vm = new CompanyStablesViewModel(databasePath, companyUid, ReturnToEditor);
                            vm.OpenSolo(recordKey);
                            CurrentPage = vm;
                            return;
                        }

                    case "tbltitlebelt":
                        {
                            var companyUid = ResolveOwnerCompanyUid(databasePath, "tblTitleBelt", "FedUID", recordKey, allowZero: false);
                            if (companyUid is null)
                            {
                                PwrMessageBox.ShowMessage("Create at least one Company before adding a Title Belt.", "Title Belts");
                                return;
                            }
                            var vm = new CompanyTitleBeltsViewModel(databasePath, companyUid, ReturnToEditor);
                            vm.OpenLineage = beltUid =>
                                CurrentPage = new CompanyTitleLineageViewModel(databasePath, companyUid, beltUid, () => CurrentPage = vm);
                            vm.OpenSolo(recordKey);
                            CurrentPage = vm;
                            return;
                        }

                    case "tblalternative":
                        {
                            var workerUid = ResolveAlterEgoOwnerWorkerUid(databasePath, recordKey);
                            if (workerUid is null)
                            {
                                PwrMessageBox.ShowMessage("Create at least one Worker before adding an Alter Ego.", "Alter Egos");
                                return;
                            }
                            var vm = new WorkerSectionViewModel(databasePath, workerUid, "alteregos", ReturnToEditor);
                            vm.OpenSoloAlterEgo(recordKey);
                            CurrentPage = vm;
                            return;
                        }

                    case "tblcontract":
                        {
                            var companyUid = ResolveOwnerCompanyUid(databasePath, "tblContract", "Employer", recordKey, allowZero: false);
                            if (companyUid is null)
                            {
                                PwrMessageBox.ShowMessage("Create at least one Company before adding a Contract.", "Contracts");
                                return;
                            }
                            var vm = new WorkerSectionViewModel(databasePath, companyUid, "contracts", ReturnToEditor, companyMode: true);
                            vm.OpenSoloContract(recordKey);
                            CurrentPage = vm;
                            return;
                        }
                }
            }
            catch (Exception ex)
            {
                log.Write("Unable to open solo table " + tableName, ex);
                editor.SetWorkerError(ex.Message);
                PwrMessageBox.ShowError("Unable to open editor.\n\n" + ex.Message, "Database Editor");
            }
        };

        var loadGame = new LoadGameViewModel(
            selectedSave =>
            {
                var loadPage = CurrentPage;
                try
                {
                    var snapshot = InsiderNewsService.Load(SaveDatabase.ValidateSelection(selectedSave), selectedSave.DatabaseFolderName,
                        restorePlayerAssignment: true);
                    CurrentPage = new GameShellViewModel(selectedSave.SaveName, snapshot,
                        () => CurrentPage = loadPage, () => CurrentPage = _home, loadedSave: selectedSave);
                }
                catch (Exception ex)
                {
                    log.Write("Unable to open PWR Insider", ex);
                    PwrMessageBox.ShowError("Unable to open PWR Insider.\n\n" + ex.Message, "Load Game");
                }
            },
            () => CurrentPage = _home,
            log);

        OptionsViewModel? options = null;
        var returnToOptions = new RelayCommand(() => CurrentPage = options!);
        var databaseSelector = new DatabaseSelectorViewModel(
            editorDatabases,
            editorDialogs.CreateDatabase,
            returnToOptions,
            log,
            selectedDb => editor.RefreshDatabases(selectedDb.FolderPath));
        var skinSelector = new SkinSelectorViewModel(returnToOptions, log);
        var achievements = new AchievementsViewModel(returnToOptions);
        var credits = new MenuPageViewModel("Credits", "Credits await their approved content.", returnToOptions);

        DatabaseSelectorPopupCommand = new RelayCommand(() =>
        {
            var popupVm = new DatabaseSelectorViewModel(
                editorDatabases,
                editorDialogs.CreateDatabase,
                returnToOptions,
                log,
                selectedDb => editor.RefreshDatabases(selectedDb.FolderPath));
            DatabaseSelectorWindow.ShowSelector(Application.Current?.MainWindow, popupVm);
        });

        SkinSelectorPopupCommand = new RelayCommand(() =>
        {
            var popupVm = new SkinSelectorViewModel(returnToOptions, log);
            SkinSelectorWindow.ShowSelector(Application.Current?.MainWindow, popupVm);
        });

        NewGameCommand = new RelayCommand(() =>
        {
            var activePath = DatabaseSelectorViewModel.LoadSavedActiveDatabasePath();
            var dbInfo = NewGameService.ResolveActiveDatabase(activePath, null);
            if (dbInfo is null)
            {
                PwrMessageBox.ShowMessage("Select an active database with a readable PWRDefault.mdb first.", "New Game");
                return;
            }

            CurrentPage = _home;
            var owner = Application.Current?.MainWindow;

            if (!NewGameDataCheckWindow.ShowAndCheck(owner, dbInfo.DatabasePath, dbInfo.DatabaseTitle))
                return;

            var setup = NewGameNameWindow.ShowSetup(owner, dbInfo);
            if (setup is null)
                return;

            var session = NewGameBuilderWindow.ShowAndBuild(owner, dbInfo, setup);
            if (session is null)
                return;

            try
            {
                CurrentPage = new AvatarSelectionViewModel(
                    session,
                    onBack: () => CurrentPage = _home,
                    onAvatarChosen: (chosenSession, selectedAvatar, password) =>
                    {
                        var avatarPage = CurrentPage;
                        try
                        {
                            CurrentPage = new CompanySelectionViewModel(
                                chosenSession, selectedAvatar, password,
                                () => CurrentPage = avatarPage,
                                companyPage =>
                                {
                                    try
                                    {
                                        var choice = companyPage.PendingChoice;
                                        // Company selection has already persisted tblPlayerInfo.
                                        // Read it back exactly as Load Game does, so the first
                                        // gameplay screen cannot mask a broken save with a temporary context.
                                        var snapshot = InsiderNewsService.Load(SaveDatabase.ValidateSession(chosenSession),
                                            System.IO.Path.GetFileName(System.IO.Path.TrimEndingDirectorySeparator(chosenSession.SourceDatabaseFolder)),
                                            restorePlayerAssignment: true);
                                        if (choice?.Role is StartingCompanyRole.Owner or StartingCompanyRole.Booker &&
                                            snapshot.Office.CompanyUid != choice.CompanyUid)
                                            throw new InvalidOperationException("The selected company was not restored from the saved player assignment.");
                                        CurrentPage = new GameShellViewModel(chosenSession.SaveName, snapshot,
                                            () => CurrentPage = companyPage, () => CurrentPage = _home, session: chosenSession,
                                            avatar: selectedAvatar, startingChoice: companyPage.PendingChoice);
                                    }
                                    catch (Exception ex)
                                    {
                                        log.Write("Unable to open PWR Insider", ex);
                                        PwrMessageBox.ShowError("Unable to open PWR Insider.\n\n" + ex.Message, "New Game");
                                    }
                                });
                        }
                        catch (Exception ex)
                        {
                            log.Write("Unable to open Company Selection", ex);
                            PwrMessageBox.ShowError("Unable to open Company Selection.\n\n" + ex.Message, "New Game");
                        }
                    });
            }
            catch (Exception ex)
            {
                log.Write("Unable to open Avatar Selection", ex);
                PwrMessageBox.ShowError("Unable to open Avatar Selection.\n\n" + ex.Message, "New Game");
            }
        });

        LoadGameCommand = new RelayCommand(() =>
        {
            loadGame.Refresh();
            CurrentPage = loadGame;
        });
        OptionsCommand = returnToOptions;
        SkinSelectorCommand = new RelayCommand(() =>
        {
            skinSelector.Refresh();
            CurrentPage = skinSelector;
        });
        AchievementsCommand = new RelayCommand(() =>
        {
            AchievementService.ClearIconCache();
            achievements.Refresh();
            CurrentPage = achievements;
        });
        CreditsCommand = new RelayCommand(() => CurrentPage = credits);
        options = new OptionsViewModel(
            new RelayCommand(() =>
            {
                databaseSelector.Refresh(editor.SelectedDatabase?.FolderPath);
                CurrentPage = databaseSelector;
            }),
            SkinSelectorCommand, AchievementsCommand, CreditsCommand, HomeCommand);
        EditorCommand = new RelayCommand(() =>
        {
            editor.Search = "";
            var activePath = DatabaseSelectorViewModel.LoadSavedActiveDatabasePath();
            editor.RefreshDatabases(string.IsNullOrWhiteSpace(activePath) ? null : activePath);
            CurrentPage = editor;
        });
        _home = new HomeViewModel(
            NewGameCommand, LoadGameCommand, EditorCommand, OptionsCommand,
            new RelayCommand(exit));
        _currentPage = _home;
    }

    private static object? ResolveOwnerCompanyUid(
        string databasePath,
        string tableName,
        string ownerColumn,
        object? recordKey,
        bool allowZero)
    {
        var builder = new OleDbConnectionStringBuilder
        {
            Provider = "Microsoft.ACE.OLEDB.12.0",
            DataSource = AccessDatabaseService.ValidateMdbPath(databasePath)
        };
        builder["Mode"] = "Read";

        using var connection = new OleDbConnection(builder.ConnectionString);
        connection.Open();

        if (recordKey is not null)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = $"SELECT [{ownerColumn}] FROM [{tableName}] WHERE [UID] = ?";
            cmd.Parameters.AddWithValue("@p1", Convert.ToInt32(recordKey, CultureInfo.InvariantCulture));
            var scalar = cmd.ExecuteScalar();
            if (scalar is not null && scalar != DBNull.Value)
            {
                var ownerId = Convert.ToInt32(scalar, CultureInfo.InvariantCulture);
                if (ownerId > 0 || allowZero)
                    return ownerId;
            }
        }

        using var firstCmd = connection.CreateCommand();
        firstCmd.CommandText = "SELECT TOP 1 [FedUID] FROM [tblCompany] ORDER BY [Name]";
        var first = firstCmd.ExecuteScalar();
        if (first is not null && first != DBNull.Value)
            return Convert.ToInt32(first, CultureInfo.InvariantCulture);

        return allowZero ? 0 : null;
    }

    private static object? ResolveAlterEgoOwnerWorkerUid(string databasePath, object? recordKey)
    {
        var builder = new OleDbConnectionStringBuilder
        {
            Provider = "Microsoft.ACE.OLEDB.12.0",
            DataSource = AccessDatabaseService.ValidateMdbPath(databasePath)
        };
        builder["Mode"] = "Read";

        using var connection = new OleDbConnection(builder.ConnectionString);
        connection.Open();

        if (recordKey is not null)
        {
            var colNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using (var schemaCmd = connection.CreateCommand())
            {
                schemaCmd.CommandText = "SELECT TOP 1 * FROM [tblAlternative]";
                using var sr = schemaCmd.ExecuteReader(System.Data.CommandBehavior.SchemaOnly);
                for (int i = 0; i < sr.FieldCount; i++)
                    colNames.Add(sr.GetName(i));
            }

            var keyCol = colNames.Contains("UID") ? "UID" : "WorkerUID";
            var workerCol = colNames.Contains("UID") ? "WorkerUID" : "Worker";

            if (colNames.Contains(workerCol))
            {
                using var cmd = connection.CreateCommand();
                cmd.CommandText = $"SELECT [{workerCol}] FROM [tblAlternative] WHERE [{keyCol}] = ?";
                cmd.Parameters.AddWithValue("@p1", Convert.ToInt32(recordKey, CultureInfo.InvariantCulture));
                var scalar = cmd.ExecuteScalar();
                if (scalar is not null && scalar != DBNull.Value)
                {
                    var ownerId = Convert.ToInt32(scalar, CultureInfo.InvariantCulture);
                    if (ownerId > 0)
                        return ownerId;
                }
            }
        }

        using var firstCmd = connection.CreateCommand();
        firstCmd.CommandText = "SELECT TOP 1 [WorkerUID] FROM [tblWorker] ORDER BY [Name]";
        var first = firstCmd.ExecuteScalar();
        if (first is not null && first != DBNull.Value)
            return Convert.ToInt32(first, CultureInfo.InvariantCulture);

        return null;
    }

    private readonly HomeViewModel _home;
}