using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Redakas.EntityFrameworkCore.Interceptors;
using Redakas.SharedKernel;

namespace Redakas.EntityFrameworkCore;

/// <summary>
/// Registers the aggregate interceptors as scoped <see cref="ISaveChangesInterceptor"/>s. EF Core
/// runs interceptors in the order they're added to the context, so register them in this order
/// (<see cref="AddAggregateInterceptors"/> does): timestamps, then the version, then events. Add
/// them to the context from the container:
/// <code>
/// services.AddDbContext&lt;AppDbContext&gt;((provider, options) =&gt; options
///     .UseNpgsql(connectionString)
///     .AddInterceptors(provider.GetServices&lt;ISaveChangesInterceptor&gt;()));
/// </code>
/// Registering one twice adds it once.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Keeps <see cref="IHasTimestamps"/>: both times on an added entity, <c>UpdatedAtUtc</c> on a
    /// changed one, and on an aggregate root changed only through an entity inside it. Uses the
    /// registered <see cref="TimeProvider"/>, or <see cref="TimeProvider.System"/>.
    /// </summary>
    public static IServiceCollection AddTimestampInterceptor(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddEnumerable(
            ServiceDescriptor.Scoped<ISaveChangesInterceptor, TimestampInterceptor>()
        );
        return services;
    }

    /// <summary>
    /// Raises <see cref="IHasOptimisticLock.Version"/> by one on every save that changes the
    /// aggregate, its own row or an entity inside it. The entity's configuration must still mark
    /// the version <c>IsConcurrencyToken()</c>.
    /// </summary>
    public static IServiceCollection AddOptimisticLockInterceptor(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddEnumerable(
            ServiceDescriptor.Scoped<ISaveChangesInterceptor, OptimisticLockInterceptor>()
        );
        return services;
    }

    /// <summary>
    /// Dispatches domain events after each successful save through the
    /// <see cref="IDomainEventDispatcher"/>, which the application registers (Redakas.Mediator's
    /// <c>AddMediatorDomainEventDispatcher()</c>, or its own).
    /// </summary>
    public static IServiceCollection AddDomainEventInterceptor(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddEnumerable(
            ServiceDescriptor.Scoped<ISaveChangesInterceptor, EventDispatchInterceptor>()
        );
        return services;
    }

    /// <summary>
    /// All three, in the order that matters: timestamps, then the version, then events (events
    /// run after the save, and see the saved timestamps and version).
    /// </summary>
    public static IServiceCollection AddAggregateInterceptors(this IServiceCollection services) =>
        services
            .AddTimestampInterceptor()
            .AddOptimisticLockInterceptor()
            .AddDomainEventInterceptor();
}
