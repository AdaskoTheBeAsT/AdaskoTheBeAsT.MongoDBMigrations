# Source Generator Implementation Plan

## Overview

This document outlines the plan to replace runtime Roslyn/CodeAnalysis usage with compile-time source generators for the MongoDbMigrations library.

## Current State Analysis

### Runtime Roslyn Usage

Currently, the library uses Microsoft.CodeAnalysis at **runtime** for two purposes:

1. **Schema Validation** (`MongoSchemeValidator.cs`)
   - Parses migration project using Buildalyzer
   - Creates Roslyn workspace at runtime
   - Walks syntax trees to find collection names in `Up`/`Down` methods

2. **Migration Method Analysis** (`MigrationMethodsFinder.cs`)
   - `CSharpSyntaxWalker` that finds migration classes
   - Extracts method bodies to identify MongoDB collection operations

### Problems with Current Approach

- **Large dependency**: Microsoft.CodeAnalysis adds ~8MB to the package
- **Slow startup**: Parsing projects at runtime is expensive
- **Not AOT-compatible**: Heavy use of reflection and dynamic compilation
- **Runtime failures**: Syntax errors discovered only at runtime

---

## Proposed Architecture

### New Project Structure

```
src/
├── AdaskoTheBeAsT.MongoDbMigrations/                    # Main library (modified)
├── AdaskoTheBeAsT.MongoDbMigrations.Abstractions/       # New: Shared interfaces/attributes
└── AdaskoTheBeAsT.MongoDbMigrations.SourceGenerators/   # New: Source generator
```

### Package Dependencies

```
┌─────────────────────────────────────────────────────────────┐
│  User's Migration Project                                   │
│  - References: AdaskoTheBeAsT.MongoDbMigrations             │
│  - Analyzer: AdaskoTheBeAsT.MongoDbMigrations.SourceGenerators │
└─────────────────────────────────────────────────────────────┘
                              │
                              ▼
┌─────────────────────────────────────────────────────────────┐
│  AdaskoTheBeAsT.MongoDbMigrations                           │
│  - References: AdaskoTheBeAsT.MongoDbMigrations.Abstractions │
│  - NO Microsoft.CodeAnalysis dependency                     │
└─────────────────────────────────────────────────────────────┘
                              │
                              ▼
┌─────────────────────────────────────────────────────────────┐
│  AdaskoTheBeAsT.MongoDbMigrations.Abstractions              │
│  - IMigration, IAsyncMigration interfaces                   │
│  - MigrationAttribute, IgnoreMigrationAttribute             │
│  - Generated code marker attributes                         │
└─────────────────────────────────────────────────────────────┘
```

---

## Implementation Phases

### Phase 1: Create Abstractions Project

**Goal**: Extract shared types to a minimal dependency project.

#### 1.1 Create Project File

```xml
<!-- src/AdaskoTheBeAsT.MongoDbMigrations.Abstractions/AdaskoTheBeAsT.MongoDbMigrations.Abstractions.csproj -->
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFrameworks>netstandard2.0;net8.0;net9.0</TargetFrameworks>
    <Nullable>enable</Nullable>
    <LangVersion>12.0</LangVersion>
  </PropertyGroup>
</Project>
```

#### 1.2 Move/Create Types

Move or create these types in Abstractions:

| Type | Action | Notes |
|------|--------|-------|
| `IMigration` | Move | Core interface |
| `IAsyncMigration` | Move | Async interface |
| `MigrationContext` | Move | Context passed to migrations |
| `Version` | Move | Version struct |
| `IgnoreMigrationAttribute` | Move | Existing attribute |
| `MigrationCollectionAttribute` | **New** | Marks collection names used |
| `GeneratedMigrationRegistryAttribute` | **New** | Marks generated registry |

#### 1.3 New Attributes

```csharp
namespace AdaskoTheBeAsT.MongoDbMigrations;

/// <summary>
/// Declares MongoDB collections used by this migration.
/// Applied by source generator or manually for schema validation.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
public sealed class MigrationCollectionAttribute : Attribute
{
    public MigrationCollectionAttribute(string collectionName, MigrationDirection direction)
    {
        CollectionName = collectionName;
        Direction = direction;
    }

    public string CollectionName { get; }
    public MigrationDirection Direction { get; }
}

public enum MigrationDirection
{
    Up,
    Down,
    Both
}

/// <summary>
/// Marks a class as a generated migration registry.
/// </summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class GeneratedMigrationRegistryAttribute : Attribute
{
}
```

---

### Phase 2: Create Source Generator Project

**Goal**: Create incremental source generator that analyzes migrations at compile time.

#### 2.1 Create Project File

```xml
<!-- src/AdaskoTheBeAsT.MongoDbMigrations.SourceGenerators/AdaskoTheBeAsT.MongoDbMigrations.SourceGenerators.csproj -->
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>netstandard2.0</TargetFramework>
    <Nullable>enable</Nullable>
    <LangVersion>12.0</LangVersion>
    <EnforceExtendedAnalyzerRules>true</EnforceExtendedAnalyzerRules>
    <IsRoslynComponent>true</IsRoslynComponent>
    <IncludeBuildOutput>false</IncludeBuildOutput>
    <DevelopmentDependency>true</DevelopmentDependency>
    <SuppressDependenciesWhenPacking>true</SuppressDependenciesWhenPacking>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Microsoft.CodeAnalysis.CSharp" Version="4.3.0" PrivateAssets="all" />
    <PackageReference Include="Microsoft.CodeAnalysis.Analyzers" Version="3.3.4" PrivateAssets="all" />
  </ItemGroup>

  <ItemGroup>
    <None Include="$(OutputPath)\$(AssemblyName).dll" Pack="true" PackagePath="analyzers/dotnet/cs" Visible="false" />
  </ItemGroup>
</Project>
```

#### 2.2 Source Generator Implementation

```
src/AdaskoTheBeAsT.MongoDbMigrations.SourceGenerators/
├── MigrationSourceGenerator.cs           # Main incremental generator
├── MigrationSyntaxReceiver.cs            # Syntax provider for migrations
├── MigrationAnalyzer.cs                  # Analyzes migration classes
├── CollectionNameExtractor.cs            # Extracts collection names from methods
├── CodeGeneration/
│   ├── MigrationRegistryGenerator.cs     # Generates registry class
│   └── SourceBuilder.cs                  # Helper for building source code
├── Models/
│   ├── MigrationInfo.cs                  # Model for migration metadata
│   └── CollectionUsage.cs                # Model for collection usage
└── Diagnostics/
    └── DiagnosticDescriptors.cs          # Compiler warnings/errors
```

#### 2.3 Main Generator Class

```csharp
namespace AdaskoTheBeAsT.MongoDbMigrations.SourceGenerators;

[Generator]
public class MigrationSourceGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        // Register syntax provider for classes implementing IMigration
        var migrationClasses = context.SyntaxProvider
            .CreateSyntaxProvider(
                predicate: static (node, _) => IsMigrationCandidate(node),
                transform: static (ctx, _) => GetMigrationInfo(ctx))
            .Where(static m => m is not null);

        // Combine with compilation
        var compilationAndMigrations = context.CompilationProvider
            .Combine(migrationClasses.Collect());

        // Generate source
        context.RegisterSourceOutput(compilationAndMigrations,
            static (spc, source) => Execute(source.Left, source.Right, spc));
    }

    private static bool IsMigrationCandidate(SyntaxNode node)
    {
        return node is ClassDeclarationSyntax classDecl
            && classDecl.BaseList?.Types.Count > 0;
    }

    private static MigrationInfo? GetMigrationInfo(GeneratorSyntaxContext context)
    {
        // Analyze class for IMigration implementation
        // Extract Version property value
        // Extract collection names from Up/Down methods
    }

    private static void Execute(
        Compilation compilation,
        ImmutableArray<MigrationInfo?> migrations,
        SourceProductionContext context)
    {
        // Generate MigrationRegistry class
        // Generate collection metadata
    }
}
```

#### 2.4 Generated Output Example

The generator will produce:

```csharp
// <auto-generated/>
#nullable enable

namespace AdaskoTheBeAsT.MongoDbMigrations.Generated;

[GeneratedMigrationRegistry]
public static class MigrationRegistry
{
    public static IReadOnlyList<MigrationDescriptor> GetAllMigrations()
    {
        return new MigrationDescriptor[]
        {
            new MigrationDescriptor(
                typeof(MyProject.Migrations.Migration_1_0_0),
                new Version(1, 0, 0),
                "Initial migration",
                new[] { "Users", "Products" },  // Up collections
                new[] { "Users", "Products" }), // Down collections
            new MigrationDescriptor(
                typeof(MyProject.Migrations.Migration_1_1_0),
                new Version(1, 1, 0),
                "Add orders",
                new[] { "Orders" },
                new[] { "Orders" }),
        };
    }
}

public sealed class MigrationDescriptor
{
    public Type MigrationType { get; }
    public Version Version { get; }
    public string Name { get; }
    public IReadOnlyList<string> UpCollections { get; }
    public IReadOnlyList<string> DownCollections { get; }

    // Constructor...
}
```

---

### Phase 3: Modify Main Library

**Goal**: Update `MigrationManager` and `MongoSchemeValidator` to use generated metadata.

#### 3.1 Update MigrationManager

```csharp
public class MigrationManager
{
    private Assembly? _assembly;
    private IReadOnlyList<MigrationDescriptor>? _generatedRegistry;

    public List<IMigration> GetAllMigrations()
    {
        // Try generated registry first
        if (_generatedRegistry != null)
        {
            return _generatedRegistry
                .Select(d => (IMigration)Activator.CreateInstance(d.MigrationType)!)
                .ToList();
        }

        // Try to find generated registry in assembly
        var registry = FindGeneratedRegistry(_assembly);
        if (registry != null)
        {
            _generatedRegistry = registry;
            return GetAllMigrations();
        }

        // Fallback to reflection (for backwards compatibility)
        return GetAllMigrationsViaReflection();
    }

    private static IReadOnlyList<MigrationDescriptor>? FindGeneratedRegistry(Assembly? assembly)
    {
        if (assembly == null) return null;

        var registryType = assembly.GetTypes()
            .FirstOrDefault(t => t.GetCustomAttribute<GeneratedMigrationRegistryAttribute>() != null);

        if (registryType == null) return null;

        var method = registryType.GetMethod("GetAllMigrations", BindingFlags.Public | BindingFlags.Static);
        return method?.Invoke(null, null) as IReadOnlyList<MigrationDescriptor>;
    }
}
```

#### 3.2 Update MongoSchemeValidator

```csharp
public class MongoSchemeValidator
{
    public async Task<SchemeValidationResult> ValidateAsync(
        IEnumerable<IMigration> migrations,
        bool isUp,
        IMongoDatabase database,
        CancellationToken cancellationToken = default)
    {
        // Use pre-computed collection names from generated registry
        var collectionNames = new List<string>();

        foreach (var migration in migrations)
        {
            var descriptor = GetDescriptor(migration);
            if (descriptor != null)
            {
                var collections = isUp ? descriptor.UpCollections : descriptor.DownCollections;
                collectionNames.AddRange(collections);
            }
            else
            {
                // Fallback: read from MigrationCollectionAttribute
                var attrs = migration.GetType()
                    .GetCustomAttributes<MigrationCollectionAttribute>();
                foreach (var attr in attrs)
                {
                    if (attr.Direction == MigrationDirection.Both ||
                        (isUp && attr.Direction == MigrationDirection.Up) ||
                        (!isUp && attr.Direction == MigrationDirection.Down))
                    {
                        collectionNames.Add(attr.CollectionName);
                    }
                }
            }
        }

        return await CheckAsync(database, collectionNames.Distinct(), cancellationToken);
    }

    // Remove: CreateRoslynWorkspace method
    // Remove: FindCollectionNames method (Roslyn-based)
}
```

#### 3.3 Remove Roslyn Dependencies

Update `AdaskoTheBeAsT.MongoDbMigrations.csproj`:

```xml
<PropertyGroup>
  <!-- Remove this line -->
  <!-- <IncludeMicrosoftCodeAnalysis>true</IncludeMicrosoftCodeAnalysis> -->
</PropertyGroup>

<ItemGroup>
  <!-- Remove these -->
  <!-- <PackageReference Include="Microsoft.CodeAnalysis" Version="5.0.0" /> -->
  
  <!-- Add reference to abstractions -->
  <ProjectReference Include="..\AdaskoTheBeAsT.MongoDbMigrations.Abstractions\AdaskoTheBeAsT.MongoDbMigrations.Abstractions.csproj" />
</ItemGroup>
```

---

### Phase 4: Collection Name Extraction Logic

**Goal**: Implement compile-time extraction of MongoDB collection names.

#### 4.1 CollectionNameExtractor

```csharp
public static class CollectionNameExtractor
{
    private static readonly HashSet<string> CollectionMethods = new(StringComparer.Ordinal)
    {
        "GetCollection",
        "CreateCollection",
        "CreateCollectionAsync",
        "DropCollection",
        "DropCollectionAsync",
        "RenameCollection",
        "RenameCollectionAsync",
    };

    public static IEnumerable<string> ExtractFromMethod(
        SemanticModel semanticModel,
        MethodDeclarationSyntax method)
    {
        var invocations = method.DescendantNodes()
            .OfType<InvocationExpressionSyntax>();

        foreach (var invocation in invocations)
        {
            var symbolInfo = semanticModel.GetSymbolInfo(invocation);
            if (symbolInfo.Symbol is not IMethodSymbol methodSymbol)
                continue;

            if (!CollectionMethods.Contains(methodSymbol.Name))
                continue;

            // Check if it's from IMongoDatabase
            var containingType = methodSymbol.ContainingType;
            if (!IsMongoDatabase(containingType))
                continue;

            // Extract first string argument
            var arguments = invocation.ArgumentList.Arguments;
            if (arguments.Count > 0)
            {
                var firstArg = arguments[0].Expression;
                if (firstArg is LiteralExpressionSyntax literal &&
                    literal.IsKind(SyntaxKind.StringLiteralExpression))
                {
                    yield return literal.Token.ValueText;
                }
                else
                {
                    // Could be a constant or variable - try to resolve
                    var constantValue = semanticModel.GetConstantValue(firstArg);
                    if (constantValue.HasValue && constantValue.Value is string str)
                    {
                        yield return str;
                    }
                }
            }
        }
    }

    private static bool IsMongoDatabase(INamedTypeSymbol? type)
    {
        while (type != null)
        {
            if (type.Name == "IMongoDatabase" &&
                type.ContainingNamespace.ToString() == "MongoDB.Driver")
                return true;

            foreach (var iface in type.AllInterfaces)
            {
                if (IsMongoDatabase(iface))
                    return true;
            }

            type = type.BaseType;
        }
        return false;
    }
}
```

#### 4.2 Handling Edge Cases

The generator should handle:

| Case | Approach |
|------|----------|
| String literals | Direct extraction |
| `const string` | Resolve via SemanticModel |
| `nameof()` | Resolve via SemanticModel |
| Variables/parameters | Emit diagnostic warning |
| Interpolated strings | Emit diagnostic warning |
| Helper methods | Consider following call chain (optional) |

---

### Phase 5: Diagnostics and Warnings

**Goal**: Provide helpful compiler diagnostics.

#### 5.1 Diagnostic Descriptors

```csharp
public static class DiagnosticDescriptors
{
    public static readonly DiagnosticDescriptor MigrationVersionNotConstant = new(
        id: "MONGO001",
        title: "Migration version must be a constant",
        messageFormat: "Migration '{0}' version property must return a constant value",
        category: "MongoDbMigrations",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor DuplicateMigrationVersion = new(
        id: "MONGO002",
        title: "Duplicate migration version",
        messageFormat: "Migration version {0} is used by multiple migrations: {1}",
        category: "MongoDbMigrations",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor DynamicCollectionName = new(
        id: "MONGO003",
        title: "Dynamic collection name detected",
        messageFormat: "Collection name in '{0}' method could not be determined at compile time. Consider using [MigrationCollection] attribute.",
        category: "MongoDbMigrations",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor MigrationMissingVersion = new(
        id: "MONGO004",
        title: "Migration missing Version property",
        messageFormat: "Migration '{0}' does not have a valid Version property",
        category: "MongoDbMigrations",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);
}
```

---

### Phase 6: Package Configuration

**Goal**: Configure NuGet package to include generator as analyzer.

#### 6.1 Main Package Structure

```xml
<!-- AdaskoTheBeAsT.MongoDbMigrations.nuspec or .csproj PackageReference -->
<ItemGroup>
  <!-- Include generator as analyzer -->
  <None Include="..\AdaskoTheBeAsT.MongoDbMigrations.SourceGenerators\bin\$(Configuration)\netstandard2.0\AdaskoTheBeAsT.MongoDbMigrations.SourceGenerators.dll"
        Pack="true"
        PackagePath="analyzers/dotnet/cs"
        Visible="false" />
</ItemGroup>
```

#### 6.2 Alternative: Separate Packages

Option to ship as separate packages:

- `AdaskoTheBeAsT.MongoDbMigrations.Abstractions` - Interfaces only
- `AdaskoTheBeAsT.MongoDbMigrations` - Main library
- `AdaskoTheBeAsT.MongoDbMigrations.SourceGenerators` - Optional generator

---

## Migration Path for Existing Users

### Backwards Compatibility

1. **Reflection fallback**: Keep reflection-based discovery as fallback
2. **Roslyn validation optional**: Make schema validation via Roslyn opt-in via separate package
3. **Attribute-based collections**: Allow manual `[MigrationCollection]` for edge cases

### Deprecation Timeline

| Version | Changes |
|---------|---------|
| 4.0.0 | Add source generator, keep Roslyn as default |
| 4.1.0 | Source generator as default, Roslyn opt-in |
| 5.0.0 | Remove Roslyn dependency entirely |

---

## Testing Strategy

### Unit Tests

1. **Generator output tests**: Verify generated code compiles and is correct
2. **Collection extraction tests**: Test all edge cases for collection name extraction
3. **Diagnostic tests**: Verify correct diagnostics are emitted

### Integration Tests

1. **End-to-end migration**: Test full migration flow with generated registry
2. **Schema validation**: Test schema validation with generated collection metadata
3. **Backwards compatibility**: Test reflection fallback

### Test Project Structure

```
test/
├── unit/
│   ├── AdaskoTheBeAsT.MongoDbMigrations.Test/
│   └── AdaskoTheBeAsT.MongoDbMigrations.SourceGenerators.Test/
│       ├── GeneratorTests.cs
│       ├── CollectionExtractorTests.cs
│       └── DiagnosticTests.cs
└── integ/
    └── AdaskoTheBeAsT.MongoDbMigrations.IntegrationTest/
```

---

## Implementation Checklist

### Phase 1: Abstractions (Est. 2-4 hours)
- [ ] Create `AdaskoTheBeAsT.MongoDbMigrations.Abstractions` project
- [ ] Move `IMigration`, `IAsyncMigration`, `MigrationContext`, `Version`
- [ ] Move `IgnoreMigrationAttribute`
- [ ] Create `MigrationCollectionAttribute`
- [ ] Create `GeneratedMigrationRegistryAttribute`
- [ ] Create `MigrationDescriptor` class
- [ ] Update main project to reference Abstractions
- [ ] Ensure all tests pass

### Phase 2: Source Generator (Est. 8-12 hours)
- [ ] Create `AdaskoTheBeAsT.MongoDbMigrations.SourceGenerators` project
- [ ] Implement `MigrationSourceGenerator` (incremental)
- [ ] Implement `MigrationSyntaxReceiver`
- [ ] Implement `CollectionNameExtractor`
- [ ] Implement `MigrationRegistryGenerator`
- [ ] Add diagnostic descriptors
- [ ] Write unit tests for generator

### Phase 3: Main Library Updates (Est. 4-6 hours)
- [ ] Update `MigrationManager` to use generated registry
- [ ] Update `MongoSchemeValidator` to use generated metadata
- [ ] Remove `MigrationMethodsFinder` (or keep for backwards compat)
- [ ] Remove/make optional Roslyn dependencies
- [ ] Update `Directory.Build.props`
- [ ] Ensure all existing tests pass

### Phase 4: Documentation & Cleanup (Est. 2-4 hours)
- [ ] Update README with source generator usage
- [ ] Add XML documentation to new types
- [ ] Update sample/example projects
- [ ] Performance benchmarking

---

## Risks and Mitigations

| Risk | Impact | Mitigation |
|------|--------|------------|
| Breaking changes for users | High | Maintain backwards compatibility with fallbacks |
| Generator bugs | Medium | Comprehensive testing, incremental rollout |
| Complex collection name patterns | Medium | Diagnostic warnings, manual attribute fallback |
| IDE support issues | Low | Test with VS, VS Code, Rider |

---

## References

- [Source Generators Cookbook](https://github.com/dotnet/roslyn/blob/main/docs/features/source-generators.cookbook.md)
- [Incremental Generators](https://github.com/dotnet/roslyn/blob/main/docs/features/incremental-generators.md)
- [Andrew Lock - Source Generators](https://andrewlock.net/series/creating-a-source-generator/)
