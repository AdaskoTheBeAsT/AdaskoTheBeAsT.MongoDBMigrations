using AdaskoTheBeAsT.MongoDbMigrations.Core;
using AdaskoTheBeAsT.MongoDbMigrations.Document;
using AdaskoTheBeAsT.MongoDbMigrations.Test.TestDoubles;
using AwesomeAssertions;
using MongoDB.Bson;
using MongoDB.Driver;
using Moq;
using Xunit;
using Version = AdaskoTheBeAsT.MongoDbMigrations.Abstractions.Version;

namespace AdaskoTheBeAsT.MongoDbMigrations.Test.Core;

public class DatabaseManagerTests
{
    [Fact]
    public void Constructor_WithNullDatabase_ShouldThrowTypeInitializationException()
    {
        var act = () => new DatabaseManager(null!, MongoEmulation.None);

        act.Should().Throw<TypeInitializationException>();
    }

    [Fact]
    public void Constructor_WhenSpecCollectionDoesNotExist_ShouldCreateCollection()
    {
        var (_, databaseMock, _) = MongoMockFactory.CreateDatabaseEnvironment(specCollectionExists: false);

        var manager = new DatabaseManager(databaseMock.Object, MongoEmulation.None);

        manager.SpecCollectionName.Should().Be("_migrations");
        databaseMock.Verify(
            d => d.CreateCollection("_migrations", It.IsAny<CreateCollectionOptions?>(), default),
            Times.Once);
    }

    [Fact]
    public void Constructor_WhenSpecCollectionAlreadyExists_ShouldNotCreateCollection()
    {
        var (_, databaseMock, _) = MongoMockFactory.CreateDatabaseEnvironment(specCollectionExists: true);

        var manager = new DatabaseManager(databaseMock.Object, MongoEmulation.None);

        manager.SpecCollectionName.Should().Be("_migrations");
        databaseMock.Verify(
            d => d.CreateCollection(
                It.IsAny<string>(),
                It.IsAny<CreateCollectionOptions?>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public void Constructor_WithAzureCosmosAndInitialRun_ShouldCreateAscendingIndex()
    {
        var (_, databaseMock, collectionMock) = MongoMockFactory.CreateDatabaseEnvironment(specCollectionExists: false);
        var indexManagerMock = new Mock<IMongoIndexManager<SpecificationItem>>(MockBehavior.Strict);
        indexManagerMock
            .Setup(i => i.CreateOne(
                It.IsAny<CreateIndexModel<SpecificationItem>>(),
                It.IsAny<CreateOneIndexOptions?>(),
                default))
            .Returns("d_1");
        collectionMock.Setup(c => c.Indexes).Returns(indexManagerMock.Object);

        _ = new DatabaseManager(databaseMock.Object, MongoEmulation.AzureCosmos);

        indexManagerMock.Verify(
            i => i.CreateOne(
                It.IsAny<CreateIndexModel<SpecificationItem>>(),
                It.IsAny<CreateOneIndexOptions?>(),
                default),
            Times.Once);
    }

    [Fact]
    public void Constructor_WithAzureCosmosAndExistingCollectionWithIndex_ShouldSucceed()
    {
        var (_, databaseMock, collectionMock) = MongoMockFactory.CreateDatabaseEnvironment(specCollectionExists: true);
        var indexManagerMock = new Mock<IMongoIndexManager<SpecificationItem>>(MockBehavior.Strict);
        indexManagerMock
            .Setup(i => i.List(default))
            .Returns(MongoMockFactory.CreateCursorMock(new BsonDocument("name", "applied_1")).Object);
        collectionMock.Setup(c => c.Indexes).Returns(indexManagerMock.Object);

        var act = () => new DatabaseManager(databaseMock.Object, MongoEmulation.AzureCosmos);

        act.Should().NotThrow();
    }

    [Fact]
    public void Constructor_WithAzureCosmosAndExistingCollectionWithoutIndex_ShouldThrowInvalidOperationException()
    {
        var (_, databaseMock, collectionMock) = MongoMockFactory.CreateDatabaseEnvironment(specCollectionExists: true);
        var indexManagerMock = new Mock<IMongoIndexManager<SpecificationItem>>(MockBehavior.Strict);
        indexManagerMock
            .Setup(i => i.List(default))
            .Returns(MongoMockFactory.CreateCursorMock(new BsonDocument("name", "_id_")).Object);
        collectionMock.Setup(c => c.Indexes).Returns(indexManagerMock.Object);

        var act = () => new DatabaseManager(databaseMock.Object, MongoEmulation.AzureCosmos);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*'applied'*'_migrations'*");
    }

    [Fact]
    public void SpecCollectionName_SetValidAndEmptyValues_ShouldUpdateOnlyForNonEmpty()
    {
        var (_, databaseMock, _) = MongoMockFactory.CreateDatabaseEnvironment(specCollectionExists: true);
        var manager = new DatabaseManager(databaseMock.Object, MongoEmulation.None);

        manager.SpecCollectionName.Should().Be("_migrations");

        manager.SpecCollectionName = "custom_migrations";
        manager.SpecCollectionName.Should().Be("custom_migrations");

        manager.SpecCollectionName = string.Empty;
        manager.SpecCollectionName.Should().Be("custom_migrations");

        manager.SpecCollectionName = null!;
        manager.SpecCollectionName.Should().Be("custom_migrations");
    }

    [Fact]
    public void GetVersion_WhenNoAppliedMigrations_ShouldReturnZero()
    {
        var (_, databaseMock, collectionMock) = MongoMockFactory.CreateDatabaseEnvironment(specCollectionExists: true);
        collectionMock
            .Setup(c => c.FindSync(
                It.IsAny<FilterDefinition<SpecificationItem>>(),
                It.IsAny<FindOptions<SpecificationItem, SpecificationItem>?>(),
                It.IsAny<CancellationToken>()))
            .Returns(() => MongoMockFactory.CreateCursorMock<SpecificationItem>().Object);

        var manager = new DatabaseManager(databaseMock.Object, MongoEmulation.None);

        var version = manager.GetVersion();

        version.Should().Be(Version.Zero());
    }

    [Fact]
    public void GetVersion_WhenLastMigrationIsUp_ShouldReturnLastMigrationVersion()
    {
        var (_, databaseMock, collectionMock) = MongoMockFactory.CreateDatabaseEnvironment(specCollectionExists: true);
        var lastItem = new SpecificationItem
        {
            Name = "Migration V2",
            Ver = new Version(2, 0, 0),
            IsUp = true,
            ApplyingDateTime = DateTime.UtcNow,
        };
        collectionMock
            .Setup(c => c.FindSync(
                It.IsAny<FilterDefinition<SpecificationItem>>(),
                It.IsAny<FindOptions<SpecificationItem, SpecificationItem>?>(),
                It.IsAny<CancellationToken>()))
            .Returns(() => MongoMockFactory.CreateCursorMock(lastItem).Object);

        var manager = new DatabaseManager(databaseMock.Object, MongoEmulation.None);

        var version = manager.GetVersion();

        version.Should().Be(new Version(2, 0, 0));
    }

    [Fact]
    public void GetVersion_WhenLastMigrationIsDownAndPreviousUpExists_ShouldReturnPreviousUpVersion()
    {
        var (_, databaseMock, collectionMock) = MongoMockFactory.CreateDatabaseEnvironment(specCollectionExists: true);
        var downItem = new SpecificationItem
        {
            Name = "Migration V2",
            Ver = new Version(2, 0, 0),
            IsUp = false,
            ApplyingDateTime = DateTime.UtcNow,
        };
        var previousUpItem = new SpecificationItem
        {
            Name = "Migration V1",
            Ver = new Version(1, 0, 0),
            IsUp = true,
            ApplyingDateTime = DateTime.UtcNow.AddMinutes(-1),
        };
        var callCount = 0;
        collectionMock
            .Setup(c => c.FindSync(
                It.IsAny<FilterDefinition<SpecificationItem>>(),
                It.IsAny<FindOptions<SpecificationItem, SpecificationItem>?>(),
                It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                callCount++;
                return callCount == 1
                    ? MongoMockFactory.CreateCursorMock(downItem).Object
                    : MongoMockFactory.CreateCursorMock(previousUpItem).Object;
            });

        var manager = new DatabaseManager(databaseMock.Object, MongoEmulation.None);

        var version = manager.GetVersion();

        version.Should().Be(new Version(1, 0, 0));
    }

    [Fact]
    public void GetVersion_WhenLastMigrationIsDownAndNoPreviousUpExists_ShouldReturnZero()
    {
        var (_, databaseMock, collectionMock) = MongoMockFactory.CreateDatabaseEnvironment(specCollectionExists: true);
        var downItem = new SpecificationItem
        {
            Name = "Migration V1",
            Ver = new Version(1, 0, 0),
            IsUp = false,
            ApplyingDateTime = DateTime.UtcNow,
        };
        var callCount = 0;
        collectionMock
            .Setup(c => c.FindSync(
                It.IsAny<FilterDefinition<SpecificationItem>>(),
                It.IsAny<FindOptions<SpecificationItem, SpecificationItem>?>(),
                It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                callCount++;
                return callCount == 1
                    ? MongoMockFactory.CreateCursorMock(downItem).Object
                    : MongoMockFactory.CreateCursorMock<SpecificationItem>().Object;
            });

        var manager = new DatabaseManager(databaseMock.Object, MongoEmulation.None);

        var version = manager.GetVersion();

        version.Should().Be(Version.Zero());
    }

    [Fact]
    public void SaveMigration_WithoutTransaction_ShouldInsertDirectly()
    {
        var (_, databaseMock, collectionMock) = MongoMockFactory.CreateDatabaseEnvironment(specCollectionExists: true);
        SpecificationItem? inserted = null;
        collectionMock
            .Setup(c => c.InsertOne(
                It.IsAny<SpecificationItem>(),
                It.IsAny<InsertOneOptions?>(),
                default))
            .Callback<SpecificationItem, InsertOneOptions?, CancellationToken>((item, _, _) => inserted = item);

        var manager = new DatabaseManager(databaseMock.Object, MongoEmulation.None);
        var migration = new TestMigrationV1();

        var result = manager.SaveMigration(migration, isUp: true, transaction: null);

        result.Name.Should().Be("Migration V1");
        result.Ver.Should().Be(new Version(1, 0, 0));
        result.IsUp.Should().BeTrue();
        inserted.Should().BeSameAs(result);
        collectionMock.Verify(c => c.InsertOne(result, It.IsAny<InsertOneOptions?>(), default), Times.Once);
    }

    [Fact]
    public void SaveMigration_WithTransaction_ShouldInsertUsingSession()
    {
        var (_, databaseMock, collectionMock) = MongoMockFactory.CreateDatabaseEnvironment(specCollectionExists: true);
        var sessionMock = new Mock<IClientSessionHandle>(MockBehavior.Strict);
        SpecificationItem? inserted = null;
        collectionMock
            .Setup(c => c.InsertOne(
                sessionMock.Object,
                It.IsAny<SpecificationItem>(),
                It.IsAny<InsertOneOptions?>(),
                default))
            .Callback<IClientSessionHandle, SpecificationItem, InsertOneOptions?, CancellationToken>((_, item, _, _) => inserted = item);

        var manager = new DatabaseManager(databaseMock.Object, MongoEmulation.None);
        var migration = new TestMigrationV2();

        var result = manager.SaveMigration(migration, isUp: false, sessionMock.Object);

        result.Name.Should().Be("Migration V2");
        result.Ver.Should().Be(new Version(2, 0, 0));
        result.IsUp.Should().BeFalse();
        inserted.Should().BeSameAs(result);
        collectionMock.Verify(c => c.InsertOne(sessionMock.Object, result, It.IsAny<InsertOneOptions?>(), default), Times.Once);
    }
}
