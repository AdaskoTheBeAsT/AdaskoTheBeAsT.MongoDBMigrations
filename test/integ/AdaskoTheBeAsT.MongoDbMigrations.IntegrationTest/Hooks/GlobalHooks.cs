using MongoDB.Driver;
using Reqnroll;
using Testcontainers.MongoDb;
using Xunit;

namespace AdaskoTheBeAsT.MongoDbMigrations.IntegrationTest.Hooks;

[Binding]
public static class GlobalHooks
{
    private static MongoDbContainer? _container;
    private static MongoClient? _client;

    [BeforeTestRun]
    public static async Task StartMongoAsync()
    {
        _container = new MongoDbBuilder("mongo:8.2.3").Build();
        await _container.StartAsync(TestContext.Current.CancellationToken);
        _client = new MongoClient(_container.GetConnectionString());
    }

    [AfterTestRun]
    public static async Task StopMongoAsync()
    {
        _client?.Dispose();
        if (_container != null)
        {
            await _container.DisposeAsync();
        }
    }

    [BeforeScenario(Order = 1)]
    public static void Register(ScenarioContext ctx)
    {
        ctx.Set(_container!.GetConnectionString(), "ConnectionString");
        ctx.Set<IMongoClient>(_client!);
    }
}
