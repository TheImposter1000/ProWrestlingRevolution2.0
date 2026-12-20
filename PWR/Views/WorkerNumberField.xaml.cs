using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace PWR.Views;

/// <summary>
/// Shared PWR rating editor with the approved PWR field-pack arrow buttons.
/// The text remains bound to the underlying Access worker field.
/// </summary>
public partial class WorkerNumberField : UserControl
{
    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(
            nameof(Text), typeof(string), typeof(WorkerNumberField),
            new FrameworkPropertyMetadata(string.Empty,
                FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public static readonly DependencyProperty MinimumProperty =
        DependencyProperty.Register(nameof(Minimum), typeof(decimal), typeof(WorkerNumberField),
            new PropertyMetadata(0m));
    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(nameof(Maximum), typeof(decimal), typeof(WorkerNumberField),
            new PropertyMetadata(100m));

    public decimal Minimum
    {
        get => (decimal)GetValue(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }
    public decimal Maximum
    {
        get => (decimal)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }
    public decimal Step { get; set; } = 1m;

    public WorkerNumberField() => InitializeComponent();

    private void Increment_Click(object sender, RoutedEventArgs e) => Shift(+1m);
    private void Decrement_Click(object sender, RoutedEventArgs e) => Shift(-1m);

    private void Shift(decimal direction)
    {
        if (!IsEnabled) return;

        if (!decimal.TryParse(Text, NumberStyles.Number,
                CultureInfo.InvariantCulture, out var value)
            && !decimal.TryParse(Text, NumberStyles.Number,
                CultureInfo.CurrentCulture, out value))
            value = 0m;

        Text = Math.Clamp(value + direction * Step, Minimum, Maximum)
            .ToString("0.##", CultureInfo.InvariantCulture);
    }
}
