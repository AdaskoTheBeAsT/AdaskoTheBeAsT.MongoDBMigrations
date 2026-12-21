using System.Threading;
using MongoDB.Driver;

namespace AdaskoTheBeAsT.MongoDbMigrations.Abstractions;

/// <summary>
/// Context passed to migration Up/Down methods.
/// </summary>
/// <param name="database">The MongoDB database.</param>
/// <param name="session">Optional client session for transactions.</param>
/// <param name="token">Cancellation token.</param>
public class MigrationContext(
    IMongoDatabase database,
    IClientSessionHandle? session,
    CancellationToken token)
{
    /// <summary>
    /// Gets the MongoDB database.
    /// </summary>
    public IMongoDatabase Database { get; } = database;

    /// <summary>
    /// Gets the client session for transaction support.
    /// </summary>
    public IClientSessionHandle? Session { get; } = session;

    /// <summary>
    /// Gets the cancellation token.
    /// </summary>
    public CancellationToken CancellationToken { get; } = token;
}
