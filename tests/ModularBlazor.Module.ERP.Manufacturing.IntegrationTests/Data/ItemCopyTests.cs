using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Manufacturing.Core.ItemAggregate;
using ModularBlazor.Module.ERP.Manufacturing.UseCases;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.Items;

namespace ModularBlazor.Module.ERP.Manufacturing.IntegrationTests.Data;

/// <summary>The item copy, kept from MasterData's events, and the list of items a bill of materials may name, on a real PostgreSQL built by the module's migrations.</summary>
public sealed class ItemCopyTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static IntegrationEnvelope Envelope(ItemChanged item) =>
        new(Guid.NewGuid(), ManufacturingEvents.ItemChanged, "copy", $"item:{item.Code}", DateTimeOffset.UnixEpoch, "test", "erp-masterdata",
            System.Text.Json.JsonSerializer.SerializeToElement(item, IntegrationEnvelope.JsonOptions));

    private static async Task HandleAsync(Infrastructure.Data.ManufacturingDbContext context, ItemChanged item)
    {
        // The platform saves with the inbox row; the test saves in its place.
        await new ItemChangedHandler(new EfRepository<ItemCopy>(context)).HandleAsync(Envelope(item), Ct);
        await context.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task TheHandlerMakesTheCopyThenUpdatesItAndIgnoresAnOlderVersion()
    {
        await using var context = database.For("item1");

        await HandleAsync(context, new ItemChanged("paper", "Paper", "ورق", "ROLL", true, "Batch", true, 1));
        await HandleAsync(context, new ItemChanged("PAPER", "Paper A4", "ورق أ4", "REAM", true, "Batch", true, 3));
        await HandleAsync(context, new ItemChanged("PAPER", "Old", "قديم", "BOX", false, "None", false, 2));

        await using var read = database.For("item1");
        var copy = await read.Items.SingleAsync(Ct);
        (copy.Code, copy.NameEn, copy.UnitCode, copy.Tracking, copy.SourceVersion, copy.CanBeUsed).ShouldBe(("PAPER", "Paper A4", "REAM", "Batch", 3, true));
    }

    [Fact]
    public async Task TheListHoldsTheItemsAndTheUsableOnesAreOnlyStockedAndActive()
    {
        await using var context = database.For("item2");
        await HandleAsync(context, new ItemChanged("PAPER", "Paper", "ورق", "ROLL", true, "None", true, 1));
        await HandleAsync(context, new ItemChanged("INK", "Ink", "حبر", "L", true, "Batch", true, 1));
        await HandleAsync(context, new ItemChanged("SERVICE", "Delivery", "توصيل", "JOB", false, "None", true, 1));
        await HandleAsync(context, new ItemChanged("OLD", "Old stock", "قديم", "PCS", true, "None", false, 1));
        var handler = new ListItemsHandler(new EfRepository<ItemCopy>(context));

        var all = (await handler.Handle(new ListItemsQuery(null, false), Ct)).Value;
        var usable = (await handler.Handle(new ListItemsQuery(null, true), Ct)).Value;
        var found = (await handler.Handle(new ListItemsQuery("حبر", false), Ct)).Value;

        all.Select(i => i.Code).ShouldBe(["INK", "OLD", "PAPER", "SERVICE"]);
        usable.Select(i => i.Code).ShouldBe(["INK", "PAPER"]);
        found.Select(i => i.Code).ShouldBe(["INK"]);
    }
}
