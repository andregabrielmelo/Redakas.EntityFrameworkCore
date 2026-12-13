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
    /// The tracked roots of type <paramref name="rootType"/> that own an added, modified or
    /// deleted entity in <paramref name="entries"/>.
    /// </summary>
    public static HashSet<EntityEntry> RootsChangedThroughChildren(
        IReadOnlyList<EntityEntry> entries,
        Type rootType
    ) =>
        entries
            .Where(entry =>
                entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted
                && entry.Entity is not IAggregateRoot
            )
            .SelectMany(child => RootsOf(child, entries, rootType))
            .ToHashSet();

    /// <summary>
    /// The tracked roots <paramref name="child"/> belongs to: principals of type
    /// <paramref name="rootType"/> that navigate to it, as an order's <c>Lines</c> do. A foreign
    /// key the principal doesn't navigate along (a line's product) is a reference to another
    /// aggregate, not ownership.
    /// </summary>
    private static IEnumerable<EntityEntry> RootsOf(
        EntityEntry child,
        IReadOnlyList<EntityEntry> entries,
        Type rootType
    )
    {
        foreach (var foreignKey in child.Metadata.GetForeignKeys())
        {
            if (
                foreignKey.PrincipalToDependent is null
                || !rootType.IsAssignableFrom(foreignKey.PrincipalEntityType.ClrType)
            )
            {
                continue;
            }
            var keyValues = foreignKey
                .Properties.Select(property => child.Property(property.Name).CurrentValue)
                .ToArray();
            var root = entries.FirstOrDefault(entry =>
                entry.Metadata == foreignKey.PrincipalEntityType
                && foreignKey
                    .PrincipalKey.Properties.Select(property =>
                        entry.Property(property.Name).CurrentValue
                    )
                    .SequenceEqual(keyValues)
            );
            if (root is not null)
            {
                yield return root;
            }
        }
    }
}
