using AdaskoTheBeAsT.MongoDbMigrations.Abstractions;
using Version = AdaskoTheBeAsT.MongoDbMigrations.Abstractions.Version;

namespace AdaskoTheBeAsT.MongoDbMigrations.Test.TestDoubles;

public sealed class TestMigrationV1 : IMigration
{
    public static AsyncLocal<Func<MigrationContext, Task>?> OnUpAsync { get; } = new();

    public static AsyncLocal<Func<MigrationContext, Task>?> OnDownAsync { get; } = new();

    public Version Version => new(1, 0, 0);

    public string Name => "Migration V1";

    public Task UpAsync(MigrationContext context)
    {
        var handler = OnUpAsync.Value;
        return handler != null ? handler(context) : Task.CompletedTask;
    }

    public Task DownAsync(MigrationContext context)
    {
        var handler = OnDownAsync.Value;
        return handler != null ? handler(context) : Task.CompletedTask;
    }
}
