namespace Redakas.EntityFrameworkCore.Tests;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class OptimisticLockInterceptorSavingChanges(PostgresFixture postgres)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task StoresVersionOneForANewOrder()
    {
        await using var shop = await ShopDatabase.CreateAsync(postgres);

        var order = await shop.SavedOrderAsync();

        (await shop.ReloadAsync(order.Id)).Version.ShouldBe(1);
    }

    [Fact]
    public async Task RaisesTheVersionWhenTheOrderItselfChanges()
    {
        await using var shop = await ShopDatabase.CreateAsync(postgres);
        var order = await shop.SavedOrderAsync();

        await shop.ChangeAsync(order.Id, loaded => loaded.Rename("Grace"));

        (await shop.ReloadAsync(order.Id)).Version.ShouldBe(2);
    }

    [Fact]
    public async Task RaisesTheVersionWhenOnlyALineChangesEvenWhenTheClockHasNotMoved()
    {
        await using var shop = await ShopDatabase.CreateAsync(postgres);
        var product = new Product { Id = Guid.CreateVersion7(), Name = "Milk" };
        var order = await shop.SavedOrderAsync(product);
        var lineId = Guid.Empty;

        await shop.ChangeAsync(order.Id, loaded => lineId = loaded.AddLine(product.Id, 2).Id);
        (await shop.ReloadAsync(order.Id)).Version.ShouldBe(2);

        await shop.ChangeAsync(order.Id, loaded => loaded.RemoveLine(lineId));
        (await shop.ReloadAsync(order.Id)).Version.ShouldBe(3);
    }

    [Fact]
    public async Task RaisesTheVersionOncePerSaveHoweverManyChanges()
    {
        await using var shop = await ShopDatabase.CreateAsync(postgres);
        var product = new Product { Id = Guid.CreateVersion7(), Name = "Milk" };
        var order = await shop.SavedOrderAsync(product);

        await shop.ChangeAsync(order.Id, loaded =>
        {
            loaded.Rename("Grace");
            loaded.AddLine(product.Id, 1);
            loaded.AddLine(product.Id, 2);
        });

        (await shop.ReloadAsync(order.Id)).Version.ShouldBe(2);
    }

    [Fact]
    public async Task LeavesTheVersionWhenASaveChangesNothing()
    {
        await using var shop = await ShopDatabase.CreateAsync(postgres);
        var order = await shop.SavedOrderAsync();

        await shop.ChangeAsync(order.Id, loaded => loaded.Rename(loaded.Customer));

        (await shop.ReloadAsync(order.Id)).Version.ShouldBe(1);
    }

    [Fact]
    public async Task ConflictsWhenAStaleCopyAddsALine()
    {
        await using var shop = await ShopDatabase.CreateAsync(postgres);
        var product = new Product { Id = Guid.CreateVersion7(), Name = "Milk" };
        var order = await shop.SavedOrderAsync(product);
        await using var stale = shop.NewContext();
        var staleOrder = await stale
            .Orders.Include(o => o.Lines)
            .SingleAsync(o => o.Id == order.Id, CancellationToken);

        await shop.ChangeAsync(order.Id, loaded => loaded.Rename("Grace"));
        staleOrder.AddLine(product.Id, 5);

        await Should.ThrowAsync<DbUpdateConcurrencyException>(() =>
            stale.SaveChangesAsync(CancellationToken)
        );
    }
}
