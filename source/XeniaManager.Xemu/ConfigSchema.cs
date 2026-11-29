namespace XeniaManager.Xemu;

public class ConfigSchema
{
    public List<ConfigSection> Sections { get; set; } = new List<ConfigSection>();
}

public class ConfigSection
{
    public string Key { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public List<ConfigField> Fields { get; set; } = new List<ConfigField>();
}

public class ConfigField
{
    public string Key { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Type { get; set; } = "string";
    public List<string>? EnumValues { get; set; }
    public object? Default { get; set; }
    public string? Description { get; set; }
}