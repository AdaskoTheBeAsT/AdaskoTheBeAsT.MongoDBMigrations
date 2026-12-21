using AdaskoTheBeAsT.MongoDbMigrations.Abstractions;
using Version = AdaskoTheBeAsT.MongoDbMigrations.Abstractions.Version;

namespace AdaskoTheBeAsT.MongoDbMigrations.Test.TestDoubles;

public abstract class AbstractTestMigration : IMigration
{
    public abstract Version Version { get; }

    public abstract string Name { get; }

    public abstract Task UpAsync(MigrationContext context);

    public abstract Task DownAsync(MigrationContext context);
}
