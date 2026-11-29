using System;
using System.Collections.Generic;
using System.Linq;

namespace XeniaManager.BigScreen.Services;

internal static class DashboardRecentGameSelector
{
    public static IReadOnlyList<TGame> Select<TGame>(
        IEnumerable<TGame> games,
        Func<TGame, DateTime?> getLastPlayed,
        Func<TGame, string> getName,
        int limit)
    {
        return games
            .OrderByDescending(getLastPlayed)
            .ThenBy(getName, StringComparer.OrdinalIgnoreCase)
            .Take(limit)
            .ToArray();
    }
}