using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Redakas.EntityFrameworkCore.Tests;

/// <summary>
/// A database of its own, with the interceptors registered as an application would: through the
/// container, then added to the context.
/// </summary>
internal sealed class ShopDatabase(ServiceProvider provider, FakeTimeProvider time)
    : IAsyncDisposable
{
    private readonly ServiceProvider _provider = provider;

    public FakeTimeProvider Time { get; } = time;

    public RecordingDispatcher Dispatcher =>
        (RecordingDispatcher)_provider.GetRequiredService<IDomainEventDispatcher>();

    public static async Task<ShopDatabase> CreateAsync(PostgresFixture postgres)
    {
        var connectionString = postgres.NewDatabase();
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
        var services = new ServiceCollection();
        services.AddSingleton<TimeProvider>(time);
        services.AddSingleton<IDomainEventDispatcher, RecordingDispatcher>();
        services.AddAggregateInterceptors();
        services.AddDbContext<ShopContext>(
            (provider, options) =>
                options
                    .UseNpgsql(connectionString)
                    .AddInterceptors(provider.GetServices<ISaveChangesInterceptor>())
        );
        var database = new ShopDatabase(services.BuildServiceProvider(), time);
        await using var context = database.NewContext();
        await context.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        return database;
    }

    /// <summary>A context in a scope of its own, as one request would have.</summary>
    public ShopContext NewContext() =>
        _provider.CreateScope().ServiceProvider.GetRequiredService<ShopContext>();

    public async Task<Order> SavedOrderAsync(Product? product = null)
    {
        await using var context = NewContext();
        var order = Order.Place("Ada");
        if (product is not null)
        {
            context.Products.Add(product);
            order.AddLine(product.Id, 1);
        }
        context.Orders.Add(order);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        return order;
    }

    public async Task<Order> ReloadAsync(Guid id)
    {
        await using var context = NewContext();
        return await context
            .Orders.Include(order => order.Lines)
            .AsNoTracking()
            .SingleAsync(order => order.Id == id, TestContext.Current.CancellationToken);
    }

    public async Task ChangeAsync(Guid id, Action<Order> change)
    {
        await using var context = NewContext();
        change(await LoadAsync(context, id));
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>The whole aggregate, tracked by <paramref name="context"/>.</summary>
    public static Task<Order> LoadAsync(ShopContext context, Guid id) =>
        context
            .Orders.Include(order => order.Lines)
                .ThenInclude(line => line.Discounts)
            .Include(order => order.Notes)
            .SingleAsync(order => order.Id == id, TestContext.Current.CancellationToken);

    /// <summary>Saves new entities together, in a context of their own.</summary>
    public async Task SaveAsync(params object[] entities)
    {
        await using var context = NewContext();
        context.AddRange(entities);
        await context.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    public ValueTask DisposeAsync() => _provider.DisposeAsync();
}
