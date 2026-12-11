using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace PWR.Resources;

// Reusable WPF converter for explicitly visible whole-number 0–100 statistics.
// Do not bind hidden values or signed Company Opinion to this converter.
public sealed class StatisticalColourConverter : IValueConverter
{
    private static readonly IReadOnlyDictionary<string,Brush> BrushesByHex=StatisticalColourRules.Bands.ToDictionary(
        b=>b.Hex,b=>
        {
            var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(b.Hex));
            brush.Freeze();
            return (Brush)brush;
        });
    public object Convert(object value,Type targetType,object parameter,CultureInfo culture)
    {
        int? score=value switch
        {
            byte b=>b,short s=>s,int i=>i,
            decimal d when d>=0m&&d<=100m&&d==decimal.Truncate(d)=>(int)d,
            _=>null
        };
        return score is >=0 and <=100?BrushesByHex[StatisticalColourRules.ForScore(score.Value).Hex]:DependencyProperty.UnsetValue;
    }
    public object ConvertBack(object value,Type targetType,object parameter,CultureInfo culture)=>Binding.DoNothing;
}
