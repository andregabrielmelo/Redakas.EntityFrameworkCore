namespace Redakas.EntityFrameworkCore.Tests;

[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class TimestampInterceptorSavingChanges(PostgresFixture postgres)
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SetsBothTimestampsOnANewOrder()
    {
        await using var shop = await ShopDatabase.CreateAsync(postgres);

        var order = await shop.SavedOrderAsync();

        var saved = await shop.ReloadAsync(order.Id);
        saved.CreatedAtUtc.ShouldBe(shop.Time.GetUtcNow());
        saved.UpdatedAtUtc.ShouldBe(shop.Time.GetUtcNow());
    }

    [Fact]
    public async Task MovesUpdatedAtForwardAndKeepsCreatedAtWhenTheOrderChanges()
    {
        await using var shop = await ShopDatabase.CreateAsync(postgres);
        var order = await shop.SavedOrderAsync();
        var created = shop.Time.GetUtcNow();
        shop.Time.Advance(TimeSpan.FromMinutes(5));

        await shop.ChangeAsync(order.Id, loaded => loaded.Rename("Grace"));

        var saved = await shop.ReloadAsync(order.Id);
        saved.CreatedAtUtc.ShouldBe(created);
        saved.UpdatedAtUtc.ShouldBe(created.AddMinutes(5));
    }

    [Fact]
    public async Task UpdatesTheOrderWhenOnlyALineIsAddedChangedOrRemoved()
    {
        await using var shop = await ShopDatabase.CreateAsync(postgres);
        var product = new Product { Id = Guid.CreateVersion7(), Name = "Milk" };
        var order = await shop.SavedOrderAsync(product);
        var lineId = Guid.Empty;

        shop.Time.Advance(TimeSpan.FromMinutes(1));
        await shop.ChangeAsync(order.Id, loaded => lineId = loaded.AddLine(product.Id, 2).Id);
        (await shop.ReloadAsync(order.Id)).UpdatedAtUtc.ShouldBe(shop.Time.GetUtcNow());

        shop.Time.Advance(TimeSpan.FromMinutes(1));
        await shop.ChangeAsync(order.Id, loaded =>
            loaded.Lines.Single(l => l.Id == lineId).Quantity = 3
        );
        (await shop.ReloadAsync(order.Id)).UpdatedAtUtc.ShouldBe(shop.Time.GetUtcNow());

        shop.Time.Advance(TimeSpan.FromMinutes(1));
        await shop.ChangeAsync(order.Id, loaded => loaded.RemoveLine(lineId));
        (await shop.ReloadAsync(order.Id)).UpdatedAtUtc.ShouldBe(shop.Time.GetUtcNow());
    }

    [Fact]
    public async Task LeavesTheOrderAloneWhenAProductItReferencesChanges()
    {
        await using var shop = await ShopDatabase.CreateAsync(postgres);
        var product = new Product { Id = Guid.CreateVersion7(), Name = "Milk" };
        var order = await shop.SavedOrderAsync(product);
        var placed = shop.Time.GetUtcNow();
        shop.Time.Advance(TimeSpan.FromMinutes(5));

        await using (var context = shop.NewContext())
        {
            var loaded = await context.Products.SingleAsync(
                p => p.Id == product.Id,
                CancellationToken
            );
            loaded.Name = "Oat milk";
            await context.SaveChangesAsync(CancellationToken);
        }

        (await shop.ReloadAsync(order.Id)).UpdatedAtUtc.ShouldBe(placed);
    }
}
