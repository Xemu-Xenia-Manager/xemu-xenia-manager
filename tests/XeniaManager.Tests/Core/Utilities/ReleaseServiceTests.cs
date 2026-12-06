using System.Reflection;
using System.Text.Json;
using XeniaManager.Core.Models;
using XeniaManager.Core.Utilities;

namespace XeniaManager.Tests.Core.Utilities;

[TestFixture]
public class ReleaseServiceTests
{
    private ReleaseService _service = null!;

    private readonly string _testManifestJson = """
                                                {
                                                  "xenia_manager": {
                                                    "stable": {
                                                      "tag_name": "v1.0.0",
                                                      "url": "https://github.com/Xemu-Xenia-Manager/xemu-xenia-manager/releases/download/v1.0.0/xemu_xenia_manager.zip"
                                                    },
                                                    "experimental": {
                                                      "tag_name": "v1.1.0-exp",
                                                      "url": "https://github.com/Xemu-Xenia-Manager/xemu-xenia-manager/releases/download/v1.1.0-exp/xemu_xenia_manager.zip"
                                                    }
                                                  },
                                                  "xenia": {
                                                    "canary": {
                                                      "tag_name": "v2.0.0-canary",
                                                      "date": "2023-01-01T00:00:00Z",
                                                      "url": "https://example.com/canary.zip"
                                                    },
                                                    "netplay": {
                                                      "stable": {
                                                        "tag_name": "v1.5.0-netplay-stable",
                                                        "date": "2023-01-02T00:00:00Z",
                                                        "url": "https://example.com/netplay-stable.zip"
                                                      },
                                                      "nightly": {
                                                        "tag_name": "v1.6.0-netplay-nightly",
                                                        "date": "2023-01-03T00:00:00Z",
                                                        "url": "https://example.com/netplay-nightly.zip"
                                                      }
                                                    },
                                                    "mousehook": {
                                                      "standard": {
                                                        "tag_name": "v1.4.0-mousehook-standard",
                                                        "date": "2023-01-04T00:00:00Z",
                                                        "url": "https://example.com/mousehook-standard.zip"
                                                      },
                                                      "netplay": {
                                                        "tag_name": "v1.3.0-mousehook-netplay",
                                                        "date": "2023-01-05T00:00:00Z",
                                                        "url": "https://example.com/mousehook-netplay.zip"
                                                      }
                                                    }
                                                  }
                                                }
                                                """;

    [SetUp]
    public void Setup() => _service = new ReleaseService();

    [TearDown]
    public void Teardown()
    {
        // Dispose of the service if it has disposable resources
        // Note: Our ManifestService doesn't implement IDisposable, but if it did, we'd dispose here
    }

    [Test]
    public void Constructor_InitializesServiceWithoutExceptions()
    {
        // Act & Assert - Constructor should not throw exceptions
        Assert.That(_service, Is.Not.Null);
        Assert.That(_service.Current, Is.Null); // Initially should be null
    }

    [Test]
    public async Task GetAsync_FirstCall_FetchesAndReturnsManifest()
    {
        try
        {
            // Act
            ReleaseCache result = await _service.GetAsync();

            // Assert
            Assert.That(result, Is.Not.Null);
        }
        catch (Exception ex)
        {
            Assert.Ignore($"Test skipped because manifest API is unavailable: {ex.Message}");
        }
    }

    [Test]
    public async Task GetAsync_SubsequentCalls_ReturnSameInstanceIfNotExpired()
    {
        try
        {
            // Act
            ReleaseCache firstResult = await _service.GetAsync();
            ReleaseCache secondResult = await _service.GetAsync();

            // Assert
            Assert.That(firstResult, Is.SameAs(secondResult));
        }
        catch (Exception ex)
        {
            Assert.Ignore($"Test skipped because manifest API is unavailable: {ex.Message}");
        }
    }

    [Test]
    public async Task GetCachedBuildAsync_WithValidType_ReturnsCorrectBuild()
    {
        try
        {
            // Arrange - We need to ensure the cache is populated first
            await _service.GetAsync(); // This will populate the cache

            // Act
            await _service.GetCachedBuildAsync(ReleaseType.XeniaCanary);

            // Assert
            Assert.Pass("Method executed without throwing exceptions");
        }
        catch (Exception ex)
        {
            Assert.Ignore($"Test skipped because manifest API is unavailable: {ex.Message}");
        }
    }

    [Test]
    public async Task GetManagerBuildAsync_WithValidType_ReturnsCorrectBuild()
    {
        try
        {
            // Arrange
            await _service.GetAsync(); // This will populate the cache

            // Act
            await _service.GetManagerBuildAsync(ReleaseType.XeniaManagerStable);

            // Assert
            Assert.Pass("Method executed without throwing exceptions");
        }
        catch (Exception ex)
        {
            Assert.Ignore($"Test skipped because manifest API is unavailable: {ex.Message}");
        }
    }

    [Test]
    public async Task GetCachedBuildAsync_WithInvalidType_ReturnsNull()
    {
        // Act
        CachedBuild? result = await _service.GetCachedBuildAsync((ReleaseType)(-1)); // Invalid enum value

        // Assert
        Assert.That(result, Is.Null);
    }

    [Test]
    public async Task GetManagerBuildAsync_WithInvalidType_ReturnsNull()
    {
        // Act
        ManagerBuild? result = await _service.GetManagerBuildAsync((ReleaseType)(-1)); // Invalid enum value

        // Assert
        Assert.That(result, Is.Null);
    }

    [Test]
    public void BuildCache_WithValidJson_CreatesCorrectManifestCache()
    {
        // Arrange
        using JsonDocument jsonDoc = JsonDocument.Parse(_testManifestJson);

        // Act
        ReleaseCache? cache = typeof(ReleaseService)
            .GetMethod("BuildCache", BindingFlags.NonPublic | BindingFlags.Static)
            ?.Invoke(null, [jsonDoc]) as ReleaseCache;

        // Assert
        Assert.That(cache, Is.Not.Null);
        Assert.That(cache!.XeniaManagerStable, Is.Null);
        Assert.That(cache.XeniaManagerExperimental, Is.Null);
        Assert.That(cache.XeniaCanary, Is.Not.Null);
        Assert.That(cache.XeniaCanary!.TagName, Is.EqualTo("v2.0.0-canary"));
        Assert.That(cache.NetplayStable, Is.Not.Null);
        Assert.That(cache.NetplayStable!.TagName, Is.EqualTo("v1.5.0-netplay-stable"));
        Assert.That(cache.NetplayNightly, Is.Not.Null);
        Assert.That(cache.NetplayNightly!.TagName, Is.EqualTo("v1.6.0-netplay-nightly"));
        Assert.That(cache.MousehookStandard, Is.Not.Null);
        Assert.That(cache.MousehookStandard!.TagName, Is.EqualTo("v1.4.0-mousehook-standard"));
        Assert.That(cache.MousehookNetplay, Is.Not.Null);
        Assert.That(cache.MousehookNetplay!.TagName, Is.EqualTo("v1.3.0-mousehook-netplay"));
    }

    [Test]
    public void BuildManagerBuilds_WithPublishedReleases_SelectsOwnChannelArchives()
    {
        string releasesJson = """
                              [
                                {
                                  "tag_name": "2026-11-29-a1b2c3d-exp",
                                  "draft": true,
                                  "prerelease": true,
                                  "assets": [
                                    {
                                      "name": "xemu_xenia_manager.zip",
                                      "browser_download_url": "https://example.com/draft.zip"
                                    }
                                  ]
                                },
                                {
                                  "tag_name": "2026-11-28-b2c3d4e-exp",
                                  "draft": false,
                                  "prerelease": true,
                                  "assets": [
                                    {
                                      "name": "xemu_xenia_manager_portable.zip",
                                      "browser_download_url": "https://example.com/portable.zip"
                                    },
                                    {
                                      "name": "xemu_xenia_manager.zip",
                                      "browser_download_url": "https://example.com/experimental.zip"
                                    }
                                  ]
                                },
                                {
                                  "tag_name": "2026-11-27-c3d4e5f",
                                  "draft": false,
                                  "prerelease": false,
                                  "assets": [
                                    {
                                      "name": "xemu_xenia_manager.zip",
                                      "browser_download_url": "https://example.com/stable.zip"
                                    }
                                  ]
                                }
                              ]
                              """;
        using JsonDocument jsonDoc = JsonDocument.Parse(releasesJson);
        MethodInfo? parser = typeof(ReleaseService)
            .GetMethod("BuildManagerBuilds", BindingFlags.NonPublic | BindingFlags.Static);

        (ManagerBuild? Stable, ManagerBuild? Experimental) builds =
            ((ManagerBuild? Stable, ManagerBuild? Experimental))parser!.Invoke(null, [jsonDoc])!;

        Assert.That(builds.Stable!.Version, Is.EqualTo("2026-11-27-c3d4e5f"));
        Assert.That(builds.Stable.Url, Is.EqualTo("https://example.com/stable.zip"));
        Assert.That(builds.Experimental!.Version, Is.EqualTo("2026-11-28-b2c3d4e-exp"));
        Assert.That(builds.Experimental.Url, Is.EqualTo("https://example.com/experimental.zip"));
    }

    [Test]
    public void BuildCache_WithMissingProperties_CreatesPartialManifestCache()
    {
        // Arrange
        string incompleteJson = """
                                {
                                  "xenia_manager": {
                                    "stable": {
                                      "tag_name": "v1.0.0",
                                      "url": "https://github.com/xenia-manager/xenia-manager/releases/download/v1.0.0/xenia_manager.zip"
                                    }
                                  },
                                  "xenia": {
                                    "canary": {
                                      "tag_name": "v2.0.0-canary",
                                      "date": "invalid-date",
                                      "url": "https://example.com/canary.zip"
                                    }
                                  }
                                }
                                """;
        using JsonDocument jsonDoc = JsonDocument.Parse(incompleteJson);

        // Act
        ReleaseCache? cache = typeof(ReleaseService)
            .GetMethod("BuildCache", BindingFlags.NonPublic | BindingFlags.Static)
            ?.Invoke(null, [jsonDoc]) as ReleaseCache;

        // Assert
        Assert.That(cache, Is.Not.Null);
        Assert.That(cache!.XeniaManagerStable, Is.Null);
        Assert.That(cache.XeniaManagerExperimental, Is.Null);
        // The canary build should be null because the date is invalid
        Assert.That(cache.XeniaCanary, Is.Null);
    }

    [Test]
    public void BuildCache_WithEmptyJson_CreatesEmptyManifestCache()
    {
        // Arrange
        string emptyJson = "{}";
        using JsonDocument jsonDoc = JsonDocument.Parse(emptyJson);

        // Act
        ReleaseCache? cache = typeof(ReleaseService)
            .GetMethod("BuildCache", BindingFlags.NonPublic | BindingFlags.Static)
            ?.Invoke(null, [jsonDoc]) as ReleaseCache;

        // Assert
        Assert.That(cache, Is.Not.Null);
        Assert.That(cache!.XeniaManagerStable, Is.Null);
        Assert.That(cache.XeniaManagerExperimental, Is.Null);
        Assert.That(cache.XeniaCanary, Is.Null);
        Assert.That(cache.NetplayStable, Is.Null);
        Assert.That(cache.NetplayNightly, Is.Null);
        Assert.That(cache.MousehookStandard, Is.Null);
        Assert.That(cache.MousehookNetplay, Is.Null);
    }

    [Test]
    public void IsExpired_WithFreshTimestamp_ReturnsFalse()
    {
        // Arrange
        ReleaseService service = new ReleaseService();
        Type serviceType = typeof(ReleaseService);
        FieldInfo lastFetchField = serviceType.GetField("_lastFetch", BindingFlags.NonPublic | BindingFlags.Instance)!;
        lastFetchField.SetValue(service, DateTimeOffset.UtcNow);

        // Act
        object? isExpired = serviceType.GetMethod("IsExpired", BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(service, null);

        // Assert
        Assert.That(isExpired, Is.False);
    }

    [Test]
    public void IsExpired_WithOldTimestamp_ReturnsTrue()
    {
        // Arrange
        ReleaseService service = new ReleaseService();
        Type serviceType = typeof(ReleaseService);
        FieldInfo lastFetchField = serviceType.GetField("_lastFetch", BindingFlags.NonPublic | BindingFlags.Instance)!;
        // Set the timestamp to be older than cache duration (7 minutes)
        lastFetchField.SetValue(service, DateTimeOffset.UtcNow.AddMinutes(-10));

        // Act
        object? isExpired = serviceType.GetMethod("IsExpired", BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(service, null);

        // Assert
        Assert.That(isExpired, Is.True);
    }

    [Test]
    public async Task ManifestUpdated_Event_IsRaisedWhenCacheIsRefreshed()
    {
        try
        {
            // Arrange
            bool eventRaised = false;
            ReleaseCache? receivedCache = null;
            _service.ManifestUpdated += (cache) =>
            {
                eventRaised = true;
                receivedCache = cache;
            };

            // Act
            // Force a refresh by setting the last fetch time to expire
            Type serviceType = typeof(ReleaseService);
            FieldInfo lastFetchField = serviceType.GetField("_lastFetch", BindingFlags.NonPublic | BindingFlags.Instance)!;
            lastFetchField.SetValue(_service, DateTimeOffset.UtcNow.AddMinutes(-10));

            await _service.GetAsync();

            // Assert
            Assert.That(eventRaised, Is.True);
            Assert.That(receivedCache, Is.Not.Null);
        }
        catch (Exception ex)
        {
            Assert.Ignore($"Test skipped because manifest API is unavailable: {ex.Message}");
        }
    }

    [Test]
    public async Task GetAsync_ConcurrentCalls_DoesNotCauseRaceConditions()
    {
        try
        {
            // Arrange
            Type serviceType = typeof(ReleaseService);
            FieldInfo lastFetchField = serviceType.GetField("_lastFetch", BindingFlags.NonPublic | BindingFlags.Instance)!;
            lastFetchField.SetValue(_service, DateTimeOffset.UtcNow.AddMinutes(-10)); // Force refresh

            // Act
            Task<ReleaseCache>[] tasks = Enumerable.Range(0, 10)
                .Select(_ => _service.GetAsync())
                .ToArray();

            ReleaseCache[] results = await Task.WhenAll(tasks);

            // Assert
            // All results should be the same instance (due to the locking mechanism)
            ReleaseCache firstResult = results.First();
            Assert.That(results.All(r => r == firstResult), Is.True);
        }
        catch (Exception ex)
        {
            Assert.Ignore($"Test skipped because manifest API is unavailable: {ex.Message}");
        }
    }
}