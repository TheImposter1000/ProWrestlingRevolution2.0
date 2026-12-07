using System.Windows;
using System.Windows.Media.Imaging;
namespace PWR.Views;
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        // Keep the original proportions on smaller displays without losing native window controls.
        Width = Math.Min(Width, SystemParameters.WorkArea.Width);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height);
#if PWR_ICON
        Icon = BitmapFrame.Create(new Uri("pack://application:,,,/Resources/Branding/ProWrestlingRevolution.ico"));
#endif
#if PWR_BORDER
        ApplicationFrame.Source = new BitmapImage(new Uri("pack://application:,,,/Resources/Branding/Border.png"));
        ApplicationFrame.Visibility = Visibility.Visible;
#endif
    }
}
