using AdaskoTheBeAsT.MongoDbMigrations.Document;
using MongoDB.Driver;
using Moq;

namespace AdaskoTheBeAsT.MongoDbMigrations.Test.TestDoubles;

internal static class MongoMockFactory
{
    public static Mock<IAsyncCursor<T>> CreateCursorMock<T>(params T[] items)
    {
        var cursorMock = new Mock<IAsyncCursor<T>>(MockBehavior.Strict);
        var moved = false;
        cursorMock
            .Setup(c => c.MoveNext(It.IsAny<CancellationToken>()))
            .Returns(() =>
            {
                if (moved)
                {
                    return false;
                }

                moved = true;
                return items.Length > 0;
            });
        cursorMock
            .Setup(c => c.MoveNextAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                if (moved)
                {
                    return false;
                }

                moved = true;
                return items.Length > 0;
            });
        cursorMock
            .Setup(c => c.Current)
            .Returns(items);
        cursorMock
            .Setup(c => c.Dispose());

        return cursorMock;
    }

    public static (Mock<IMongoClient> ClientMock, Mock<IMongoDatabase> DatabaseMock, Mock<IMongoCollection<SpecificationItem>> CollectionMock) CreateDatabaseEnvironment(
        string databaseName = "testDb",
        string specCollectionName = "_migrations",
        bool specCollectionExists = true)
    {
        var settings = new MongoClientSettings
        {
            Server = new MongoServerAddress("localhost", 27017),
        };

        var clientMock = new Mock<IMongoClient>(MockBehavior.Strict);
        clientMock.Setup(c => c.Settings).Returns(settings);

        var collectionMock = new Mock<IMongoCollection<SpecificationItem>>(MockBehavior.Strict);

        var databaseMock = new Mock<IMongoDatabase>(MockBehavior.Strict);
        databaseMock.Setup(d => d.Client).Returns(clientMock.Object);
        databaseMock.Setup(d => d.DatabaseNamespace).Returns(new DatabaseNamespace(databaseName));
        databaseMock
            .Setup(d => d.ListCollectionNames(
                It.IsAny<ListCollectionNamesOptions?>(),
                It.IsAny<CancellationToken>()))
            .Returns(() => CreateCursorMock(specCollectionExists ? [specCollectionName] : Array.Empty<string>()).Object);

        if (!specCollectionExists)
        {
            databaseMock
                .Setup(d => d.CreateCollection(
                    specCollectionName,
                    It.IsAny<CreateCollectionOptions?>(),
                    It.IsAny<CancellationToken>()));
        }

        databaseMock
            .Setup(d => d.GetCollection<SpecificationItem>(
                It.IsAny<string>(),
                It.IsAny<MongoCollectionSettings?>()))
            .Returns(collectionMock.Object);

        clientMock
            .Setup(c => c.GetDatabase(databaseName, It.IsAny<MongoDatabaseSettings?>()))
            .Returns(databaseMock.Object);

        return (clientMock, databaseMock, collectionMock);
    }
}
