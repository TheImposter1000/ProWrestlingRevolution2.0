using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Windows.Input;
using Microsoft.Win32;
using PWR.Services;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using PWR.ViewModels;
using PWR.Editor;

namespace PWR.Views;

public partial class WorkerGeneralView : UserControl
{
    public WorkerGeneralView()
    {
        InitializeComponent();
        if (DesignerProperties.GetIsInDesignMode(this))
            DataContext = new WorkerGeneralDesignData();
    }

    private void Portrait_Click(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is not WorkerGeneralViewModel worker) return;
        try
        {
            var peopleFolder = Path.Combine(GamePaths.Pictures, "People");
            Directory.CreateDirectory(peopleFolder);
            var chooser = new OpenFileDialog
            {
                Title = "Select Worker Portrait",
                Filter = "PNG images (*.png)|*.png|JPEG images (*.jpg;*.jpeg)|*.jpg;*.jpeg",
                InitialDirectory = peopleFolder,
                CheckFileExists = true,
                Multiselect = false
            };
            if (chooser.ShowDialog() != true) return;

            var source = Path.GetFullPath(chooser.FileName);
            var name = Path.GetFileName(source);
            var destination = Path.GetFullPath(Path.Combine(peopleFolder, name));
            if (!string.Equals(source, destination, StringComparison.OrdinalIgnoreCase))
            {
                if (File.Exists(destination))
                {
                    var stem = Path.GetFileNameWithoutExtension(name);
                    var ext = Path.GetExtension(name);
                    var index = 1;
                    do
                    {
                        name = stem + "_" + index.ToString(System.Globalization.CultureInfo.InvariantCulture) + ext;
                        destination = Path.Combine(peopleFolder, name);
                        index++;
                    }
                    while (File.Exists(destination));
                }
                File.Copy(source, destination, overwrite: false);
            }
            worker.PictureName = name;
            e.Handled = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show("Unable to select portrait. " + ex.Message,
                "Worker Editor", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void WorkerDateButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: WorkerGeneralField field } || !field.IsDate || !field.Available)
            return;
        if (Window.GetWindow(this) is not Window owner) return;

        var startYear = field.Date?.Year ?? 2010;
        var selected = CalendarWindow.PickDate(owner, startYear, field.Date);
        if (selected.HasValue) field.Date = selected.Value;
    }
}

// Designer-only preview. Never opens a database or writes game data.
public sealed class WorkerGeneralDesignData
{
    public string PictureName { get; set; } = "worker_portrait.png";
    public string Biography { get; set; } = "Sample worker biography.";
    public string BiographyCount => "132 / 5,000";
    public string Error => "";
    public object? Portrait => null;
    public bool IsExisting => true;
    public IReadOnlyList<WorkerEditorNavigationItem> Navigation { get; } =
        WorkerSectionCatalog.Sections.Select(section =>
            new WorkerEditorNavigationItem(section.Key, section.Label,
                new RelayCommand(() => { }))).ToArray();

    public IReadOnlyList<WorkerGeneralField> Personal { get; } = Make(WorkerGeneralLayout.Personal);
    public IReadOnlyList<WorkerGeneralField> Background { get; } = Make(WorkerGeneralLayout.Background);
    public IReadOnlyList<WorkerGeneralField> Physical { get; } = Make(WorkerGeneralLayout.Physical);
    public IReadOnlyList<WorkerGeneralField> Roles { get; } = Make(WorkerGeneralLayout.Roles, true);
    public IReadOnlyList<WorkerGeneralField> Status { get; } = Make(WorkerGeneralLayout.Status, true);
    public IReadOnlyList<string> GameStatusOptions { get; } = ["Active", "Left the Business", "Deceased"];
    public IReadOnlyList<string> InRingStatusOptions { get; } = ["Active", "Retired", "Not a Wrestler"];
    public IReadOnlyList<WorkerOption> FameOptions { get; } = WorkerEditorLookups.Famous;
    public string GameStatus { get; set; } = "Active";
    public string InRingStatus { get; set; } = "Active";
    public int FameLevel { get; set; } = 1;
    public bool FameAvailable => true;
    public IReadOnlyList<WorkerGeneralField> Locations { get; } = Make(WorkerGeneralLayout.Locations, true);
    public IReadOnlyList<WorkerGeneralField> Languages { get; } = Make(WorkerGeneralLayout.Languages);
    public IReadOnlyList<WorkerGeneralField> Other { get; } = Make(WorkerGeneralLayout.Other);

    private static readonly HashSet<string> DateColumns = new(StringComparer.OrdinalIgnoreCase)
        { "Born", "Debut", "Death" };
    private static readonly HashSet<string> NumberColumns = new(StringComparer.OrdinalIgnoreCase)
        { "WorkerHeight", "WorkerWeight", "WorkerMinWeight", "WorkerMaxWeight",
          "LoyalStrength", "Age_Matures", "Age_Declines", "Age_Relevant", "Age_Retirement" };

    private static WorkerGeneralField[] Make(IReadOnlyList<(string Column, string Label)> definitions, bool flags = false)
    {
        return definitions.Select(d =>
        {
            var field = new WorkerGeneralField(d.Column, d.Label, flags);
            var type = flags ? typeof(bool) : DateColumns.Contains(d.Column) ? typeof(DateTime)
                : NumberColumns.Contains(d.Column) || d.Column.StartsWith("Speak_", StringComparison.OrdinalIgnoreCase)
                    || d.Column.StartsWith("Speaks_", StringComparison.OrdinalIgnoreCase)
                    ? typeof(int) : typeof(string);
            object? value = flags ? d.Column is "Wrestler" or "Active" or "USA"
                : type == typeof(DateTime) ? d.Column == "Born" ? new DateTime(1990, 5, 12) : null
                : type == typeof(int) ? d.Column.StartsWith("Speak", StringComparison.OrdinalIgnoreCase) ? 4 : 75 : d.Column switch
                {
                    "Name" => "Sample Wrestler",
                    "Short Name" => "Sample",
                    "Gender" => "Male",
                    "Nationality" => "American",
                    "Pronouns" => "He/Him",
                    "BasedIn" => "USA",
                    "Hometown" => "California",
                    "Race" => "White",
                    "Sexuality" => "Straight",
                    "Hair" => "Brown",
                    "CompetesAgainst" => "Men",
                    "Relationship" => "Single",
                    "BodyType" => "Athletic",
                    "Style" => "Regular",
                    _ => ""
                };
            field.Load(value, type);
            return field;
        }).ToArray();
    }
}

 
// Purely visual XAML designer model. Runtime records continue to use WorkerGeneralField.
public sealed class WorkerGeneralDesignField
{
    public string Column { get; set; } = "";
    public string Label { get; set; } = "";
    public string Text { get; set; } = "";
    public bool Checked { get; set; }
    public bool Available { get; set; } = true;
    public bool IsBoolean { get; set; }
    public bool IsDate { get; set; }
    public bool IsNumber { get; set; }
    public bool IsSelection { get; set; }
    public bool IsCodedSelection { get; set; }
    public bool IsPlainText => !IsBoolean && !IsDate && !IsNumber && !IsSelection && !IsCodedSelection;
    public DateTime? Date { get; set; }
    public IReadOnlyList<string> Options { get; set; } = Array.Empty<string>();
    public IReadOnlyList<WorkerOption> CodeOptions { get; set; } = WorkerEditorLookups.LanguageProficiency;
    public int? SelectedCode { get; set; } = 4;
    public IReadOnlyList<WorkerOption> LanguageOptions => WorkerEditorLookups.LanguageProficiency;
}
