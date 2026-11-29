using XeniaManager.BigScreen.Services;

namespace XeniaManager.Tests.BigScreen;

[TestFixture]
public class DashboardRecentGameSelectorTests
{
    [Test]
    public void Select_MixesPlatformsByLastPlayedAndKeepsOnlyTheNewestEight()
    {
        DateTime baseTime = new DateTime(2026, 1, 1);
        (string Platform, string Name, DateTime? LastPlayed)[] games =
        [
            ("Xenia", "Xenia newest", baseTime.AddHours(8)),
            ("Xemu", "Xemu newest", baseTime.AddHours(9)),
            ("Xenia", "Xenia middle", baseTime.AddHours(5)),
            ("Xemu", "Xemu middle", baseTime.AddHours(6)),
            ("Xenia", "Xenia older", baseTime.AddHours(3)),
            ("Xemu", "Xemu older", baseTime.AddHours(4)),
            ("Xenia", "Xenia old", baseTime.AddHours(1)),
            ("Xemu", "Xemu old", baseTime.AddHours(2)),
            ("Xenia", "Never played", null)
        ];

        IReadOnlyList<(string Platform, string Name, DateTime? LastPlayed)> result =
            DashboardRecentGameSelector.Select(games, game => game.LastPlayed, game => game.Name, 8);

        Assert.That(result.Select(game => game.Name), Is.EqualTo(new[]
        {
            "Xemu newest", "Xenia newest", "Xemu middle", "Xenia middle", "Xemu older", "Xenia older", "Xemu old", "Xenia old"
        }));
    }

    [Test]
    public void Select_OrdersNeverPlayedGamesAfterPlayedGames()
    {
        (string Name, DateTime? LastPlayed)[] games =
        [
            ("Never played", null),
            ("Played", new DateTime(2026, 1, 1))
        ];

        IReadOnlyList<(string Name, DateTime? LastPlayed)> result =
            DashboardRecentGameSelector.Select(games, game => game.LastPlayed, game => game.Name, 2);

        Assert.That(result.Select(game => game.Name), Is.EqualTo(new[]
        {
            "Played", "Never played"
        }));
    }
}