using XeniaManager.Xemu;

namespace XeniaManager.Tests.Xemu;

[TestFixture]
public class XemuGameFileNameTests
{
    [Test]
    public void FromTitle_ReplacesInvalidFilenameCharacters()
    {
        char invalidCharacter = Path.GetInvalidFileNameChars()[0];

        string fileName = XemuGameFileName.FromTitle($"Halo{invalidCharacter}2");

        Assert.That(fileName, Is.EqualTo("Halo 2"));
        Assert.That(fileName.IndexOfAny(Path.GetInvalidFileNameChars()), Is.EqualTo(-1));
    }

    [Test]
    public void FromTitle_PreservesAlreadyValidTitle()
    {
        string fileName = XemuGameFileName.FromTitle("America's Army - Rise of the Soldier");

        Assert.That(fileName, Is.EqualTo("America's Army - Rise of the Soldier"));
    }
}