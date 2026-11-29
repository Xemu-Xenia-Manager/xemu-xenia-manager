using System;
using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using XeniaManager.Xemu;
using XeniaManager.BigScreen.Utilities;

namespace XeniaManager.BigScreen.ViewModels.Items;

public class XemuComboBoxOption
{
    public string Value { get; }
    public string DisplayName { get; }

    public XemuComboBoxOption(string value, string displayName)
    {
        Value = value;
        DisplayName = displayName;
    }

    public override string ToString() => DisplayName;
}

public partial class XemuConfigRowViewModel : ObservableObject, ISelectable
{
    private object _savedValue;
    private object? _editorValue;

    public string Key { get; }
    public string Label { get; }

    public string Description
    {
        get
        {
            return XemuSettingDescriptions.GetDescription(Key);
        }
    }

    public string? SectionTitle { get; }

    public bool HasSectionTitle
    {
        get
        {
            return SectionTitle != null;
        }
    }

    public bool IsToggle { get; }
    public bool IsComboBox { get; }
    public bool IsPath { get; }

    public bool IsDirty
    {
        get
        {
            return !IsSameValue(GetCurrentValue(), _savedValue);
        }
    }

    [ObservableProperty] private bool _isEditing;

    [ObservableProperty] private bool _isSelected;

    [ObservableProperty] private bool _boolValue;

    [ObservableProperty] private int _selectedIndex = -1;

    [ObservableProperty] private ObservableCollection<XemuComboBoxOption>? _comboBoxOptions;

    [ObservableProperty] private string _pathValue = "";

    public event Action? ValueChanged;

    /// <summary>
    /// Creates a toggle row.
    /// </summary>
    public XemuConfigRowViewModel(string key, string label, string? sectionTitle, bool initialValue)
    {
        Key = key;
        Label = label;
        SectionTitle = sectionTitle;
        IsToggle = true;
        IsComboBox = false;
        IsPath = false;
        _boolValue = initialValue;
        _savedValue = initialValue;
    }

    /// <summary>
    /// Creates a combo box row.
    /// </summary>
    public XemuConfigRowViewModel(string key, string label, string? sectionTitle,
        XemuComboBoxOption[] options, string initialValue)
    {
        Key = key;
        Label = label;
        SectionTitle = sectionTitle;
        IsToggle = false;
        IsComboBox = true;
        IsPath = false;

        _comboBoxOptions = new ObservableCollection<XemuComboBoxOption>(options);
        int matchIndex = 0;
        for (int i = 0; i < options.Length; i++)
        {
            if (string.Equals(options[i].Value, initialValue, StringComparison.OrdinalIgnoreCase))
            {
                matchIndex = i;
                break;
            }
        }

        _selectedIndex = matchIndex;
        _savedValue = options[matchIndex].Value;
    }

    /// <summary>
    /// Creates a path row (browsable file picker).
    /// </summary>
    public XemuConfigRowViewModel(string key, string label, string? sectionTitle, string pathValue)
    {
        Key = key;
        Label = label;
        SectionTitle = sectionTitle;
        IsToggle = false;
        IsComboBox = false;
        IsPath = true;
        PathValue = string.IsNullOrEmpty(pathValue) ? "(not set)" : pathValue;
        _savedValue = pathValue;
    }

    /// <summary>
    /// Sets the path value (after file picker).
    /// </summary>
    public void SetPath(string path)
    {
        PathValue = string.IsNullOrEmpty(path) ? "(not set)" : path;
        OnPropertyChanged(nameof(IsDirty));
        ValueChanged?.Invoke();
    }

    public object GetCurrentValue()
    {
        if (IsToggle)
        {
            return BoolValue;
        }

        if (IsComboBox && ComboBoxOptions != null && SelectedIndex >= 0 && SelectedIndex < ComboBoxOptions.Count)
        {
            return ComboBoxOptions[SelectedIndex].Value;
        }

        if (IsPath)
        {
            return PathValue == "(not set)" ? "" : PathValue;
        }

        return "";
    }

    public object GetTomlValue()
    {
        if (IsToggle)
        {
            return BoolValue;
        }

        if (IsComboBox && ComboBoxOptions != null && SelectedIndex >= 0 && SelectedIndex < ComboBoxOptions.Count)
        {
            string val = ComboBoxOptions[SelectedIndex].Value;
            if (Key == "sys.mem_limit")
            {
                return val;
            }

            if (int.TryParse(val, out int i))
            {
                return i;
            }

            if (float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out float f))
            {
                return f;
            }

            return val;
        }

        if (IsPath)
        {
            string p = PathValue == "(not set)" ? "" : PathValue;
            return p;
        }

        return "";
    }

    public void SetValue(object value)
    {
        string textValue = Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
        if (IsToggle && value is bool boolValue)
        {
            BoolValue = boolValue;
            return;
        }

        if (IsComboBox && ComboBoxOptions != null)
        {
            for (int index = 0; index < ComboBoxOptions.Count; index++)
            {
                string option = ComboBoxOptions[index].Value;
                bool matches = string.Equals(option, textValue, StringComparison.OrdinalIgnoreCase);
                if (!matches
                    && double.TryParse(option, NumberStyles.Float, CultureInfo.InvariantCulture, out double optionValue)
                    && double.TryParse(textValue, NumberStyles.Float, CultureInfo.InvariantCulture, out double requestedValue))
                {
                    matches = optionValue.Equals(requestedValue);
                }

                if (matches)
                {
                    SelectedIndex = index;
                    return;
                }
            }

            return;
        }

        if (IsPath)
        {
            SetPath(textValue);
        }
    }

    public void StartEdit()
    {
        IsEditing = true;
        _editorValue = GetCurrentValue();
    }

    public void CancelEdit()
    {
        IsEditing = false;

        if (_editorValue == null)
        {
            return;
        }

        if (IsToggle)
        {
            BoolValue = _editorValue is true;
        }
        else if (IsComboBox && ComboBoxOptions != null)
        {
            for (int i = 0; i < ComboBoxOptions.Count; i++)
            {
                if (IsSameValue(_editorValue, ComboBoxOptions[i].Value))
                {
                    SelectedIndex = i;
                    break;
                }
            }
        }

        ValueChanged?.Invoke();
    }

    public void MarkAsSaved()
    {
        IsEditing = false;
        _savedValue = GetCurrentValue();
        OnPropertyChanged(nameof(IsDirty));
    }

    partial void OnBoolValueChanged(bool value)
    {
        OnPropertyChanged(nameof(IsDirty));
        ValueChanged?.Invoke();
    }

    partial void OnSelectedIndexChanged(int value)
    {
        if (value < 0 || ComboBoxOptions == null || value >= ComboBoxOptions.Count)
        {
            return;
        }

        OnPropertyChanged(nameof(IsDirty));
        ValueChanged?.Invoke();
    }

    private static bool IsSameValue(object? a, object? b)
        => string.Equals(
            Convert.ToString(a, CultureInfo.InvariantCulture),
            Convert.ToString(b, CultureInfo.InvariantCulture),
            StringComparison.Ordinal);
}