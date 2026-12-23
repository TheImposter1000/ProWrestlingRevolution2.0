using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using PWR.Views;

namespace PWR.Resources;

/// <summary>
/// Attached behavior that turns any DatePicker into the unified PWR clickable
/// date box: clicking anywhere on the field (or pressing Enter/Space) opens
/// CalendarWindow.PickDate instead of the default WPF calendar popup.
/// </summary>
public static class PwrDatePickerBehavior
{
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

        if (e.NewValue is true)
        {
            picker.PreviewMouseLeftButtonDown += Picker_PreviewMouseLeftButtonDown;
            picker.PreviewKeyDown += Picker_PreviewKeyDown;
        }
    }

    private static void Picker_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not DatePicker picker || !picker.IsEnabled) return;
        if (DesignerProperties.GetIsInDesignMode(picker)) return;

        e.Handled = true;
        OpenCalendar(picker);
    }

    private static void Picker_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not DatePicker picker || !picker.IsEnabled) return;
        if (DesignerProperties.GetIsInDesignMode(picker)) return;
        if (e.Key is not (Key.Enter or Key.Space)) return;

        e.Handled = true;
        OpenCalendar(picker);
    }

    private static void OpenCalendar(DatePicker picker)
    {
        if (Window.GetWindow(picker) is not Window owner) return;

        var startYear = picker.SelectedDate?.Year ?? 2010;
        var selected = CalendarWindow.PickDate(owner, startYear, picker.SelectedDate);
        if (selected.HasValue)
            picker.SelectedDate = selected.Value;
    }
}