using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using PWR.Services;

namespace PWR.Views;

/// <summary>An in-game date picker that opens on the save's start year and allows quick Month/Year jumping for birth/debut dates.</summary>
public partial class CalendarWindow : Window, INotifyPropertyChanged
{
    private static readonly string[] MonthNames =
    [
        "January", "February", "March", "April", "May", "June",
        "July", "August", "September", "October", "November", "December"
    ];

    private readonly int _firstYear;
    private readonly int _lastYear;
    private DateTime _displayMonth;
    private DateTime _selectedDate;
    private bool _syncingSelectors;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string DisplayMonthYear => _displayMonth.ToString("MMMM yyyy", CultureInfo.InvariantCulture);
    public DateTime SelectedDate => _selectedDate;

    public CalendarWindow(int gameStartYear, DateTime? initialDate = null)
    {
        if (gameStartYear < 1 || gameStartYear > 9975)
            throw new ArgumentOutOfRangeException(nameof(gameStartYear));
        _firstYear = Math.Min(1900, gameStartYear);
        _lastYear = Math.Max(2100, gameStartYear + 24);
        var defaultStart = new DateTime(gameStartYear, 1, 1);
        var first = new DateTime(_firstYear, 1, 1);
        var last = new DateTime(_lastYear, 12, 31);
        _selectedDate = initialDate?.Date ?? defaultStart;
        if (_selectedDate < first) _selectedDate = first;
        if (_selectedDate > last) _selectedDate = last;
        _displayMonth = new DateTime(_selectedDate.Year, _selectedDate.Month, 1);

        InitializeComponent();
        DataContext = this;
        InitializeSelectors();
        LoadArtwork();
        RenderMonth();
    }

    private void InitializeSelectors()
    {
        _syncingSelectors = true;
        try
        {
            MonthComboBox.ItemsSource = MonthNames;
            YearComboBox.ItemsSource = Enumerable.Range(_firstYear, _lastYear - _firstYear + 1).ToList();
        }
        finally
        {
            _syncingSelectors = false;
        }
    }

    private void SyncSelectors()
    {
        _syncingSelectors = true;
        try
        {
            MonthComboBox.SelectedIndex = _displayMonth.Month - 1;
            YearComboBox.SelectedItem = _displayMonth.Year;
            YearComboBox.Text = _displayMonth.Year.ToString(CultureInfo.InvariantCulture);
        }
        finally
        {
            _syncingSelectors = false;
        }
    }

    private void LoadArtwork()
    {
        CalendarArtwork.Source = SkinAssets.Load("Graphics", "Calendar.png");
    }

    private void RenderMonth()
    {
        MonthYearText.Text = DisplayMonthYear.ToUpperInvariant();
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DisplayMonthYear)));
        SyncSelectors();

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
                FontSize = 24,
                FontFamily = (FontFamily)FindResource("BodyFont"),
                Foreground = Brushes.White,
                Background = isSelected
                    ? new SolidColorBrush(Color.FromArgb(180, 161, 24, 45))
                    : Brushes.Transparent,
                BorderBrush = isSelected ? Brushes.White : Brushes.Transparent,
                BorderThickness = new Thickness(isSelected ? 2 : 0),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(0),
                Margin = new Thickness(2),
                Cursor = Cursors.Hand
            };
            button.Click += (_, _) =>
            {
                _selectedDate = date;
                RenderMonth();
            };
            button.MouseDoubleClick += (_, _) =>
            {
                _selectedDate = date;
                DialogResult = true;
            };
            DateGrid.Children.Add(button);
        }
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
            DragMove();
    }

    private void MonthYearPill_Click(object sender, RoutedEventArgs e)
    {
        YearComboBox.Focus();
    }

    private void MonthYearCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingSelectors) return;

        var month = MonthComboBox.SelectedIndex >= 0 ? MonthComboBox.SelectedIndex + 1 : _displayMonth.Month;
        var year = YearComboBox.SelectedItem is int y ? y : _displayMonth.Year;
        year = Math.Clamp(year, _firstYear, _lastYear);

        _displayMonth = new DateTime(year, month, 1);
        RenderMonth();
    }

    private void YearComboBox_Commit(object sender, RoutedEventArgs e)
    {
        CommitTypedYear();
    }

    private void YearComboBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            CommitTypedYear();
            e.Handled = true;
        }
    }

    private void CommitTypedYear()
    {
        if (int.TryParse(YearComboBox.Text?.Trim(), out var typedYear))
        {
            var clamped = Math.Clamp(typedYear, _firstYear, _lastYear);
            _displayMonth = new DateTime(clamped, _displayMonth.Month, 1);
            RenderMonth();
        }
        else
        {
            SyncSelectors();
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