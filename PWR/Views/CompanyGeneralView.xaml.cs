using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using PWR.Editor;
using PWR.Services;
using PWR.ViewModels;

namespace PWR.Views;

public partial class CompanyGeneralView : UserControl
{
    public CompanyGeneralView()
    {
        InitializeComponent();
        if (DesignerProperties.GetIsInDesignMode(this))
            DataContext = new CompanyGeneralDesignData();
    }

    private void CompanyDateButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: WorkerGeneralField field }
            || !field.IsDate || !field.Available)
            return;
        if (Window.GetWindow(this) is not Window owner) return;

        var startYear = field.Date?.Year ?? 2010;
        var selected = CalendarWindow.PickDate(owner, startYear, field.Date);
        if (selected.HasValue) field.Date = selected.Value;
    }

    private void Logo_Click(object sender, MouseButtonEventArgs e)
    {
        if (DesignerProperties.GetIsInDesignMode(this)
            || DataContext is not CompanyGeneralViewModel company)
            return;

        if (!company.LogoColumnExists)
        {
            MessageBox.Show(
                "This database does not have the company Logo field, so a logo cannot be saved.",
                "Company Logo", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var chosen = PickPicture(company.Pictures, "Select Company Logo", "Logos");
        if (chosen is null) return;
        company.LogoName = chosen;
        e.Handled = true;
    }

    private void Backdrop_Click(object sender, MouseButtonEventArgs e)
    {
        if (DesignerProperties.GetIsInDesignMode(this)
            || DataContext is not CompanyGeneralViewModel company)
            return;

        if (!company.BackdropColumnExists)
        {
            MessageBox.Show(
                "This database does not have the company Backdrop field, so a backdrop cannot be saved.",
                "Company Backdrop", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var chosen = PickPicture(company.Pictures, "Select Company Backdrop", "Logo_Backdrops");
        if (chosen is null) return;
        company.BackdropName = chosen;
        e.Handled = true;
    }

    private void BannerBrowse_Click(object sender, RoutedEventArgs e)
    {
        if (DesignerProperties.GetIsInDesignMode(this)
            || DataContext is not CompanyGeneralViewModel company)
            return;

        var chosen = PickPicture(company.Pictures, "Select Company Banner", "Banners");
        if (chosen is null) return;
        company.BannerField.Text = chosen;
    }

    private string? PickPicture(PicturePack pictures, string title, string subfolder)
    {
        try
        {
            string folder = pictures.DirectoryFor(subfolder);
            Directory.CreateDirectory(folder);
            var chooser = new OpenFileDialog
            {
                Title = title,
                Filter = "Supported pictures (*.png;*.jpg;*.jpeg;*.gif)|*.png;*.jpg;*.jpeg;*.gif|All files (*.*)|*.*",
                FilterIndex = 1,
                InitialDirectory = folder,
                CheckFileExists = true,
                Multiselect = false
            };
            if (chooser.ShowDialog(Window.GetWindow(this)) != true)
                return null;

            return WorkerPortraitFiles.Import(chooser.FileName, folder);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Unable to select picture: " + ex.Message,
                title, MessageBoxButton.OK, MessageBoxImage.Warning);
            return null;
        }
    }
}

// Designer-only preview. Never opens a database or writes game data.
public sealed class CompanyGeneralDesignData
{
    public bool IsExisting => true;
    public IReadOnlyList<WorkerEditorNavigationItem> Navigation { get; } =
        CompanySectionCatalog.Sections.Select(section =>
            new WorkerEditorNavigationItem(section.Key, section.Label,
                new RelayCommand(() => { }))).ToArray();

    public string Caption => "EDIT COMPANY";
    public string Biography { get; set; } =
        "Sample company biography for Visual Studio Design View. Displays the promotion's history, style, and notable milestones.";
    public string BiographyCount => "121 / 5,000";
    public string Error => "";
    public object? LogoImage => null;
    public object? BackdropImage => null;

    public IReadOnlyList<WorkerGeneralField> Identity { get; } = Make(CompanyGeneralLayout.Identity);
    public IReadOnlyList<WorkerGeneralField> DatesAndLocation { get; } = Make(CompanyGeneralLayout.DatesAndLocation);
    public IReadOnlyList<WorkerGeneralField> FinancesAndPolicies { get; } = Make(CompanyGeneralLayout.FinancesAndPolicies);
    public IReadOnlyList<WorkerGeneralField> LeadershipAndCommentary { get; } = Make(CompanyGeneralLayout.LeadershipAndCommentary);
    public IReadOnlyList<WorkerGeneralField> ShowStructureAndSystems { get; } = Make(CompanyGeneralLayout.ShowStructureAndSystems, flags: true);
    public IReadOnlyList<WorkerGeneralField> BackstageRules { get; } = Make(DatabaseClassificationCatalog.CompanyGeneral.BackstageRules, flags: true);

    private static readonly HashSet<string> DateColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        "CompanyOpens", "CompanyClosed", "CompanyNotBefore", "CompanyNotAfter"
    };

    private static readonly HashSet<string> NumberColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        "Money", "Prestige", "Momentum", "FanLoyalty", "TheFaceLength", "HeirLength"
    };

    private static readonly HashSet<string> ReferenceColumns = new(StringComparer.OrdinalIgnoreCase)
    {
        "HomeArena", "Mediagroup", "Alliance", "TheFace", "Heir",
        "CommentaryTeam1", "CommentaryTeam2", "CommentaryTeam3"
    };

    private static WorkerGeneralField[] Make(
        IReadOnlyList<(string Column, string Label)> definitions,
        bool flags = false)
    {
        var noneList = new[] { new WorkerOption(null, "None") };

        return definitions.Select(d =>
        {
            var field = new WorkerGeneralField(d.Column, d.Label, flags);
            if (flags)
            {
                field.Load(d.Column is "BackstageCatering" or "MedicalStaffProvided" or "HQ", typeof(bool));
                return field;
            }
            if (DateColumns.Contains(d.Column))
            {
                field.Load(d.Column == "CompanyOpens" ? new DateTime(1998, 4, 12) : null, typeof(DateTime));
                return field;
            }
            if (DatabaseClassificationCatalog.CompanyGeneral.ByDatabaseField.TryGetValue(d.Column, out var coded))
            {
                field.Load(d.Column == "Based_In" ? 17 : 0, typeof(int), codedOptions: coded);
                return field;
            }
            if (ReferenceColumns.Contains(d.Column))
            {
                field.Load(null, typeof(int), codedOptions: noneList);
                return field;
            }
            if (NumberColumns.Contains(d.Column))
            {
                object val = d.Column == "Money" ? 500000 : 65;
                field.Load(val, typeof(int));
                return field;
            }

            string sample = d.Column switch
            {
                "Name" => "Pro Wrestling Revolution",
                "Initals" => "PWR",
                "Banner" => "pwr_banner.png",
                "URL" => "https://pwrwrestling.example",
                _ => ""
            };
            field.Load(sample, typeof(string));
            return field;
        }).ToArray();
    }
}