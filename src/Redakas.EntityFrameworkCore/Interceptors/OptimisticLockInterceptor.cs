using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Redakas.SharedKernel;

namespace Redakas.EntityFrameworkCore.Interceptors;

/// <summary>
/// Raises the version of every <see cref="IHasOptimisticLock"/> aggregate a save changes:
/// one whose own row is modified, or one that's changed only through an entity inside it (an order
/// whose only change is an added, changed or removed line), so the root's row is always
/// written and EF Core's check on the version guards the whole aggregate. A save that loses a race
/// is EF Core's <c>DbUpdateConcurrencyException</c>.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>An idempotent repeat changes nothing EF can see, so the version stays.</item>
/// <item>An added aggregate keeps its initial version (1), and a deleted one isn't changed: EF
/// checks its original version on <c>DELETE</c> anyway.</item>
/// <item>The new version is the original one plus one, never the current one plus one, so a save
/// that runs again (a retried transient failure) still raises it by one.</item>
/// </list>
/// </remarks>
internal sealed class OptimisticLockInterceptor : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result
    )
    {
        RaiseVersions(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default
    )
    {
        RaiseVersions(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private static void RaiseVersions(DbContext? context)
    {
        if (context is null)
        {
            return;
        }
        var entries = context.ChangeTracker.Entries().ToList();
        var changedThroughChildren = AggregateEntries.RootsChangedThroughChildren(
            entries,
            typeof(IHasOptimisticLock)
        );

        foreach (var entry in entries.Where(entry => entry.Entity is IHasOptimisticLock))
        {
            if (
                entry.State == EntityState.Modified
                || (entry.State == EntityState.Unchanged && changedThroughChildren.Contains(entry))
            )
            {
                var version = entry.Property(nameof(IHasOptimisticLock.Version));
                version.CurrentValue = (int)version.OriginalValue! + 1;
            }
        }
    }
}
