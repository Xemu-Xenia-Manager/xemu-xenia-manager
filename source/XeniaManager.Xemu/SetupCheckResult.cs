namespace XeniaManager.Xemu;

public class SetupCheckResult
{
    public bool Complete { get; set; }
    public List<SetupStep> Steps { get; set; } = new List<SetupStep>();
}

public class SetupStep
{
    public string Name { get; set; } = "";
    public bool IsComplete { get; set; }
    public string? Path { get; set; }
    public string? Hint { get; set; }
}