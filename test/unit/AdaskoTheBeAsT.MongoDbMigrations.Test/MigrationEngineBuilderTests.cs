using AdaskoTheBeAsT.MongoDbMigrations.Document;
using AdaskoTheBeAsT.MongoDbMigrations.Test.TestDoubles;
using AwesomeAssertions;
using MongoDB.Driver;
using Moq;
using Renci.SshNet.Common;
using Xunit;

namespace AdaskoTheBeAsT.MongoDbMigrations.Test;

public class MigrationEngineBuilderTests
{
    [Fact]
    public void UseTls_WithNullCertificate_ShouldThrowArgumentNullException()
    {
        var builder = new MigrationEngineBuilder();

        var act = () => builder.UseTls(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void UseTls_WithValidCertificate_ShouldConfigureTlsSettingsOnClient()
    {
        var (clientMock, _, _) = MongoMockFactory.CreateDatabaseEnvironment();
        using var cert = PemKeyHelper.CreateSelfSignedCertificate();
        var builder = new MigrationEngineBuilder();

        var returned = builder.UseTls(cert);
        using var engine = returned.UseDatabase(clientMock.Object, "testDb");

        returned.Should().BeSameAs(builder);
        engine.Should().NotBeNull();
        clientMock.Object.Settings.UseTls.Should().BeTrue();
        clientMock.Object.Settings.SslSettings.ClientCertificates.Should().ContainSingle()
            .Which.Should().BeSameAs(cert);
    }

    [Fact]
    public void UseDatabase_WithNullMongoClient_ShouldThrowArgumentNullException()
    {
        var builder = new MigrationEngineBuilder();

        var act = () => builder.UseDatabase((IMongoClient)null!, "testDb");

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void UseDatabase_WithExistingMongoClient_ShouldNotDisposeClientOnEngineDispose()
    {
        var (clientMock, _, _) = MongoMockFactory.CreateDatabaseEnvironment();
        var builder = new MigrationEngineBuilder();

        using (var engine = builder.UseDatabase(clientMock.Object, "testDb", MongoEmulation.None))
        {
            engine.Should().NotBeNull();
        }

        clientMock.Verify(c => c.GetDatabase("testDb", It.IsAny<MongoDatabaseSettings?>()), Times.Once);
        clientMock.Verify(c => c.Dispose(), Times.Never);
    }

    [Fact]
    public void UseDatabase_WithInvalidConnectionString_ShouldThrowMongoConfigurationException()
    {
        var builder = new MigrationEngineBuilder();

        var act = () => builder.UseDatabase("not-a-valid-connection-string", "testDb");

        act.Should().Throw<MongoConfigurationException>();
    }

    [Fact]
    public void UseSshTunnel_WithPassword_WhenServerClosesConnection_ShouldThrow()
    {
        using var server = new ImmediateCloseTcpServer();
        var builder = new MigrationEngineBuilder();
        var sshAddress = new ServerAddressConfig { Host = "127.0.0.1", Port = server.Port };
        var mongoAddress = new ServerAddressConfig { Host = "127.0.0.1", Port = 27017 };

        var act = () => builder.UseSshTunnel(sshAddress, "user", "password", mongoAddress);

        act.Should().Throw<SshConnectionException>();
    }

    [Fact]
    public void UseSshTunnel_WithUnencryptedPrivateKey_WhenServerClosesConnection_ShouldThrow()
    {
        using var server = new ImmediateCloseTcpServer();
        using var keyStream = PemKeyHelper.CreateUnencryptedRsaPrivateKeyStream();
        var builder = new MigrationEngineBuilder();
        var sshAddress = new ServerAddressConfig { Host = "127.0.0.1", Port = server.Port };
        var mongoAddress = new ServerAddressConfig { Host = "127.0.0.1", Port = 27017 };

        var act = () => builder.UseSshTunnel(sshAddress, "user", keyStream, mongoAddress);

        act.Should().Throw<SshConnectionException>();
    }

    [Fact]
    public void UseSshTunnel_WithEncryptedPrivateKey_WhenServerClosesConnection_ShouldThrow()
    {
        using var server = new ImmediateCloseTcpServer();
        using var keyStream = PemKeyHelper.CreateEncryptedRsaPrivateKeyStream("test-passphrase");
        var builder = new MigrationEngineBuilder();
        var sshAddress = new ServerAddressConfig { Host = "127.0.0.1", Port = server.Port };
        var mongoAddress = new ServerAddressConfig { Host = "127.0.0.1", Port = 27017 };

        var act = () => builder.UseSshTunnel(sshAddress, "user", keyStream, mongoAddress, "test-passphrase");

        act.Should().Throw<SshConnectionException>();
    }
}
