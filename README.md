# Redakas.EntityFrameworkCore

EF Core interceptors for aggregates built on Redakas.SharedKernel. Provider-independent, and
independent of how events are published: they go through the kernel's `IDomainEventDispatcher`
port. Everything is in the `Redakas.EntityFrameworkCore.Behaviors` namespace.

| Registration | What it does |
|---|---|
| `AddTimestampInterceptor()` | sets `IHasTimestamps`: both times on an added entity, `UpdatedAtUtc` on a changed one, and on a root changed only through an entity inside it. Uses the registered `TimeProvider`, or the system clock |
| `AddOptimisticLockInterceptor()` | raises `IHasOptimisticLock.Version` by one (its original value plus one) on every save that changes the aggregate, its own row or an entity inside it; a save that changes nothing leaves it |
| `AddDomainEventInterceptor()` | after a successful save, dispatches every tracked `IHasDomainEvents`' events through the registered `IDomainEventDispatcher` |
| `AddAggregateInterceptors()` | all three, in the order that matters: timestamps, version, events |

```csharp
using Redakas.EntityFrameworkCore.Behaviors;

services.AddAggregateInterceptors();
services.AddMediatorDomainEventDispatcher();   // Redakas.Mediator, or register your own IDomainEventDispatcher
services.AddDbContext<AppDbContext>((provider, options) => options
    .UseNpgsql(connectionString)
    .AddInterceptors(provider.GetServices<ISaveChangesInterceptor>()));
```

EF Core runs interceptors in the order they're added, so register them one by one in that order
too. Registering one twice adds it once. The interceptors are internal: the registration methods
are the API.

## The markers an entity implements

The package also defines the two interfaces its interceptors look for:

| Type | Purpose |
|---|---|
| `IHasTimestamps` | an entity whose `CreatedAtUtc`/`UpdatedAtUtc` the persistence layer keeps |
| `IHasOptimisticLock` | an aggregate whose `Version` the persistence layer raises on every save that changes it |

They live here, not in Redakas.SharedKernel, because only a persistence layer gives them meaning. A
domain project that must not reference EF Core declares its own copies instead. These interceptors
don't recognize the copies, so its persistence layer needs interceptors of its own too.

## What it needs from your model

- **"Inside the aggregate" means navigated to.** A child belongs to a root when the root has a
  navigation to it (`Order.Lines`), or to an entity that does, at any depth (`Order.Lines`'
  `Discounts`). A foreign key the principal doesn't navigate along (a line's product) is a
  reference to another aggregate, and changing that one leaves the order alone.
- **Roots are marked `IAggregateRoot`, and tracked.** A change is followed up to the first
  `IAggregateRoot`, through tracked entities only, so load the whole aggregate, and both roots when
  an entity moves from one to the other.
- **A many-to-many link isn't a change to either side.** Adding or removing one through skip
  navigations (`HasMany().WithMany()`) changes neither root's version nor its timestamps, since
  nothing says which side owns the link. When one does, map the link as an entity inside that root.
- **The version is a concurrency token.** Mark it in the configuration:
  `builder.Property(o => o.Version).IsConcurrencyToken();`. A save from a stale copy then fails with
  `DbUpdateConcurrencyException`; turning that into your own exception or a 409 is the
  application's job.
- **Timestamps and version have private setters**, which EF writes through. The domain never sets
  them.
- **Events are best-effort:** they're dispatched after the save, so a failing handler can't undo it.

## What stays in your application

Value converters (Vogen, smart enums), translating provider exceptions (a Postgres unique
violation), entity configurations and migrations.

## Upgrading from 1.x

2.0 moves every public type to `Redakas.EntityFrameworkCore.Behaviors`. Nothing else changes:

| Type | Namespace in 1.x |
|---|---|
| `IHasTimestamps`, `IHasOptimisticLock` | `Redakas.SharedKernel` |
| `ServiceCollectionExtensions` (`AddAggregateInterceptors()` and the others) | `Redakas.EntityFrameworkCore` |

Add `using Redakas.EntityFrameworkCore.Behaviors;` where they're used, and recompile anything built
against 1.x.

Copied from Cartly at `24db868` (`Infrastructure/Data/Interceptors`). The event interceptor now
works on any `DbContext` and finds entities by `IHasDomainEvents`.
