using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using PWR.Database;

namespace PWR.Views;

public partial class DataCheckWindow : Window
{
    private readonly string _databasePath;
    private IReadOnlyList<DataCheckIssue> _allIssues = [];

    public DataCheckWindow(string databaseName, string databasePath)
    {
        InitializeComponent();
        _databasePath = databasePath;
        DatabaseNameText.Text = databaseName;
        RunCheck();
    }

    private void RunCheck()
    {
        try
        {
            var report = DataCheckService.Run(_databasePath);
            _allIssues = report.Issues;
            SummaryText.Text = report.Summary;
            ApplyFilter();
        }
        catch (Exception ex)
        {
            _allIssues = [new DataCheckIssue(DataCheckSeverity.Error, "Data Check", "Database", ex.Message)];
            SummaryText.Text = "Data Check failed to complete.";
            ApplyFilter();
        }
    }

    private void ApplyFilter()
    {
        if (IssuesGrid is null || ShowErrorsCheck is null || ShowWarningsCheck is null)
            return;

        var showErrors = ShowErrorsCheck.IsChecked == true;
        var showWarnings = ShowWarningsCheck.IsChecked == true;

        IssuesGrid.ItemsSource = _allIssues
            .Where(i => (i.Severity == DataCheckSeverity.Error && showErrors) ||
                        (i.Severity == DataCheckSeverity.Warning && showWarnings))
            .ToArray();
    }

    private void DragArea_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }

    private void Filter_Changed(object sender, RoutedEventArgs e) => ApplyFilter();

    private void Rerun_Click(object sender, RoutedEventArgs e) => RunCheck();

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}