namespace Redakas.EntityFrameworkCore.Tests;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class EventDispatchInterceptorSavedChanges(PostgresFixture postgres)
{
    [Fact]
    public async Task DispatchesAfterAnAsynchronousSave()
    {
        await using var shop = await ShopDatabase.CreateAsync(postgres);

        var order = await shop.SavedOrderAsync();

        shop.Dispatcher.Dispatched.OfType<OrderPlaced>().Single().OrderId.ShouldBe(order.Id);
        order.DomainEvents.ShouldBeEmpty();
    }

    [Fact]
    public async Task DispatchesAfterASynchronousSave()
    {
        await using var shop = await ShopDatabase.CreateAsync(postgres);
        var order = Order.Place("Ada");

        using (var context = shop.NewContext())
        {
            context.Orders.Add(order);
            context.SaveChanges();
        }

        shop.Dispatcher.Dispatched.OfType<OrderPlaced>().Single().OrderId.ShouldBe(order.Id);
        order.DomainEvents.ShouldBeEmpty();
    }
}
