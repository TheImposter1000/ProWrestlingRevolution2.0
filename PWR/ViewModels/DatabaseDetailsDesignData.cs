using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using PWR.Editor;

namespace PWR.ViewModels;

// Designer-only preview: no database connection, file dialogs or save operations.
public sealed class DatabaseDetailsDesignData
{
    public string DatabaseTitle { get; set; } = "PWR Default Database";
    public string Version { get; set; } = "1.0";
    public string Author { get; set; } = "PWR";
    public string PictureFolder { get; set; } = "Default";
    public string Description { get; set; } = "Database description.";
    public int GameStartMonth { get; set; } = 1;
    public string GameStartYearText { get; set; } = "2026";
    public int RestrictedAreas { get; set; } = DatabaseClassificationCatalog.DatabaseDetails.DefaultRestrictedAreas;
    public int StartDataVariance { get; set; } = DatabaseClassificationCatalog.DatabaseDetails.DefaultStartingDataVariance;
    public string PpvRatingUnitText { get; set; } = "50000";
    public string TvRatingUnitText { get; set; } = "75000";
    public bool BackgroundLogos { get; set; } = true;
    public bool DefaultBackdrop { get; set; } = true;
    public bool CelebrityGeneration { get; set; } = true;
    public bool CanSave => true;
    public string Status => "Database Details";
    public IReadOnlyList<WorkerOption> GameStartMonthOptions => DatabaseClassificationCatalog.DatabaseDetails.StartMonth;
    public IReadOnlyList<WorkerOption> RestrictedAreaOptions => DatabaseClassificationCatalog.DatabaseDetails.RestrictedAreas;
    public IReadOnlyList<WorkerOption> StartDataVarianceOptions => DatabaseClassificationCatalog.DatabaseDetails.StartingDataVariance;
    public IReadOnlyList<DatabaseAreaConditionViewModel> Areas { get; } = DatabaseDetailsViewModel.AreaDefinitions
        .Select(area => new DatabaseAreaConditionViewModel(area.Prefix, area.DisplayName, area.DefaultActive, () => { })).ToArray();
    public ICommand BrowsePictureFolderCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand CancelCommand { get; } = new RelayCommand(() => { });
}
