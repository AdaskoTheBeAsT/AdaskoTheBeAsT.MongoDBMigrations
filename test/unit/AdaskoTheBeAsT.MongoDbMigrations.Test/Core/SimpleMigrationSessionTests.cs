using AdaskoTheBeAsT.MongoDbMigrations.Core;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.MongoDbMigrations.Test.Core;

public class SimpleMigrationSessionTests
{
    [Fact]
    public void BeginTransaction_ShouldReturnSimpleTransaction()
    {
        var session = new SimpleMigrationSession();

        using var transaction = session.BeginTransaction();

        transaction.Should().NotBeNull();
    }

    [Fact]
    public void SimpleTransaction_Session_ShouldBeNull()
    {
        var session = new SimpleMigrationSession();

        using var transaction = session.BeginTransaction();

        transaction.Session.Should().BeNull();
    }

    [Fact]
    public void SimpleTransaction_Commit_ShouldNotThrow()
    {
        var session = new SimpleMigrationSession();

        using var transaction = session.BeginTransaction();

#pragma warning disable MA0040 // Intentionally testing default CancellationToken parameter
        var act = () => transaction.Commit();
#pragma warning restore MA0040

        act.Should().NotThrow();
    }

    [Fact]
    public void SimpleTransaction_CommitWithCancellationToken_ShouldNotThrow()
    {
        var session = new SimpleMigrationSession();
        using var cts = new CancellationTokenSource();

        using var transaction = session.BeginTransaction();

        var act = () => transaction.Commit(cts.Token);

        act.Should().NotThrow();
    }

    [Fact]
    public void SimpleTransaction_Dispose_ShouldNotThrow()
    {
        var session = new SimpleMigrationSession();

        var transaction = session.BeginTransaction();

        var act = () => transaction.Dispose();

        act.Should().NotThrow();
    }

    [Fact]
    public void SimpleTransaction_MultipleDisposes_ShouldNotThrow()
    {
        var session = new SimpleMigrationSession();

#pragma warning disable IDE0063 // Explicit using block clarifies double-dispose scope and avoids IDISP017
#pragma warning disable S3966 // Intentional double dispose to verify idempotent Dispose behavior
        using (var transaction = session.BeginTransaction())
        {
#pragma warning disable IDISP016 // Don't use disposed instance
            transaction.Dispose();
#pragma warning restore IDISP016 // Don't use disposed instance
            transaction.Session.Should().BeNull();
        }
#pragma warning restore S3966
#pragma warning restore IDE0063
    }
}
