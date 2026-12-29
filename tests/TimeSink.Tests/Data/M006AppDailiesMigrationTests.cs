using System.IO.Compression;
using TimeSink.Core.Data;
using TimeSink.Core.Data.Migrations;
using TimeSink.Core.Sync;
using TimeSink.Tests.Backup;

namespace TimeSink.Tests.Data;

public sealed class M006AppDailiesMigrationTests : IDisposable
{
    private readonly BackupTestRig _rig = new();

    public void Dispose() => _rig.Dispose();

    /// <summary>A database as version 5 left it: a Main app with a Merged app, Sessions, usage, an icon, and one imported file on record.</summary>
    private string Version5()
    {
        var path = _rig.P("v5.db");
        using var c = _rig.Open(path);
        Migrator.Migrate(c, [.. Migrator.Shipped.Where(m => m.Version <= 5)]);
        Migrator.CurrentVersion(c).Should().Be(5);
        BackupTestRig.Exec(c, """
            INSERT INTO apps (id, exe_path, display_name, added_utc, device_id, kind, updated_utc, canonical_id)
              SELECT 1, 'c:\a.exe', 'a', 100, value, 2, 50, NULL FROM settings WHERE key = 'device.id' UNION ALL
              SELECT 2, 'c:\b.exe', 'b', 200, value, NULL, 0, 1 FROM settings WHERE key = 'device.id';
            INSERT INTO sessions (app_id, start_utc, end_utc, last_seen_utc, end_reason) VALUES (1, 1000, 2000, 2000, 'exit'), (2, 3000, NULL, 3100, NULL);
            INSERT INTO daily_usage VALUES (1, '1970-01-01', 1000);
            INSERT INTO icons VALUES (1, x'01', 'h');
            INSERT INTO settings VALUES ('ui.theme', 'Dark'), ('sync.lastImportUtc', '7'), ('sync.imported.mac-1', 'abc:2026');
            """);
        return path;
    }

    private static readonly string[] Tables = ["apps", "sessions", "daily_usage", "icons", "devices", "goals"];

    private string Data(string path) => string.Join("\n", Tables.SelectMany(t => _rig.Rows(path, $"SELECT * FROM {t} ORDER BY 1, 2").Select(r => t + ":" + r)));

    [Fact]
    public void A_version_5_database_gains_the_table_and_keeps_its_data()
    {
        var path = Version5();
        var before = Data(path);

        using (var db = Db.Open(path)) db.SchemaVersion.Should().Be(M006_AppDailies.Version);

        Data(path).Should().Be(before);
        _rig.Scalar<long>(path, "SELECT COUNT(*) FROM app_dailies").Should().Be(0);
        _rig.Rows(path, "SELECT key, value FROM settings WHERE key IN ('ui.theme', 'sync.lastImportUtc') ORDER BY key").Should().Equal("sync.lastImportUtc|7", "ui.theme|Dark");
        _rig.Scalar<long>(path, "SELECT COUNT(*) FROM settings WHERE key LIKE 'sync.imported.%'").Should().Be(0, "a file imported before is read again, with its dailies");
        _rig.Rows(path, "PRAGMA foreign_key_check").Should().BeEmpty();
    }

    [Fact]
    public void Running_the_migration_twice_keeps_stored_dailies()
    {
        var path = Version5();
        using (Db.Open(path)) { }
        _rig.Exec(path, "INSERT INTO app_dailies VALUES (1, 0, 180, 'play10', 42)");
        var before = Data(path);

        using (Db.Open(path)) { }                                 // the ordinary way: nothing left to do
        using (var c = _rig.Open(path)) M006_AppDailies.Apply(c); // and forced

        Data(path).Should().Be(before);
        _rig.Rows(path, "SELECT * FROM app_dailies").Should().Equal("1|0|180|play10|42");
    }

    [Theory]
    [InlineData("1, 1, -1, 'open', 0")]
    [InlineData("1, 1, 1440, 'open', 0")]
    [InlineData("1, 1, 60, 'tick', 0")]
    public void Invalid_values_are_refused(string values)
    {
        var path = Version5();
        using (Db.Open(path)) { }
        var act = () => _rig.Exec(path, $"INSERT INTO app_dailies VALUES ({values})");
        act.Should().Throw<Microsoft.Data.Sqlite.SqliteException>();
    }

    [Fact]
    public void A_snapshot_written_by_a_migrated_database_still_has_schema_version_5()
    {
        var path = Version5();
        using (var db = Db.Open(path)) db.SchemaVersion.Should().BeGreaterThan(5);

        var file = SyncWriter.Write(path, _rig.P("sync"), DateTimeOffset.UnixEpoch);

        var snapshot = _rig.P("snapshot.db");
        using (var zip = ZipFile.OpenRead(file))
        {
            using var manifest = new StreamReader(zip.GetEntry(SyncManifest.EntryName)!.Open());
            SyncManifest.Parse(manifest.ReadToEnd()).SchemaVersion.Should().Be(5);
            zip.GetEntry(SyncManifest.DbEntryName)!.ExtractToFile(snapshot);
        }
        using var c = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={snapshot};Mode=ReadOnly;Pooling=False");
        c.Open();
        Migrator.CurrentVersion(c).Should().Be(5);
    }
}
