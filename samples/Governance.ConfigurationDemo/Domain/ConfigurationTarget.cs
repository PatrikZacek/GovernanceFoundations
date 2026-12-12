using Governance.Abstractions;
using Governance.Abstractions.Contracts;
using Governance.Abstractions.Enums;
using Microsoft.Data.Sqlite;

namespace Governance.ConfigurationDemo.Domain;

public sealed class ConfigurationTarget(string databasePath, TimeProvider time)
{
    private readonly string connectionString = new SqliteConnectionStringBuilder
    {
        DataSource = Path.GetFullPath(databasePath),
        Pooling = false,
        ForeignKeys = true,
        DefaultTimeout = 10
    }.ToString();
    private readonly SemaphoreSlim writeGate = new(1, 1);
    private async Task<SqliteConnection> Open(CancellationToken ct)
    {
        var c = new SqliteConnection(connectionString);
        await c.OpenAsync(ct);
        return c;
    }

    private static SqliteCommand Command(SqliteConnection c, string sql, params (string, object)[] args)
    {
        var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        foreach (var (k, v) in args)
        {
            cmd.Parameters.AddWithValue(k, v);
        }

        return cmd;
    }

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(databasePath))!);
        await using var c = await Open(ct);
        await using var cmd = Command(c, """
        CREATE TABLE IF NOT EXISTS TargetSchemaVersions (Version INTEGER PRIMARY KEY);
        CREATE TABLE IF NOT EXISTS ConfigurationEntries (TenantId TEXT NOT NULL, Environment TEXT NOT NULL, Key TEXT NOT NULL, Value TEXT NOT NULL, Version INTEGER NOT NULL, PRIMARY KEY(TenantId,Environment,Key));
        CREATE TABLE IF NOT EXISTS OperationReceipts (TenantId TEXT NOT NULL, ExecutionKey TEXT NOT NULL, PayloadFingerprint TEXT NOT NULL, Environment TEXT NOT NULL, Key TEXT NOT NULL, PreviousVersion INTEGER NOT NULL, ResultVersion INTEGER NOT NULL, AppliedValue TEXT NOT NULL, AppliedAt TEXT NOT NULL, PRIMARY KEY(TenantId,ExecutionKey), FOREIGN KEY(TenantId,Environment,Key) REFERENCES ConfigurationEntries(TenantId,Environment,Key));
        INSERT OR IGNORE INTO TargetSchemaVersions VALUES (1);
        """);
        await cmd.ExecuteNonQueryAsync(ct);
        foreach (var tenant in new[]
        {
            "tenant-a",
            "tenant-b"
        }

        )
        {
            foreach (var environment in new[]
            {
                "development",
                "production"
            }

            )
            {
                foreach (var key in new[]
                {
                    "feature.new-search",
                    "limits.max-items"
                }

                )
                {
                    await using var seed = Command(
c,
"INSERT OR IGNORE INTO ConfigurationEntries VALUES ($t,$e,$k,$v,1)",
("$t", tenant),
("$e", environment),
("$k", key),
("$v", key == "feature.new-search" ? "false" : "10")
);
                    await seed.ExecuteNonQueryAsync(ct);
                }
            }
        }
    }

    public async Task<ConfigurationEntry?> ReadAsync(string tenant, string environment, string key, CancellationToken ct = default)
    {
        await using var c = await Open(ct);
        await using var cmd = Command(
c,
"SELECT Value,Version FROM ConfigurationEntries WHERE TenantId=$t AND Environment=$e AND Key=$k",
("$t", tenant),
("$e", environment),
("$k", key)
);
        await using var r = await cmd.ExecuteReaderAsync(ct);
        return await r.ReadAsync(ct) ? new(r.GetString(0), r.GetInt64(1)) : null;
    }

    private static async Task<OperationReceipt?> Receipt(SqliteConnection c, string tenant, string executionKey, SqliteTransaction? tx, CancellationToken ct)
    {
        await using var cmd = Command(
c,
"SELECT PayloadFingerprint,Environment,Key,PreviousVersion,ResultVersion,AppliedValue FROM OperationReceipts WHERE TenantId=$t AND ExecutionKey=$x",
("$t", tenant),
("$x", executionKey)
);
        cmd.Transaction = tx;
        await using var r = await cmd.ExecuteReaderAsync(ct);
        return await r.ReadAsync(ct) ? new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetInt64(3), r.GetInt64(4), r.GetString(5)) : null;
    }

    public async Task<OperationReceipt?> ReceiptAsync(string tenant, string key, CancellationToken ct = default)
    {
        await using var c = await Open(ct);
        return await Receipt(c, tenant, key, null, ct);
    }

    public async Task<ExecutionResult> ApplyAsync(ExecutionContext<UpdateConfigurationValue> context, CancellationToken ct)
    {
        await writeGate.WaitAsync(ct);
        try
        {
            await using var c = await Open(ct);
            await using var tx = c.BeginTransaction();
            var p = context.Payload;
            var previous = await Receipt(c, context.TenantId, context.ExecutionKey, tx, ct);
            if (previous is not null)
            {
                return previous.Fingerprint == context.PayloadFingerprint ? new(Effect.Applied, ConfigurationReasonCodes.ReceiptFound, context.ExecutionKey) : new(Effect.Unknown, ConfigurationReasonCodes.ReceiptIntegrityConflict);
            }

            await using var update = Command(
c,
"UPDATE ConfigurationEntries SET Value=$v,Version=Version+1 WHERE TenantId=$t AND Environment=$e AND Key=$k AND Version=$n",
("$v", p.NewValue),
("$t", context.TenantId),
("$e", p.Environment),
("$k", p.Key),
("$n", context.ExpectedVersion)
);
            update.Transaction = tx;
            if (await update.ExecuteNonQueryAsync(ct) != 1)
            {
                return new(Effect.NotApplied, RuntimeReasonCode.TargetVersionConflict);
            }

            await using var receipt = Command(
c,
"INSERT INTO OperationReceipts VALUES ($t,$x,$f,$e,$k,$p,$r,$v,$at)",
("$t", context.TenantId),
("$x", context.ExecutionKey),
("$f", context.PayloadFingerprint),
("$e", p.Environment),
("$k", p.Key),
("$p", context.ExpectedVersion),
("$r", context.ExpectedVersion + 1),
("$v", p.NewValue),
("$at", time.GetUtcNow().ToString("O"))
);
            receipt.Transaction = tx;
            await receipt.ExecuteNonQueryAsync(ct);
            await tx.CommitAsync(ct);
            return new(Effect.Applied, ConfigurationReasonCodes.Applied, context.ExecutionKey);
        }
        finally
        {
            writeGate.Release();
        }
    }

    public async Task ForceExternalChangeAsync(string environment, string key, string value, bool advance = true)
    {
        await using var c = await Open(default);
        await using var cmd = Command(
c,
"UPDATE ConfigurationEntries SET Value=$v,Version=Version+$a WHERE TenantId='tenant-a' AND Environment=$e AND Key=$k",
("$v", value),
("$a", advance ? 1 : 0),
("$e", environment),
("$k", key)
);
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<long> ReceiptCountAsync()
    {
        await using var c = await Open(default);
        await using var cmd = Command(c, "SELECT COUNT(*) FROM OperationReceipts");
        return (long)(await cmd.ExecuteScalarAsync())!;
    }
}
