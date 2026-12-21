using System.Collections.Generic;

namespace AdaskoTheBeAsT.MongoDbMigrations.SourceGenerators;

/// <summary>
/// Holds information about a discovered migration.
/// </summary>
internal sealed class MigrationInfo(
    string fullTypeName,
    VersionInfo version,
    string name,
    IReadOnlyList<string> upCollections,
    IReadOnlyList<string> downCollections)
{
    public string FullTypeName { get; } = fullTypeName;

    public VersionInfo Version { get; } = version;

    public string Name { get; } = name;

    public IReadOnlyList<string> UpCollections { get; } = upCollections;

    public IReadOnlyList<string> DownCollections { get; } = downCollections;
}
