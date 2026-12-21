using AdaskoTheBeAsT.MongoDbMigrations.Abstractions;
using AdaskoTheBeAsT.MongoDbMigrations.Core;
using AdaskoTheBeAsT.MongoDbMigrations.Core.Contracts;
using AdaskoTheBeAsT.MongoDbMigrations.Document;
using AdaskoTheBeAsT.MongoDbMigrations.Test.TestDoubles;
using AwesomeAssertions;
using MongoDB.Bson;
using MongoDB.Driver;
using Moq;
using Renci.SshNet;
using Xunit;
using Version = AdaskoTheBeAsT.MongoDbMigrations.Abstractions.Version;

namespace AdaskoTheBeAsT.MongoDbMigrations.Test;

public class MigrationEngineTests
{
    [Fact]
    public void Constructor_WithNullMongoClient_ShouldThrowArgumentNullException()
    {
        var (_, databaseMock, _) = MongoMockFactory.CreateDatabaseEnvironment();

        var act = () => new MigrationEngine(null!, databaseMock.Object, MongoEmulation.None, ownsClient: false);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Constructor_WithNullDatabase_ShouldThrowArgumentNullException()
    {
        var (clientMock, _, _) = MongoMockFactory.CreateDatabaseEnvironment();

        var act = () => new MigrationEngine(clientMock.Object, null!, MongoEmulation.None, ownsClient: false);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void UseAssembly_WithNull_ShouldThrowArgumentNullException()
    {
        var (clientMock, databaseMock, _) = MongoMockFactory.CreateDatabaseEnvironment();
        using var engine = new MigrationEngine(clientMock.Object, databaseMock.Object, MongoEmulation.None, ownsClient: false);

        var act = () => engine.UseAssembly(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void UseAssemblyOfType_WithNullType_ShouldThrowArgumentNullException()
    {
        var (clientMock, databaseMock, _) = MongoMockFactory.CreateDatabaseEnvironment();
        using var engine = new MigrationEngine(clientMock.Object, databaseMock.Object, MongoEmulation.None, ownsClient: false);

        var act = () => engine.UseAssemblyOfType(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void UseAssemblyOfType_WithValidTypeAndGeneric_ShouldReturnEngine()
    {
        var (clientMock, databaseMock, _) = MongoMockFactory.CreateDatabaseEnvironment();
        using var engine = new MigrationEngine(clientMock.Object, databaseMock.Object, MongoEmulation.None, ownsClient: false);

#pragma warning disable CA2263 // Intentionally testing the non-generic Type overload
        var runner1 = engine.UseAssemblyOfType(typeof(TestMigrationV1));
#pragma warning restore CA2263
        var runner2 = engine.UseAssemblyOfType<TestMigrationV1>();

        runner1.Should().BeSameAs(engine);
        runner2.Should().BeSameAs(engine);
    }

    [Fact]
    public void UseProgressHandler_WithNull_ShouldThrowArgumentNullException()
    {
        var (clientMock, databaseMock, _) = MongoMockFactory.CreateDatabaseEnvironment();
        using var engine = new MigrationEngine(clientMock.Object, databaseMock.Object, MongoEmulation.None, ownsClient: false);

        var act = () => engine.UseProgressHandler(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void UseCancellationToken_WithNonCancelableToken_ShouldThrowArgumentException()
    {
        var (clientMock, databaseMock, _) = MongoMockFactory.CreateDatabaseEnvironment();
        using var engine = new MigrationEngine(clientMock.Object, databaseMock.Object, MongoEmulation.None, ownsClient: false);

        var act = () => engine.UseCancellationToken(CancellationToken.None);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void UseCustomSpecificationCollectionName_WithNullOrEmpty_ShouldThrowArgumentNullException()
    {
        var (clientMock, databaseMock, _) = MongoMockFactory.CreateDatabaseEnvironment();
        using var engine = new MigrationEngine(clientMock.Object, databaseMock.Object, MongoEmulation.None, ownsClient: false);

        var actNull = () => engine.UseCustomSpecificationCollectionName(null!);
        var actEmpty = () => engine.UseCustomSpecificationCollectionName(string.Empty);

        actNull.Should().Throw<ArgumentNullException>();
        actEmpty.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void UseBeforeMigration_WithNull_ShouldThrowArgumentNullException()
    {
        var (clientMock, databaseMock, _) = MongoMockFactory.CreateDatabaseEnvironment();
        using var engine = new MigrationEngine(clientMock.Object, databaseMock.Object, MongoEmulation.None, ownsClient: false);

        var act = () => engine.UseBeforeMigration(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void UseAfterMigration_WithNull_ShouldThrowArgumentNullException()
    {
        var (clientMock, databaseMock, _) = MongoMockFactory.CreateDatabaseEnvironment();
        using var engine = new MigrationEngine(clientMock.Object, databaseMock.Object, MongoEmulation.None, ownsClient: false);

        var act = () => engine.UseAfterMigration(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public async Task RunAsync_WhenAlreadyAtTargetVersion_ShouldReturnImmediatelyWithoutRunningMigrationsAsync()
    {
        var (clientMock, databaseMock, collectionMock) = MongoMockFactory.CreateDatabaseEnvironment();
        var applied = new SpecificationItem
        {
            Name = "Migration V1",
            Ver = new Version(1, 0, 0),
            IsUp = true,
            ApplyingDateTime = DateTime.UtcNow,
        };
        collectionMock
            .Setup(c => c.FindSync(
                It.IsAny<FilterDefinition<SpecificationItem>>(),
                It.IsAny<FindOptions<SpecificationItem, SpecificationItem>?>(),
                It.IsAny<CancellationToken>()))
            .Returns(() => MongoMockFactory.CreateCursorMock(applied).Object);

        using var engine = new MigrationEngine(clientMock.Object, databaseMock.Object, MongoEmulation.None, ownsClient: false);
        engine.UseAssembly(new StubAssembly("TestAsm", [typeof(TestMigrationV1)]));

        var result = await engine.RunAsync(new Version(1, 0, 0), TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.CurrentVersion.Should().Be(new Version(1, 0, 0));
        result.InterimSteps.Should().BeEmpty();
        result.DatabaseName.Should().Be("testDb");
        result.ServerAddress.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task RunAsync_UpMigration_ShouldExecuteMigrationsAndInvokeAllHandlersAsync()
    {
        var (clientMock, databaseMock, collectionMock) = MongoMockFactory.CreateDatabaseEnvironment();
        var history = new List<SpecificationItem>();
        SetupInMemorySpecCollection(collectionMock, history);

        var beforeCalled = new List<string>();
        var afterCalled = new List<(string Name, bool Success)>();
        var progressCalled = new List<InterimMigrationResult>();
        var upCalled = new List<string>();

        TestMigrationV1.OnUpAsync.Value = _ =>
        {
            upCalled.Add("V1");
            return Task.CompletedTask;
        };
        TestMigrationV2.OnUpAsync.Value = _ =>
        {
            upCalled.Add("V2");
            return Task.CompletedTask;
        };

        try
        {
            using var engine = new MigrationEngine(clientMock.Object, databaseMock.Object, MongoEmulation.None, ownsClient: false);
            engine
                .UseAssembly(new StubAssembly("TestAsm", [typeof(TestMigrationV1), typeof(TestMigrationV2)]))
                .UseSchemeValidation(enabled: false)
                .UseCustomSpecificationCollectionName("custom_spec")
                .UseBeforeMigration(m => beforeCalled.Add(m.Name))
                .UseAfterMigration((m, success) => afterCalled.Add((m.Name, success)))
                .UseProgressHandler(p => progressCalled.Add(p));

            var result = await engine.RunAsync(TestContext.Current.CancellationToken);

            result.Success.Should().BeTrue();
            result.IsDryRun.Should().BeFalse();
            result.CurrentVersion.Should().Be(new Version(2, 0, 0));
            result.InterimSteps.Should().HaveCount(2);
            upCalled.Should().Equal("V1", "V2");
            beforeCalled.Should().Equal("Migration V1", "Migration V2");
            afterCalled.Should().Equal(("Migration V1", true), ("Migration V2", true));
            progressCalled.Should().HaveCount(2);
            databaseMock.Verify(d => d.GetCollection<SpecificationItem>("custom_spec", It.IsAny<MongoCollectionSettings?>()), Times.AtLeastOnce);
        }
        finally
        {
            TestMigrationV1.OnUpAsync.Value = null;
            TestMigrationV2.OnUpAsync.Value = null;
        }
    }

    [Fact]
    public async Task RunAsync_DownMigration_ShouldExecuteDownAsync()
    {
        var (clientMock, databaseMock, collectionMock) = MongoMockFactory.CreateDatabaseEnvironment();
        var history = new List<SpecificationItem>
        {
            new()
            {
                Name = "Migration V1",
                Ver = new Version(1, 0, 0),
                IsUp = true,
                ApplyingDateTime = DateTime.UtcNow.AddMinutes(-1),
            },
        };
        SetupInMemorySpecCollection(collectionMock, history);

        var downCalled = false;
        TestMigrationV1.OnDownAsync.Value = _ =>
        {
            downCalled = true;
            return Task.CompletedTask;
        };

        try
        {
            using var engine = new MigrationEngine(clientMock.Object, databaseMock.Object, MongoEmulation.None, ownsClient: false);
            engine.UseAssembly(new StubAssembly("TestAsm", [typeof(TestMigrationV1)]));

            var result = await engine.RunAsync(Version.Zero(), TestContext.Current.CancellationToken);

            result.Success.Should().BeTrue();
            downCalled.Should().BeTrue();
            result.InterimSteps.Should().ContainSingle();
        }
        finally
        {
            TestMigrationV1.OnDownAsync.Value = null;
        }
    }

    [Fact]
    public async Task RunAsync_WithTransaction_ShouldStartAndCommitSessionTransactionAsync()
    {
        var (clientMock, databaseMock, collectionMock) = MongoMockFactory.CreateDatabaseEnvironment();
        var history = new List<SpecificationItem>();
        SetupInMemorySpecCollection(collectionMock, history);

        var sessionHandleMock = new Mock<IClientSessionHandle>(MockBehavior.Strict);
        sessionHandleMock.Setup(s => s.StartTransaction(It.IsAny<TransactionOptions?>()));
        sessionHandleMock.Setup(s => s.CommitTransaction(It.IsAny<CancellationToken>()));
        sessionHandleMock.Setup(s => s.Dispose());

        clientMock
            .Setup(c => c.StartSession(It.IsAny<ClientSessionOptions?>(), default))
            .Returns(sessionHandleMock.Object);

        IClientSessionHandle? observedSession = null;
        TestMigrationV1.OnUpAsync.Value = ctx =>
        {
            observedSession = ctx.Session;
            return Task.CompletedTask;
        };

        try
        {
            using var engine = new MigrationEngine(clientMock.Object, databaseMock.Object, MongoEmulation.None, ownsClient: false);
            engine
                .UseTransaction()
                .UseAssembly(new StubAssembly("TestAsm", [typeof(TestMigrationV1)]));

            var result = await engine.RunAsync(new Version(1, 0, 0), TestContext.Current.CancellationToken);

            result.Success.Should().BeTrue();
            observedSession.Should().BeSameAs(sessionHandleMock.Object);
            sessionHandleMock.Verify(s => s.StartTransaction(It.IsAny<TransactionOptions?>()), Times.Once);
            sessionHandleMock.Verify(s => s.CommitTransaction(It.IsAny<CancellationToken>()), Times.Once);
            sessionHandleMock.Verify(s => s.Dispose(), Times.Once);
        }
        finally
        {
            TestMigrationV1.OnUpAsync.Value = null;
        }
    }

    [Fact]
    public async Task RunAsync_WithDryRun_ShouldNotInvokeMigrationOrInsertOrCommitAsync()
    {
        var (clientMock, databaseMock, collectionMock) = MongoMockFactory.CreateDatabaseEnvironment();
        var history = new List<SpecificationItem>();
        SetupInMemorySpecCollection(collectionMock, history);

        var upInvoked = false;
        TestMigrationV1.OnUpAsync.Value = _ =>
        {
            upInvoked = true;
            return Task.CompletedTask;
        };

        try
        {
            using var engine = new MigrationEngine(clientMock.Object, databaseMock.Object, MongoEmulation.None, ownsClient: false);
            engine
                .UseAssembly(new StubAssembly("TestAsm", [typeof(TestMigrationV1)]))
                .UseSchemeValidation(enabled: false)
                .UseDryRun(enabled: true);

            var result = await engine.RunAsync(new Version(1, 0, 0), TestContext.Current.CancellationToken);

            result.Success.Should().BeTrue();
            result.IsDryRun.Should().BeTrue();
            result.CurrentVersion.Should().Be(new Version(1, 0, 0));
            result.InterimSteps.Should().ContainSingle();
            upInvoked.Should().BeFalse();
            history.Should().BeEmpty();
        }
        finally
        {
            TestMigrationV1.OnUpAsync.Value = null;
        }
    }

    [Fact]
    public async Task RunAsync_WithConfiguredCancellationToken_WhenCancelled_ShouldThrowOperationCanceledExceptionAsync()
    {
        var (clientMock, databaseMock, collectionMock) = MongoMockFactory.CreateDatabaseEnvironment();
        SetupInMemorySpecCollection(collectionMock, []);

        using var cts = new CancellationTokenSource();
#if NET8_0_OR_GREATER
        await cts.CancelAsync();
#else
        cts.Cancel();
#endif

        using var engine = new MigrationEngine(clientMock.Object, databaseMock.Object, MongoEmulation.None, ownsClient: false);
        engine
            .UseAssembly(new StubAssembly("TestAsm", [typeof(TestMigrationV1)]))
            .UseSchemeValidation(enabled: false)
            .UseCancellationToken(cts.Token);

        var act = async () => await engine.RunAsync(new Version(1, 0, 0), TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task RunAsync_WhenMigrationThrows_ShouldInvokeAfterHandlerWithFalseAndWrapExceptionAsync()
    {
        var (clientMock, databaseMock, collectionMock) = MongoMockFactory.CreateDatabaseEnvironment();
        SetupInMemorySpecCollection(collectionMock, []);

        var afterStates = new List<bool>();
        var progressCount = 0;
        TestMigrationV1.OnUpAsync.Value = _ => throw new InvalidOperationException("Boom");

        try
        {
            using var engine = new MigrationEngine(clientMock.Object, databaseMock.Object, MongoEmulation.None, ownsClient: false);
            engine
                .UseAssembly(new StubAssembly("TestAsm", [typeof(TestMigrationV1)]))
                .UseSchemeValidation(enabled: false)
                .UseAfterMigration((_, success) => afterStates.Add(success))
                .UseProgressHandler(_ => progressCount++);

            var act = async () => await engine.RunAsync(new Version(1, 0, 0), TestContext.Current.CancellationToken);

            var exception = await act.Should().ThrowAsync<InvalidOperationException>()
                .WithMessage("Something went wrong during migration");
            exception.Which.InnerException.Should().BeOfType<InvalidOperationException>()
                .Which.Message.Should().Be("Boom");

            afterStates.Should().Equal(false);
            progressCount.Should().Be(1);
        }
        finally
        {
            TestMigrationV1.OnUpAsync.Value = null;
        }
    }

    [Fact]
    public async Task RunAsync_WithSchemaValidationEnabled_WhenAllCollectionsValid_ShouldSucceedAsync()
    {
        var (clientMock, databaseMock, collectionMock) = MongoMockFactory.CreateDatabaseEnvironment();
        var history = new List<SpecificationItem>();
        SetupInMemorySpecCollection(collectionMock, history);
        SetupBsonCollection(
            databaseMock,
            "users",
            new BsonDocument("name", "Alice"),
            new BsonDocument("name", "Bob"));

        using var engine = new MigrationEngine(clientMock.Object, databaseMock.Object, MongoEmulation.None, ownsClient: false);
        engine
            .UseAssembly(new StubAssembly("RegAsm", [typeof(StubGeneratedMigrationRegistry)]))
            .UseSchemeValidation(enabled: true);

        var result = await engine.RunAsync(new Version(1, 0, 0), TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        databaseMock.Verify(d => d.GetCollection<BsonDocument>("users", It.IsAny<MongoCollectionSettings?>()), Times.Once);
    }

    [Fact]
    public async Task RunAsync_WithSchemaValidationEnabled_WhenCollectionInvalid_ShouldThrowInvalidOperationExceptionAsync()
    {
        var (clientMock, databaseMock, collectionMock) = MongoMockFactory.CreateDatabaseEnvironment();
        SetupInMemorySpecCollection(collectionMock, []);
        SetupBsonCollection(
            databaseMock,
            "users",
            new BsonDocument("name", "Alice"),
            new BsonDocument("name", 42));

        using var engine = new MigrationEngine(clientMock.Object, databaseMock.Object, MongoEmulation.None, ownsClient: false);
        engine
            .UseAssembly(new StubAssembly("RegAsm", [typeof(StubGeneratedMigrationRegistry)]))
            .UseSchemeValidation(enabled: true);

        var act = async () => await engine.RunAsync(new Version(1, 0, 0), TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*users*");
    }

    [Fact]
    public async Task RunAsync_WithSchemaValidationEnabled_WhenNoCollectionsFound_ShouldSkipValidationAsync()
    {
        var (clientMock, databaseMock, collectionMock) = MongoMockFactory.CreateDatabaseEnvironment();
        var history = new List<SpecificationItem>();
        SetupInMemorySpecCollection(collectionMock, history);

        using var engine = new MigrationEngine(clientMock.Object, databaseMock.Object, MongoEmulation.None, ownsClient: false);
        engine
            .UseAssembly(new StubAssembly("NoRegAsm", [typeof(TestMigrationV1)]))
            .UseSchemeValidation(enabled: true);

        var result = await engine.RunAsync(new Version(1, 0, 0), TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
    }

    [Fact]
    public async Task RollbackAsync_WhenStepsBackLessThanOne_ShouldThrowArgumentOutOfRangeExceptionAsync()
    {
        var (clientMock, databaseMock, _) = MongoMockFactory.CreateDatabaseEnvironment();
        using var engine = new MigrationEngine(clientMock.Object, databaseMock.Object, MongoEmulation.None, ownsClient: false);

        var act = async () => await engine.RollbackAsync(0, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task RollbackAsync_WhenStepsBackLessThanAppliedCount_ShouldRollbackToTargetVersionAsync()
    {
        var (clientMock, databaseMock, collectionMock) = MongoMockFactory.CreateDatabaseEnvironment();
        var history = new List<SpecificationItem>
        {
            new()
            {
                Name = "Migration V1",
                Ver = new Version(1, 0, 0),
                IsUp = true,
                ApplyingDateTime = DateTime.UtcNow.AddMinutes(-2),
            },
            new()
            {
                Name = "Migration V2",
                Ver = new Version(2, 0, 0),
                IsUp = true,
                ApplyingDateTime = DateTime.UtcNow.AddMinutes(-1),
            },
        };
        SetupInMemorySpecCollection(collectionMock, history);

        using var engine = new MigrationEngine(clientMock.Object, databaseMock.Object, MongoEmulation.None, ownsClient: false);
        engine.UseAssembly(new StubAssembly("TestAsm", [typeof(TestMigrationV1), typeof(TestMigrationV2)]));

        var result = await engine.RollbackAsync(1, TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.InterimSteps.Should().ContainSingle()
            .Which.TargetVersion.Should().Be(new Version(2, 0, 0));
    }

    [Fact]
    public async Task RollbackAsync_WhenStepsBackCoversAllAppliedMigrations_ShouldRollbackToZeroAsync()
    {
        var (clientMock, databaseMock, collectionMock) = MongoMockFactory.CreateDatabaseEnvironment();
        var history = new List<SpecificationItem>
        {
            new()
            {
                Name = "Migration V1",
                Ver = new Version(1, 0, 0),
                IsUp = true,
                ApplyingDateTime = DateTime.UtcNow.AddMinutes(-2),
            },
            new()
            {
                Name = "Migration V2",
                Ver = new Version(2, 0, 0),
                IsUp = true,
                ApplyingDateTime = DateTime.UtcNow.AddMinutes(-1),
            },
        };
        SetupInMemorySpecCollection(collectionMock, history);

        using var engine = new MigrationEngine(clientMock.Object, databaseMock.Object, MongoEmulation.None, ownsClient: false);
        engine.UseAssembly(new StubAssembly("TestAsm", [typeof(TestMigrationV1), typeof(TestMigrationV2)]));

        var result = await engine.RollbackAsync(2, TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.InterimSteps.Should().HaveCount(2);
    }

    [Fact]
    public void Dispose_WhenOwnsClient_ShouldDisposeClientOnce()
    {
        var (clientMock, databaseMock, _) = MongoMockFactory.CreateDatabaseEnvironment();
        clientMock.Setup(c => c.Dispose());

#pragma warning disable IDE0063 // Explicit using block clarifies double-dispose scope and avoids IDISP017
#pragma warning disable S3966 // Intentional double dispose to verify idempotent Dispose behavior
        using (var engine = new MigrationEngine(clientMock.Object, databaseMock.Object, MongoEmulation.None, ownsClient: true))
        {
#pragma warning disable IDISP016 // Don't use disposed instance
            engine.Dispose();
#pragma warning restore IDISP016
        }
#pragma warning restore S3966
#pragma warning restore IDE0063

        clientMock.Verify(c => c.Dispose(), Times.Once);
    }

    [Fact]
    public void Dispose_WhenDoesNotOwnClient_ShouldNotDisposeClient()
    {
        var (clientMock, databaseMock, _) = MongoMockFactory.CreateDatabaseEnvironment();

        using (var engine = new MigrationEngine(clientMock.Object, databaseMock.Object, MongoEmulation.None, ownsClient: false))
        {
            engine.Should().NotBeNull();
        }

        clientMock.Verify(c => c.Dispose(), Times.Never);
    }

    [Fact]
    public void Dispose_WithConnectedSshClient_ShouldDisposeSshClientAndForwardedPort()
    {
        var (clientMock, databaseMock, _) = MongoMockFactory.CreateDatabaseEnvironment();
        using var forwardedPort = new ForwardedPortLocal("127.0.0.1", 27018, "remoteHost", 27017);
        using var sshClient = new TestSshClient(isConnected: true);
        var sshConfig = new SshConfig(sshClient, forwardedPort, 27018, "127.0.0.1");

        using (var engine = new MigrationEngine(clientMock.Object, databaseMock.Object, MongoEmulation.None, ownsClient: false, sshConfig))
        {
            engine.Should().NotBeNull();
        }

        sshClient.DisposeCalled.Should().BeTrue();
    }

    [Fact]
    public void Dispose_WithDisconnectedSshClient_ShouldNotDisposeSshClient()
    {
        var (clientMock, databaseMock, _) = MongoMockFactory.CreateDatabaseEnvironment();
        using var forwardedPort = new ForwardedPortLocal("127.0.0.1", 27018, "remoteHost", 27017);
        using var sshClient = new TestSshClient(isConnected: false);
        var sshConfig = new SshConfig(sshClient, forwardedPort, 27018, "127.0.0.1");

        using (var engine = new MigrationEngine(clientMock.Object, databaseMock.Object, MongoEmulation.None, ownsClient: false, sshConfig))
        {
            engine.Should().NotBeNull();
        }

        sshClient.DisposeCalled.Should().BeFalse();
    }

    private static void SetupBsonCollection(
        Mock<IMongoDatabase> databaseMock,
        string collectionName,
        params BsonDocument[] documents)
    {
        var bsonCollectionMock = new Mock<IMongoCollection<BsonDocument>>(MockBehavior.Strict);
        bsonCollectionMock
            .Setup(c => c.CountDocumentsAsync(
                It.IsAny<FilterDefinition<BsonDocument>>(),
                It.IsAny<CountOptions?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(documents.Length);
        bsonCollectionMock
            .Setup(c => c.FindAsync(
                It.IsAny<FilterDefinition<BsonDocument>>(),
                It.IsAny<FindOptions<BsonDocument, BsonDocument>?>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => MongoMockFactory.CreateCursorMock(documents).Object);

        databaseMock
            .Setup(d => d.GetCollection<BsonDocument>(collectionName, It.IsAny<MongoCollectionSettings?>()))
            .Returns(bsonCollectionMock.Object);
    }

    private static void SetupInMemorySpecCollection(
        Mock<IMongoCollection<SpecificationItem>> collectionMock,
        List<SpecificationItem> history)
    {
        collectionMock
            .Setup(c => c.FindSync(
                It.IsAny<FilterDefinition<SpecificationItem>>(),
                It.IsAny<FindOptions<SpecificationItem, SpecificationItem>?>(),
                It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                var latest = history.Count > 0 ? history[history.Count - 1] : null;
                return latest != null
                    ? MongoMockFactory.CreateCursorMock(latest).Object
                    : MongoMockFactory.CreateCursorMock<SpecificationItem>().Object;
            });

        collectionMock
            .Setup(c => c.InsertOne(
                It.IsAny<SpecificationItem>(),
                It.IsAny<InsertOneOptions?>(),
                default))
            .Callback<SpecificationItem, InsertOneOptions?, CancellationToken>((item, _, _) => history.Add(item));

        collectionMock
            .Setup(c => c.InsertOne(
                It.IsAny<IClientSessionHandle>(),
                It.IsAny<SpecificationItem>(),
                It.IsAny<InsertOneOptions?>(),
                default))
            .Callback<IClientSessionHandle, SpecificationItem, InsertOneOptions?, CancellationToken>((_, item, _, _) => history.Add(item));
    }
}
