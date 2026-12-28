using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PWR.Services;
using PWR.Views;

namespace PWR.ViewModels;

public class NewsViewModel : ViewModelBase
{
    private readonly AvatarWorkerData? _avatar;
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
            OnPropertyChanged(nameof(ShowPortraitPlaceholder));
        }
    }
    public bool CanOpenProfile => _avatar is not null && SelectedStory?.PortraitName == _avatar.Name.ToUpperInvariant();
    public bool ShowPortraitPlaceholder => SelectedStory?.Portrait is null;
    public ICommand SelectNewsCommand { get; }
    public ICommand OpenProfileCommand { get; }

    public NewsViewModel(InsiderSnapshot snapshot, AvatarWorkerData? avatar = null)
    {
        _avatar = avatar;
        var stories = snapshot.Stories.ToArray();
        if (avatar is not null && stories.Length > 0)
        {
            stories[0] = stories[0] with
            {
                Body = stories[0].Body + $"\n\nYour selected character is {avatar.Name}. Click the portrait to view their recorded profile.",
                PortraitName = avatar.Name.ToUpperInvariant(),
                Caption = avatar.PrimaryCompany.ToUpperInvariant(),
                Portrait = LoadPortrait(avatar.PictureFullPath)
            };
        }
        Headlines = stories.Select((story, index) => story with { Number = index + 1 }).ToArray();
        Results = snapshot.Results;
        SelectedStory = Headlines.FirstOrDefault();
        SelectNewsCommand = new RelayCommand(() => SelectedStory = Headlines.FirstOrDefault());
        OpenProfileCommand = new RelayCommand(() =>
        {
            if (!CanOpenProfile || _avatar is null) return;
            PwrMessageBox.ShowMessage(_avatar.ListSubtitle + "\n\n" + _avatar.Bio, _avatar.Name);
        });
    }

    private static ImageSource? LoadPortrait(string file)
    {
        if (string.IsNullOrWhiteSpace(file) || !File.Exists(file)) return null;
        try
        {
            using var stream = File.OpenRead(file);
            var image = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            image.Freeze();
            return image;
        }
        catch (IOException) { return null; }
        catch (NotSupportedException) { return null; }
        catch (FileFormatException) { return null; }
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
    public ViewModelBase CurrentSection => News;
    public ImageSource? TopBackground => SkinAssets.GameplayTopBackground;
    public ImageSource? AmBackground => SkinAssets.GameplayAmBackground;
    public ImageSource? PmBackground => SkinAssets.GameplayPmBackground;
    public ImageSource? InformationBackground => SkinAssets.GameplayInformationBackground;
    public ICommand BackCommand { get; }
    public ICommand NewsCommand => News.SelectNewsCommand;
    public ICommand HelpCommand { get; }
    public GameShellViewModel(string saveName, InsiderSnapshot snapshot, Action back,
        NewGameSession? session = null, SavedGameInfo? loadedSave = null,
        AvatarWorkerData? avatar = null, StartingCompanyChoice? startingChoice = null)
    {
        SaveName = saveName;
        DateText = snapshot.DateText;
        Session = session;
        LoadedSave = loadedSave;
        Avatar = avatar;
        StartingChoice = startingChoice;
        News = new NewsViewModel(snapshot, avatar);
        BackCommand = new RelayCommand(back);
        HelpCommand = new RelayCommand(() => PwrMessageBox.ShowMessage(
            "PWR Insider displays recorded show history. News generation, management, saved player assignment and advancement are not connected yet. The current game date is read from the save. No save changes are made here.", "PWR Insider"));
    }
}
