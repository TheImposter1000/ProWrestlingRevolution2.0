using PWR.Services;
using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace PWR.Views;

public partial class NewGameBuilderWindow : Window
{
    private const double ProgressBarMaxWidth = 648.0;

    private readonly NewGameDatabaseInfo _dbInfo;
    private readonly NewGameSetupResult _setup;
    private string? _createdSaveDbPath;

    public NewGameSession? Session { get; private set; }

    public NewGameBuilderWindow(NewGameDatabaseInfo dbInfo, NewGameSetupResult setup)
    {
        InitializeComponent();
        _dbInfo = dbInfo;
        _setup = setup;
        Loaded += OnLoaded;
    }

    public static NewGameSession? ShowAndBuild(Window? owner, NewGameDatabaseInfo dbInfo, NewGameSetupResult setup)
    {
        var win = new NewGameBuilderWindow(dbInfo, setup);
        if (owner is not null && owner.IsLoaded)
            win.Owner = owner;
        return win.ShowDialog() == true ? win.Session : null;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            SetProgress(15, "Initializing World Database...", $"Current Step: Creating save folder SaveGames\\{_setup.SaveName}...");
            await Task.Delay(180);

            SetProgress(45, "Copying Database...", "Current Step: Copying active database into PWRsave.mdb...");
            _createdSaveDbPath = await Task.Run(() =>
                NewGameService.CreateSaveCopy(_dbInfo.DatabasePath, _dbInfo.DatabaseFolder, _setup.SaveName,
                    stagedSave =>
                    {
                        Dispatcher.Invoke(() => SetProgress(80, "Preparing Game World...",
                            $"Current Step: Configuring {_setup.ActiveAreaIds.Count} active game area(s)..."));
                        NewGameService.InitializeSave(stagedSave, _setup.ActiveAreaIds);
                    }));

            SetProgress(100, "Creation Complete", "Current Step: Save file PWRsave.mdb ready.");
            await Task.Delay(150);

            HeaderTitleText.Text = "THE GAME WORLD HAS BEEN CREATED";
            BuildingPanel.Visibility = Visibility.Collapsed;
            CompletePanel.Visibility = Visibility.Visible;
            CompleteSummaryText.Text = $"Save \"{_setup.SaveName}\" created ({_setup.ActiveAreaIds.Count} active game areas).";
            FooterStatusText.Visibility = Visibility.Collapsed;
            ContinueButton.Visibility = Visibility.Visible;
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError("Unable to create new game save.\n\n" + ex.Message, "New Game");
            DialogResult = false;
            Close();
        }
    }

    private void SetProgress(int percent, string phaseTitle, string stepText)
    {
        var clamped = Math.Clamp(percent, 0, 100);
        PhaseTitleText.Text = phaseTitle;
        PercentText.Text = $"{clamped}%";
        CurrentStepText.Text = stepText;
        ProgressFill.Width = ProgressBarMaxWidth * (clamped / 100.0);
    }

    private void Continue_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_createdSaveDbPath))
            return;

        var playerCount = 1;
        if (PlayerCountCombo.SelectedItem is ComboBoxItem item && item.Tag is not null)
            playerCount = Convert.ToInt32(item.Tag, CultureInfo.InvariantCulture);

        Session = new NewGameSession(
            _setup.SaveName,
            Path.GetDirectoryName(_createdSaveDbPath)!,
            _createdSaveDbPath,
            _dbInfo.DatabaseFolder,
            _dbInfo.DatabaseTitle,
            _setup.ActiveAreaIds,
            playerCount);

        DialogResult = true;
        Close();
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }
}