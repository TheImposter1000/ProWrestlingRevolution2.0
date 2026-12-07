using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using PWR.Services;

namespace PWR.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        // Fit the borderless frame to the available desktop without changing its proportions.
        var workArea = SystemParameters.WorkArea;
        var scale = Math.Min(1.0, Math.Min(workArea.Width / 1672.0, workArea.Height / 941.0));
        MinWidth = Math.Min(MinWidth, 1672 * scale);
        MinHeight = Math.Min(MinHeight, 941 * scale);
        Width = 1672 * scale;
        Height = 941 * scale;

        var iconPath = Path.Combine(GamePaths.System, "ProWrestlingRevolution.ico");
        if (File.Exists(iconPath))
            Icon = LoadImage(iconPath);

        var borderPath = Path.Combine(GamePaths.System, "Border.png");
        if (File.Exists(borderPath))
        {
            ApplicationFrame.Source = LoadImage(borderPath);
            ApplicationFrame.Visibility = Visibility.Visible;
        }
    }

    private void Frame_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) return;
        e.Handled = true;
        DragMove();
    }

    private static BitmapFrame LoadImage(string path)
    {
        using var stream = File.OpenRead(path);
        var frame = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        frame.Freeze();
        return frame;
    }
}
