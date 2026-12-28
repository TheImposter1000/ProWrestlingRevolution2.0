using PWR.Services;
using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace PWR.Views;

public partial class NewGameNameWindow : Window
{
    private readonly NewGameDatabaseInfo _dbInfo;
    private readonly ToggleButton[] _areaToggles;

    public NewGameSetupResult? Result { get; private set; }

    public NewGameNameWindow(NewGameDatabaseInfo dbInfo)
    {
        InitializeComponent();
        _dbInfo = dbInfo;

        _areaToggles = new[]
        {
            Area1Toggle, Area2Toggle, Area3Toggle, Area4Toggle,
            Area5Toggle, Area6Toggle, Area7Toggle, Area8Toggle,
            Area9Toggle, Area10Toggle, Area11Toggle
        };

        SelectedDatabaseText.Text = dbInfo.DisplayHeader;

        foreach (var toggle in _areaToggles)
        {
            var id = Convert.ToInt32(toggle.Tag, CultureInfo.InvariantCulture);
            toggle.IsChecked = dbInfo.DefaultActiveAreaIds.Contains(id);
        }

        UpdateUiState();
        Loaded += (_, _) => SaveNameBox.Focus();
    }

    public static NewGameSetupResult? ShowSetup(Window? owner, NewGameDatabaseInfo dbInfo)
    {
        var win = new NewGameNameWindow(dbInfo);
        if (owner is not null && owner.IsLoaded)
            win.Owner = owner;
        return win.ShowDialog() == true ? win.Result : null;
    }

    private void UpdateUiState()
    {
        var selectedCount = _areaToggles.Count(t => t.IsChecked == true);
        ActiveAreasCountText.Text = $"ACTIVE GAME AREAS ({selectedCount} OF 11 SELECTED)";
        SelectAllButton.Content = selectedCount == 11 ? "Deselect All" : "Select All";

        var nameError = NewGameService.ValidateSaveName(_dbInfo.DatabaseFolder, SaveNameBox.Text);
        if (selectedCount == 0)
        {
            ValidationErrorText.Text = "Select at least one active game area.";
            StartNewGameButton.IsEnabled = false;
        }
        else if (!string.IsNullOrWhiteSpace(nameError))
        {
            ValidationErrorText.Text = string.IsNullOrWhiteSpace(SaveNameBox.Text) ? "" : nameError;
            StartNewGameButton.IsEnabled = false;
        }
        else
        {
            ValidationErrorText.Text = "";
            StartNewGameButton.IsEnabled = true;
        }
    }

    private void SaveNameBox_TextChanged(object sender, TextChangedEventArgs e) => UpdateUiState();

    private void AreaToggle_Click(object sender, RoutedEventArgs e) => UpdateUiState();

    private void SelectAll_Click(object sender, RoutedEventArgs e)
    {
        var target = _areaToggles.Any(t => t.IsChecked != true);
        foreach (var toggle in _areaToggles)
            toggle.IsChecked = target;
        UpdateUiState();
    }

    private void StartNewGame_Click(object sender, RoutedEventArgs e)
    {
        var nameError = NewGameService.ValidateSaveName(_dbInfo.DatabaseFolder, SaveNameBox.Text);
        if (!string.IsNullOrWhiteSpace(nameError))
        {
            ValidationErrorText.Text = nameError;
            return;
        }

        var selectedIds = _areaToggles
            .Where(t => t.IsChecked == true)
            .Select(t => Convert.ToInt32(t.Tag, CultureInfo.InvariantCulture))
            .OrderBy(id => id)
            .ToArray();

        if (selectedIds.Length == 0)
        {
            ValidationErrorText.Text = "Select at least one active game area.";
            return;
        }

        Result = new NewGameSetupResult(SaveNameBox.Text.Trim(), selectedIds);
        DialogResult = true;
        Close();
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}