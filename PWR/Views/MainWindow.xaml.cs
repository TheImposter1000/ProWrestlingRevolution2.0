using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using PWR.Services;

namespace PWR.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);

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

    private static BitmapFrame LoadImage(string path)
    {
        using var stream = File.OpenRead(path);
        var frame = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        frame.Freeze();
        return frame;
    }
}
