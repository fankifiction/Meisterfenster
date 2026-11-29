using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using Wochenplanung.Domain.Entities;

namespace Wochenplanung.Presentation.Converters;

public class TaskColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is TaskColor color)
            return new SolidColorBrush(Resolve(color, App.IsDarkMode));
        return new SolidColorBrush(App.IsDarkMode ? Color.FromRgb(0x2A, 0x30, 0x3A) : Colors.White);
    }

    public static Color Resolve(TaskColor color, bool dark) => dark
        ? color switch
        {
            TaskColor.Orange => Color.FromRgb(214, 164, 112),
            TaskColor.Green => Color.FromRgb(126, 186, 132),
            TaskColor.Blue => Color.FromRgb(122, 168, 186),
            TaskColor.Beige => Color.FromRgb(196, 184, 154),
            TaskColor.Yellow => Color.FromRgb(214, 196, 108),
            TaskColor.Red => Color.FromRgb(214, 138, 128),
            _ => Color.FromRgb(0x2A, 0x26, 0x20)
        }
        : color switch
        {
            TaskColor.Orange => Color.FromRgb(242, 188, 138),
            TaskColor.Green => Color.FromRgb(168, 212, 164),
            TaskColor.Blue => Color.FromRgb(168, 200, 214),
            TaskColor.Beige => Color.FromRgb(232, 220, 192),
            TaskColor.Yellow => Color.FromRgb(232, 216, 120),
            TaskColor.Red => Color.FromRgb(232, 168, 160),
            _ => Color.FromRgb(0xFF, 0xFB, 0xF5)
        };

    public static Color ResolveRail(TaskColor color, bool dark)
    {
        var fill = Resolve(color, dark);
        return Color.FromRgb(
            (byte)(fill.R * 0.72),
            (byte)(fill.G * 0.72),
            (byte)(fill.B * 0.72));
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => System.Windows.Data.Binding.DoNothing;
}
