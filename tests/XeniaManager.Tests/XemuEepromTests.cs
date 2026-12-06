using System.IO.Compression;
using XeniaManager.Xemu;

namespace XeniaManager.Tests;

[TestFixture]
public sealed class XemuEepromTests
{
    private string _tempDirectory = null!;

    [SetUp]
    public void SetUp()
    {
        _tempDirectory = Path.Combine(Path.GetTempPath(), $"xemu-eeprom-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDirectory);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_tempDirectory))
        {
            Directory.Delete(_tempDirectory, recursive: true);
        }
    }

    [Test]
    public void EnsureEepromFile_KeepsValidInstallEeprom()
    {
        string installDir = Path.Combine(_tempDirectory, "install");
        string roamingEeprom = Path.Combine(_tempDirectory, "roaming", "eeprom.bin");
        Directory.CreateDirectory(installDir);
        Directory.CreateDirectory(Path.GetDirectoryName(roamingEeprom)!);
        byte[] installed = CreateValidEeprom(0x11);
        File.WriteAllBytes(Path.Combine(installDir, "eeprom.bin"), installed);
        File.WriteAllBytes(roamingEeprom, CreateValidEeprom(0x22));

        XemuBackend.EnsureEepromFile(installDir, roamingEeprom);

        Assert.That(File.ReadAllBytes(Path.Combine(installDir, "eeprom.bin")), Is.EqualTo(installed));
    }

    [Test]
    public void EnsureEepromFile_RecoversValidRoamingEepromAndRemovesInvalidLocalFile()
    {
        string installDir = Path.Combine(_tempDirectory, "install");
        string roamingEeprom = Path.Combine(_tempDirectory, "roaming", "eeprom.bin");
        Directory.CreateDirectory(installDir);
        Directory.CreateDirectory(Path.GetDirectoryName(roamingEeprom)!);
        File.WriteAllBytes(Path.Combine(installDir, "eeprom.bin"), new byte[256]);
        byte[] roaming = CreateValidEeprom(0x33);
        File.WriteAllBytes(roamingEeprom, roaming);

        XemuBackend.EnsureEepromFile(installDir, roamingEeprom);

        Assert.That(File.ReadAllBytes(Path.Combine(installDir, "eeprom.bin")), Is.EqualTo(roaming));
    }

    [Test]
    public void EnsureEepromFile_LeavesEepromAbsentWhenNoValidSourceExists()
    {
        string installDir = Path.Combine(_tempDirectory, "install");
        string roamingEeprom = Path.Combine(_tempDirectory, "roaming", "eeprom.bin");
        Directory.CreateDirectory(installDir);
        File.WriteAllBytes(Path.Combine(installDir, "eeprom.bin"), new byte[256]);

        XemuBackend.EnsureEepromFile(installDir, roamingEeprom);

        Assert.That(File.Exists(Path.Combine(installDir, "eeprom.bin")), Is.False);
    }

    [Test]
    public void ExtractArchivePreservingEeprom_RestoresValidInstallEepromOverArchiveCopy()
    {
        string installDir = Path.Combine(_tempDirectory, "install");
        Directory.CreateDirectory(installDir);
        byte[] installed = CreateValidEeprom(0x44);
        File.WriteAllBytes(Path.Combine(installDir, "eeprom.bin"), installed);
        string archivePath = Path.Combine(_tempDirectory, "xemu.zip");

        using (ZipArchive archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
        using (Stream stream = archive.CreateEntry("eeprom.bin").Open())
        {
            byte[] archiveEeprom = CreateValidEeprom(0x55);
            stream.Write(archiveEeprom);
        }

        XemuBackend.ExtractArchivePreservingEeprom(
            archivePath,
            installDir,
            Path.Combine(_tempDirectory, "missing-roaming-eeprom.bin"));

        Assert.That(File.ReadAllBytes(Path.Combine(installDir, "eeprom.bin")), Is.EqualTo(installed));
    }

    [Test]
    public void EnsureEepromPathInConfig_AddsDefaultWithoutReplacingExistingOverride()
    {
        string configPath = Path.Combine(_tempDirectory, "xemu.toml");
        const string customPath = "C:\\Users\\Test\\custom-eeprom.bin";
        string tomlCustomPath = System.Text.Json.JsonSerializer.Serialize(customPath);
        File.WriteAllText(configPath, $"[sys.files]{Environment.NewLine}eeprom_path = {tomlCustomPath}{Environment.NewLine}");

        XemuBackend.EnsureEepromPathInConfig(configPath, Path.Combine(_tempDirectory, "install", "eeprom.bin"));

        Assert.That(File.ReadAllText(configPath), Does.Contain($"eeprom_path = {tomlCustomPath}"));

        string perGameConfigPath = Path.Combine(_tempDirectory, "per-game.toml");
        XemuBackend.EnsureEepromPathInConfig(perGameConfigPath, customPath);
        Assert.That(File.ReadAllText(perGameConfigPath), Does.Contain($"eeprom_path = {tomlCustomPath}"));
    }

    private static byte[] CreateValidEeprom(byte value)
    {
        byte[] contents = new byte[256];
        Array.Fill(contents, value);
        return contents;
    }
}
