using XeniaManager.Xemu;

namespace XeniaManager.Tests.Xemu;

[TestFixture]
public class XemuMetadataTests
{
    [TestCase("titleid:55530043")]
    [TestCase("tag:US/067")]
    public async Task Lookup_IdentifierInput_ReturnsCanonicalGameName(string input)
    {
        string tempDirectory = Path.Combine(Path.GetTempPath(), $"xemu-metadata-{Guid.NewGuid():N}");
        string coversDirectory = Path.Combine(tempDirectory, "covers");
        Directory.CreateDirectory(tempDirectory);
        try
        {
            await File.WriteAllTextAsync(
                Path.Combine(tempDirectory, "compat_list.json"),
                """[{"name":"America's Army - Rise of the Soldier","title_id":"55530043","status":"Playable"}]""");

            XemuMetadata metadata = new XemuMetadata();
            metadata.Initialize(coversDirectory);
            await metadata.LoadAsync();

            (string? name, _, _) = metadata.Lookup(input)!.Value;

            Assert.That(name, Is.EqualTo("America's Army - Rise of the Soldier"));
        }
        finally
        {
            Directory.Delete(tempDirectory, true);
        }
    }
}