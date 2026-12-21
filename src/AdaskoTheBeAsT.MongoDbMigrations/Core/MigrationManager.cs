using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using AdaskoTheBeAsT.MongoDbMigrations.Abstractions;
using AdaskoTheBeAsT.MongoDbMigrations.Exceptions;
using Version = AdaskoTheBeAsT.MongoDbMigrations.Abstractions.Version;

namespace AdaskoTheBeAsT.MongoDbMigrations.Core;

/// <summary>
/// Works with local migrations.
/// </summary>
internal sealed class MigrationManager
{
    private Assembly? _assembly;

    /// <summary>
    /// Migration manager constructor.
    /// </summary>
    public MigrationManager()
    {
    }

    /// <summary>
    /// Find all migrations in specific assembly.
    /// </summary>
    /// <param name="assembly">Assembly with migrations classes.</param>
    /// <returns>List of all found migrations.</returns>
    public static List<IMigration> GetAllMigrations(Assembly assembly)
    {
        var registry = FindGeneratedRegistry(assembly);
        if (registry?.Count > 0)
        {
            return [.. registry.Select(d => d.CreateInstance())];
        }

        return GetAllMigrationsViaReflection(assembly);
    }

    /// <summary>
    /// Sets assembly.
    /// </summary>
    /// <param name="assembly">Assembly where migration classes located.</param>
    public void SetAssembly(Assembly assembly)
    {
        _assembly = assembly ?? throw new ArgumentNullException(nameof(assembly));
    }

    /// <summary>
    /// Set assembly for finding migrations.
    /// </summary>
    /// <typeparam name="T">Type in assembly with migrations.</typeparam>
    public void LookInAssemblyOfType<T>()
    {
        var assembly = typeof(T).Assembly;
        _assembly = assembly;
    }

    /// <summary>
    /// Set assembly for finding migrations.
    /// </summary>
    /// <param name="type">Type in assembly with migrations.</param>
    public void LookInAssemblyOfType(Type type)
    {
        var assembly = type.Assembly;
        _assembly = assembly;
    }

    /// <summary>
    /// Find all migrations in executing assembly or assembly which found by <see cref="LookInAssemblyOfType"/> method.
    /// </summary>
    /// <returns>List of all found migrations.</returns>
    public List<IMigration> GetAllMigrations()
    {
        if (_assembly != null)
        {
            return GetAllMigrations(_assembly);
        }

        // Ok no problem let's try to find migrations in executing assembly
        var stackFrames = new StackTrace().GetFrames()
            ?? throw new InvalidOperationException("Can't find assembly with migrations. Try use LookInAssemblyOfType() method before.");

        var currentAssembly = Assembly.GetExecutingAssembly();
        var callingFrame = stackFrames
            .FirstOrDefault(a => a.GetMethod()?.DeclaringType?.Assembly != currentAssembly);

        var trueCallingAssembly = callingFrame?.GetMethod()?.DeclaringType?.Assembly
            ?? throw new InvalidOperationException("Can't find assembly with migrations. Try use LookInAssemblyOfType() method before.");

        return GetAllMigrations(trueCallingAssembly);
    }

    /// <summary>
    /// Find all migrations in executing assembly or assembly which found by <see cref="LookInAssemblyOfType"/> method.
    /// Between current and target versions.
    /// </summary>
    /// <param name="currentVersion">Version of database.</param>
    /// <param name="targetVersion">Target version for migrating.</param>
    /// <returns>List of all found migrations.</returns>
    public List<IMigration> GetMigrations(Version currentVersion, Version targetVersion)
    {
        var migrations = GetAllMigrations();
        if (migrations.TrueForAll(x => x.Version != targetVersion) && targetVersion != Version.Zero())
        {
            throw new MigrationNotFoundException(_assembly?.FullName ?? string.Empty, innerException: null);
        }

        if (targetVersion > currentVersion)
        {
            migrations =
            [
                .. migrations
                    .Where(x => x.Version > currentVersion && x.Version <= targetVersion)
                    .OrderBy(x => x.Version),
            ];
        }
        else if (targetVersion < currentVersion)
        {
            migrations =
            [
                .. migrations
                    .Where(x => x.Version <= currentVersion && x.Version > targetVersion)
                    .OrderByDescending(x => x.Version),
            ];
        }
        else
        {
            return [];
        }

        if (migrations.Count == 0)
        {
            throw new MigrationNotFoundException(_assembly?.FullName ?? string.Empty, innerException: null);
        }

        return migrations;
    }

    /// <summary>
    /// Gets collection names for the given migrations based on direction.
    /// Uses the generated registry if available.
    /// </summary>
    /// <param name="migrations">List of migrations.</param>
    /// <param name="isUp">True for Up direction, false for Down.</param>
    /// <returns>Collection names used by the migrations.</returns>
    public IEnumerable<string> GetCollectionNames(IEnumerable<IMigration> migrations, bool isUp)
    {
        var registry = FindGeneratedRegistry(_assembly);
        if (registry == null || registry.Count == 0)
        {
            return [];
        }

        var migrationTypes = migrations.Select(m => m.GetType().FullName).ToHashSet(StringComparer.Ordinal);
        var matchingDescriptors = registry.Where(d => migrationTypes.Contains(d.MigrationType.FullName));

        return matchingDescriptors
            .SelectMany(d => isUp ? d.UpCollections : d.DownCollections)
            .Distinct(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Find the highest version of migrations.
    /// </summary>
    /// <returns>Highest version in semantic view.</returns>
    public Version GetNewestLocalVersion()
    {
        var migrations = GetAllMigrations();
        if (migrations.Count == 0)
        {
            return Version.Zero();
        }

        return migrations.Max(m => m.Version);
    }

    /// <summary>
    /// Find all migrations in specific assembly via reflection (fallback).
    /// </summary>
    /// <param name="assembly">Assembly with migrations classes.</param>
    /// <returns>List of all found migrations.</returns>
    private static List<IMigration> GetAllMigrationsViaReflection(Assembly assembly)
    {
        List<IMigration> result;
        try
        {
            result =
            [
                .. assembly.GetTypes()
                    .Where(type =>
                        typeof(IMigration).IsAssignableFrom(type)
                        && !type.IsAbstract
                        && !Attribute.IsDefined(type, typeof(IgnoreMigrationAttribute)))
                    .Select(Activator.CreateInstance)
                    .OfType<IMigration>(),
            ];
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException($"Can't find migrations in assembly {assembly.FullName}", exception);
        }

        if (result.Count == 0)
        {
            throw new MigrationNotFoundException(assembly.FullName ?? string.Empty, innerException: null);
        }

        return result;
    }

    /// <summary>
    /// Finds the generated migration registry in the assembly.
    /// </summary>
    /// <param name="assembly">Assembly to search.</param>
    /// <returns>List of migration descriptors, or null if not found.</returns>
    private static IReadOnlyList<MigrationDescriptor>? FindGeneratedRegistry(Assembly? assembly)
    {
        if (assembly == null)
        {
            return null;
        }

        try
        {
            var registryType = assembly.GetTypes()
                .FirstOrDefault(t => Attribute.IsDefined(t, typeof(GeneratedMigrationRegistryAttribute)));

            if (registryType == null)
            {
                return null;
            }

            var method = registryType.GetMethod(nameof(GetAllMigrations), BindingFlags.Public | BindingFlags.Static);
            return method?.Invoke(obj: null, parameters: null) as IReadOnlyList<MigrationDescriptor>;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
