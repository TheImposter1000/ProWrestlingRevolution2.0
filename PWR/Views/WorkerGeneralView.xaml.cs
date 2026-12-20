using System;
using System.Windows;
using System.Windows.Controls;
using PWR.ViewModels;

namespace PWR.Views;

public partial class WorkerGeneralView : UserControl
{
    public WorkerGeneralView() => InitializeComponent();

    private void WorkerDateButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: WorkerGeneralField field } || !field.IsDate || !field.Available)
            return;
        if (Window.GetWindow(this) is not Window owner) return;

        // Until a save's starting year is available, show a 25-year window that
        // includes the field's existing date. Empty fields begin at 2010.
        var startYear = field.Date?.Year ?? 2010;
        var selected = CalendarWindow.PickDate(owner, startYear, field.Date);
        if (selected.HasValue) field.Date = selected.Value;
    }
}
