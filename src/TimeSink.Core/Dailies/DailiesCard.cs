using Microsoft.Data.Sqlite;
using TimeSink.Core.Apps;
using TimeSink.Core.Settings;
using TimeSink.Core.Usage;

namespace TimeSink.Core.Dailies;

/// <summary>A Gacha game whose Daily was never set up, offered in the setup card.</summary>
public sealed record DailyCandidate(long AppId, string Name);

/// <summary>What Today shows of dailies: the Dailies card, and the setup card for games not set up yet. Both are empty while dailies are off on this device.</summary>
public sealed record DailiesCard(DailiesResult Dailies, IReadOnlyList<DailyCandidate> Setup, bool Folded)
{
    public static readonly DailiesCard Nothing = new(new DailiesResult([], []), [], false);

    /// <summary>Reads the card over the context's database, ignoring its Device scope and Games filter. A database the Agent has not migrated yet has nothing to show.</summary>
    public static DailiesCard Load(UsageContext context)
    {
        var path = context.DbPath ?? throw new ArgumentException("The context has no database.", nameof(context));
        var settings = AppSettings.ForFile(path);
        if (!settings.Get(Setting.DailiesEnabled)) return Nothing;
        try
        {
            using var c = UsageDb.OpenReadOnly(path);
            return new DailiesCard(DailiesQuery.Run(c, context.Now, context.Zone, context.Running),
                Candidates(c, settings.Get(Setting.DailiesSkipped).ToHashSet()), settings.Get(Setting.DailiesFolded));
        }
        catch (SqliteException e) when (e.SqliteErrorCode == 1) { return Nothing; } // no such table
    }

    private static List<DailyCandidate> Candidates(SqliteConnection c, HashSet<long> skipped)
    {
        var apps = DailyStore.Groups(c);
        var stored = DailyStore.Load(c, apps);
        return apps.Values.GroupBy(a => a.Group)
            .Where(g => !stored.ContainsKey(g.Key) && UsageRank.KindOf(apps, g.Key) == AppKind.Gacha && !g.Any(a => skipped.Contains(a.Id)))
            .Select(g => new DailyCandidate(g.Key, UsageRank.NameOf(apps, g.Key)))
            .OrderBy(g => g.Name, UsageRank.ByName).ToList();
    }

    /// <summary>Stops offering these games in the setup card. They can still be set up in their App settings.</summary>
    public static void Skip(string dbPath, IEnumerable<long> appIds)
    {
        var settings = AppSettings.ForFile(dbPath);
        settings.Set(Setting.DailiesSkipped, settings.Get(Setting.DailiesSkipped).Union(appIds).ToList());
    }
}
