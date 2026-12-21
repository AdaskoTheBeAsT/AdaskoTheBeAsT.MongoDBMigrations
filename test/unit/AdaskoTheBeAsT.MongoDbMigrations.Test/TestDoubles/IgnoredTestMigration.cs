using AdaskoTheBeAsT.MongoDbMigrations.Abstractions;
using Version = AdaskoTheBeAsT.MongoDbMigrations.Abstractions.Version;

namespace AdaskoTheBeAsT.MongoDbMigrations.Test.TestDoubles;

[IgnoreMigration]
public sealed class IgnoredTestMigration : IMigration
{
    public Version Version => new(9, 0, 0);

    public string Name => "Ignored Migration";

    public Task UpAsync(MigrationContext context) => Task.CompletedTask;

    public Task DownAsync(MigrationContext context) => Task.CompletedTask;
}
