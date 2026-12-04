using ClaimStatusTracker.Api.Data;
using ClaimStatusTracker.Api.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace ClaimStatusTracker.Tests;

// A fresh, empty-but-seeded SQLite database for ONE test.
//
// Why a real SQLite database instead of EF Core's "InMemory" provider?
// The InMemory provider is not a relational database: it ignores unique indexes and does not
// check concurrency tokens, which are exactly the two things we need to prove. SQLite in memory
// is the same engine production uses, so these tests behave like the real app.
//
// "DataSource=:memory:" creates a database that lives only as long as the connection is open.
// We open the connection ourselves and keep it open, so every DbContext in the test sees the
// same data. Two DbContexts on one connection are how we imitate "two adjusters" in a test.
public sealed class TestDatabase : IDisposable
{
    private readonly SqliteConnection _connection;

    public TestDatabase()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        // EnsureCreated builds the tables from the model, including the HasData seed rows
        // (CLM-1001, CLM-1002, CLM-1003). Production uses Migrate(); the schema is the same.
        using var db = CreateContext();
        db.Database.EnsureCreated();
    }

    public AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);

    public ClaimService CreateClaimService() => new(CreateContext());

    public void Dispose() => _connection.Dispose();
}

// A stand-in for the messaging vendor. Tests queue up the answers they want
// (accepted, 503-style retryable, rejected) and afterwards inspect what was "sent".
public class FakeVendorClient : IMessagingVendorClient
{
    private readonly Queue<VendorSendResult> _results = new();

    public List<VendorMessage> Sent { get; } = new();

    public FakeVendorClient Returns(VendorSendResult result)
    {
        _results.Enqueue(result);
        return this;
    }

    public Task<VendorSendResult> SendAsync(VendorMessage message, CancellationToken ct)
    {
        Sent.Add(message);
        var result = _results.Count > 0 ? _results.Dequeue() : VendorSendResult.Accepted("msg-default");
        return Task.FromResult(result);
    }
}
