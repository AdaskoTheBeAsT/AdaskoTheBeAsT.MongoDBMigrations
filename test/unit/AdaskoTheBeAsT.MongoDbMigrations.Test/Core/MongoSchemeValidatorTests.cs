using AdaskoTheBeAsT.MongoDbMigrations.Core;
using AwesomeAssertions;
using MongoDB.Driver;
using Moq;
using Xunit;

namespace AdaskoTheBeAsT.MongoDbMigrations.Test.Core;

public class MongoSchemeValidatorTests
{
    [Fact]
    public Task ValidateAsync_WithNullCollectionNames_ShouldThrowArgumentNullExceptionAsync()
    {
        var databaseMock = new Mock<IMongoDatabase>(MockBehavior.Strict);

        var act = () => MongoSchemeValidator.ValidateAsync(null!, databaseMock.Object, TestContext.Current.CancellationToken);

        return act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public Task ValidateAsync_WithNullDatabase_ShouldThrowArgumentNullExceptionAsync()
    {
        var collectionNames = new List<string>();

        var act = () => MongoSchemeValidator.ValidateAsync(collectionNames, null!, TestContext.Current.CancellationToken);

        return act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task ValidateAsync_WithEmptyCollectionNames_ShouldReturnEmptyResultAsync()
    {
        var databaseMock = new Mock<IMongoDatabase>(MockBehavior.Strict);
        var collectionNames = new List<string>();

        var result = await MongoSchemeValidator.ValidateAsync(collectionNames, databaseMock.Object, TestContext.Current.CancellationToken);

        result.Should().NotBeNull();
        result.ValidCollections.Should().BeEmpty();
        result.FailedCollections.Should().BeEmpty();
    }
}
