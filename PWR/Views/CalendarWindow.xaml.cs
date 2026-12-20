using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PWR.Services;

namespace PWR.Views;

/// <summary>A 25-year in-game date picker. The start year is supplied by the save game.</summary>
public partial class CalendarWindow : Window, INotifyPropertyChanged
{
    private readonly int _firstYear;
    private readonly int _lastYear;
    private DateTime _displayMonth;
    private DateTime _selectedDate;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string DisplayMonthYear => _displayMonth.ToString("MMMM yyyy", CultureInfo.InvariantCulture);
    public DateTime SelectedDate => _selectedDate;

    /// <param name="gameStartYear">First calendar year of the save; 25 complete years are available.</param>
    /// <param name="initialDate">Date initially displayed and selected; defaults to January 1 of the starting year.</param>
    public CalendarWindow(int gameStartYear, DateTime? initialDate = null)
    {
        if (gameStartYear < 1 || gameStartYear > 9975)
            throw new ArgumentOutOfRangeException(nameof(gameStartYear));
        _firstYear = gameStartYear;
        _lastYear = gameStartYear + 24;
        var first = new DateTime(_firstYear, 1, 1);
        var last = new DateTime(_lastYear, 12, 31);
        _selectedDate = initialDate?.Date ?? first;
        if (_selectedDate < first || _selectedDate > last)
            throw new ArgumentOutOfRangeException(nameof(initialDate), "The date must fall within the 25-year calendar.");
        _displayMonth = new DateTime(_selectedDate.Year, _selectedDate.Month, 1);

        InitializeComponent();
        DataContext = this;
        LoadArtwork();
        RenderMonth();
    }

    private void LoadArtwork()
    {
        // The supplied 760 x 832 calendar graphic is installed in Skins/Graphics.
        var path = Path.Combine(GamePaths.Skins, "Graphics", "Calendar.webp");
        if (!File.Exists(path)) return;
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.UriSource = new Uri(path, UriKind.Absolute);
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.EndInit();
            image.Freeze();
            CalendarArtwork.Source = image;
        }
        catch (Exception) { /* The picker remains usable without optional artwork. */ }
    }

    private void RenderMonth()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DisplayMonthYear)));
        DateGrid.Children.Clear();
        int offset = (int)_displayMonth.DayOfWeek;
        int count = DateTime.DaysInMonth(_displayMonth.Year, _displayMonth.Month);
        for (int i = 0; i < 42; i++)
        {
            int day = i - offset + 1;
            if (day < 1 || day > count)
            {
                DateGrid.Children.Add(new Border { Background = Brushes.Transparent });
                continue;
            }

            var date = new DateTime(_displayMonth.Year, _displayMonth.Month, day);
            var isSelected = date == _selectedDate;
            var button = new Button
            {
                Content = day.ToString(CultureInfo.InvariantCulture),
                Tag = date,
                FontSize = 21,
                FontFamily = (FontFamily)FindResource("BodyFont"),
                Foreground = Brushes.White,
                Background = isSelected
                    ? new SolidColorBrush(Color.FromArgb(180, 161, 24, 45))
                    : Brushes.Transparent,
                BorderBrush = isSelected ? Brushes.White : Brushes.Transparent,
                BorderThickness = new Thickness(isSelected ? 2 : 0),
                HorizontalContentAlignment = HorizontalAlignment.Left,
                VerticalContentAlignment = VerticalAlignment.Top,
                Padding = new Thickness(12, 8, 0, 0),
                Margin = new Thickness(2),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            button.Click += (_, _) =>
            {
                _selectedDate = date;
                RenderMonth();
            };
            DateGrid.Children.Add(button);
        }
    }

    private void PreviousMonth_Click(object sender, RoutedEventArgs e)
    {
        if (_displayMonth.Year == _firstYear && _displayMonth.Month == 1) return;
        _displayMonth = _displayMonth.AddMonths(-1);
        RenderMonth();
    }

    private void NextMonth_Click(object sender, RoutedEventArgs e)
    {
        if (_displayMonth.Year == _lastYear && _displayMonth.Month == 12) return;
        _displayMonth = _displayMonth.AddMonths(1);
        RenderMonth();
    }

    private void Select_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    /// <summary>Opens the calendar as a modal popup and returns the selected date, or null on cancellation.</summary>
    public static DateTime? PickDate(Window owner, int gameStartYear, DateTime? initialDate = null)
    {
        var popup = new CalendarWindow(gameStartYear, initialDate) { Owner = owner };
        return popup.ShowDialog() == true ? popup.SelectedDate : null;
    }
}