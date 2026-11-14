using System;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace XeniaManager.BigScreen.ViewModels.Items;

public partial class SettingRow : ObservableObject
{
    [ObservableProperty] private bool _isSelected;
    [ObservableProperty] private bool _isDirty;

    public string Label { get; }
    public string Section { get; }
    public string Key { get; }

    private readonly string[] _options;
    private int _currentIndex;
    private string _originalValue;

    public SettingRow(string label, string section, string key, string[] options, string originalValue)
    {
        Label = label;
        Section = section;
        Key = key;
        _options = options;
        _originalValue = originalValue;
        _currentIndex = Math.Max(0, Array.IndexOf(options, originalValue));
    }

    public string CurrentValue
    {
        get
        {
            return _options[_currentIndex];
        }
    }

    public bool IsToggle
    {
        get
        {
            return _options.Length == 2 && _options[0] == "true" && _options[1] == "false";
        }
    }

    public bool IsPath
    {
        get
        {
            return _options.Length == 1;
        }
    }

    public string DisplayValue
    {
        get
        {
            return IsToggle
                ? (CurrentValue == "true" ? "On" : "Off")
                : CurrentValue;
        }
    }

    public void Move(int delta)
    {
        int newIdx = (_currentIndex + delta + _options.Length) % _options.Length;
        if (newIdx != _currentIndex)
        {
            _currentIndex = newIdx;
            IsDirty = CurrentValue != _originalValue;
            OnPropertyChanged(nameof(CurrentValue));
            OnPropertyChanged(nameof(DisplayValue));
        }
    }

    public object GetTomlValue()
    {
        if (IsToggle)
        {
            return CurrentValue == "true";
        }

        if (int.TryParse(CurrentValue, out int i))
        {
            return i;
        }

        if (float.TryParse(CurrentValue, NumberStyles.Float, CultureInfo.InvariantCulture, out float f))
        {
            return f;
        }

        return CurrentValue;
    }
}