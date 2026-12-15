namespace Redakas.EntityFrameworkCore.Behaviors;

/// <summary>
/// An aggregate under optimistic locking: an application-managed version that the persistence
/// layer raises on every save that changes the aggregate, its root or anything inside it (an item
/// added to a list raises the list's version). An entity opts in by implementing it and declaring
/// <see cref="Version"/> with a private setter: <c>public int Version { get; private set; } = 1;</c>.
/// The domain never changes it.
/// </summary>
/// <remarks>
/// Implementing it doesn't configure the database: with EF Core, the entity's configuration marks
/// <see cref="Version"/> with <c>IsConcurrencyToken()</c>, and Redakas.EntityFrameworkCore's
/// optimistic lock interceptor raises it.
/// </remarks>
public interface IHasOptimisticLock
{
    /// <summary>The aggregate's version: 1 when it's created, then raised by each save that changes it.</summary>
    int Version { get; }
}
