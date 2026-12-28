using PWR.ViewModels;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PWR.Views;

public partial class LoadGameView : UserControl
{
    public LoadGameView()
    {
        InitializeComponent();
    }

    private void Rename_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not LoadGameViewModel vm || vm.SelectedSave is null) return;
        var input = PromptForSaveName("Rename Saved Game", $"Enter a new name for '{vm.SelectedSave.SaveName}' (max. 12 characters):", vm.SelectedSave.SaveName);
        if (!string.IsNullOrWhiteSpace(input))
            vm.RenameSelected(input);
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not LoadGameViewModel vm || vm.SelectedSave is null) return;
        var suggested = vm.SelectedSave.SaveName.Length <= 7
            ? vm.SelectedSave.SaveName + "_Copy"
            : vm.SelectedSave.SaveName[..7] + "_Copy";
        var input = PromptForSaveName("Copy Saved Game", $"Enter a name for the copy of '{vm.SelectedSave.SaveName}' (max. 12 characters):", suggested);
        if (!string.IsNullOrWhiteSpace(input))
            vm.CopySelected(input);
    }

    private static string? PromptForSaveName(string title, string prompt, string defaultValue)
    {
        var dialog = new Window
        {
            Title = title,
            Width = 440,
            Height = 190,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            Background = new SolidColorBrush(Color.FromRgb(0x14, 0x16, 0x1D)),
            Foreground = Brushes.White,
            Owner = Application.Current?.MainWindow
        };

        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(new TextBlock
        {
            Text = prompt,
            Foreground = new SolidColorBrush(Color.FromRgb(0xDC, 0xE0, 0xEC)),
            FontSize = 13,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 10)
        });

        var box = new TextBox
        {
            Text = defaultValue,
            MaxLength = 12,
            Height = 32,
            FontSize = 13.5,
            Padding = new Thickness(8, 0, 8, 0),
            VerticalContentAlignment = VerticalAlignment.Center
        };
        box.SelectAll();
        panel.Children.Add(box);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 14, 0, 0)
        };
        var cancel = new Button { Content = "Cancel", Width = 96, Height = 32, Margin = new Thickness(0, 0, 10, 0), IsCancel = true };
        var ok = new Button { Content = "OK", Width = 96, Height = 32, IsDefault = true };
        ok.Click += (_, _) =>
        {
            var val = box.Text.Trim();
            if (string.IsNullOrWhiteSpace(val) || val.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                PwrMessageBox.ShowMessage("Enter a valid save folder name (max 12 characters).", title);
                return;
            }
            dialog.DialogResult = true;
            dialog.Close();
        };
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);
        panel.Children.Add(buttons);

        dialog.Content = panel;
        dialog.Loaded += (_, _) => box.Focus();
        return dialog.ShowDialog() == true ? box.Text.Trim() : null;
    }
}