using System.IO.Compression;
using DocumentInbox;
using Npgsql;

static byte[] Fixture(string title)
{
    using var buffer = new MemoryStream();
    using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
    {
        using var writer = new StreamWriter(zip.CreateEntry("word/document.xml").Open());
        writer.Write($"""
            <w:document xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main">
              <w:body>
                <w:p><w:pPr><w:pStyle w:val="Heading1"/></w:pPr><w:r><w:t>{title}</w:t></w:r></w:p>
                <w:p><w:r><w:t>Two</w:t></w:r><w:r><w:t> runs</w:t></w:r></w:p>
              </w:body>
            </w:document>
            """);
    }
    return buffer.ToArray();
}

static void Check(bool condition, string name)
{
    if (!condition) throw new Exception(name);
    Console.WriteLine("PASS " + name);
}

var reader = new DocxReader();
var source = Fixture("Current");
var blocks = reader.Read(source);
Check(blocks.SequenceEqual(new[] { new Block("heading", "Current"), new Block("paragraph", "Two runs") }),
    "paragraph styles and split runs");
try { reader.Read([1, 2, 3]); throw new Exception("Accepted corrupt archive"); }
catch (InvalidDataException) { Console.WriteLine("PASS corrupt archive rejected"); }

await using var db = NpgsqlDataSource.Create(Environment.GetEnvironmentVariable("INBOX_DB")
    ?? throw new InvalidOperationException("Set INBOX_DB to a disposable PostgreSQL database."));
await using var schema = db.CreateCommand(Consumer.Schema);
await schema.ExecuteNonQueryAsync();
var worker = new Consumer(db, reader);
var item = new Delivery(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 2, source);
await using (var connection = await db.OpenConnectionAsync())
await using (var tx = await connection.BeginTransactionAsync())
{
    await using var hold = new NpgsqlCommand(Consumer.LockSql, connection, tx);
    hold.Parameters.Add(new NpgsqlParameter { Value = $"{item.Tenant:N}/{item.Document:N}" });
    Check(await hold.ExecuteScalarAsync() is true, "first connection takes lock");
    Check(await worker.HandleAsync(item) == Outcome.Busy, "second connection backs off");
    await tx.RollbackAsync();
}
Check(await worker.HandleAsync(item) == Outcome.Applied, "lock released on rollback");
var restarted = new Consumer(db, reader);
Check(await restarted.HandleAsync(item) == Outcome.Duplicate, "retry after lost acknowledgement");
try { await worker.HandleAsync(item with { Content = Fixture("Different") }); throw new Exception("Reused key"); }
catch (InvalidDataException) { Console.WriteLine("PASS conflicting event rejected"); }
Check(await worker.HandleAsync(item with { Tenant = Guid.NewGuid() }) == Outcome.Applied, "tenant isolation");
var old = item with { EventId = Guid.NewGuid(), Revision = 1, Content = Fixture("Old") };
Check(await worker.HandleAsync(old) == Outcome.Stale, "late revision");
Check(await worker.HandleAsync(old) == Outcome.Duplicate, "stale event receipt committed");
await using var verify = db.CreateCommand("""
    SELECT revision=2 AND blocks->0->>'Text'='Current' FROM document_projection
    WHERE tenant=$1 AND document_id=$2
    """);
verify.Parameters.Add(new NpgsqlParameter { Value = item.Tenant });
verify.Parameters.Add(new NpgsqlParameter { Value = item.Document });
Check(await verify.ExecuteScalarAsync() is true, "projection retains newer text");

// Inject a failure between receipt insertion and commit in this disposable database.
await using var constraint = db.CreateCommand("""
    ALTER TABLE document_projection ADD CONSTRAINT inbox_test_reject CHECK (revision <> 99) NOT VALID
    """);
await constraint.ExecuteNonQueryAsync();
var retry = item with { EventId = Guid.NewGuid(), Revision = 99 };
try
{
    await worker.HandleAsync(retry);
    throw new Exception("Expected projection failure");
}
catch (PostgresException e) when (e.SqlState == "23514") { }
finally
{
    await using var drop = db.CreateCommand("ALTER TABLE document_projection DROP CONSTRAINT inbox_test_reject");
    await drop.ExecuteNonQueryAsync();
}
Check(await worker.HandleAsync(retry) == Outcome.Applied, "failed projection rolled back receipt");
