using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace XeniaManager.Converters;

public class RatingToColorConverter : IValueConverter
{
    private static readonly SolidColorBrush Blue = new SolidColorBrush(Color.FromRgb(0x21, 0x96, 0xF3));
    private static readonly SolidColorBrush Green = new SolidColorBrush(Color.FromRgb(0x4C, 0xAF, 0x50));
    private static readonly SolidColorBrush Yellow = new SolidColorBrush(Color.FromRgb(0xFF, 0xC1, 0x07));
    private static readonly SolidColorBrush Orange = new SolidColorBrush(Color.FromRgb(0xFF, 0x98, 0x00));
    private static readonly SolidColorBrush Red = new SolidColorBrush(Color.FromRgb(0xF4, 0x43, 0x36));
    private static readonly SolidColorBrush Grey = new SolidColorBrush(Color.FromRgb(0x9E, 0x9E, 0x9E));

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value?.ToString()?.ToLowerInvariant() switch
        {
            "perfect" => Blue,
            "playable" or "ingame" or "great" => Green,
            "starts" or "menu" => Yellow,
            "intro" or "boot" => Orange,
            "broken" or "no boot" or "crash" => Red,
            _ => Grey
        };
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotImplementedException();
}