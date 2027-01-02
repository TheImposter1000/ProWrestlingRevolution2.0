using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using PWR.Services;
using PWR.Views;
using PWR.Simulation;

namespace PWR.ViewModels;

public class NewsViewModel : ViewModelBase
{
    private InsiderStory? _selectedStory;
    public ImageSource? WebsiteBackground => SkinAssets.InsiderWebsiteBackground;
    public IReadOnlyList<InsiderStory> Headlines { get; }
    public IReadOnlyList<InsiderResult> Results { get; }
    public bool HasResults => Results.Count > 0;
    public InsiderStory? SelectedStory
    {
        get => _selectedStory;
        set
        {
            if (!Set(ref _selectedStory, value)) return;
            OnPropertyChanged(nameof(CanOpenProfile));
            OnPropertyChanged(nameof(StoryImage));
            OnPropertyChanged(nameof(ShowPortraitPlaceholder));
            OnPropertyChanged(nameof(HasStoryImage));
            OnPropertyChanged(nameof(HasRelatedCompanyImage));
        }
    }
    public bool CanOpenProfile => SelectedStory?.FeaturedWorker is not null;
    public ImageSource? StoryImage => SelectedStory?.Portrait ?? SkinAssets.NoPicture;
    public bool ShowPortraitPlaceholder => StoryImage is null;
    public bool HasStoryImage => SelectedStory?.Portrait is not null || SelectedStory?.FeaturedWorker is not null;
    public bool HasRelatedCompanyImage => SelectedStory?.RelatedCompanyImage is not null;
    public ICommand SelectNewsCommand { get; }
    public ICommand SelectDiaryCommand { get; }
    public ICommand SelectRankingCommand { get; }
    public ICommand SelectPower500Command { get; }
    public ICommand SelectHallOfImmortalsCommand { get; }
    public ICommand SelectHallOfFameCommand { get; }
    public ICommand SelectAnnualAwardsCommand { get; }
    public ICommand SelectMostPopularCommand { get; }
    public ICommand SelectRecordsCommand { get; }
    public ICommand SelectOnThisDayCommand { get; }
    public ICommand OpenProfileCommand { get; }

    public NewsViewModel(InsiderSnapshot snapshot, Action<InsiderSection>? openSection = null)
    {
        Headlines = snapshot.Stories.Select((story, index) => story with { Number = index + 1 }).ToArray();
        Results = snapshot.Results;
        SelectedStory = Headlines.FirstOrDefault();
        ICommand Navigate(InsiderSection section) => new RelayCommand(() =>
        {
            if (openSection is not null) openSection(section);
            else if (section == InsiderSection.News) SelectedStory = Headlines.FirstOrDefault();
        });
        SelectNewsCommand = Navigate(InsiderSection.News);
        SelectDiaryCommand = Navigate(InsiderSection.Diary);
        SelectRankingCommand = Navigate(InsiderSection.Ranking);
        SelectPower500Command = Navigate(InsiderSection.Power500);
        SelectHallOfImmortalsCommand = Navigate(InsiderSection.HallOfImmortals);
        SelectHallOfFameCommand = Navigate(InsiderSection.HallOfFame);
        SelectAnnualAwardsCommand = Navigate(InsiderSection.AnnualAwards);
        SelectMostPopularCommand = Navigate(InsiderSection.MostPopular);
        SelectRecordsCommand = Navigate(InsiderSection.Records);
        SelectOnThisDayCommand = Navigate(InsiderSection.OnThisDay);
        OpenProfileCommand = new RelayCommand(() =>
        {
            if (SelectedStory?.FeaturedWorker is { } worker)
            {
                PwrMessageBox.ShowMessage(worker.ProfileText, worker.Name);
            }
        });
    }
}

/// <summary>Reusable gameplay frame. Hosts PWR Insider, Office, Companies, and full-screen Office overlays.</summary>
public class GameShellViewModel : ViewModelBase
{
    public string SaveName { get; }
    public string DateText { get; }
    public string GameTitle => "Pro Wrestling Revolution 2.0";
    public NewGameSession? Session { get; }
    public SavedGameInfo? LoadedSave { get; }
    public AvatarWorkerData? Avatar { get; }
    public StartingCompanyChoice? StartingChoice { get; }
    public NewsViewModel News { get; }
    public OfficeViewModel Office { get; }
    public CompanyDirectoryViewModel Companies { get; }
    public bool HasCompany => Office.Data.HasCompany;
    private GamePhase? _phase;
    public bool IsPm => _phase == GamePhase.PM;
    public bool IsAmLayout => !IsPm;
    private ViewModelBase _currentSection = null!;
    public ViewModelBase CurrentSection { get => _currentSection; private set => Set(ref _currentSection, value); }
    private ViewModelBase? _activeOverlay;
    public ViewModelBase? ActiveOverlay
    {
        get => _activeOverlay;
        private set
        {
            if (!Set(ref _activeOverlay, value)) return;
            OnPropertyChanged(nameof(HasActiveOverlay));
        }
    }
    public bool HasActiveOverlay => ActiveOverlay is not null;
    public ImageSource? TopBackground => SkinAssets.GameplayTopBackground;
    public ImageSource? AmBackground => IsPm ? SkinAssets.GameplayPmBackground : SkinAssets.GameplayAmBackground;
    public ImageSource? InformationBackground => SkinAssets.GameplayInformationBackground;
    public ICommand BackCommand { get; }
    public ICommand ReturnToMainMenuCommand { get; }
    public ICommand NewsCommand { get; }
    public ICommand OfficeCommand { get; }
    public ICommand CompaniesCommand { get; }
    public ICommand WorkersCommand { get; }
    public ICommand TrainingFacilitiesCommand { get; }
    public ICommand AlliancesCommand { get; }
    public ICommand BroadcastersCommand { get; }
    public ICommand GameWorldCommand { get; }
    public ICommand OpenOfficeSectionCommand { get; }
    public ICommand OpenCreativeCommand { get; }
    public ICommand OpenChemistryCommand { get; }
    public ICommand HelpCommand { get; }

    public string? SavedDatabasePath { get; }
    private readonly string? _configuredPictureFolder;
    private string PictureFolder => _configuredPictureFolder ?? PicturePack.SelectConfiguredName(null,
        LoadedSave?.DatabaseFolderName ?? (Session?.SourceDatabaseFolder is { Length: > 0 } folder
            ? Path.GetFileName(Path.TrimEndingDirectorySeparator(folder)) : null), GamePaths.Pictures);

    public GameShellViewModel(string saveName, InsiderSnapshot snapshot, Action back, Action returnToMainMenu,
        NewGameSession? session = null, SavedGameInfo? loadedSave = null,
        AvatarWorkerData? avatar = null, StartingCompanyChoice? startingChoice = null, GamePhase? phase = null)
    {
        SaveName = saveName;
        DateText = snapshot.DateText;
        _configuredPictureFolder = string.IsNullOrWhiteSpace(snapshot.PictureFolder) ? null : snapshot.PictureFolder;
        Session = session;
        LoadedSave = loadedSave;
        // Preview models can have no database. Real gameplay binds to exactly one
        // verified save and rejects a snapshot built from a different file.
        if (session is not null && loadedSave is not null)
            throw new InvalidOperationException("A gameplay session must have exactly one save source.");
        SavedDatabasePath = loadedSave is not null ? SaveDatabase.ValidateSelection(loadedSave)
            : session is { SaveDatabasePath.Length: > 0 } ? SaveDatabase.ValidateSession(session)
            : null;
        if (SavedDatabasePath is not null && !SaveDatabase.SamePath(SavedDatabasePath, snapshot.SourceSavePath))
            throw new InvalidOperationException("The gameplay snapshot was not read from the selected save database.");
        Avatar = avatar;
        StartingChoice = startingChoice;
        _phase = phase;
        Office = new OfficeViewModel(snapshot.Office, phase, OpenOfficeSection);
        OfficeCommand = new RelayCommand(() => { ActiveOverlay = null; CurrentSection = Office; });
        Companies = new CompanyDirectoryViewModel(snapshot.Companies);
        CompaniesCommand = new RelayCommand(OpenCompanyDirectory);
        WorkersCommand = new RelayCommand(OpenWorkersDirectory);
        TrainingFacilitiesCommand = new RelayCommand(OpenTrainingFacilities);
        AlliancesCommand = new RelayCommand(OpenAlliances);
        BroadcastersCommand = new RelayCommand(OpenBroadcastersDirectory);
        GameWorldCommand = new RelayCommand(OpenGameWorld);
        OpenOfficeSectionCommand = new ParameterRelayCommand<string>(label =>
        {
            if (!string.IsNullOrWhiteSpace(label)) OpenOfficeSection(label);
        });
        OpenCreativeCommand = new RelayCommand(() => OpenOfficeSection("Creative"));
        OpenChemistryCommand = new RelayCommand(() => OpenOfficeSection("Chemistry"));
        void Home() { ActiveOverlay = null; CurrentSection = News; }
        void OpenSection(InsiderSection section)
        {
            ActiveOverlay = null;
            CurrentSection = new InsiderWebsitePageViewModel(section, News, snapshot.Archive, Home);
        }
        News = new NewsViewModel(snapshot, OpenSection);
        CurrentSection = News;
        BackCommand = new RelayCommand(() =>
        {
            if (HasActiveOverlay) { ActiveOverlay = null; return; }
            if (CurrentSection != News) Home();
            else back();
        });
        ReturnToMainMenuCommand = new RelayCommand(returnToMainMenu);
        NewsCommand = new RelayCommand(Home);
        HelpCommand = new RelayCommand(() => PwrMessageBox.ShowMessage(
            "PWR Insider displays recorded news, schedule, Power 500, Annual Awards, inductions and historical anniversaries.", "PWR Insider"));
    }

    private void OpenCompanyDirectory()
    {
        if (SavedDatabasePath is not null)
        {
            try
            {
                var folder = LoadedSave?.DatabaseFolderName ??
                    (Session?.SourceDatabaseFolder is { Length: > 0 } source
                        ? Path.GetFileName(Path.TrimEndingDirectorySeparator(source)) : null);
                var current = InsiderNewsService.Load(SavedDatabasePath, folder, restorePlayerAssignment: true);
                Companies.Refresh(current.Companies);
            }
            catch (Exception ex)
            {
                PwrMessageBox.ShowError("Unable to refresh companies from the selected save: " + ex.Message, "Companies");
                return;
            }
        }
        ActiveOverlay = null;
        CurrentSection = Companies;
    }

    private void OpenWorkersDirectory()
    {
        var companyUid = Office.Data.CompanyUid ?? 0;
        if (SavedDatabasePath is not null && !File.Exists(SavedDatabasePath))
        {
            PwrMessageBox.ShowError("The selected save database is missing. Return to the main menu and reload the save.", "Save Game");
            return;
        }
        ActiveOverlay = new WorkersViewModel(
            SavedDatabasePath,
            companyUid,
            PictureFolder,
            () => ActiveOverlay = null,
            News.Headlines);
    }

    private void OpenTrainingFacilities()
    {
        if (SavedDatabasePath is not null && !File.Exists(SavedDatabasePath))
        {
            PwrMessageBox.ShowError("The selected save database is missing. Return to the main menu and reload the save.", "Save Game");
            return;
        }
        ActiveOverlay = new TrainingFacilitiesViewModel(
            SavedDatabasePath,
            PictureFolder,
            () => ActiveOverlay = null);
    }

    private void OpenAlliances()
    {
        var companyUid = Office.Data.CompanyUid ?? 0;
        if (SavedDatabasePath is not null && !File.Exists(SavedDatabasePath))
        {
            PwrMessageBox.ShowError("The selected save database is missing. Return to the main menu and reload the save.", "Save Game");
            return;
        }
        ActiveOverlay = new AlliancesViewModel(
            SavedDatabasePath,
            companyUid,
            PictureFolder,
            () => ActiveOverlay = null);
    }

    private void OpenBroadcastersDirectory()
    {
        var companyUid = Office.Data.CompanyUid ?? 0;
        if (SavedDatabasePath is not null && !File.Exists(SavedDatabasePath))
        {
            PwrMessageBox.ShowError("The selected save database is missing. Return to the main menu and reload the save.", "Save Game");
            return;
        }
        void Close() => ActiveOverlay = null;
        BroadcastersViewModel? directory = null;
        directory = new BroadcastersViewModel(
            SavedDatabasePath,
            companyUid,
            PictureFolder,
            Close,
            () => ActiveOverlay = new OfficeCoverageViewModel(SavedDatabasePath, companyUid, PictureFolder, Close, () => ActiveOverlay = directory));
        ActiveOverlay = directory;
    }

    private void OpenGameWorld()
    {
        if (SavedDatabasePath is not null && !File.Exists(SavedDatabasePath))
        {
            PwrMessageBox.ShowError("The selected save database is missing. Return to the main menu and reload the save.", "Save Game");
            return;
        }
        ActiveOverlay = new GameWorldViewModel(
            SavedDatabasePath,
            () => ActiveOverlay = null);
    }

    private void OpenOfficeSection(string label)
    {
        if (!Office.Data.HasCompany || Office.Data.CompanyUid is not int companyUid) return;
        if (SavedDatabasePath is not null && !File.Exists(SavedDatabasePath))
        {
            PwrMessageBox.ShowError("The selected save database is missing. Return to the main menu and reload the save.", "Save Game");
            return;
        }
        void Close() => ActiveOverlay = null;
        switch (label)
        {
            case "Booking Team":
                ActiveOverlay = new OfficeBookingTeamViewModel(SavedDatabasePath, companyUid, PictureFolder, Close);
                break;
            case "Brand Split":
                ActiveOverlay = new OfficeBrandSplitViewModel(SavedDatabasePath, companyUid,
                    Office.Data.CompanyName, Office.Data.Initials, Close, PictureFolder);
                break;
            case "Chemistry":
                ActiveOverlay = new OfficeChemistryViewModel(SavedDatabasePath, companyUid, Close);
                break;
            case "Creative":
                ActiveOverlay = new OfficeCreativeViewModel(SavedDatabasePath, companyUid,
                    Office.Data.CompanyName, Office.Data.Initials, Office.Data.Logo, PictureFolder, Close);
                break;
            case "Divisions":
                if (!string.IsNullOrWhiteSpace(SavedDatabasePath))
                    ActiveOverlay = new CompanyDivisionsViewModel(SavedDatabasePath!, companyUid, Close);
                break;
            case "End of Year Awards":
                ActiveOverlay = new OfficeAwardsViewModel(SavedDatabasePath, companyUid, Close);
                break;
            case "Figurehead":
                ActiveOverlay = new OfficeFigureheadViewModel(SavedDatabasePath, companyUid, PictureFolder, Close);
                break;
            case "Inner Circle":
                ActiveOverlay = new OfficeInnerCircleViewModel(SavedDatabasePath, companyUid, PictureFolder, Close, Office.Data.Logo);
                break;
            case "Product":
                if (!string.IsNullOrWhiteSpace(SavedDatabasePath))
                    ActiveOverlay = new CompanyProductViewModel(SavedDatabasePath!, companyUid, Close);
                break;
            case "Roster":
            case "Contracts":
                ActiveOverlay = new OfficeRosterViewModel(SavedDatabasePath, companyUid, PictureFolder, Close, News.Headlines, label == "Contracts");
                break;
            case "Stables":
                {
                    OfficeStablesViewModel? stables = null;
                    void Modify(int stableUid)
                    {
                        if (string.IsNullOrWhiteSpace(SavedDatabasePath) || stables is null) return;
                        var editor = new CompanyStablesViewModel(SavedDatabasePath, companyUid, () =>
                        {
                            stables.Reload();
                            ActiveOverlay = stables;
                        });
                        editor.OpenSolo(stableUid);
                        ActiveOverlay = editor;
                    }
                    stables = new OfficeStablesViewModel(SavedDatabasePath, companyUid, PictureFolder, Close, Modify);
                    ActiveOverlay = stables;
                    break;
                }
            case "Storylines":
                ActiveOverlay = new OfficeStorylinesViewModel(SavedDatabasePath, companyUid, PictureFolder, Close);
                break;
            case "Teams":
                {
                    OfficeTeamsViewModel? teams = null;
                    void OpenChemistryFromTeams()
                    {
                        ActiveOverlay = new OfficeChemistryViewModel(SavedDatabasePath, companyUid, () =>
                        {
                            ActiveOverlay = teams;
                        });
                    }
                    teams = new OfficeTeamsViewModel(SavedDatabasePath, companyUid, PictureFolder, Close, OpenChemistryFromTeams);
                    ActiveOverlay = teams;
                    break;
                }
            case "Titles":
            case "Title Belts":
                ActiveOverlay = new OfficeTitlesViewModel(SavedDatabasePath, companyUid, PictureFolder, Close);
                break;
            case "Tournaments":
                {
                    OfficeTournamentsViewModel? tournaments = null;
                    void OpenFromTournaments(string target)
                    {
                        if (string.Equals(target, "Teams", StringComparison.OrdinalIgnoreCase))
                        {
                            OfficeTeamsViewModel? teamsFromTournaments = null;
                            teamsFromTournaments = new OfficeTeamsViewModel(
                                SavedDatabasePath,
                                companyUid,
                                PictureFolder,
                                () => ActiveOverlay = tournaments,
                                () => ActiveOverlay = new OfficeChemistryViewModel(SavedDatabasePath, companyUid, () => ActiveOverlay = teamsFromTournaments));
                            ActiveOverlay = teamsFromTournaments;
                        }
                        else
                        {
                            ActiveOverlay = new OfficeRosterViewModel(
                                SavedDatabasePath,
                                companyUid,
                                PictureFolder,
                                () => ActiveOverlay = tournaments,
                                News.Headlines);
                        }
                    }
                    tournaments = new OfficeTournamentsViewModel(SavedDatabasePath, companyUid, Close, OpenFromTournaments);
                    ActiveOverlay = tournaments;
                    break;
                }
            case "Commentary":
                {
                    OfficeCommentaryViewModel? commentary = null;
                    commentary = new OfficeCommentaryViewModel(
                        SavedDatabasePath,
                        companyUid,
                        PictureFolder,
                        Close,
                        () => ActiveOverlay = new OfficeChemistryViewModel(SavedDatabasePath, companyUid, () => ActiveOverlay = commentary));
                    ActiveOverlay = commentary;
                    break;
                }
            case "Broadcasting":
                {
                    OfficeBroadcastingViewModel? broadcasting = null;
                    broadcasting = new OfficeBroadcastingViewModel(
                        SavedDatabasePath,
                        companyUid,
                        PictureFolder,
                        Close,
                        () => ActiveOverlay = new OfficeCoverageViewModel(SavedDatabasePath, companyUid, PictureFolder, Close, () => ActiveOverlay = broadcasting));
                    ActiveOverlay = broadcasting;
                    break;
                }
            case "Coverage":
                {
                    void OpenBroadcastingFromCoverage()
                    {
                        OfficeBroadcastingViewModel? broadcasting = null;
                        broadcasting = new OfficeBroadcastingViewModel(
                            SavedDatabasePath,
                            companyUid,
                            PictureFolder,
                            Close,
                            () => ActiveOverlay = new OfficeCoverageViewModel(SavedDatabasePath, companyUid, PictureFolder, Close, () => ActiveOverlay = broadcasting));
                        ActiveOverlay = broadcasting;
                    }
                    ActiveOverlay = new OfficeCoverageViewModel(SavedDatabasePath, companyUid, PictureFolder, Close, OpenBroadcastingFromCoverage);
                    break;
                }
        }
    }

    public void ApplyPhase(GamePhase phase)
    {
        if (!Enum.IsDefined(phase)) throw new ArgumentOutOfRangeException(nameof(phase));
        if (_phase == phase) return;
        _phase = phase;
        Office.ApplyPhase(phase);
        OnPropertyChanged(nameof(IsPm));
        OnPropertyChanged(nameof(IsAmLayout));
        OnPropertyChanged(nameof(AmBackground));
    }

    public void ApplyGamePhase(GamePhase phase) => ApplyPhase(phase);
}