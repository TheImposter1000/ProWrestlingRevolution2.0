using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.ComponentModel;
using Microsoft.Win32;
using PWR.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PWR.ViewModels;
using PWR.Editor;
using System.Windows.Media.Imaging;

namespace PWR.Views;

public partial class WorkerGeneralView : UserControl
{
    public WorkerGeneralView()
    {
        InitializeComponent();
        if (DesignerProperties.GetIsInDesignMode(this))
            DataContext = new WorkerGeneralDesignData();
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

    private void Portrait_Click(object sender, MouseButtonEventArgs e)
    {
        if (DesignerProperties.GetIsInDesignMode(this)
            || DataContext is not WorkerGeneralViewModel worker)
            return;

        if (!worker.PictureColumnExists)
        {
            MessageBox.Show(
                "This database does not have the worker Picture field, so a portrait cannot be saved.",
                "Worker Portrait", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            string peopleFolder = Path.Combine(GamePaths.Pictures, "People");
            Directory.CreateDirectory(peopleFolder);
            var chooser = new OpenFileDialog
            {
                Title = "Select Worker Portrait",
                Filter = "Supported pictures (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif|All files (*.*)|*.*",
                FilterIndex = 1,
                InitialDirectory = peopleFolder,
                CheckFileExists = true,
                Multiselect = false
            };
            if (chooser.ShowDialog(Window.GetWindow(this)) != true)
                return;

            // Preserve existing portraits rather than overwriting a different
            // worker's file with the same filename.
            string chosenName = WorkerPortraitFiles.Import(chooser.FileName, peopleFolder);
            worker.PictureName = chosenName;
            e.Handled = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show("Unable to select worker portrait: " + ex.Message,
                "Worker Portrait", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Button_Click(object sender, RoutedEventArgs e)
    {
        // Cancel already has Command="{Binding BackCommand}", so you can leave this empty
        // or remove Click="Button_Click" from the Cancel <Button> in XAML.
    }
}
// Designer-only preview. Never opens a database or writes game data.
public sealed class WorkerGeneralDesignData
{
    // Preview the actual worker section buttons without requiring a saved worker.
    public bool IsExisting => true;
    public IReadOnlyList<WorkerEditorNavigationItem> Navigation { get; } =
        WorkerSectionCatalog.Sections.Select(section =>
            new WorkerEditorNavigationItem(section.Key, section.Label,
                new RelayCommand(() => { }))).ToArray();

    public string Caption => "EDITING WORKER";
    public string PictureName { get; set; } = "worker_portrait.png";
    public string Biography { get; set; } = "Sample worker biography. This text is displayed only in Visual Studio's designer so the biography area can be positioned and styled.";
    public string BiographyCount => $"{Biography.Length:N0} / 5,000";
    public string Error => "";
    public BitmapSource? Portrait => SkinAssets.Placeholder;
    public ICommand SuggestNameCommand { get; } = new RelayCommand(() => { });
    public ICommand SaveCommand { get; } = new RelayCommand(() => { });
    public ICommand BackCommand { get; } = new RelayCommand(() => { });

    public IReadOnlyList<WorkerGeneralField> Personal { get; } = Make(WorkerGeneralLayout.Personal);
    public IReadOnlyList<WorkerGeneralField> Background { get; } = Make(WorkerGeneralLayout.Background);
    public IReadOnlyList<WorkerGeneralField> Physical { get; } = Make(WorkerGeneralLayout.Physical);
    public IReadOnlyList<WorkerGeneralField> Health { get; } = Make(WorkerGeneralLayout.Condition);
    public IReadOnlyList<WorkerGeneralField> Roles { get; } = Make(WorkerGeneralLayout.Roles, true);
    public IReadOnlyList<WorkerGeneralField> Status { get; } = Make(WorkerGeneralLayout.Status, true);
    public IReadOnlyList<string> GameStatusOptions { get; } = ["Active", "Left the Business", "Deceased"];
    public IReadOnlyList<string> InRingStatusOptions { get; } = ["Active", "Retired", "Not a Wrestler"];
    public IReadOnlyList<WorkerOption> FameOptions { get; } = DatabaseClassificationCatalog.WorkerProfile.Famous;
    public string GameStatus { get; set; } = "Active";
    public string InRingStatus { get; set; } = "Active";
    public int FameLevel { get; set; } = 1;
    public bool FameAvailable => true;
    public IReadOnlyList<WorkerGeneralField> Locations { get; } = Make(WorkerGeneralLayout.Locations, true);
    public IReadOnlyList<WorkerGeneralField> Languages { get; } = Make(WorkerGeneralLayout.Languages);
    public IReadOnlyList<WorkerGeneralField> Other { get; } = Make(WorkerGeneralLayout.Other);

    // Designer preview uses the same Based In/Hometown logic as the running game.
    private readonly WorkerHometownBinding _hometownBinding;
    public WorkerGeneralDesignData()
    {
        _hometownBinding = new WorkerHometownBinding(Background[4], Background[5]);
    }

    private static WorkerGeneralField[] Make(IReadOnlyList<(string Column, string Label)> definitions, bool flags = false)
    {
        return definitions.Select(d =>
        {
            var field = new WorkerGeneralField(d.Column, d.Label, flags);
            if (flags || d.Column == "OrganicBio")
            {
                field.Load(d.Column is "Wrestler" or "Personality" or "User" or "USA" or "Canada" or "OrganicBio", typeof(bool));
            }
            else if (d.Column is "Born" or "Debut" or "Death")
            {
                field.Load(d.Column switch
                {
                    "Born" => new DateTime(1990, 5, 12),
                    "Debut" => new DateTime(2008, 6, 1),
                    _ => (DateTime?)null
                }, typeof(DateTime));
            }
            else if (d.Column == "Hometown")
            {
                field.Load((byte)8, typeof(byte));
            }
            else if (d.Column is "Loyalty" or "Moveset")
            {
                field.Load(1, typeof(int), codedOptions:
                    [new WorkerOption(null, "None"), new WorkerOption(1, d.Column == "Loyalty" ? "Dynamic National Alliance" : "Standard Moveset")]);
            }
            else if (DatabaseClassificationCatalog.WorkerProfile.ByDatabaseField.TryGetValue(d.Column, out var choices))
            {
                int? sampleCode = d.Column switch
                {
                    "BasedIn" => 16,
                    "WorkerHeight" => 70,
                    "Nationality" => 4,
                    "BodyType" => 102,
                    "Speak_English" => 5,
                    "Speak_Spanish" => 3,
                    _ when d.Column.StartsWith("Speak", StringComparison.OrdinalIgnoreCase) => 0,
                    _ => 1
                };
                if (!choices.Any(option => option.Code == sampleCode))
                    sampleCode = choices.FirstOrDefault()?.Code;
                field.Load(sampleCode, typeof(int), codedOptions: choices);
            }
            else if (d.Column is "HeadCondition" or "BodyCondition" or "ArmsCondition" or "LegsCondition"
                or "WorkerWeight" or "WorkerMinWeight" or "WorkerMaxWeight" or "LoyalStrength")
            {
                field.Load(d.Column switch
                {
                    "WorkerWeight" => 223, "WorkerMinWeight" => 200, "WorkerMaxWeight" => 245,
                    "HeadCondition" => 96, "BodyCondition" => 83, "ArmsCondition" => 92,
                    "LegsCondition" => 68, _ => 75
                }, typeof(int));
            }
            else
            {
                field.Load(d.Column switch
                {
                    "Name" => "Sample Wrestler",
                    "Short Name" => "Sample",
                    "FaceGimmicks" => "Fan Favorite",
                    "HeelGimmicks" => "The Villain",
                    _ => "Sample"
                }, typeof(string));
            }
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
    public IReadOnlyList<CodeOptionStub> CodeOptions { get; set; } = Array.Empty<CodeOptionStub>();
    public object? SelectedCode { get; set; }
    public IReadOnlyList<string> LanguageOptions { get; } =
        Enumerable.Range(0, 101).Select(n => n.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray();

    public sealed record CodeOptionStub(object Code, string Label);
}
