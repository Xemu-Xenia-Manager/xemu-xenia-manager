using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace XeniaManager.Converters;

public class RatingToColorConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return value?.ToString()?.ToLowerInvariant() switch
        {
            "playable" or "ingame" or "perfect" or "great" => new SolidColorBrush(Color.FromRgb(0x4C, 0xAF, 0x50)),
            "intro" or "boot" => new SolidColorBrush(Color.FromRgb(0xFF, 0xC1, 0x07)),
            "starts" or "menu" => new SolidColorBrush(Color.FromRgb(0xFF, 0x98, 0x00)),
            "broken" or "no boot" or "crash" => new SolidColorBrush(Color.FromRgb(0xF4, 0x43, 0x36)),
            _ => new SolidColorBrush(Color.FromRgb(0x9E, 0x9E, 0x9E))
        };
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotImplementedException();
}