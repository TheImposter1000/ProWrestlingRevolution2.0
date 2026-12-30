using System;
using System.Globalization;
using System.Windows.Controls;
using System.Windows.Data;

namespace PWR.Views;

public partial class OfficeBookingTeamView : UserControl
{
    public OfficeBookingTeamView() => InitializeComponent();
}

public sealed class UpperCaseTextConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value?.ToString()?.ToUpper(culture) ?? string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}