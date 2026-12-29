using System;
using System.Collections.Generic;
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
    public ImageSource? StoryImage => SelectedStory?.Portrait ?? SkinAssets.Placeholder;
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

/// <summary>Reusable gameplay frame. The first available content page is PWR Insider.
/// The selection and snapshot are read-only until the approved save world is connected.</summary>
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
    private GamePhase? _phase;
    public bool IsPm => _phase == GamePhase.PM;
    public bool IsAmLayout => !IsPm;
    private ViewModelBase _currentSection = null!;
    public ViewModelBase CurrentSection { get => _currentSection; private set => Set(ref _currentSection, value); }
    public ImageSource? TopBackground => SkinAssets.GameplayTopBackground;
    public ImageSource? AmBackground => IsPm ? SkinAssets.GameplayPmBackground : SkinAssets.GameplayAmBackground;
    public ImageSource? InformationBackground => SkinAssets.GameplayInformationBackground;
    public ICommand BackCommand { get; }
    public ICommand ReturnToMainMenuCommand { get; }
    public ICommand NewsCommand { get; }
    public ICommand OfficeCommand { get; }
    public ICommand CompaniesCommand { get; }
    public ICommand HelpCommand { get; }
    public GameShellViewModel(string saveName, InsiderSnapshot snapshot, Action back, Action returnToMainMenu,
        NewGameSession? session = null, SavedGameInfo? loadedSave = null,
        AvatarWorkerData? avatar = null, StartingCompanyChoice? startingChoice = null, GamePhase? phase = null)
    {
        SaveName = saveName;
        DateText = snapshot.DateText;
        Session = session;
        LoadedSave = loadedSave;
        Avatar = avatar;
        StartingChoice = startingChoice;
        _phase = phase;
        Office = new OfficeViewModel(snapshot.Office, phase);
        OfficeCommand = new RelayCommand(() => CurrentSection = Office);
        Companies = new CompanyDirectoryViewModel(snapshot.Companies);
        CompaniesCommand = new RelayCommand(() => CurrentSection = Companies);
        void Home() => CurrentSection = News;
        News = new NewsViewModel(snapshot, section =>
            CurrentSection = new InsiderWebsitePageViewModel(section, News, snapshot.Archive, Home));
        CurrentSection = News;
        NewsCommand = new RelayCommand(Home);
        BackCommand = new RelayCommand(() => { if (CurrentSection != News) Home(); else back(); });
        ReturnToMainMenuCommand = new RelayCommand(returnToMainMenu);
        HelpCommand = new RelayCommand(() => PwrMessageBox.ShowMessage(
            "PWR Insider displays the save's recorded news, schedule, Power 500, Annual Awards, inductions and historical anniversaries. Ranking, Most Popular and Records await their approved designs. Live award scoring and advancement are not connected yet. No save changes are made here.", "PWR Insider"));
    }
    // Called only when the world adapter supplies a verified logical phase.
    // No automatic advancement or raw save phase-code interpretation.
    public void ApplyGamePhase(GamePhase phase)
    {
        if (!Enum.IsDefined(phase)) throw new ArgumentOutOfRangeException(nameof(phase));
        if (_phase == phase) return;
        _phase = phase;
        Office.ApplyPhase(phase);
        OnPropertyChanged(nameof(IsPm));
        OnPropertyChanged(nameof(IsAmLayout));
        OnPropertyChanged(nameof(AmBackground));
    }

}
