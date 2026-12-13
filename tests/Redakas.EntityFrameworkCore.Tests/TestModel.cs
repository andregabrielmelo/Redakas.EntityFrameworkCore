namespace Redakas.EntityFrameworkCore.Tests;

internal sealed record OrderPlaced(Guid OrderId) : DomainEventBase;

/// <summary>An aggregate root with timestamps, a version and domain events.</summary>
internal sealed class Order : EntityBase<Guid>, IAggregateRoot, IHasTimestamps, IHasOptimisticLock
{
    private readonly List<OrderLine> _lines = [];

    public string Customer { get; private set; } = "";

    public IReadOnlyList<OrderLine> Lines => _lines;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public int Version { get; private set; } = 1;

    public static Order Place(string customer)
    {
        var order = new Order { Id = Guid.CreateVersion7(), Customer = customer };
        order.RegisterDomainEvent(new OrderPlaced(order.Id));
        return order;
    }

    public void Rename(string customer) => Customer = customer;

    public OrderLine AddLine(Guid productId, int quantity)
    {
        var line = new OrderLine(Guid.CreateVersion7(), Id, productId, quantity);
        _lines.Add(line);
        return line;
    }

    public void RemoveLine(Guid lineId) => _lines.RemoveAll(line => line.Id == lineId);
}

/// <summary>An entity inside the order: the order navigates to it.</summary>
internal sealed class OrderLine(Guid id, Guid orderId, Guid productId, int quantity)
{
    public Guid Id { get; private set; } = id;

    public Guid OrderId { get; private set; } = orderId;

    /// <summary>A reference to another aggregate: the product doesn't navigate to its lines.</summary>
    public Guid ProductId { get; private set; } = productId;

    public int Quantity { get; set; } = quantity;
}

/// <summary>Another aggregate, with timestamps and a version of its own.</summary>
internal sealed class Product : EntityBase<Guid>, IAggregateRoot, IHasTimestamps, IHasOptimisticLock
{
    public string Name { get; set; } = "";

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public int Version { get; private set; } = 1;
}

internal sealed class ShopContext(DbContextOptions<ShopContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();

    public DbSet<Product> Products => Set<Product>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Order>(order =>
        {
            order.Property(o => o.Id).ValueGeneratedNever();
            order.Property(o => o.Version).IsConcurrencyToken();
            order.HasMany(o => o.Lines).WithOne().HasForeignKey(line => line.OrderId);
            order.Navigation(o => o.Lines).HasField("_lines");
        });
        modelBuilder.Entity<OrderLine>().Property(line => line.Id).ValueGeneratedNever();
        modelBuilder
            .Entity<OrderLine>()
            .HasOne<Product>()
            .WithMany()
            .HasForeignKey(l => l.ProductId);
        modelBuilder.Entity<Product>(product =>
        {
            product.Property(p => p.Id).ValueGeneratedNever();
            product.Property(p => p.Version).IsConcurrencyToken();
        });
    }
}

/// <summary>Records the events it's given, as a real dispatcher would publish them.</summary>
internal sealed class RecordingDispatcher : IDomainEventDispatcher
{
    public List<IDomainEvent> Dispatched { get; } = [];

    public Task DispatchAndClearEvents(IEnumerable<IHasDomainEvents> entitiesWithEvents)
    {
        foreach (var entity in entitiesWithEvents)
        {
            Dispatched.AddRange(entity.DomainEvents);
            entity.ClearDomainEvents();
        }
        return Task.CompletedTask;
    }
}
