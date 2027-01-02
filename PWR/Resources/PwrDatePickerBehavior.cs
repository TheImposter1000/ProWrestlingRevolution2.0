using System;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using PWR.Views;

namespace PWR.Resources;

/// <summary>
/// Attached behavior that makes any DatePicker both directly typeable and
/// connected to CalendarWindow.PickDate when clicking its calendar icon
/// (or pressing F4 / Alt+Down), replacing the default WPF calendar popup.
/// </summary>
public static class PwrDatePickerBehavior
{
    private static readonly string[] ParseFormats =
    [
        "yyyy-MM-dd", "yyyy/MM/dd",
        "MM/dd/yyyy", "M/d/yyyy", "MM-dd-yyyy", "M-d-yyyy",
        "MM/dd/yy", "M/d/yy",
        "dd MMM yyyy", "d MMM yyyy", "dd MMMM yyyy", "d MMMM yyyy",
        "MMM dd, yyyy", "MMM d, yyyy", "MMMM dd, yyyy", "MMMM d, yyyy",
        "dd/MM/yyyy", "d/M/yyyy"
    ];

    public static readonly DependencyProperty UsePwrCalendarProperty =
        DependencyProperty.RegisterAttached(
            "UsePwrCalendar",
            typeof(bool),
            typeof(PwrDatePickerBehavior),
            new PropertyMetadata(false, OnUsePwrCalendarChanged));

    public static bool GetUsePwrCalendar(DependencyObject obj) =>
        (bool)obj.GetValue(UsePwrCalendarProperty);

    public static void SetUsePwrCalendar(DependencyObject obj, bool value) =>
        obj.SetValue(UsePwrCalendarProperty, value);

    private static void OnUsePwrCalendarChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not DatePicker picker) return;

        picker.PreviewMouseLeftButtonDown -= Picker_PreviewMouseLeftButtonDown;
        picker.PreviewKeyDown -= Picker_PreviewKeyDown;
        picker.CalendarOpened -= Picker_CalendarOpened;
        picker.LostKeyboardFocus -= Picker_LostKeyboardFocus;
        picker.DateValidationError -= Picker_DateValidationError;

        if (e.NewValue is true)
        {
            picker.PreviewMouseLeftButtonDown += Picker_PreviewMouseLeftButtonDown;
            picker.PreviewKeyDown += Picker_PreviewKeyDown;
            picker.CalendarOpened += Picker_CalendarOpened;
            picker.LostKeyboardFocus += Picker_LostKeyboardFocus;
            picker.DateValidationError += Picker_DateValidationError;
        }
    }

    private static void Picker_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not DatePicker picker || !picker.IsEnabled) return;
        if (DesignerProperties.GetIsInDesignMode(picker)) return;

        // Only open CalendarWindow when clicking the calendar icon button;
        // clicking inside the text area lets the user type normally.
        if (IsInsideCalendarButton(e.OriginalSource as DependencyObject, picker))
        {
            e.Handled = true;
            CommitTypedDate(picker);
            OpenCalendar(picker);
        }
    }

    private static void Picker_CalendarOpened(object sender, RoutedEventArgs e)
    {
        if (sender is not DatePicker picker || !picker.IsEnabled) return;
        if (DesignerProperties.GetIsInDesignMode(picker)) return;

        // Never allow WPF's default calendar popup; redirect to CalendarWindow
        picker.IsDropDownOpen = false;
        OpenCalendar(picker);
    }

    private static void Picker_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not DatePicker picker || !picker.IsEnabled) return;
        if (DesignerProperties.GetIsInDesignMode(picker)) return;

        if (e.Key == Key.Enter)
        {
            CommitTypedDate(picker);
            e.Handled = true;
        }
        else if (e.Key == Key.F4 || (e.Key == Key.Down && (Keyboard.Modifiers & ModifierKeys.Alt) != 0))
        {
            e.Handled = true;
            CommitTypedDate(picker);
            OpenCalendar(picker);
        }
    }

    private static void Picker_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is not DatePicker picker || !picker.IsEnabled) return;
        if (e.NewFocus is DependencyObject next && IsDescendantOf(next, picker)) return;

        CommitTypedDate(picker);
    }

    private static void Picker_DateValidationError(object sender, DatePickerDateValidationErrorEventArgs e)
    {
        if (sender is not DatePicker picker) return;

        if (TryParseFlexibleDate(e.Text, out var parsed))
        {
            picker.SetCurrentValue(DatePicker.SelectedDateProperty, parsed);
            e.ThrowException = false;
        }
    }

    private static void CommitTypedDate(DatePicker picker)
    {
        var textBox = picker.Template?.FindName("PART_TextBox", picker) as DatePickerTextBox;
        var raw = (textBox?.Text ?? picker.Text ?? string.Empty).Trim();

        if (string.IsNullOrEmpty(raw))
        {
            picker.SetCurrentValue(DatePicker.SelectedDateProperty, null);
            return;
        }

        if (TryParseFlexibleDate(raw, out var parsed))
        {
            if (picker.SelectedDate != parsed)
                picker.SetCurrentValue(DatePicker.SelectedDateProperty, parsed);
        }
    }

    private static void OpenCalendar(DatePicker picker)
    {
        if (Window.GetWindow(picker) is not Window owner) return;

        var startYear = picker.SelectedDate?.Year ?? 2010;
        var selected = CalendarWindow.PickDate(owner, startYear, picker.SelectedDate);
        if (selected.HasValue)
            picker.SetCurrentValue(DatePicker.SelectedDateProperty, selected.Value);
    }

    private static bool IsInsideCalendarButton(DependencyObject? source, DatePicker picker)
    {
        var current = source;
        while (current is not null && current != picker)
        {
            if (current is ButtonBase)
                return true;
            current = VisualTreeHelper.GetParent(current);
        }
        return false;
    }

    private static bool IsDescendantOf(DependencyObject? child, DependencyObject ancestor)
    {
        var current = child;
        while (current is not null)
        {
            if (ReferenceEquals(current, ancestor))
                return true;
            current = VisualTreeHelper.GetParent(current);
        }
        return false;
    }

    internal static bool TryParseFlexibleDate(string? input, out DateTime result)
    {
        result = default;
        if (string.IsNullOrWhiteSpace(input))
            return false;

        var s = input.Trim();
        if (DateTime.TryParseExact(s, ParseFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out result))
            return true;

        return DateTime.TryParse(s, CultureInfo.CurrentCulture, DateTimeStyles.None, out result)
               || DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out result);
    }
}