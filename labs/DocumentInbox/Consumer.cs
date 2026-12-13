using System.Security.Cryptography;
using System.Text.Json;
using Npgsql;

namespace DocumentInbox;

public enum Outcome { Applied, Duplicate, Stale, Busy }
public sealed record Delivery(Guid Tenant, Guid EventId, Guid Document, long Revision, byte[] Content);

public sealed class Consumer(NpgsqlDataSource db, IDocumentReader reader)
{
    public const string Schema = """
        CREATE TABLE IF NOT EXISTS document_receipts (
            tenant uuid NOT NULL, event_id uuid NOT NULL, fingerprint bytea NOT NULL,
            PRIMARY KEY (tenant, event_id)
        );
        CREATE TABLE IF NOT EXISTS document_projection (
            tenant uuid NOT NULL, document_id uuid NOT NULL, revision bigint NOT NULL,
            blocks jsonb NOT NULL, PRIMARY KEY (tenant, document_id)
        );
        """;

    public const string LockSql = """
        SELECT pg_try_advisory_xact_lock(hashtextextended($1, 0))
        """;

    public async Task<Outcome> HandleAsync(Delivery item, CancellationToken ct = default)
    {
        if (item.Revision < 1 || item.Tenant == Guid.Empty ||
            item.EventId == Guid.Empty || item.Document == Guid.Empty)
            throw new ArgumentException("A positive revision and nonempty IDs are required.");

        // CPU work happens before we acquire a connection or a lock.
        var blocks = JsonSerializer.Serialize(reader.Read(item.Content));
        var fingerprint = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            item.Document, item.Revision, Digest = Convert.ToHexString(SHA256.HashData(item.Content))
        }));
        await using var connection = await db.OpenConnectionAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(System.Data.IsolationLevel.ReadCommitted, ct);
        NpgsqlCommand Command(string sql, params object[] values)
        {
            var command = new NpgsqlCommand(sql, connection, tx);
            foreach (var value in values)
                command.Parameters.Add(new NpgsqlParameter { Value = value });
            return command;
        }

        await using var acquire = Command(LockSql, $"{item.Tenant:N}/{item.Document:N}");
        if (await acquire.ExecuteScalarAsync(ct) is not true) return Outcome.Busy;

        await using var receipt = Command("""
            INSERT INTO document_receipts (tenant,event_id,fingerprint)
            VALUES ($1,$2,$3) ON CONFLICT DO NOTHING
            """, item.Tenant, item.EventId, fingerprint);
        if (await receipt.ExecuteNonQueryAsync(ct) == 0)
        {
            await using var check = Command("""
                SELECT fingerprint FROM document_receipts WHERE tenant=$1 AND event_id=$2
                """, item.Tenant, item.EventId);
            if (await check.ExecuteScalarAsync(ct) is not byte[] prior ||
                !prior.AsSpan().SequenceEqual(fingerprint))
                throw new InvalidDataException("Event ID reused with a different payload.");
            return Outcome.Duplicate;
        }

        // The conditional write is authoritative even if another writer ignores our lock.
        await using var write = Command("""
            INSERT INTO document_projection (tenant,document_id,revision,blocks)
            VALUES ($1,$2,$3,$4::jsonb)
            ON CONFLICT (tenant,document_id) DO UPDATE
            SET revision=excluded.revision, blocks=excluded.blocks
            WHERE document_projection.revision < excluded.revision
            """, item.Tenant, item.Document, item.Revision, blocks);
        var changed = await write.ExecuteNonQueryAsync(ct);
        await tx.CommitAsync(ct);
        return changed == 1 ? Outcome.Applied : Outcome.Stale;
    }
}
