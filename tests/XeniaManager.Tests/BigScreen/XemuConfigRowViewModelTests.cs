using XeniaManager.BigScreen.ViewModels.Items;

namespace XeniaManager.Tests.BigScreen;

[TestFixture]
public class XemuConfigRowViewModelTests
{
    [TestCase("64")]
    [TestCase("128")]
    public void MemoryLimitComboKeepsXemuEnumAsTomlString(string value)
    {
        XemuConfigRowViewModel row = new XemuConfigRowViewModel(
            "sys.mem_limit",
            "Memory Limit",
            null,
            new[]
            {
                new XemuComboBoxOption("64", "64 MB"), new XemuComboBoxOption("128", "128 MB")
            },
            value);

        object tomlValue = row.GetTomlValue();

        Assert.That(tomlValue, Is.TypeOf<string>());
        Assert.That(tomlValue, Is.EqualTo(value));
    }
}