using Renci.SshNet;

namespace AdaskoTheBeAsT.MongoDbMigrations.Test.TestDoubles;

internal sealed class TestSshClient(bool isConnected)
    : SshClient("host", "user", "pass")
{
    public override bool IsConnected => isConnected;

    public bool DisposeCalled { get; private set; }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            DisposeCalled = true;
        }

        base.Dispose(disposing);
    }
}
