using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace PWR.Views;

/// <summary>Reusable skin frame; the page supplies its own workspace and contextual lower bar.</summary>
public partial class NavigationFrame : UserControl
{
    public static readonly DependencyProperty WorkspaceProperty =
        DependencyProperty.Register(nameof(Workspace), typeof(object), typeof(NavigationFrame));
    public static readonly DependencyProperty LowerBarContentProperty =
        DependencyProperty.Register(nameof(LowerBarContent), typeof(object), typeof(NavigationFrame));
    public static readonly DependencyProperty PageTitleProperty =
        DependencyProperty.Register(nameof(PageTitle), typeof(string), typeof(NavigationFrame), new PropertyMetadata("Pro Wrestling Revolution"));
    public static readonly DependencyProperty ShowBackProperty =
        DependencyProperty.Register(nameof(ShowBack), typeof(bool), typeof(NavigationFrame), new PropertyMetadata(true));
    public static readonly DependencyProperty BackCommandProperty =
        DependencyProperty.Register(nameof(BackCommand), typeof(ICommand), typeof(NavigationFrame));
    public static readonly DependencyProperty HelpTextProperty =
        DependencyProperty.Register(nameof(HelpText), typeof(string), typeof(NavigationFrame), new PropertyMetadata("Use the sidebar to navigate PWR."));

    public object? Workspace { get => GetValue(WorkspaceProperty); set => SetValue(WorkspaceProperty, value); }
    public object? LowerBarContent { get => GetValue(LowerBarContentProperty); set => SetValue(LowerBarContentProperty, value); }
    public string PageTitle { get => (string)GetValue(PageTitleProperty); set => SetValue(PageTitleProperty, value); }
    public bool ShowBack { get => (bool)GetValue(ShowBackProperty); set => SetValue(ShowBackProperty, value); }
    public ICommand? BackCommand { get => (ICommand?)GetValue(BackCommandProperty); set => SetValue(BackCommandProperty, value); }
    public string HelpText { get => (string)GetValue(HelpTextProperty); set => SetValue(HelpTextProperty, value); }

    public NavigationFrame() => InitializeComponent();

    private void TopBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            e.Handled = true;
            Window.GetWindow(this)?.DragMove();
        }
    }

    private void Help_Click(object sender, RoutedEventArgs e)
    {
        var owner = Window.GetWindow(this);
        if (owner is not null) MessageBox.Show(owner, HelpText, PageTitle, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void Calendar_Click(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is not Window owner) return;
        // The editor has no active save-game clock yet. Use the 2010 test calendar
        // until game initialization supplies its own starting year and current date.
        CalendarWindow.PickDate(owner, 2010, new System.DateTime(2010, 1, 1));
    }

    private void Minimize_Click(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is Window window) window.WindowState = WindowState.Minimized;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Window.GetWindow(this)?.Close();
}
