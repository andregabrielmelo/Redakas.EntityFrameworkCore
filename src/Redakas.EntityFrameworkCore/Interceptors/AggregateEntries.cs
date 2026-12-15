using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Redakas.SharedKernel;

namespace Redakas.EntityFrameworkCore.Interceptors;

/// <summary>
/// Finds the aggregate roots a save changes only through an entity inside them, such as an order
/// whose only change is an added line. Those roots' own rows aren't modified, so the interceptors
/// that keep a root's timestamps and version (<see cref="TimestampInterceptor"/>,
/// <see cref="OptimisticLockInterceptor"/>) use this to reach them.
/// </summary>
internal static class AggregateEntries
{
    /// <summary>
    /// The tracked entities of type <paramref name="rootType"/> that an added, modified or deleted
    /// entity in <paramref name="entries"/> is inside, at any depth up to its aggregate root.
    /// </summary>
    public static HashSet<EntityEntry> RootsChangedThroughChildren(
        IReadOnlyList<EntityEntry> entries,
        Type rootType
    )
    {
        var roots = new HashSet<EntityEntry>();
        // Every entity is climbed from once, which also ends a cycle of navigations.
        var visited = new HashSet<EntityEntry>();
        var pending = new Stack<EntityEntry>(
            entries.Where(entry =>
                entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
                && entry.Entity is not IAggregateRoot
            )
        );

        while (pending.TryPop(out var child))
        {
            if (!visited.Add(child))
            {
                continue;
            }
            foreach (var owner in OwnersOf(child, entries))
            {
                if (rootType.IsInstanceOfType(owner.Entity))
                {
                    roots.Add(owner);
                }
                // An aggregate root is the top: what navigates to it is another aggregate.
                if (owner.Entity is not IAggregateRoot)
                {
                    pending.Push(owner);
                }
            }
        }
        return roots;
    }

    /// <summary>
    /// The tracked entities <paramref name="child"/> is directly inside: the principals that
    /// navigate to it, as an order's <c>Lines</c> do. A foreign key the principal doesn't navigate
    /// along (a line's product) is a reference to another aggregate, not ownership. A child that
    /// this save moves or takes out has two: the principal it has now, if any, and the one it had.
    /// </summary>
    private static IEnumerable<EntityEntry> OwnersOf(
        EntityEntry child,
        IReadOnlyList<EntityEntry> entries
    )
    {
        foreach (var foreignKey in child.Metadata.GetForeignKeys())
        {
            if (foreignKey.PrincipalToDependent is null)
            {
                continue;
            }
            var properties = foreignKey.Properties.Select(key => child.Property(key.Name)).ToList();
            var current = properties.Select(property => property.CurrentValue).ToArray();
            var original = properties.Select(property => property.OriginalValue).ToArray();

            foreach (var entry in entries)
            {
                // The principal may be of a type derived from the one the foreign key points at.
                if (!foreignKey.PrincipalEntityType.IsAssignableFrom(entry.Metadata))
                {
                    continue;
                }
                var key = foreignKey
                    .PrincipalKey.Properties.Select(property =>
                        entry.Property(property.Name).CurrentValue
                    )
                    .ToArray();
                if (key.SequenceEqual(current) || key.SequenceEqual(original))
                {
                    yield return entry;
                }
            }
        }
    }
}
