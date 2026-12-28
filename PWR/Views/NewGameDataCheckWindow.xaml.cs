using PWR.Database;
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace PWR.Views;

public partial class NewGameDataCheckWindow : Window
{
    private readonly string _databasePath;
    private readonly string _databaseTitle;
    private DataCheckReport? _report;

    public NewGameDataCheckWindow(string databasePath, string databaseTitle)
    {
        InitializeComponent();
        _databasePath = databasePath;
        _databaseTitle = databaseTitle;
        Loaded += OnLoaded;
    }

    public static bool ShowAndCheck(Window? owner, string databasePath, string databaseTitle)
    {
        var win = new NewGameDataCheckWindow(databasePath, databaseTitle);
        if (owner is not null && owner.IsLoaded)
            win.Owner = owner;
        return win.ShowDialog() == true;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        StatusSubText.Text = $"Checking data integrity of {_databaseTitle}...";
        try
        {
            var report = await Task.Run(() => DataCheckService.Run(_databasePath));
            _report = report;

            CheckingProgressBar.Visibility = Visibility.Collapsed;
            IssuesList.ItemsSource = report.Issues;
            TextVersionButton.IsEnabled = true;

            if (report.ErrorCount > 0)
            {
                StatusHeadlineText.Text = $"Check is complete — {report.ErrorCount} critical error(s) and {report.WarningCount} warning(s) were found.";
                StatusSubText.Text = "Fix all critical errors in the Database Editor before starting a new game.";
                BeginGameButton.IsEnabled = false;
            }
            else if (report.WarningCount > 0)
            {
                StatusHeadlineText.Text = $"Check is complete, no critical errors were found but there were {report.WarningCount} warning(s).";
                StatusSubText.Text = "You may proceed to start a new game or review the warnings below.";
                BeginGameButton.IsEnabled = true;
            }
            else
            {
                StatusHeadlineText.Text = "Check is complete, no errors or warnings were found.";
                StatusSubText.Text = "Your database is ready to start a new game.";
                BeginGameButton.IsEnabled = true;
            }
        }
        catch (Exception ex)
        {
            CheckingProgressBar.Visibility = Visibility.Collapsed;
            StatusHeadlineText.Text = "Data Check could not complete.";
            StatusSubText.Text = ex.Message;
            BeginGameButton.IsEnabled = false;
        }
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }

    private void BeginGame_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void TextVersion_Click(object sender, RoutedEventArgs e)
    {
        if (_report is null) return;
        try
        {
            var sb = new StringBuilder();
            sb.AppendLine($"PWR Data Check Report — {_databaseTitle}");
            sb.AppendLine($"Summary: {_report.Summary}");
            sb.AppendLine(new string('-', 72));
            foreach (var issue in _report.Issues)
                sb.AppendLine($"[{issue.SeverityLabel}] {issue.Category} | {issue.Record} — {issue.Message}");

            var tempPath = Path.Combine(Path.GetTempPath(), $"PWR_DataCheck_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
            File.WriteAllText(tempPath, sb.ToString());
            Process.Start(new ProcessStartInfo(tempPath) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            PwrMessageBox.ShowError("Unable to open text report.\n\n" + ex.Message, "Data Check");
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}