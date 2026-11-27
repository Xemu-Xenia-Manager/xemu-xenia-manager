using XeniaManager.ViewModels.Pages;

namespace XeniaManager.Tests.Xemu;

[TestFixture]
public class XemuPerGameSettingsPageViewModelTests
{
    [Test]
    public void NormalizeNumericOption_MatchesEquivalentTomlValueToComboBoxOption()
    {
        string normalized = XemuPerGameSettingsPageViewModel.NormalizeNumericOption(
            "1",
            "1.0",
            new[]
            {
                "0.5", "0.75", "1.0", "1.5", "2.0"
            });

        Assert.That(normalized, Is.EqualTo("1.0"));
    }

    [Test]
    public void NormalizeNumericOption_UsesFallbackForMissingValue()
    {
        string normalized = XemuPerGameSettingsPageViewModel.NormalizeNumericOption(
            null,
            "1",
            new[]
            {
                "0.5", "0.75", "1", "1.25", "1.5", "2"
            });

        Assert.That(normalized, Is.EqualTo("1"));
    }

    [Test]
    public void NormalizeNumericOption_PreservesUnsupportedValueForValidation()
    {
        string normalized = XemuPerGameSettingsPageViewModel.NormalizeNumericOption(
            "1.1",
            "1",
            new[]
            {
                "0.5", "0.75", "1", "1.25", "1.5", "2"
            });

        Assert.That(normalized, Is.EqualTo("1.1"));
    }
}