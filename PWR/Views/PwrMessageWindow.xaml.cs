using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace PWR.Views;

public enum PwrPopupKind
{
    Message,
    Error,
    Warning,
    Confirm
}

public partial class PwrMessageWindow : Window
{
    public MessageBoxResult Result { get; private set; } = MessageBoxResult.None;

    public PwrMessageWindow(
        string message,
        string title,
        PwrPopupKind kind = PwrPopupKind.Message,
        string? primaryText = null,
        string? secondaryText = null)
    {
        InitializeComponent();

        Title = string.IsNullOrWhiteSpace(title)
            ? (kind == PwrPopupKind.Error ? "ERROR" : "MESSAGE")
            : title;

        HeaderText.Text = Title.ToUpperInvariant();
        HeaderText.Foreground = kind switch
        {
            PwrPopupKind.Error => new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF6B73")),
            PwrPopupKind.Warning => new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F2C96B")),
            _ => new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F5F5F7"))
        };

        MessageText.Text = message ?? "";

        if (kind == PwrPopupKind.Confirm)
        {
            PrimaryButton.Content = string.IsNullOrWhiteSpace(primaryText) ? "YES" : primaryText.ToUpperInvariant();
            SecondaryButton.Content = string.IsNullOrWhiteSpace(secondaryText) ? "NO" : secondaryText.ToUpperInvariant();
            SecondaryButton.Visibility = Visibility.Visible;
        }
        else
        {
            PrimaryButton.Content = string.IsNullOrWhiteSpace(primaryText) ? "OK" : primaryText.ToUpperInvariant();
            SecondaryButton.Visibility = string.IsNullOrWhiteSpace(secondaryText)
                ? Visibility.Collapsed
                : Visibility.Visible;
            if (!string.IsNullOrWhiteSpace(secondaryText))
                SecondaryButton.Content = secondaryText.ToUpperInvariant();
        }
    }

    private void DragArea_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
            DragMove();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Result = SecondaryButton.Visibility == Visibility.Visible
            ? MessageBoxResult.Cancel
            : MessageBoxResult.OK;
        DialogResult = false;
        Close();
    }

    private void PrimaryButton_Click(object sender, RoutedEventArgs e)
    {
        Result = SecondaryButton.Visibility == Visibility.Visible
            ? MessageBoxResult.Yes
            : MessageBoxResult.OK;
        DialogResult = true;
        Close();
    }

    private void SecondaryButton_Click(object sender, RoutedEventArgs e)
    {
        Result = MessageBoxResult.No;
        DialogResult = false;
        Close();
    }
}

/// <summary>
/// Drop-in PWR skinned popup helper backed by SkinAssets.GenericPopup1Background
/// for messages, errors, warnings, and confirmations.
/// </summary>
public static class PwrMessageBox
{
    public static void ShowMessage(string message, string title = "Message") =>
        ShowInternal(message, title, PwrPopupKind.Message);

    public static void ShowError(string message, string title = "Error") =>
        ShowInternal(message, title, PwrPopupKind.Error);

    public static void ShowWarning(string message, string title = "Warning") =>
        ShowInternal(message, title, PwrPopupKind.Warning);

    public static bool Confirm(string message, string title = "Confirm", string yesText = "YES", string noText = "NO") =>
        ShowInternal(message, title, PwrPopupKind.Confirm, yesText, noText) == MessageBoxResult.Yes;

    public static MessageBoxResult Show(
        string message,
        string title = "Message",
        MessageBoxButton button = MessageBoxButton.OK,
        MessageBoxImage icon = MessageBoxImage.Information)
    {
        var kind = button is MessageBoxButton.YesNo or MessageBoxButton.YesNoCancel or MessageBoxButton.OKCancel
            ? PwrPopupKind.Confirm
            : icon switch
            {
                MessageBoxImage.Error => PwrPopupKind.Error,
                MessageBoxImage.Warning => PwrPopupKind.Warning,
                _ => PwrPopupKind.Message
            };

        var primary = button == MessageBoxButton.OKCancel ? "OK" : null;
        var secondary = button == MessageBoxButton.OKCancel ? "CANCEL" : null;

        return ShowInternal(message, title, kind, primary, secondary);
    }

    private static MessageBoxResult ShowInternal(
        string message,
        string title,
        PwrPopupKind kind,
        string? primaryText = null,
        string? secondaryText = null)
    {
        var dialog = new PwrMessageWindow(message, title, kind, primaryText, secondaryText);

        var owner = Application.Current?.Windows
            .OfType<Window>()
            .FirstOrDefault(w => w.IsActive && w.IsVisible)
            ?? Application.Current?.MainWindow;

        if (owner is not null && owner != dialog && owner.IsVisible)
        {
            dialog.Owner = owner;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        dialog.ShowDialog();
        return dialog.Result;
    }
}