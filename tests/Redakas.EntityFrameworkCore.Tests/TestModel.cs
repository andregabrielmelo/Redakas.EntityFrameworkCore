namespace Redakas.EntityFrameworkCore.Tests;

internal sealed record OrderPlaced(Guid OrderId) : DomainEventBase;

/// <summary>An aggregate root with timestamps, a version and domain events.</summary>
internal class Order : EntityBase<Guid>, IAggregateRoot, IHasTimestamps, IHasOptimisticLock
{
    private readonly List<OrderLine> _lines = [];

    private readonly List<OrderNote> _notes = [];

    public string Customer { get; private set; } = "";

    public IReadOnlyList<OrderLine> Lines => _lines;

    public IReadOnlyList<OrderNote> Notes => _notes;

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

    public void MoveLinesTo(Order other)
    {
        other._lines.AddRange(_lines);
        _lines.Clear();
    }

    public void AddNote(string text) => _notes.Add(new OrderNote(Guid.CreateVersion7(), text));

    public void RemoveNotes() => _notes.Clear();
}

/// <summary>A root derived from another, stored in the same table (TPH).</summary>
internal sealed class RushOrder : Order
{
    public static RushOrder PlaceRush(string customer)
    {
        var order = new RushOrder { Id = Guid.CreateVersion7() };
        order.Rename(customer);
        return order;
    }
}

/// <summary>An entity inside the order: the order navigates to it.</summary>
internal sealed class OrderLine(Guid id, Guid orderId, Guid productId, int quantity)
{
    public Guid Id { get; private set; } = id;

    public Guid OrderId { get; private set; } = orderId;

    /// <summary>A reference to another aggregate: the product doesn't navigate to its lines.</summary>
    public Guid ProductId { get; private set; } = productId;

    public int Quantity { get; set; } = quantity;

    /// <summary>Entities two levels inside the order.</summary>
    public List<LineDiscount> Discounts { get; } = [];
}

/// <summary>An entity inside an order's line.</summary>
internal sealed class LineDiscount(Guid id, int percent)
{
    public Guid Id { get; private set; } = id;

    public int Percent { get; set; } = percent;
}

/// <summary>An entity inside the order whose foreign key is optional, so removing it keeps its row.</summary>
internal sealed class OrderNote(Guid id, string text)
{
    public Guid Id { get; private set; } = id;

    public Guid? OrderId { get; private set; }

    public string Text { get; set; } = text;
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
            order.HasMany(o => o.Notes).WithOne().HasForeignKey(note => note.OrderId);
            order.Navigation(o => o.Notes).HasField("_notes");
        });
        modelBuilder.Entity<RushOrder>();
        modelBuilder.Entity<OrderNote>().Property(note => note.Id).ValueGeneratedNever();
        modelBuilder.Entity<OrderLine>(line =>
        {
            line.Property(l => l.Id).ValueGeneratedNever();
            line.HasMany(l => l.Discounts).WithOne().IsRequired();
        });
        modelBuilder.Entity<LineDiscount>().Property(d => d.Id).ValueGeneratedNever();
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
