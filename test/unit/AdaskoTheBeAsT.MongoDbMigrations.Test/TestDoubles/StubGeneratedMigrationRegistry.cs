using AdaskoTheBeAsT.MongoDbMigrations.Abstractions;
using Version = AdaskoTheBeAsT.MongoDbMigrations.Abstractions.Version;

namespace AdaskoTheBeAsT.MongoDbMigrations.Test.TestDoubles;

[GeneratedMigrationRegistry]
public static class StubGeneratedMigrationRegistry
{
    private static readonly MigrationDescriptor[] Migrations =
    [
        new(
            typeof(TestMigrationV1),
            new Version(1, 0, 0),
            "Migration V1",
            ["users", "Users"],
            ["users_old"]),
        new(
            typeof(TestMigrationV2),
            new Version(2, 0, 0),
            "Migration V2",
            ["orders"],
            ["orders", "audit"]),
    ];

    public static IReadOnlyList<MigrationDescriptor> GetAllMigrations() => Migrations;
}
