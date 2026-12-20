# MongoDbMigrations Improvement Plan

## Overview
This document outlines planned improvements for the AdaskoTheBeAsT.MongoDbMigrations library, organized by priority and complexity.

---

## Phase 1: Quick Wins (Low Risk, High Value)

### 1.1 Fix Package Metadata
**Status:** [x] Complete
**Files:** `src/AdaskoTheBeAsT.MongoDbMigrations/AdaskoTheBeAsT.MongoDbMigrations.csproj`

- [ ] Update `PackageProjectUrl` to GitHub URL
- [ ] Update `RepositoryUrl` to GitHub URL
- [ ] Update `Copyright` to 2018-2025
- [ ] Bump version to 3.0.0 (breaking async changes)
- [ ] Update `PackageReleaseNotes` URL

### 1.2 Make InterimSteps Non-Nullable
**Status:** [x] Complete
**Files:** `src/AdaskoTheBeAsT.MongoDbMigrations/Core/Contracts/MigrationResult.cs`

- [ ] Change `IList<InterimMigrationResult>?` to `IList<InterimMigrationResult>`
- [ ] Initialize with empty list by default
- [ ] Remove null-forgiving operators from test code

---

## Phase 2: API Improvements (Medium Complexity)

### 2.1 Add Async Migration Interface
**Status:** [x] Complete
**Files:** 
- `src/AdaskoTheBeAsT.MongoDbMigrations/Core/Contracts/IAsyncMigration.cs` (new)
- `src/AdaskoTheBeAsT.MongoDbMigrations/MigrationEngine.cs`

```csharp
public interface IAsyncMigration : IMigration
{
    Task UpAsync(MigrationContext context);
    Task DownAsync(MigrationContext context);
}
```

- [ ] Create `IAsyncMigration` interface
- [ ] Update `MigrationEngine.RunInternalAsync` to detect and call async methods
- [ ] Add documentation

### 2.2 Add Dry Run Mode
**Status:** [x] Complete
**Files:**
- `src/AdaskoTheBeAsT.MongoDbMigrations/Core/Contracts/IMigrationRunner.cs`
- `src/AdaskoTheBeAsT.MongoDbMigrations/MigrationEngine.cs`
- `src/AdaskoTheBeAsT.MongoDbMigrations/Core/Contracts/MigrationResult.cs`

- [ ] Add `UseDryRun(bool enabled)` method to interface
- [ ] Add `IsDryRun` property to `MigrationResult`
- [ ] Skip actual migration execution when dry run enabled
- [ ] Still return what would be executed

### 2.3 Add Migration Hooks
**Status:** [x] Complete
**Files:**
- `src/AdaskoTheBeAsT.MongoDbMigrations/Core/Contracts/IMigrationRunner.cs`
- `src/AdaskoTheBeAsT.MongoDbMigrations/MigrationEngine.cs`

- [ ] Add `UseBeforeMigration(Action<IMigration> action)` method
- [ ] Add `UseAfterMigration(Action<IMigration, bool> action)` method
- [ ] Call hooks at appropriate points in `RunInternalAsync`

### 2.4 Add Version Range Support
**Status:** [x] Complete
**Files:**
- `src/AdaskoTheBeAsT.MongoDbMigrations/Core/Contracts/IMigrationRunner.cs`
- `src/AdaskoTheBeAsT.MongoDbMigrations/MigrationEngine.cs`

- [ ] Add `RunAsync(int stepsBack)` for "rollback N versions"
- [ ] Add helper method to calculate target version

---

## Phase 3: Architecture Improvements (Higher Complexity)

### 3.1 Dependency Injection Support
**Status:** [ ] Pending
**Files:**
- `src/AdaskoTheBeAsT.MongoDbMigrations/Core/Contracts/IMigrationManager.cs` (new)
- `src/AdaskoTheBeAsT.MongoDbMigrations/Core/Contracts/IDatabaseManager.cs` (new)
- `src/AdaskoTheBeAsT.MongoDbMigrations/Core/MigrationManager.cs`
- `src/AdaskoTheBeAsT.MongoDbMigrations/Core/DatabaseManager.cs`
- `src/AdaskoTheBeAsT.MongoDbMigrations/MigrationEngine.cs`

- [ ] Extract `IMigrationManager` interface
- [ ] Extract `IDatabaseManager` interface
- [ ] Add DI-friendly constructor to `MigrationEngine`
- [ ] Keep fluent API for backward compatibility

### 3.2 Logging Support
**Status:** [ ] Pending
**Files:**
- `src/AdaskoTheBeAsT.MongoDbMigrations/MigrationEngine.cs`
- `src/AdaskoTheBeAsT.MongoDbMigrations/AdaskoTheBeAsT.MongoDbMigrations.csproj`

- [ ] Add `Microsoft.Extensions.Logging.Abstractions` package reference
- [ ] Add `ILogger?` parameter to constructor
- [ ] Add logging at key points (migration start/end, errors)
- [ ] Keep optional (null logger = no logging)

### 3.3 Retry Logic with Polly
**Status:** [ ] Pending
**Files:**
- `src/AdaskoTheBeAsT.MongoDbMigrations/Core/Contracts/IMigrationRunner.cs`
- `src/AdaskoTheBeAsT.MongoDbMigrations/MigrationEngine.cs`
- `src/AdaskoTheBeAsT.MongoDbMigrations/AdaskoTheBeAsT.MongoDbMigrations.csproj`

- [ ] Add optional `Polly` package reference
- [ ] Add `UseRetryPolicy(IAsyncPolicy policy)` method
- [ ] Wrap migration execution with retry policy

---

## Phase 4: Code Quality & Testing

### 4.1 Add Unit Tests
**Status:** [ ] Pending
**Files:** `test/unit/AdaskoTheBeAsT.MongoDbMigrations.UnitTest/` (new project)

- [ ] Create unit test project
- [ ] Add tests for `Version` struct
- [ ] Add tests for `MigrationManager`
- [ ] Add tests for `DatabaseManager` (with mocked MongoDB)
- [ ] Add tests for exception scenarios

### 4.2 Remove Newtonsoft.Json Dependency
**Status:** [ ] Pending
**Files:** `src/AdaskoTheBeAsT.MongoDbMigrations/AdaskoTheBeAsT.MongoDbMigrations.csproj`

- [ ] Analyze if Newtonsoft.Json is actually used
- [ ] If only transitive, remove explicit reference
- [ ] If used, evaluate migration to System.Text.Json

### 4.3 SSH Key Security Review
**Status:** [ ] Pending
**Files:** `src/AdaskoTheBeAsT.MongoDbMigrations/MigrationEngine.cs`

- [ ] Review `UseSshTunnel` implementation
- [ ] Ensure private key is properly cleared from memory
- [ ] Consider `SecureString` or similar for passphrase

---

## Implementation Order

1. **Phase 1.1** - Fix Package Metadata
2. **Phase 1.2** - Make InterimSteps Non-Nullable
3. **Phase 2.1** - Add Async Migration Interface
4. **Phase 2.2** - Add Dry Run Mode
5. **Phase 2.3** - Add Migration Hooks
6. **Phase 2.4** - Add Version Range Support
7. **Phase 3.1** - Dependency Injection Support
8. **Phase 3.2** - Logging Support
9. **Phase 3.3** - Retry Logic
10. **Phase 4.1** - Add Unit Tests
11. **Phase 4.2** - Remove Newtonsoft.Json
12. **Phase 4.3** - SSH Key Security Review

---

## Notes

- Each phase should be completed with passing build
- Breaking changes documented in README.md
- Consider creating GitHub issues for tracking
