using System.Threading;
using AdaskoTheBeAsT.MongoDbMigrations.Core.Contracts;
using MongoDB.Driver;

namespace AdaskoTheBeAsT.MongoDbMigrations.Core;

/// <summary>
/// MongoDB migration session with transaction support.
/// </summary>
/// <param name="client">MongoDB client.</param>
public sealed class MongoMigrationSession(IMongoClient client) : IMigrationSession
{
    /// <inheritdoc/>
    public IMigrationTransaction BeginTransaction() => new MongoMigrationTransaction(client.StartSession());

    private sealed class MongoMigrationTransaction : IMigrationTransaction
    {
        public MongoMigrationTransaction(IClientSessionHandle session)
        {
            Session = session;
            session.StartTransaction();
        }

        /// <inheritdoc/>
        public IClientSessionHandle? Session { get; }

        /// <inheritdoc/>
#pragma warning disable IDISP007
        public void Dispose() => Session?.Dispose();
#pragma warning restore IDISP007

        /// <inheritdoc/>
        public void Commit(CancellationToken cancellationToken = default) => Session?.CommitTransaction(cancellationToken);
    }
}
