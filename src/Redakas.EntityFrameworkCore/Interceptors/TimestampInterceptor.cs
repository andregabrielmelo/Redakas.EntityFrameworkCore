using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Redakas.SharedKernel;

namespace Redakas.EntityFrameworkCore.Interceptors;

/// <summary>
/// Sets <see cref="IHasTimestamps"/> before each save, to the save's time: both timestamps on an
/// added entity, and <c>UpdatedAtUtc</c> on a changed one. A change to an entity inside an
/// aggregate (an order's line) also sets its root's <c>UpdatedAtUtc</c>, so it says when the
/// aggregate last changed. Concurrency isn't this interceptor's job:
/// <see cref="OptimisticLockInterceptor"/> raises the aggregate's version, which writes
/// the root's row even when the clock hasn't moved.
/// </summary>
internal sealed class TimestampInterceptor(TimeProvider time) : SaveChangesInterceptor
{
    private readonly TimeProvider _time = time;

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result
    )
    {
        SetTimestamps(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default
    )
    {
        SetTimestamps(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void SetTimestamps(DbContext? context)
    {
        if (context is null)
        {
            return;
        }
        var now = _time.GetUtcNow();
        var entries = context.ChangeTracker.Entries().ToList();

        // Roots whose aggregate changed only through an entity inside it.
        var touchedRoots = AggregateEntries.RootsChangedThroughChildren(
            entries,
            typeof(IHasTimestamps)
        );

        foreach (var entry in entries.Where(entry => entry.Entity is IHasTimestamps))
        {
            if (entry.State == EntityState.Added)
            {
                entry.Property(nameof(IHasTimestamps.CreatedAtUtc)).CurrentValue = now;
                entry.Property(nameof(IHasTimestamps.UpdatedAtUtc)).CurrentValue = now;
            }
            else if (entry.State == EntityState.Modified || touchedRoots.Contains(entry))
            {
                entry.Property(nameof(IHasTimestamps.UpdatedAtUtc)).CurrentValue = now;
            }
        }
    }
}
