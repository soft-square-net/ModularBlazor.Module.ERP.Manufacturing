using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Manufacturing.Core.BomAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.ItemAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Infrastructure.Data;
using ModularBlazor.Module.ERP.Manufacturing.UseCases;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.Boms;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.Companies;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.Items;

namespace ModularBlazor.Module.ERP.Manufacturing.IntegrationTests.Data;

/// <summary>Bills of materials on a real PostgreSQL built by the module's migrations, through the handlers.</summary>
public sealed class BomTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2027, 3, 15, 9, 0, 0, TimeSpan.Zero);
    }

    private sealed class Access(string? user) : IAccessScopes
    {
        public string? UserId => user;
        public Task<bool> HasPermissionAsync(string permission, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> HasPermissionAsync(string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
        public Task<IReadOnlyList<string>> ScopesAsync(string permission, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<string>>([]);
        public Task<IReadOnlyCollection<string>> PermissionsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyCollection<string>>([]);
        public Task<bool> UserHasPermissionAsync(string userId, string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
    }

    private static EfRepository<T> Repo<T>(ManufacturingDbContext c) where T : class, IAggregateRoot => new(c);

    private static async Task<ManufacturingDbContext> SeededAsync(PostgreSqlDatabase database, string tenant)
    {
        var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        context.Add(ItemCopy.Create("BOOK", "Book", "كتاب", "PCS", true, "None", true, 1));
        context.Add(ItemCopy.Create("PAPER", "Paper ream", "رزمة ورق", "PCS", true, "None", true, 1));
        context.Add(ItemCopy.Create("INK", "Ink", "حبر", "L", true, "Batch", true, 1));
        context.Add(ItemCopy.Create("DELIVERY", "Delivery", "توصيل", "JOB", false, "None", true, 1));
        await context.SaveChangesAsync(Ct);
        return context;
    }

    private static BomInput Input(string name = "V1", decimal paper = 200m) =>
        new("BOOK", name, 100, [new BomComponentInput("PAPER", paper, 5), new BomComponentInput("INK", 2.5m, null)], [new BomOperationInput("Print", 90, 120)]);

    private static Task<Result<BomDto>> CreateAsync(ManufacturingDbContext c, string user, BomInput? input = null) =>
        new CreateBomHandler(Repo<Bom>(c), Repo<ItemCopy>(c), new Access(user), new Clock()).Handle(new CreateBomCommand(input ?? Input()), Ct).AsTask();

    private static Task<Result<BomDto>> MoveAsync(ManufacturingDbContext c, string user, BomDto bom, BomStep step, string? reason = null) =>
        new MoveBomHandler(Repo<Bom>(c), Repo<ItemCopy>(c), new Access(user), new Clock()).Handle(new MoveBomCommand(bom.Id, bom.Version, step, reason), Ct).AsTask();

    [Fact]
    public async Task ABillIsMadeKeptWithItsLinesAndRefusesASecondUnderTheSameName()
    {
        await using var context = await SeededAsync(database, "bom1");

        var made = await CreateAsync(context, "ann");
        var again = await CreateAsync(context, "ann", Input("v1"));

        made.IsSuccess.ShouldBeTrue();
        again.Status.ShouldBe(ResultStatus.Conflict);
        await using var read = database.For("bom1");
        var bom = await read.Boms.Include(b => b.Components).Include(b => b.Operations).SingleAsync(Ct);
        (bom.ItemCode, bom.Name, bom.Status, bom.BatchQuantity, bom.CreatedBy).ShouldBe(("BOOK", "V1", BomStatus.Draft, 100m, "ann"));
        bom.Components.Select(c => (c.ItemCode, c.Quantity, c.ScrapPercent)).ShouldBe([("PAPER", 200m, 5m), ("INK", 2.5m, 0m)]);
        bom.Operations.Select(o => (o.Name, o.Minutes, o.RatePerHour)).ShouldBe([("Print", 90m, 120m)]);
        made.Value.Components[0].NameEn.ShouldBe("Paper ream");
        made.Value.Components[0].QuantityWithScrap.ShouldBe(210m);
    }

    [Fact]
    public async Task AServiceOrAnUnknownItemIsRefusedAndNothingIsSaved()
    {
        await using var context = await SeededAsync(database, "bom2");
        var handler = new CreateBomHandler(Repo<Bom>(context), Repo<ItemCopy>(context), new Access("ann"), new Clock());

        var unknown = await handler.Handle(new CreateBomCommand(Input() with { ItemCode = "NOPE" }), Ct);
        var service = await Should.ThrowAsync<soft.square.net.WebApi.SharedKernel.DomainException>(async () => await handler.Handle(new CreateBomCommand(Input() with { ItemCode = "DELIVERY" }), Ct));

        unknown.Status.ShouldBe(ResultStatus.NotFound);
        service.Message.ShouldContain("stocked");
        (await context.Boms.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact]
    public async Task ADraftIsChangedWithTheVersionAndAStaleVersionConflicts()
    {
        await using var context = await SeededAsync(database, "bom3");
        var made = (await CreateAsync(context, "ann")).Value;
        var update = new UpdateBomHandler(Repo<Bom>(context), Repo<ItemCopy>(context), new Access("ann"));

        var changed = await update.Handle(new UpdateBomCommand(made.Id, made.Version, Input("V1 final", 250m)), Ct);
        var stale = await update.Handle(new UpdateBomCommand(made.Id, made.Version, Input("again")), Ct);
        var otherItem = await update.Handle(new UpdateBomCommand(made.Id, changed.Value.Version, Input() with { ItemCode = "PAPER" }), Ct);

        (changed.Value.Name, changed.Value.Components[0].Quantity, changed.Value.Version).ShouldBe(("V1 final", 250m, made.Version + 1));
        stale.Status.ShouldBe(ResultStatus.Conflict);
        otherItem.Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task ASecondPersonApprovesAndApprovingANewVersionRetiresTheActiveOne()
    {
        await using var context = await SeededAsync(database, "bom4");
        var v1 = (await CreateAsync(context, "ann")).Value;
        v1 = (await MoveAsync(context, "ann", v1, BomStep.Submit)).Value;
        var sameUser = await MoveAsync(context, "ann", v1, BomStep.Approve);
        v1 = (await MoveAsync(context, "bob", v1, BomStep.Approve)).Value;
        var copy = await new CopyBomHandler(Repo<Bom>(context), Repo<ItemCopy>(context), new Access("ann"), new Clock()).Handle(new CopyBomCommand(v1.Id, "V2"), Ct);
        var v2 = (await MoveAsync(context, "ann", copy.Value, BomStep.Submit)).Value;
        v2 = (await MoveAsync(context, "bob", v2, BomStep.Approve)).Value;

        sameUser.Status.ShouldBe(ResultStatus.Conflict);
        (v1.Status, v1.IsActive).ShouldBe(("approved", true));
        (copy.Value.Status, copy.Value.CopiedFrom).ShouldBe(("draft", "V1"));
        v2.IsActive.ShouldBeTrue();
        await using var read = database.For("bom4");
        (await read.Boms.OrderBy(b => b.Name).Select(b => b.Status).ToListAsync(Ct)).ShouldBe([BomStatus.Retired, BomStatus.Approved]);
    }

    [Fact]
    public async Task ARejectionKeepsTheReasonAndOnlyADraftIsDeleted()
    {
        await using var context = await SeededAsync(database, "bom5");
        var made = (await CreateAsync(context, "ann")).Value;
        var submitted = (await MoveAsync(context, "ann", made, BomStep.Submit)).Value;
        var noReason = await Should.ThrowAsync<soft.square.net.WebApi.SharedKernel.DomainException>(async () => await MoveAsync(context, "bob", submitted, BomStep.Reject, " "));
        var rejected = (await MoveAsync(context, "bob", submitted, BomStep.Reject, "scrap too low")).Value;
        var delete = new DeleteBomHandler(Repo<Bom>(context));

        var refused = await delete.Handle(new DeleteBomCommand(rejected.Id), Ct);
        var reopened = (await MoveAsync(context, "ann", rejected, BomStep.Reopen)).Value;
        var deleted = await delete.Handle(new DeleteBomCommand(reopened.Id), Ct);

        noReason.Message.ShouldContain("reason");
        rejected.RejectedReason.ShouldBe("scrap too low");
        refused.Status.ShouldBe(ResultStatus.Conflict);
        deleted.IsSuccess.ShouldBeTrue();
        (await context.Boms.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact]
    public async Task TheCostIsTheLastCostOfEachComponentWithScrapPlusTheOperationsAndMissingCostsAreCounted()
    {
        await using var context = await SeededAsync(database, "bom6");
        context.Add(ItemCostCopy.Create("HQ", "PAPER", 40m, new DateOnly(2027, 3, 1)));
        await context.SaveChangesAsync(Ct);
        var made = (await CreateAsync(context, "ann")).Value;
        var handler = new GetBomCostHandler(Repo<Bom>(context), Repo<ItemCopy>(context), Repo<ItemCostCopy>(context),
            new CompanyDirectory(Repo<CompanyCopy>(context), new NoCompanies()), new Access("ann"));

        var cost = (await handler.Handle(new GetBomCostQuery(made.Id, "hq"), Ct)).Value;
        var unknown = await handler.Handle(new GetBomCostQuery(made.Id, "NOPE"), Ct);

        // paper 200 + 5% scrap = 210 at 40 = 8,400; ink has no cost yet; print 90 min at 120 an hour = 180
        (cost.MaterialsCost, cost.OperationsCost, cost.TotalCost, cost.UnitCost, cost.MissingCosts, cost.Currency).ShouldBe((8400m, 180m, 8580m, 85.8m, 1, "EGP"));
        cost.Components.Select(c => (c.ItemCode, c.UnitCost, c.Cost)).ShouldBe([("PAPER", (decimal?)40m, (decimal?)8400m), ("INK", null, null)]);
        unknown.Status.ShouldBe(ResultStatus.NotFound);
    }

    private static IntegrationEnvelope Envelope(StockPosted stock) =>
        new(Guid.NewGuid(), ManufacturingEvents.StockPosted, "copy", $"stock:{stock.CompanyCode}", DateTimeOffset.UnixEpoch, "test", "erp-inventory",
            System.Text.Json.JsonSerializer.SerializeToElement(stock, IntegrationEnvelope.JsonOptions));

    private static async Task HandleAsync(ManufacturingDbContext context, StockPosted stock)
    {
        await new StockPostedHandler(Repo<ItemCostCopy>(context)).HandleAsync(Envelope(stock), Ct);
        await context.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task AStockDocumentSetsTheLastCostAndAnOlderOneOrAReversalChangesNothing()
    {
        await using var context = database.For("cost1");

        await HandleAsync(context, new StockPosted("hq", new DateOnly(2027, 3, 1), null, [new StockMoved("paper", 10, 400), new StockMoved("INK", 4, 0)]));
        await HandleAsync(context, new StockPosted("HQ", new DateOnly(2027, 2, 1), null, [new StockMoved("PAPER", 10, 900)]));
        await HandleAsync(context, new StockPosted("HQ", new DateOnly(2027, 3, 5), "ISS-1", [new StockMoved("PAPER", -10, -999)]));
        await HandleAsync(context, new StockPosted("HQ", new DateOnly(2027, 3, 9), null, [new StockMoved("PAPER", -5, -250)]));

        await using var read = database.For("cost1");
        var copy = await read.ItemCosts.SingleAsync(Ct); // INK had no value: no cost is made up
        (copy.CompanyCode, copy.ItemCode, copy.UnitCost, copy.AsOf).ShouldBe(("HQ", "PAPER", 50m, new DateOnly(2027, 3, 9)));
    }
}
