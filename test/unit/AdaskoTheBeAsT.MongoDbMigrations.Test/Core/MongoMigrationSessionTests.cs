using AdaskoTheBeAsT.MongoDbMigrations.Core;
using AwesomeAssertions;
using MongoDB.Driver;
using Moq;
using Xunit;

namespace AdaskoTheBeAsT.MongoDbMigrations.Test.Core;

public class MongoMigrationSessionTests
{
    [Fact]
    public void BeginTransaction_ShouldStartSessionAndTransaction()
    {
        var sessionHandleMock = new Mock<IClientSessionHandle>(MockBehavior.Strict);
        sessionHandleMock.Setup(s => s.StartTransaction(It.IsAny<TransactionOptions?>()));
        sessionHandleMock.Setup(s => s.Dispose());

        var clientMock = new Mock<IMongoClient>(MockBehavior.Strict);
        clientMock
            .Setup(c => c.StartSession(It.IsAny<ClientSessionOptions?>(), default))
            .Returns(sessionHandleMock.Object);

        var session = new MongoMigrationSession(clientMock.Object);

        using var transaction = session.BeginTransaction();

        transaction.Should().NotBeNull();
        transaction.Session.Should().BeSameAs(sessionHandleMock.Object);
        clientMock.Verify(c => c.StartSession(It.IsAny<ClientSessionOptions?>(), default), Times.Once);
        sessionHandleMock.Verify(s => s.StartTransaction(It.IsAny<TransactionOptions?>()), Times.Once);
    }

    [Fact]
    public void Commit_WithCancellationToken_ShouldCommitSessionTransaction()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var sessionHandleMock = new Mock<IClientSessionHandle>(MockBehavior.Strict);
        sessionHandleMock.Setup(s => s.StartTransaction(It.IsAny<TransactionOptions?>()));
        sessionHandleMock.Setup(s => s.CommitTransaction(cancellationToken));
        sessionHandleMock.Setup(s => s.Dispose());

        var clientMock = new Mock<IMongoClient>(MockBehavior.Strict);
        clientMock
            .Setup(c => c.StartSession(It.IsAny<ClientSessionOptions?>(), default))
            .Returns(sessionHandleMock.Object);

        var session = new MongoMigrationSession(clientMock.Object);

        using var transaction = session.BeginTransaction();
        transaction.Commit(cancellationToken);

        sessionHandleMock.Verify(s => s.CommitTransaction(cancellationToken), Times.Once);
    }

    [Fact]
    public void Commit_WithDefaultCancellationToken_ShouldCommitSessionTransaction()
    {
        var sessionHandleMock = new Mock<IClientSessionHandle>(MockBehavior.Strict);
        sessionHandleMock.Setup(s => s.StartTransaction(It.IsAny<TransactionOptions?>()));
        sessionHandleMock.Setup(s => s.CommitTransaction(default));
        sessionHandleMock.Setup(s => s.Dispose());

        var clientMock = new Mock<IMongoClient>(MockBehavior.Strict);
        clientMock
            .Setup(c => c.StartSession(It.IsAny<ClientSessionOptions?>(), default))
            .Returns(sessionHandleMock.Object);

        var session = new MongoMigrationSession(clientMock.Object);

        using var transaction = session.BeginTransaction();
#pragma warning disable MA0040, xUnit1051 // Intentionally testing default CancellationToken parameter
        transaction.Commit();
#pragma warning restore MA0040, xUnit1051

        sessionHandleMock.Verify(s => s.CommitTransaction(default), Times.Once);
    }

    [Fact]
    public void Dispose_ShouldDisposeSessionHandle()
    {
        var sessionHandleMock = new Mock<IClientSessionHandle>(MockBehavior.Strict);
        sessionHandleMock.Setup(s => s.StartTransaction(It.IsAny<TransactionOptions?>()));
        sessionHandleMock.Setup(s => s.Dispose());

        var clientMock = new Mock<IMongoClient>(MockBehavior.Strict);
        clientMock
            .Setup(c => c.StartSession(It.IsAny<ClientSessionOptions?>(), default))
            .Returns(sessionHandleMock.Object);

        var session = new MongoMigrationSession(clientMock.Object);

        using (var transaction = session.BeginTransaction())
        {
            transaction.Session.Should().BeSameAs(sessionHandleMock.Object);
        }

        sessionHandleMock.Verify(s => s.Dispose(), Times.Once);
    }
}
