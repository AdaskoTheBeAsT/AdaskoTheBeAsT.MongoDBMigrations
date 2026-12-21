using System;
using System.Collections.Generic;

namespace AdaskoTheBeAsT.MongoDbMigrations.Abstractions;

/// <summary>
/// Describes a migration with its metadata.
/// Used by the generated migration registry.
/// </summary>
/// <param name="migrationType">The type of the migration class.</param>
/// <param name="version">The migration version.</param>
/// <param name="name">The migration name.</param>
/// <param name="upCollections">Collection names used in Up method.</param>
/// <param name="downCollections">Collection names used in Down method.</param>
public sealed class MigrationDescriptor(
    Type migrationType,
    Version version,
    string name,
    IReadOnlyList<string> upCollections,
    IReadOnlyList<string> downCollections)
{
    /// <summary>
    /// Gets the type of the migration class.
    /// </summary>
    public Type MigrationType { get; } = migrationType ?? throw new ArgumentNullException(nameof(migrationType));

    /// <summary>
    /// Gets the migration version.
    /// </summary>
    public Version Version { get; } = version;

    /// <summary>
    /// Gets the migration name.
    /// </summary>
    public string Name { get; } = name ?? throw new ArgumentNullException(nameof(name));

    /// <summary>
    /// Gets the collection names used in the Up method.
    /// </summary>
    public IReadOnlyList<string> UpCollections { get; } = upCollections ?? throw new ArgumentNullException(nameof(upCollections));

    /// <summary>
    /// Gets the collection names used in the Down method.
    /// </summary>
    public IReadOnlyList<string> DownCollections { get; } = downCollections ?? throw new ArgumentNullException(nameof(downCollections));

    /// <summary>
    /// Creates a new instance of the migration.
    /// </summary>
    /// <returns>A new migration instance.</returns>
    public IMigration CreateInstance()
    {
        var instance = Activator.CreateInstance(MigrationType)
            ?? throw new InvalidOperationException($"Failed to create an instance of '{MigrationType.FullName}'.");
        return (IMigration)instance;
    }
}
