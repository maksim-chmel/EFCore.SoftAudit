# EFCore.SoftAudit

[![CI](https://github.com/maksim-chmel/EFCore.SoftAudit/actions/workflows/ci.yml/badge.svg)](https://github.com/maksim-chmel/EFCore.SoftAudit/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/v/EFCore.SoftAudit.svg)](https://www.nuget.org/packages/EFCore.SoftAudit)

**Website:** https://maksim-chmel.github.io/EFCore.SoftAudit/

A lightweight extension for [Entity Framework Core](https://learn.microsoft.com/en-us/ef/core/) that adds **audit fields** and **soft delete** with minimal setup.

Implement two marker interfaces on your entities, then either inherit from `AuditableDbContext` or plug the interceptor into any existing `DbContext` (including `IdentityDbContext`).

## Features

- **Automatic audit fields** on create and update (`CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`)
- **Soft delete** — `Remove()` sets `IsDeleted = true` and issues an `UPDATE` of only the soft-delete columns instead of a `DELETE`
- **Global query filter** — soft-deleted entities are hidden from queries, including in inheritance hierarchies (TPH/TPT/TPC)
- **Works with your own query filters** — a filter you configure (e.g. multi-tenancy) is combined with the soft-delete filter, not replaced
- **Owned types are kept** — `OwnsOne`/`OwnsMany` data survives a soft delete
- **Restore** — `Restore()` / `RestoreRange()` undo a soft delete without touching related entities
- **Query extensions** — `WithDeleted()` and `OnlyDeleted()`
- **No base class required** — `UseSoftAudit()` interceptor + `AddSoftDeleteQueryFilters()` convention
- **Pluggable user and time** via `ICurrentUserProvider` and `ITimeProvider` (backed by `System.TimeProvider`)
- **.NET 8 and .NET 10** (EF Core 8.0.10+ and EF Core 10); the .NET 10 build is API-compatible with EF Core 11

## Packages

| Package | Use it when |
|---|---|
| [`EFCore.SoftAudit`](https://www.nuget.org/packages/EFCore.SoftAudit) | ASP.NET Core apps: `AuditableDbContext`, `AddSoftAudit()`, current user from `HttpContext`. Includes `EFCore.SoftAudit.Core`. |
| [`EFCore.SoftAudit.Core`](https://www.nuget.org/packages/EFCore.SoftAudit.Core) | Workers, console apps, libraries — anything without ASP.NET Core. Interfaces, interceptor, query filters, restore. |

```bash
dotnet add package EFCore.SoftAudit
```

## Quick start

### 1. Implement the interfaces

```csharp
using EFCore.SoftAudit.Interfaces;

public class Order : IAuditable, ISoftDeletable
{
    public int Id { get; set; }
    public string? Name { get; set; }

    // IAuditable
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public string? UpdatedBy { get; set; }

    // ISoftDeletable
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }
}
```

Either interface works on its own: an entity with only `ISoftDeletable` gets soft delete without audit fields; an entity with only `IAuditable` gets audit fields with a normal (hard) delete.

### 2a. Inherit from `AuditableDbContext`

```csharp
using EFCore.SoftAudit;
using EFCore.SoftAudit.Interfaces;
using Microsoft.EntityFrameworkCore;

public class AppDbContext(
    DbContextOptions<AppDbContext> options,
    ICurrentUserProvider? currentUserProvider,
    ITimeProvider? timeProvider)
    : AuditableDbContext(options, currentUserProvider, timeProvider)
{
    public DbSet<Order> Orders => Set<Order>();
}
```

```csharp
// Program.cs — reads ClaimTypes.NameIdentifier from the current HTTP request
builder.Services.AddSoftAudit<AppDbContext>(options =>
    options.UseNpgsql(connectionString));

// Or read another claim, e.g. "sub" for OpenID Connect
builder.Services.AddSoftAudit<AppDbContext>(
    options => options.UseNpgsql(connectionString),
    audit => audit.UserClaimType = "sub");
```

If you override `OnModelCreating` or `ConfigureConventions`, call the `base` method.

### 2b. Or keep your own base class (e.g. `IdentityDbContext`)

```csharp
public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<AppUser>(options)
{
    public DbSet<Order> Orders => Set<Order>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        => configurationBuilder.AddSoftDeleteQueryFilters();
}
```

```csharp
builder.Services.AddSoftAuditServices(); // IHttpContextAccessor, ICurrentUserProvider, ITimeProvider
builder.Services.AddDbContext<AppDbContext>((sp, options) => options
    .UseNpgsql(connectionString)
    .UseSoftAudit(sp));
```

`AddSoftDeleteQueryFilters()` runs after `OnModelCreating`, so it doesn't matter where you configure your other filters. If you prefer, call `modelBuilder.ApplySoftDeleteQueryFilters()` at the end of `OnModelCreating` instead.

### Without ASP.NET Core (workers, console apps, tests)

Reference `EFCore.SoftAudit.Core` and provide the user yourself:

```csharp
services.AddSoftAuditCore();                                  // ITimeProvider
services.AddSingleton<ICurrentUserProvider, SystemUserProvider>(); // your implementation
services.AddDbContext<AppDbContext>((sp, o) => o.UseSqlite(cs).UseSoftAudit(sp));
```

Existing registrations always win: `AddSoftAudit*` only registers `ITimeProvider` and `ICurrentUserProvider` if you haven't. In tests, registering a `System.TimeProvider` (such as `FakeTimeProvider` from `Microsoft.Extensions.TimeProvider.Testing`) is enough — the default `ITimeProvider` uses it.

## How it works

### Audit fields (`IAuditable`)

| Event  | Fields set               |
|--------|--------------------------|
| Insert | `CreatedAt`, `CreatedBy` |
| Update | `UpdatedAt`, `UpdatedBy` |

On update, an empty `CreatedAt`/`CreatedBy` (for example from a detached entity built from a DTO and passed to `Update()`) is not written, so the stored creation data is kept. Setting a non-empty value explicitly still updates it.

### Soft delete (`ISoftDeletable`)

`Remove(entity)` does **not** issue a SQL `DELETE`. Instead the entity gets `IsDeleted = true`, `DeletedAt = <UTC now>`, `DeletedBy = <current user>`, and the `UPDATE` writes only those columns (plus any property you changed before calling `Remove`). Owned entities stay as they are.

A global query filter hides soft-deleted entities. It is applied on the root of each inheritance hierarchy; if only some derived types implement `ISoftDeletable`, only those are filtered. On EF Core 10 the filter is named `SoftAuditDefaults.SoftDeleteFilterName` when no other unnamed filter is configured on the entity.

### Querying soft-deleted entities

```csharp
var all = await db.Orders.WithDeleted().ToListAsync();     // active + deleted
var deleted = await db.Orders.OnlyDeleted().ToListAsync(); // deleted only
```

> **Note:** `WithDeleted()` and `OnlyDeleted()` call `IgnoreQueryFilters()`, which removes **all** query filters, including e.g. multi-tenancy filters. On EF Core 10 you can ignore only the soft-delete filter:
>
> ```csharp
> db.Orders.IgnoreQueryFilters([SoftAuditDefaults.SoftDeleteFilterName])
> ```
>
> This works with `AuditableDbContext` or `AddSoftDeleteQueryFilters()` when the entity has no other *unnamed* filter. If it has one, the two are combined into that unnamed filter, because EF Core does not allow mixing unnamed and named filters on one entity.

### Restoring soft-deleted entities

```csharp
db.Restore(order);
db.RestoreRange(orders);
await db.SaveChangesAsync();
```

Restore clears `IsDeleted`, `DeletedAt` and `DeletedBy` and marks only those columns as modified; related entities are not attached or changed. If the entity also implements `IAuditable`, `UpdatedAt`/`UpdatedBy` are stamped on save. `Restore` is available on any `DbContext`.

Prefer `FirstOrDefaultAsync` over `FindAsync` when loading by id — `FindAsync` may return soft-deleted entities already tracked by the context.

## Limitations

- `ExecuteDelete()` and `ExecuteUpdate()` bypass `SaveChanges`, so soft delete and audit fields do not apply.
- Cascade delete: when you remove a principal, EF marks its loaded dependents as deleted. Dependents that implement `ISoftDeletable` are soft-deleted too; dependents that don't are **hard-deleted**, even though the principal row stays. Make such dependents `ISoftDeletable` or change the delete behavior.
- `UpdatedAt` is set on any `Modified` entity, even without business property changes.
- `CreatedAt` is always set on insert, overwriting any value you assign.

## Upgrading

1.3.0 is backward compatible with 1.2.x: no code changes are needed, and the public API is checked against 1.2.0 on every build. See [CHANGELOG.md](CHANGELOG.md) for behavior fixes.

## Sample API

`samples/SampleApi` is a minimal API with SQLite:

```bash
dotnet run --project samples/SampleApi
```

| Method | Endpoint                | Description                 |
|--------|-------------------------|-----------------------------|
| POST   | `/orders`               | Create an order             |
| GET    | `/orders`               | List active orders          |
| DELETE | `/orders/{id}`          | Soft-delete an order        |
| GET    | `/orders/deleted`       | List soft-deleted orders    |
| POST   | `/orders/{id}/restore`  | Restore a soft-deleted order|

The OpenAPI document is at `/openapi/v1.json` in Development.

## Development

```
EFCore.SoftAudit/
├── src/
│   ├── EFCore.SoftAudit.Core/   # interfaces, rules, interceptor, query filters (no ASP.NET Core)
│   └── EFCore.SoftAudit/        # AuditableDbContext, HttpCurrentUserProvider, AddSoftAudit
├── tests/EFCore.SoftAudit.Tests # xUnit, InMemory + SQLite, net8.0 and net10.0
└── samples/SampleApi
```

```bash
dotnet test     # requires the .NET 10 SDK and the .NET 8 runtime
dotnet pack     # also validates the public API against the published 1.2.0 package
```

Releases are published by CI when a `v*` tag is pushed.

## License

MIT
