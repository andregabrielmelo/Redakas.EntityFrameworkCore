namespace Redakas.EntityFrameworkCore.Behaviors;

/// <summary>
/// An entity whose creation and last change times are kept by the persistence layer: it sets
/// <see cref="CreatedAtUtc"/> when the entity is added and moves <see cref="UpdatedAtUtc"/>
/// forward on every save that changes it, or (for an aggregate root) any entity inside it.
/// An entity opts in by implementing it and declaring both properties with a private setter,
/// which the persistence layer writes through:
/// <c>public DateTimeOffset CreatedAtUtc { get; private set; }</c>. The domain never sets them.
/// </summary>
/// <remarks>Redakas.EntityFrameworkCore's timestamp interceptor implements this for EF Core.</remarks>
public interface IHasTimestamps
{
    DateTimeOffset CreatedAtUtc { get; }

    DateTimeOffset UpdatedAtUtc { get; }
}
