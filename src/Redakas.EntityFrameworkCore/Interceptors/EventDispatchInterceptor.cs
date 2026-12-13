using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Redakas.SharedKernel;

namespace Redakas.EntityFrameworkCore.Interceptors;

/// <summary>
/// Dispatches the domain events of every tracked <see cref="IHasDomainEvents"/> once
/// <c>SaveChanges</c> has succeeded, through the registered <see cref="IDomainEventDispatcher"/>.
/// The changes are already saved at that point, so a failing handler can't undo them: domain
/// events dispatched this way are best-effort, and work that must happen reliably needs a
/// transactional outbox.
/// </summary>
internal sealed class EventDispatchInterceptor(IDomainEventDispatcher domainEventDispatcher)
    : SaveChangesInterceptor
{
    private readonly IDomainEventDispatcher _domainEventDispatcher = domainEventDispatcher;

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default
    )
    {
        await DispatchAsync(eventData.Context).ConfigureAwait(false);
        return await base.SavedChangesAsync(eventData, result, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// A synchronous <c>SaveChanges</c> dispatches too, blocking on the handlers, so its events
    /// aren't silently left on the entities. Prefer saving asynchronously.
    /// </summary>
    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        DispatchAsync(eventData.Context).GetAwaiter().GetResult();
        return base.SavedChanges(eventData, result);
    }

    private Task DispatchAsync(DbContext? context)
    {
        if (context is null)
        {
            return Task.CompletedTask;
        }

        IHasDomainEvents[] entitiesWithEvents =
        [
            .. context
                .ChangeTracker.Entries<IHasDomainEvents>()
                .Select(entry => entry.Entity)
                .Where(entity => entity.DomainEvents.Count > 0),
        ];

        return entitiesWithEvents.Length == 0
            ? Task.CompletedTask
            : _domainEventDispatcher.DispatchAndClearEvents(entitiesWithEvents);
    }
}
