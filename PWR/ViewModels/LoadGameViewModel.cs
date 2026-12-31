using PWR.Database;
using PWR.Services;
using PWR.Views;
using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace PWR.ViewModels;

public sealed class LoadGameViewModel : ViewModelBase
{
    private readonly Action<SavedGameInfo> _onLoadSave;
    private readonly Action _onBack;
    private readonly DiagnosticLog _log;

    public ObservableCollection<SavedGameInfo> SavedGames { get; } = new();

    private SavedGameInfo? _selectedSave;
    public SavedGameInfo? SelectedSave
    {
        get => _selectedSave;
        set
        {
            if (Set(ref _selectedSave, value))
            {
                OnPropertyChanged(nameof(HasSelection));
                OnPropertyChanged(nameof(CanLoadSelected));
                OnPropertyChanged(nameof(CanRecoverSelected));
            }
        }
    }

    public bool HasSelection => SelectedSave is not null;
    public bool CanLoadSelected => SelectedSave?.IsValid == true;
    public bool CanRecoverSelected => SelectedSave?.HasRecoveryFile == true;

    public ICommand LoadCommand { get; }
    public ICommand RecoveryCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand RepairCommand { get; }
    public ICommand BackCommand { get; }

    public LoadGameViewModel(Action<SavedGameInfo> onLoadSave, Action onBack, DiagnosticLog log)
    {
        _onLoadSave = onLoadSave;
        _onBack = onBack;
        _log = log;

        LoadCommand = new RelayCommand(() =>
        {
            if (SelectedSave is { IsValid: true } save && CheckSelectedSaveScope(save))
                _onLoadSave(save);
        });

        RecoveryCommand = new RelayCommand(() =>
        {
            if (SelectedSave is null || !CheckSelectedSaveScope(SelectedSave)) return;
            if (!SelectedSave.HasRecoveryFile)
            {
                PwrMessageBox.ShowMessage("There is no recovery file available for this save game.", "Recovery");
                return;
            }
            try
            {
                LoadGameService.RestoreRecovery(SelectedSave);
                PwrMessageBox.ShowMessage($"Restored recovery backup for '{SelectedSave.SaveName}'.", "Recovery");
                Refresh(SelectedSave.SaveDatabasePath);
            }
            catch (Exception ex)
            {
                _log.Write("Unable to restore save recovery", ex);
                PwrMessageBox.ShowError("Unable to restore recovery file.\n\n" + ex.Message, "Recovery");
            }
        });

        DeleteCommand = new RelayCommand(() =>
        {
            if (SelectedSave is null || !CheckSelectedSaveScope(SelectedSave)) return;
            var confirm = MessageBox.Show(
                $"Permanently delete saved game '{SelectedSave.SaveName}'?\n\nThis cannot be undone.",
                "Delete Saved Game",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes) return;

            try
            {
                LoadGameService.DeleteSave(SelectedSave);
                Refresh();
            }
            catch (Exception ex)
            {
                _log.Write("Unable to delete save", ex);
                PwrMessageBox.ShowError("Unable to delete saved game.\n\n" + ex.Message, "Delete Saved Game");
            }
        });

        RepairCommand = new RelayCommand(() =>
        {
            if (SelectedSave is null || !File.Exists(SelectedSave.SaveDatabasePath))
            {
                PwrMessageBox.ShowMessage("Select a valid save game to check and repair.", "Repair");
                return;
            }
            if (!CheckSelectedSaveScope(SelectedSave)) return;
            try
            {
                var report = DataCheckService.Run(SaveDatabase.ValidateSelection(SelectedSave));
                PwrMessageBox.ShowMessage(
                    $"Save '{SelectedSave.SaveName}' verification complete.\n\n{report.Summary}",
                    "Repair / Verify Save");
                Refresh(SelectedSave.SaveDatabasePath);
            }
            catch (Exception ex)
            {
                _log.Write("Save repair check failed", ex);
                PwrMessageBox.ShowError("Unable to verify save database.\n\n" + ex.Message, "Repair");
            }
        });

        BackCommand = new RelayCommand(_onBack);
    }

    public void Refresh(string? preferredSavePath = null)
    {
        var pathToKeep = preferredSavePath ?? SelectedSave?.SaveDatabasePath;
        var activePath = DatabaseSelectorViewModel.LoadSavedActiveDatabasePath();
        var saves = LoadGameService.DiscoverSaves(activePath);

        SavedGames.Clear();
        foreach (var s in saves)
            SavedGames.Add(s);

        SelectedSave = FindSaveByPath(SavedGames, pathToKeep) ?? SavedGames.FirstOrDefault();
    }

    private bool CheckSelectedSaveScope(SavedGameInfo save)
    {
        var activePath = DatabaseSelectorViewModel.LoadSavedActiveDatabasePath();
        if (LoadGameService.BelongsToSelectedDatabase(GamePaths.Database, activePath, save)) return true;
        Refresh();
        PwrMessageBox.ShowMessage("This save does not belong to the currently selected database.", "Load Game");
        return false;
    }

    internal static SavedGameInfo? FindSaveByPath(
        System.Collections.Generic.IEnumerable<SavedGameInfo> saves, string? path) =>
        saves.FirstOrDefault(save => SaveDatabase.SamePath(save.SaveDatabasePath, path));

    public void RenameSelected(string newName)
    {
        if (SelectedSave is null || !CheckSelectedSaveScope(SelectedSave)) return;
        try
        {
            var renamedPath = LoadGameService.RenameSave(SelectedSave, newName);
            Refresh(renamedPath);
        }
        catch (Exception ex)
        {
            _log.Write("Unable to rename save", ex);
            PwrMessageBox.ShowError("Unable to rename saved game.\n\n" + ex.Message, "Rename");
        }
    }

    public void CopySelected(string newName)
    {
        if (SelectedSave is null || !CheckSelectedSaveScope(SelectedSave)) return;
        try
        {
            var copiedPath = LoadGameService.CopySave(SelectedSave, newName);
            Refresh(copiedPath);
        }
        catch (Exception ex)
        {
            _log.Write("Unable to copy save", ex);
            PwrMessageBox.ShowError("Unable to copy saved game.\n\n" + ex.Message, "Copy");
        }
    }
}