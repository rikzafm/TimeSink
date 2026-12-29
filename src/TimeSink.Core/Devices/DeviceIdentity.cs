using System.Runtime.InteropServices;
using TimeSink.Core.Data;

namespace TimeSink.Core.Devices;

/// <summary>
/// Manages local device identity (UUID, name, platform) and duplicate/cloned install conflict resolution.
/// </summary>
public static class DeviceIdentity
{
    public static DeviceRecord GetLocalDevice(Db db) => GetLocalDevice(db.Connection);

    public static DeviceRecord GetLocalDevice(System.Data.Common.DbConnection connection)
    {
        string? id;
        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "SELECT value FROM settings WHERE key = 'device.id';";
            id = cmd.ExecuteScalar() as string;
        }

        if (string.IsNullOrWhiteSpace(id))
        {
            id = Guid.NewGuid().ToString();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "INSERT INTO settings (key, value) VALUES ('device.id', $id) ON CONFLICT(key) DO UPDATE SET value = $id;";
            var p = cmd.CreateParameter();
            p.ParameterName = "$id";
            p.Value = id;
            cmd.Parameters.Add(p);
            cmd.ExecuteNonQuery();
        }

        string? name;
        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "SELECT value FROM settings WHERE key = 'device.name';";
            name = cmd.ExecuteScalar() as string;
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            try { name = Environment.MachineName; } catch { name = "Unknown Device"; }
            if (string.IsNullOrWhiteSpace(name)) name = "Unknown Device";
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "INSERT INTO settings (key, value) VALUES ('device.name', $n) ON CONFLICT(key) DO UPDATE SET value = $n;";
            var p = cmd.CreateParameter();
            p.ParameterName = "$n";
            p.Value = name;
            cmd.Parameters.Add(p);
            cmd.ExecuteNonQuery();
        }

        string? existingPlatform = null;
        using (var checkCmd = connection.CreateCommand())
        {
            checkCmd.CommandText = "SELECT platform FROM devices WHERE device_id = $id;";
            var pCheck = checkCmd.CreateParameter();
            pCheck.ParameterName = "$id";
            pCheck.Value = id;
            checkCmd.Parameters.Add(pCheck);
            existingPlatform = checkCmd.ExecuteScalar() as string;
        }

        var platform = !string.IsNullOrWhiteSpace(existingPlatform)
            ? existingPlatform
            : (RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "windows" : "macos");
        var nowUtc = DateTimeOffset.UtcNow;

        using var insCmd = connection.CreateCommand();
        insCmd.CommandText = """
            INSERT INTO devices (device_id, name, platform, is_local, first_seen_utc, state)
            VALUES ($id, $name, $platform, 1, $now, 'active')
            ON CONFLICT(device_id) DO UPDATE SET is_local = 1, state = 'active'
            RETURNING first_seen_utc, last_import_utc, last_file_utc, state;
            """;
        var p1 = insCmd.CreateParameter(); p1.ParameterName = "$id"; p1.Value = id; insCmd.Parameters.Add(p1);
        var p2 = insCmd.CreateParameter(); p2.ParameterName = "$name"; p2.Value = name; insCmd.Parameters.Add(p2);
        var p3 = insCmd.CreateParameter(); p3.ParameterName = "$platform"; p3.Value = platform; insCmd.Parameters.Add(p3);
        var p4 = insCmd.CreateParameter(); p4.ParameterName = "$now"; p4.Value = nowUtc.ToString("O"); insCmd.Parameters.Add(p4);

        using var r = insCmd.ExecuteReader();
        r.Read();
        var firstSeen = DateTimeOffset.Parse(r.GetString(0));
        DateTimeOffset? lastImport = r.IsDBNull(1) ? null : DateTimeOffset.Parse(r.GetString(1));
        DateTimeOffset? lastFile = r.IsDBNull(2) ? null : DateTimeOffset.Parse(r.GetString(2));
        var state = r.GetString(3);

        return new DeviceRecord(id, name, platform, true, firstSeen, lastImport, lastFile, state);
    }

    /// <summary>Parses a stored device timestamp: unix seconds (long or text) or an ISO date. Null when empty or unreadable.</summary>
    public static DateTimeOffset? ParseStoredTime(object? val)
    {
        if (val is null or DBNull) return null;
        if (val is long l) return DateTimeOffset.FromUnixTimeSeconds(l);
        if (val is int i) return DateTimeOffset.FromUnixTimeSeconds(i);
        var str = val.ToString();
        if (string.IsNullOrWhiteSpace(str)) return null;
        if (long.TryParse(str, out var unixSecs)) return DateTimeOffset.FromUnixTimeSeconds(unixSecs);
        if (DateTimeOffset.TryParse(str, out var dto)) return dto;
        return null;
    }

    public static void RenameLocalDevice(Db db, string newName)
    {
        if (string.IsNullOrWhiteSpace(newName))
            throw new ArgumentException("Device name cannot be empty", nameof(newName));

        var id = db.GetSetting("device.id") ?? throw new InvalidOperationException("No local device configured");
        db.SetSetting("device.name", newName);

        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText = "UPDATE devices SET name = $n WHERE device_id = $id";
        cmd.Parameters.AddWithValue("$n", newName);
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    public static void RenameDevice(Db db, string deviceId, string newName)
    {
        if (string.IsNullOrWhiteSpace(newName))
            throw new ArgumentException("Device name cannot be empty", nameof(newName));

        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText = "UPDATE devices SET name = $n WHERE device_id = $id";
        cmd.Parameters.AddWithValue("$n", newName);
        cmd.Parameters.AddWithValue("$id", deviceId);
        cmd.ExecuteNonQuery();

        if (db.GetSetting("device.id") == deviceId)
            db.SetSetting("device.name", newName);
    }

    public static void ForgetDevice(Db db, string deviceId)
    {
        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText = $"UPDATE devices SET state = 'forgotten' WHERE device_id = $id; DELETE FROM settings WHERE key = '{Sync.SyncReader.FingerprintKeyPrefix}' || $id;";
        cmd.Parameters.AddWithValue("$id", deviceId);
        cmd.ExecuteNonQuery();
    }

    /// <summary>
    /// Deletes a device with its apps and everything recorded for them. An app of another device that is merged into one of them
    /// stays: the first such app (tracked before retired) becomes the Main app of those that stay, as in "make main". A reset time
    /// stored on a deleted app passes to the Main app that stays, when it is the newer one.
    /// </summary>
    public static void DeleteDeviceHistory(Db db, string deviceId)
    {
        using var tx = db.Connection.BeginTransaction();
        using (var cmd = db.Connection.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = $"""
                CREATE TEMP TABLE heirs AS
                SELECT old.id AS old_id,
                       (SELECT m.id FROM apps m WHERE m.canonical_id = old.id AND m.device_id <> $id ORDER BY m.state = 'retired', m.id LIMIT 1) AS new_id
                FROM apps old
                WHERE old.device_id = $id AND EXISTS (SELECT 1 FROM apps m WHERE m.canonical_id = old.id AND m.device_id <> $id);
                UPDATE apps SET
                    kind = COALESCE((SELECT o.kind FROM heirs h JOIN apps o ON o.id = h.old_id WHERE h.new_id = apps.id), kind),
                    is_background = (SELECT o.is_background FROM heirs h JOIN apps o ON o.id = h.old_id WHERE h.new_id = apps.id)
                WHERE id IN (SELECT new_id FROM heirs);
                UPDATE OR IGNORE goals SET app_id = (SELECT new_id FROM heirs WHERE old_id = goals.app_id) WHERE app_id IN (SELECT old_id FROM heirs);
                UPDATE apps SET canonical_id = (SELECT new_id FROM heirs WHERE old_id IN (apps.id, apps.canonical_id))
                WHERE id IN (SELECT old_id FROM heirs) OR canonical_id IN (SELECT old_id FROM heirs);
                UPDATE apps SET canonical_id = NULL WHERE id IN (SELECT new_id FROM heirs);
                DROP TABLE heirs;

                INSERT INTO app_dailies (app_id, enabled, reset_minute, done_rule, updated_utc)
                SELECT main.id, d.enabled, d.reset_minute, d.done_rule, d.updated_utc
                FROM app_dailies d JOIN apps a ON a.id = d.app_id JOIN apps main ON main.id = a.canonical_id
                WHERE a.device_id = $id AND main.device_id <> $id
                ON CONFLICT(app_id) DO UPDATE SET enabled = excluded.enabled, reset_minute = excluded.reset_minute,
                    done_rule = excluded.done_rule, updated_utc = excluded.updated_utc
                WHERE excluded.updated_utc > app_dailies.updated_utc;

                DELETE FROM icons WHERE app_id IN (SELECT id FROM apps WHERE device_id = $id);
                DELETE FROM goals WHERE app_id IN (SELECT id FROM apps WHERE device_id = $id);
                DELETE FROM sessions WHERE app_id IN (SELECT id FROM apps WHERE device_id = $id);
                DELETE FROM daily_usage WHERE app_id IN (SELECT id FROM apps WHERE device_id = $id);
                DELETE FROM app_dailies WHERE app_id IN (SELECT id FROM apps WHERE device_id = $id);
                DELETE FROM apps WHERE device_id = $id;
                DELETE FROM devices WHERE device_id = $id;
                DELETE FROM settings WHERE key = '{Sync.SyncReader.FingerprintKeyPrefix}' || $id;
                """;
            cmd.Parameters.AddWithValue("$id", deviceId);
            cmd.ExecuteNonQuery();
        }
        tx.Commit();
    }

    /// <summary>
    /// When an incoming snapshot file has the exact same device ID as the local device,
    /// a cloned install has occurred. The local device regenerates its UUID and rebinds its apps.
    /// </summary>
    public static string HandleClonedDeviceConflict(Db db, string incomingSnapshotDeviceId)
    {
        var currentLocalId = db.GetSetting("device.id");
        if (string.IsNullOrEmpty(currentLocalId)) return "";

        if (string.Equals(currentLocalId, incomingSnapshotDeviceId, StringComparison.OrdinalIgnoreCase))
        {
            var newId = Guid.NewGuid().ToString();
            var name = db.GetSetting("device.name") ?? "Cloned Device";
            var platform = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "windows" : "macos";
            var nowUtc = DateTimeOffset.UtcNow.ToString("O");

            db.SetSetting("device.id", newId);

            using var tx = db.Connection.BeginTransaction();

            // Insert new local device
            using (var ins = db.Connection.CreateCommand())
            {
                ins.CommandText = """
                    INSERT INTO devices (device_id, name, platform, is_local, first_seen_utc, state)
                    VALUES ($newId, $name, $platform, 1, $now, 'active');
                    """;
                ins.Parameters.AddWithValue("$newId", newId);
                ins.Parameters.AddWithValue("$name", name);
                ins.Parameters.AddWithValue("$platform", platform);
                ins.Parameters.AddWithValue("$now", nowUtc);
                ins.ExecuteNonQuery();
            }

            // Remap local apps to the new local device id
            using (var upApps = db.Connection.CreateCommand())
            {
                upApps.CommandText = "UPDATE apps SET device_id = $newId WHERE device_id = $oldId";
                upApps.Parameters.AddWithValue("$newId", newId);
                upApps.Parameters.AddWithValue("$oldId", currentLocalId);
                upApps.ExecuteNonQuery();
            }

            // Demote the old cloned device to remote (is_local = 0)
            using (var upOld = db.Connection.CreateCommand())
            {
                upOld.CommandText = "UPDATE devices SET is_local = 0 WHERE device_id = $oldId";
                upOld.Parameters.AddWithValue("$oldId", currentLocalId);
                upOld.ExecuteNonQuery();
            }

            tx.Commit();

            return $"Cloned device identity detected ({currentLocalId}). Regenerated new local device ID: {newId}.";
        }

        return "";
    }

    /// <summary>
    /// Merges unmerged tracked apps with matching display names across devices.
    /// Designates the local device's instance as canonical (or earliest created if none is local),
    /// merging remote instances under it. Returns the count of subordinate apps merged.
    /// </summary>
    public static int MergeMatchingCrossDeviceApps(Db db)
    {
        var localDeviceId = db.GetSetting("device.id");
        if (string.IsNullOrEmpty(localDeviceId))
        {
            using var findLocalCmd = db.Connection.CreateCommand();
            findLocalCmd.CommandText = "SELECT device_id FROM devices WHERE is_local = 1 LIMIT 1;";
            localDeviceId = findLocalCmd.ExecuteScalar() as string;
        }

        using var tx = db.Connection.BeginTransaction();
        var names = new List<string>();
        using (var cmd = db.Connection.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = """
                SELECT display_name FROM apps
                WHERE canonical_id IS NULL AND state = 'tracked'
                GROUP BY display_name
                HAVING COUNT(*) > 1;
                """;
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                names.Add(r.GetString(0));
            }
        }

        var totalMerged = 0;
        foreach (var name in names)
        {
            var apps = new List<(long Id, string? DeviceId, long AddedUtc)>();
            using (var cmd = db.Connection.CreateCommand())
            {
                cmd.Transaction = tx;
                cmd.CommandText = "SELECT id, device_id, added_utc FROM apps WHERE display_name = $n AND canonical_id IS NULL AND state = 'tracked' ORDER BY id ASC;";
                cmd.Parameters.AddWithValue("$n", name);
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    apps.Add((r.GetInt64(0), r.IsDBNull(1) ? null : r.GetString(1), r.GetInt64(2)));
                }
            }

            if (apps.Count <= 1) continue;

            // Prefer local device instance as canonical, else earliest added_utc
            var canonicalApp = apps.FirstOrDefault(a => !string.IsNullOrEmpty(localDeviceId) && string.Equals(a.DeviceId, localDeviceId, StringComparison.OrdinalIgnoreCase));
            if (canonicalApp == default)
            {
                canonicalApp = apps.OrderBy(a => a.AddedUtc).First();
            }

            foreach (var app in apps)
            {
                if (app.Id == canonicalApp.Id) continue;
                using var up = db.Connection.CreateCommand();
                up.Transaction = tx;
                up.CommandText = "UPDATE apps SET canonical_id = $c WHERE id = $id OR canonical_id = $id;";
                up.Parameters.AddWithValue("$c", canonicalApp.Id);
                up.Parameters.AddWithValue("$id", app.Id);
                up.ExecuteNonQuery();
                totalMerged++;
            }
        }

        tx.Commit();
        return totalMerged;
    }
}

