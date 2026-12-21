using AdaskoTheBeAsT.MongoDbMigrations.Abstractions;
using AdaskoTheBeAsT.MongoDbMigrations.Core;
using AdaskoTheBeAsT.MongoDbMigrations.Exceptions;
using AdaskoTheBeAsT.MongoDbMigrations.Test.TestDoubles;
using AwesomeAssertions;
using Xunit;
using Version = AdaskoTheBeAsT.MongoDbMigrations.Abstractions.Version;

namespace AdaskoTheBeAsT.MongoDbMigrations.Test.Core;

public class MigrationManagerTests
{
    [Fact]
    public void SetAssembly_WithNull_ShouldThrowArgumentNullException()
    {
        var manager = new MigrationManager();

        var act = () => manager.SetAssembly(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void SetAssembly_WithValidAssembly_ShouldReturnMigrationsFromThatAssembly()
    {
        var manager = new MigrationManager();
        var assembly = new StubAssembly("TestAsm", [typeof(TestMigrationV1)]);

        manager.SetAssembly(assembly);
        var migrations = manager.GetAllMigrations();

        migrations.Should().ContainSingle()
            .Which.Should().BeOfType<TestMigrationV1>();
    }

    [Fact]
    public void LookInAssemblyOfType_Generic_ShouldDiscoverMigrationsInAssembly()
    {
        var manager = new MigrationManager();

        manager.LookInAssemblyOfType<TestMigrationV1>();
        var migrations = manager.GetAllMigrations();

        migrations.Should().HaveCount(2);
    }

    [Fact]
    public void LookInAssemblyOfType_NonGeneric_ShouldDiscoverMigrationsInAssembly()
    {
        var manager = new MigrationManager();

#pragma warning disable CA2263 // Intentionally testing the non-generic Type overload
        manager.LookInAssemblyOfType(typeof(TestMigrationV1));
#pragma warning restore CA2263
        var migrations = manager.GetAllMigrations();

        migrations.Should().HaveCount(2);
    }

    [Fact]
    public void GetAllMigrations_WithoutConfiguredAssembly_ShouldUseCallingAssemblyFromStackTrace()
    {
        var manager = new MigrationManager();

        var migrations = manager.GetAllMigrations();

        migrations.Should().HaveCount(2);
        migrations.Select(m => m.Version).Should().Contain(new Version(1, 0, 0));
        migrations.Select(m => m.Version).Should().Contain(new Version(2, 0, 0));
    }

    [Fact]
    public void GetAllMigrations_WithGeneratedRegistry_ShouldInstantiateMigrationsFromRegistry()
    {
        var assembly = new StubAssembly("RegistryAsm", [typeof(StubGeneratedMigrationRegistry)]);

        var migrations = MigrationManager.GetAllMigrations(assembly);

        migrations.Should().HaveCount(2);
        migrations[0].Should().BeOfType<TestMigrationV1>();
        migrations[1].Should().BeOfType<TestMigrationV2>();
    }

    [Fact]
    public void GetAllMigrations_WithEmptyGeneratedRegistry_ShouldFallbackToReflection()
    {
        var assembly = new StubAssembly(
            "EmptyRegistryAsm",
            [typeof(StubEmptyMigrationRegistry), typeof(TestMigrationV1)]);

        var migrations = MigrationManager.GetAllMigrations(assembly);

        migrations.Should().ContainSingle()
            .Which.Should().BeOfType<TestMigrationV1>();
    }

    [Fact]
    public void GetAllMigrations_WithThrowingGeneratedRegistry_ShouldFallbackToReflection()
    {
        var assembly = new StubAssembly(
            "ThrowingRegistryAsm",
            [typeof(StubThrowingMigrationRegistry), typeof(TestMigrationV1)]);

        var migrations = MigrationManager.GetAllMigrations(assembly);

        migrations.Should().ContainSingle()
            .Which.Should().BeOfType<TestMigrationV1>();
    }

    [Fact]
    public void GetAllMigrations_ViaReflection_ShouldSkipAbstractIgnoredAndNonMigrationTypes()
    {
        var assembly = new StubAssembly(
            "ReflectionAsm",
            [
                typeof(string),
                typeof(AbstractTestMigration),
                typeof(IgnoredTestMigration),
                typeof(TestMigrationV1),
                typeof(TestMigrationV2),
            ]);

        var migrations = MigrationManager.GetAllMigrations(assembly);

        migrations.Should().HaveCount(2);
        migrations.Select(m => m.GetType()).Should().BeEquivalentTo([typeof(TestMigrationV1), typeof(TestMigrationV2)]);
    }

    [Fact]
    public void GetAllMigrations_WhenGetTypesThrows_ShouldThrowInvalidOperationException()
    {
        var inner = new InvalidOperationException("Load failed");
        var assembly = new StubAssembly("BrokenAsm", [], inner);

        var act = () => MigrationManager.GetAllMigrations(assembly);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*BrokenAsm*")
            .WithInnerException<InvalidOperationException>()
            .WithMessage("Load failed");
    }

    [Fact]
    public void GetAllMigrations_WhenNoMigrationsFound_ShouldThrowMigrationNotFoundException()
    {
        var assembly = new StubAssembly("EmptyAsm", [typeof(AbstractTestMigration), typeof(IgnoredTestMigration)]);

        var act = () => MigrationManager.GetAllMigrations(assembly);

        act.Should().Throw<MigrationNotFoundException>()
            .WithMessage("*EmptyAsm*");
    }

    [Fact]
    public void GetAllMigrations_WhenNoMigrationsFoundAndNullFullName_ShouldThrowMigrationNotFoundException()
    {
        var assembly = new StubAssembly(fullName: null, []);

        var act = () => MigrationManager.GetAllMigrations(assembly);

        act.Should().Throw<MigrationNotFoundException>();
    }

    [Fact]
    public void GetMigrations_WhenTargetVersionDoesNotExistAndNotZero_ShouldThrowMigrationNotFoundException()
    {
        var manager = new MigrationManager();
        manager.SetAssembly(new StubAssembly("TestAsm", [typeof(TestMigrationV1)]));

        var act = () => manager.GetMigrations(Version.Zero(), new Version(9, 9, 9));

        act.Should().Throw<MigrationNotFoundException>();
    }

    [Fact]
    public void GetMigrations_WhenTargetGreaterThanCurrent_ShouldReturnOrderedAscending()
    {
        var manager = new MigrationManager();
        manager.SetAssembly(new StubAssembly("TestAsm", [typeof(TestMigrationV2), typeof(TestMigrationV1)]));

        var migrations = manager.GetMigrations(Version.Zero(), new Version(2, 0, 0));

        migrations.Should().HaveCount(2);
        migrations[0].Version.Should().Be(new Version(1, 0, 0));
        migrations[1].Version.Should().Be(new Version(2, 0, 0));
    }

    [Fact]
    public void GetMigrations_WhenTargetLessThanCurrent_ShouldReturnOrderedDescending()
    {
        var manager = new MigrationManager();
        manager.SetAssembly(new StubAssembly("TestAsm", [typeof(TestMigrationV1), typeof(TestMigrationV2)]));

        var migrations = manager.GetMigrations(new Version(2, 0, 0), Version.Zero());

        migrations.Should().HaveCount(2);
        migrations[0].Version.Should().Be(new Version(2, 0, 0));
        migrations[1].Version.Should().Be(new Version(1, 0, 0));
    }

    [Fact]
    public void GetMigrations_WhenTargetEqualsCurrent_ShouldReturnEmptyList()
    {
        var manager = new MigrationManager();
        manager.SetAssembly(new StubAssembly("TestAsm", [typeof(TestMigrationV1)]));

        var migrations = manager.GetMigrations(new Version(1, 0, 0), new Version(1, 0, 0));

        migrations.Should().BeEmpty();
    }

    [Fact]
    public void GetMigrations_WhenNoMigrationsMatchRange_ShouldThrowMigrationNotFoundException()
    {
        var manager = new MigrationManager();
        manager.SetAssembly(new StubAssembly("TestAsm", [typeof(TestMigrationV1)]));

        var act = () => manager.GetMigrations(new Version(2, 0, 0), new Version(1, 0, 0));

        act.Should().Throw<MigrationNotFoundException>();
    }

    [Fact]
    public void GetCollectionNames_WhenAssemblyNotSet_ShouldReturnEmpty()
    {
        var manager = new MigrationManager();

        var names = manager.GetCollectionNames([new TestMigrationV1()], isUp: true);

        names.Should().BeEmpty();
    }

    [Fact]
    public void GetCollectionNames_WhenAssemblyHasNoRegistry_ShouldReturnEmpty()
    {
        var manager = new MigrationManager();
        manager.SetAssembly(new StubAssembly("NoRegAsm", [typeof(TestMigrationV1)]));

        var names = manager.GetCollectionNames([new TestMigrationV1()], isUp: true);

        names.Should().BeEmpty();
    }

    [Fact]
    public void GetCollectionNames_WhenAssemblyHasEmptyRegistry_ShouldReturnEmpty()
    {
        var manager = new MigrationManager();
        manager.SetAssembly(new StubAssembly("EmptyRegAsm", [typeof(StubEmptyMigrationRegistry)]));

        var names = manager.GetCollectionNames([new TestMigrationV1()], isUp: true);

        names.Should().BeEmpty();
    }

    [Fact]
    public void GetCollectionNames_WithRegistry_UpDirection_ShouldReturnDistinctUpCollections()
    {
        var manager = new MigrationManager();
        manager.SetAssembly(new StubAssembly("RegAsm", [typeof(StubGeneratedMigrationRegistry)]));

        var names = manager.GetCollectionNames([new TestMigrationV1(), new TestMigrationV2()], isUp: true).ToList();

        names.Should().HaveCount(2);
        names.Should().Contain("users");
        names.Should().Contain("orders");
    }

    [Fact]
    public void GetCollectionNames_WithRegistry_DownDirection_ShouldReturnDistinctDownCollections()
    {
        var manager = new MigrationManager();
        manager.SetAssembly(new StubAssembly("RegAsm", [typeof(StubGeneratedMigrationRegistry)]));

        var names = manager.GetCollectionNames([new TestMigrationV1(), new TestMigrationV2()], isUp: false).ToList();

        names.Should().BeEquivalentTo("users_old", "orders", "audit");
    }

    [Fact]
    public void GetNewestLocalVersion_ShouldReturnHighestMigrationVersion()
    {
        var manager = new MigrationManager();
        manager.SetAssembly(new StubAssembly("TestAsm", [typeof(TestMigrationV1), typeof(TestMigrationV2)]));

        var newest = manager.GetNewestLocalVersion();

        newest.Should().Be(new Version(2, 0, 0));
    }
}
