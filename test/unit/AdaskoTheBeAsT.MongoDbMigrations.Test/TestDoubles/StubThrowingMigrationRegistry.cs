using AdaskoTheBeAsT.MongoDbMigrations.Abstractions;

namespace AdaskoTheBeAsT.MongoDbMigrations.Test.TestDoubles;

[GeneratedMigrationRegistry]
public static class StubThrowingMigrationRegistry
{
    public static IReadOnlyList<MigrationDescriptor> GetAllMigrations()
    {
        throw new InvalidOperationException("Registry failure");
    }
}
