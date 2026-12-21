using System;
using System.Diagnostics.CodeAnalysis;

namespace AdaskoTheBeAsT.MongoDbMigrations.Abstractions;

/// <summary>
/// Declares MongoDB collections used by this migration.
/// Applied by source generator or manually for schema validation.
/// </summary>
/// <param name="collectionName">Name of the MongoDB collection.</param>
/// <param name="direction">Migration direction in which this collection is used.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
[ExcludeFromCodeCoverage]
public sealed class MigrationCollectionAttribute(
    string collectionName,
    MigrationDirection direction = MigrationDirection.Both) : Attribute
{
    /// <summary>
    /// Gets the name of the MongoDB collection.
    /// </summary>
    public string CollectionName { get; } = collectionName;

    /// <summary>
    /// Gets the migration direction in which this collection is used.
    /// </summary>
    public MigrationDirection Direction { get; } = direction;
}
