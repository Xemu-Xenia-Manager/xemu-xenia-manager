using System;
using System.Globalization;
using Avalonia.Data.Converters;
using XeniaManager.Xemu;

namespace XeniaManager.Converters;

public class XemuSettingDescriptionConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (parameter is not string key)
        {
            throw new ArgumentException("A Xemu setting key is required.", nameof(parameter));
        }

        return XemuSettingDescriptions.GetDescription(key);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotImplementedException();
}