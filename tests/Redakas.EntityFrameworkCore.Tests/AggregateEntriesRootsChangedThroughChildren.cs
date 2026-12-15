namespace Redakas.EntityFrameworkCore.Tests;

/// <summary>
/// Which roots a save reaches when only entities inside them change, in the model shapes beyond a
/// root with a list of children. Each change must raise the version and move <c>UpdatedAtUtc</c>
/// of every order it's a change to, and of no other.
/// </summary>
[Trait(TestCategories.Name, TestCategories.RequiresDocker)]
public class AggregateEntriesRootsChangedThroughChildren(PostgresFixture postgres)
{
    [Fact]
    public async Task ReachesARootOfADerivedType()
    {
        await using var shop = await ShopDatabase.CreateAsync(postgres);
        var product = NewProduct();
        var order = RushOrder.PlaceRush("Ada");
        order.AddLine(product.Id, 1);
        await shop.SaveAsync(product, order);
        shop.Time.Advance(TimeSpan.FromMinutes(1));

        await shop.ChangeAsync(order.Id, loaded => loaded.Lines.Single().Quantity = 2);

        await ShouldHaveChangedAsync(shop, order);
    }

    [Fact]
    public async Task ReachesTheRootFromAnEntityAddedChangedOrRemovedTwoLevelsInside()
    {
        await using var shop = await ShopDatabase.CreateAsync(postgres);
        var order = await shop.SavedOrderAsync(NewProduct());

        shop.Time.Advance(TimeSpan.FromMinutes(1));
        await shop.ChangeAsync(order.Id, loaded =>
            loaded.Lines.Single().Discounts.Add(new LineDiscount(Guid.CreateVersion7(), 10))
        );
        await ShouldHaveChangedAsync(shop, order, version: 2);

        shop.Time.Advance(TimeSpan.FromMinutes(1));
        await shop.ChangeAsync(order.Id, loaded =>
            loaded.Lines.Single().Discounts.Single().Percent = 20
        );
        await ShouldHaveChangedAsync(shop, order, version: 3);

        shop.Time.Advance(TimeSpan.FromMinutes(1));
        await shop.ChangeAsync(order.Id, loaded => loaded.Lines.Single().Discounts.Clear());
        await ShouldHaveChangedAsync(shop, order, version: 4);
    }

    [Fact]
    public async Task ReachesTheRootAnEntityWithAnOptionalForeignKeyIsRemovedFrom()
    {
        await using var shop = await ShopDatabase.CreateAsync(postgres);
        var order = Order.Place("Ada");
        order.AddNote("Ring twice");
        await shop.SaveAsync(order);
        shop.Time.Advance(TimeSpan.FromMinutes(1));

        await shop.ChangeAsync(order.Id, loaded => loaded.RemoveNotes());

        await ShouldHaveChangedAsync(shop, order);
    }

    [Fact]
    public async Task ReachesBothRootsWhenAnEntityMovesBetweenThem()
    {
        await using var shop = await ShopDatabase.CreateAsync(postgres);
        var from = await shop.SavedOrderAsync(NewProduct());
        var to = await shop.SavedOrderAsync();
        shop.Time.Advance(TimeSpan.FromMinutes(1));

        await using (var context = shop.NewContext())
        {
            var loadedFrom = await ShopDatabase.LoadAsync(context, from.Id);
            loadedFrom.MoveLinesTo(await ShopDatabase.LoadAsync(context, to.Id));
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        (await shop.ReloadAsync(to.Id)).Lines.ShouldHaveSingleItem();
        await ShouldHaveChangedAsync(shop, from);
        await ShouldHaveChangedAsync(shop, to);
    }

    [Fact]
    public async Task LeavesATrackedRootAloneWhenOnlyAnotherOnesLineChanges()
    {
        await using var shop = await ShopDatabase.CreateAsync(postgres);
        var changed = await shop.SavedOrderAsync(NewProduct());
        var untouched = await shop.SavedOrderAsync(NewProduct());
        var placed = shop.Time.GetUtcNow();
        shop.Time.Advance(TimeSpan.FromMinutes(1));

        await using (var context = shop.NewContext())
        {
            await ShopDatabase.LoadAsync(context, untouched.Id);
            (await ShopDatabase.LoadAsync(context, changed.Id)).Lines.Single().Quantity = 2;
            await context.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await ShouldHaveChangedAsync(shop, changed);
        var saved = await shop.ReloadAsync(untouched.Id);
        saved.Version.ShouldBe(1);
        saved.UpdatedAtUtc.ShouldBe(placed);
    }

    private static Product NewProduct() => new() { Id = Guid.CreateVersion7(), Name = "Milk" };

    private static async Task ShouldHaveChangedAsync(
        ShopDatabase shop,
        Order order,
        int version = 2
    )
    {
        var saved = await shop.ReloadAsync(order.Id);
        saved.Version.ShouldBe(version);
        saved.UpdatedAtUtc.ShouldBe(shop.Time.GetUtcNow());
    }
}
