# Document inbox — Yousof

A worker receives revision 2, commits it, then crashes before acknowledging the queue.
When another worker receives the same event it returns Duplicate. If revision 1
arrives later, it records that event as Stale and keeps revision 2 visible.

## Run the integration checks

Use .NET 10 and a **dedicated disposable PostgreSQL database**. The checks create
two tables and temporarily change a constraint to simulate a failed write.
Do not point them at a shared or production database.

```bash
docker run --rm -d --name inbox-demo -p 127.0.0.1:55432:5432 -e POSTGRES_PASSWORD=disposable -e POSTGRES_DB=inbox postgres:16
# Wait until this reports accepting connections:
docker exec inbox-demo pg_isready -U postgres
export INBOX_DB='Host=localhost;Port=55432;Database=inbox;Username=postgres;Password=disposable'
dotnet run --project labs/DocumentInbox/Checks -c Release
docker stop inbox-demo
```

## Decision: keep receipt and projection in one database

- [Reader](DocxReader.cs): a local provider reads the main document part, Heading1–3
  and ordinary paragraphs. It joins runs, ignores tables and images, and rejects
  empty or oversized input. This is a DOCX subset for trusted fixtures, without OCR,
  PDF support or a dependency on a preview SDK. A different reader can implement
  the same interface. Parsing happens before locking, so replays still spend CPU.
- [Consumer](Consumer.cs): use an authenticated tenant and immutable event bytes.
  A transaction-scoped advisory lock coordinates cooperating workers for a document.
  A hash collision can cause extra contention. Busy means retry with backoff.
  The revision check lives in the SQL write; it also protects against an older
  update from a writer following the same conditional-write rule.
- A unique tenant/event receipt stores a fingerprint of document ID, revision and
  source bytes. Quarantine conflicting reuse. Different events with equal revisions
  use first-write-wins. Applied, Duplicate and Stale may be acknowledged; retry
  transient database failures. Retain receipts for the full redelivery window.
- [Checks](Checks/Program.cs): two connections demonstrate lock contention and
  release. A constraint failure proves whether both writes roll back together.

The lab begins at the consumer boundary. It does not host a broker or perform
remote side effects. A remote indexer would need its own idempotency key and
reconciliation strategy. Keep this lab in a separate database; removing it
requires no changes to the messaging API schema.
