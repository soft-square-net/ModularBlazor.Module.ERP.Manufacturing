using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using soft.square.net.WebApi.Data.Messaging;
using System.Text.Json;
using soft.square.net.WebApi.SharedKernel;
using ModularBlazor.Module.ERP.Manufacturing.Core.BomAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.ItemAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.WarehouseAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.WorkOrderAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Infrastructure.Data;
using ModularBlazor.Module.ERP.Manufacturing.UseCases;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.Boms;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.Companies;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.Ledger;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.Reports;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.Warehouses;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.WorkOrders;

namespace ModularBlazor.Module.ERP.Manufacturing.IntegrationTests.Data;

/// <summary>Work orders on a real PostgreSQL built by the module's migrations, through the handlers.</summary>
public sealed class WorkOrderTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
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

    private static CompanyDirectory Companies(ManufacturingDbContext c) => new(Repo<CompanyCopy>(c), new NoCompanies());

    /// <summary>Two companies, a warehouse in each, items, a cost for paper, and an approved bill for 100 books (made as the other approver).</summary>
    private static async Task<(ManufacturingDbContext Context, int BomId)> SeededAsync(PostgreSqlDatabase database, string tenant)
    {
        var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        context.Add(CompanyCopy.Create("OTH", "Other", "أخرى", "USD", true, 1));
        context.Add(ItemCopy.Create("BOOK", "Book", "كتاب", "PCS", true, "None", true, 1));
        context.Add(ItemCopy.Create("PAPER", "Paper ream", "رزمة ورق", "PCS", true, "None", true, 1));
        context.Add(ItemCopy.Create("INK", "Ink", "حبر", "L", true, "None", true, 1));
        context.Add(WarehouseCopy.Create("HQ", "MAIN", "Main", "الرئيسي", true, 1));
        context.Add(WarehouseCopy.Create("HQ", "OLD", "Old", "قديم", false, 1));
        context.Add(WarehouseCopy.Create("OTH", "MAIN", "Main", "الرئيسي", true, 1));
        context.Add(ItemCostCopy.Create("HQ", "PAPER", 40m, new DateOnly(2027, 3, 1)));
        await context.SaveChangesAsync(Ct);
        var input = new BomInput("BOOK", "V1", 100, [new BomComponentInput("PAPER", 200, 5), new BomComponentInput("INK", 2.5m, null)], [new BomOperationInput("Print", 90, 120)]);
        var made = (await new CreateBomHandler(Repo<Bom>(context), Repo<ItemCopy>(context), new Access("ann"), new Clock()).Handle(new CreateBomCommand(input), Ct)).Value;
        var move = new MoveBomHandler(Repo<Bom>(context), Repo<ItemCopy>(context), new Access("ann"), new Clock());
        var submitted = (await move.Handle(new MoveBomCommand(made.Id, made.Version, BomStep.Submit), Ct)).Value;
        await new MoveBomHandler(Repo<Bom>(context), Repo<ItemCopy>(context), new Access("bob"), new Clock()).Handle(new MoveBomCommand(made.Id, submitted.Version, BomStep.Approve), Ct);
        return (context, made.Id);
    }

    private static WorkOrderInput Input(int bomId, decimal quantity = 250, string warehouse = "main") => new(bomId, quantity, warehouse, new DateOnly(2027, 3, 20), new DateOnly(2027, 3, 25));

    private static Task<Result<WorkOrderDto>> CreateAsync(ManufacturingDbContext c, WorkOrderInput input, string company = "hq") =>
        new CreateWorkOrderHandler(Repo<WorkOrder>(c), Repo<Bom>(c), Repo<WarehouseCopy>(c), Repo<ItemCopy>(c), Repo<ItemCostCopy>(c), Companies(c), new WorkOrderNumbers(c), new Transactions(c),
            new Access("ann"), new Clock()).Handle(new CreateWorkOrderCommand(company, input), Ct).AsTask();

    private static Task<Result<WorkOrderDto>> MoveAsync(ManufacturingDbContext c, WorkOrderDto order, WorkOrderStep step, string? reason = null) =>
        new MoveWorkOrderHandler(Repo<WorkOrder>(c), Repo<Bom>(c), Repo<WarehouseCopy>(c), Repo<ItemCopy>(c), Repo<ItemCostCopy>(c), Companies(c), Events(c), new Access("cy"), new Clock())
            .Handle(new MoveWorkOrderCommand(order.CompanyCode, order.Id, order.Version, step, reason), Ct).AsTask();

    [Fact]
    public async Task AnOrderIsNumberedPerCompanyAndYearWithoutGapsAndShowsAPreviewOfTheBillScaled()
    {
        var (context, bomId) = await SeededAsync(database, "wo1");
        await using var _ = context;

        var first = (await CreateAsync(context, Input(bomId))).Value;
        var second = (await CreateAsync(context, Input(bomId, 10))).Value;
        var other = (await CreateAsync(context, Input(bomId), "oth")).Value;

        (first.Number, second.Number, other.Number).ShouldBe(("WO-2027-000001", "WO-2027-000002", "WO-2027-000001"));
        (first.Status, first.Preview, first.Currency, first.WarehouseNameEn, first.UnitCode).ShouldBe(("draft", true, "EGP", "Main", "PCS"));
        first.Components.Select(c => (c.ItemCode, c.Quantity)).ShouldBe([("PAPER", 525m), ("INK", 6.25m)]);
        // paper 525 at 40 = 21,000; ink has no cost; print 90 min x 2.5 = 225 min at 120 an hour = 450
        (first.MaterialsCost, first.OperationsCost, first.TotalCost, first.MissingCosts).ShouldBe((21000m, 450m, 21450m, 1));
    }

    [Fact]
    public async Task ABadWarehouseOrBillRefusesTheOrderAndGivesTheNumberBack()
    {
        var (context, bomId) = await SeededAsync(database, "wo2");
        await using var _ = context;

        await Should.ThrowAsync<DomainException>(async () => await CreateAsync(context, Input(bomId, warehouse: "OLD")));
        await Should.ThrowAsync<DomainException>(async () => await CreateAsync(context, Input(bomId, 0)));
        var noBill = await CreateAsync(context, Input(999));
        var good = (await CreateAsync(context, Input(bomId))).Value;

        noBill.Status.ShouldBe(ResultStatus.NotFound);
        good.Number.ShouldBe("WO-2027-000001"); // the refused ones took no number
        (await context.WorkOrders.CountAsync(Ct)).ShouldBe(1);
    }

    [Fact]
    public async Task ADraftIsChangedWithTheVersionAndAStaleVersionConflicts()
    {
        var (context, bomId) = await SeededAsync(database, "wo3");
        await using var _ = context;
        var made = (await CreateAsync(context, Input(bomId))).Value;
        var update = new UpdateWorkOrderHandler(Repo<WorkOrder>(context), Repo<Bom>(context), Repo<WarehouseCopy>(context), Repo<ItemCopy>(context), Repo<ItemCostCopy>(context), Companies(context));

        var changed = await update.Handle(new UpdateWorkOrderCommand("HQ", made.Id, made.Version, Input(bomId, 100)), Ct);
        var stale = await update.Handle(new UpdateWorkOrderCommand("HQ", made.Id, made.Version, Input(bomId, 5)), Ct);

        (changed.Value.Quantity, changed.Value.Version).ShouldBe((100m, made.Version + 1));
        stale.Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task ReleasingCopiesTheLinesAndAChangeOfTheBillAfterwardsLeavesThemAlone()
    {
        var (context, bomId) = await SeededAsync(database, "wo4");
        await using var _ = context;
        var made = (await CreateAsync(context, Input(bomId, 50))).Value;

        var released = (await MoveAsync(context, made, WorkOrderStep.Release)).Value;
        // the bill is replaced by a newer approved version
        var copy = (await new CopyBomHandler(Repo<Bom>(context), Repo<ItemCopy>(context), new Access("ann"), new Clock()).Handle(new CopyBomCommand(bomId, "V2"), Ct)).Value;
        var submitted = (await new MoveBomHandler(Repo<Bom>(context), Repo<ItemCopy>(context), new Access("ann"), new Clock()).Handle(new MoveBomCommand(copy.Id, copy.Version, BomStep.Submit), Ct)).Value;
        await new MoveBomHandler(Repo<Bom>(context), Repo<ItemCopy>(context), new Access("bob"), new Clock()).Handle(new MoveBomCommand(copy.Id, submitted.Version, BomStep.Approve), Ct);
        var read = (await new GetWorkOrderHandler(Repo<WorkOrder>(context), Companies(context), Repo<ItemCopy>(context), Repo<ItemCostCopy>(context), Repo<WarehouseCopy>(context), Repo<Bom>(context))
            .Handle(new GetWorkOrderQuery("HQ", made.Id), Ct)).Value;

        (released.Status, released.Preview, released.Version).ShouldBe(("released", false, made.Version + 1));
        read.Components.Select(c => (c.ItemCode, c.Quantity)).ShouldBe([("PAPER", 105m), ("INK", 1.25m)]);
        read.BomName.ShouldBe("V1");
    }

    [Fact]
    public async Task AReleaseOfAnOrderWhoseBillWasRetiredConflictsAndTheOrderStaysADraft()
    {
        var (context, bomId) = await SeededAsync(database, "wo5");
        await using var _ = context;
        var made = (await CreateAsync(context, Input(bomId))).Value;
        var copy = (await new CopyBomHandler(Repo<Bom>(context), Repo<ItemCopy>(context), new Access("ann"), new Clock()).Handle(new CopyBomCommand(bomId, "V2"), Ct)).Value;
        var submitted = (await new MoveBomHandler(Repo<Bom>(context), Repo<ItemCopy>(context), new Access("ann"), new Clock()).Handle(new MoveBomCommand(copy.Id, copy.Version, BomStep.Submit), Ct)).Value;
        await new MoveBomHandler(Repo<Bom>(context), Repo<ItemCopy>(context), new Access("bob"), new Clock()).Handle(new MoveBomCommand(copy.Id, submitted.Version, BomStep.Approve), Ct);

        var release = await MoveAsync(context, made, WorkOrderStep.Release);
        var moved = (await new UpdateWorkOrderHandler(Repo<WorkOrder>(context), Repo<Bom>(context), Repo<WarehouseCopy>(context), Repo<ItemCopy>(context), Repo<ItemCostCopy>(context), Companies(context))
            .Handle(new UpdateWorkOrderCommand("HQ", made.Id, made.Version, Input(copy.Id)), Ct)).Value;
        var again = await MoveAsync(context, moved, WorkOrderStep.Release);

        release.Status.ShouldBe(ResultStatus.Conflict);
        release.Errors.Single().ShouldContain("no longer");
        (moved.BomName, again.Value.Status).ShouldBe(("V2", "released"));
    }

    [Fact]
    public async Task CancellingNeedsAReasonOnlyADraftIsDeletedAndTheListFiltersByStatus()
    {
        var (context, bomId) = await SeededAsync(database, "wo6");
        await using var _ = context;
        var a = (await CreateAsync(context, Input(bomId))).Value;
        var b = (await CreateAsync(context, Input(bomId))).Value;
        var released = (await MoveAsync(context, b, WorkOrderStep.Release)).Value;
        var delete = new DeleteWorkOrderHandler(Repo<WorkOrder>(context));

        await Should.ThrowAsync<DomainException>(async () => await MoveAsync(context, released, WorkOrderStep.Cancel, " "));
        var cancelled = (await MoveAsync(context, released, WorkOrderStep.Cancel, "customer cancelled")).Value;
        var refused = await delete.Handle(new DeleteWorkOrderCommand("HQ", b.Id), Ct);
        var deleted = await delete.Handle(new DeleteWorkOrderCommand("HQ", a.Id), Ct);
        var list = new ListWorkOrdersHandler(Repo<WorkOrder>(context), Repo<ItemCopy>(context), Companies(context));

        (cancelled.Status, cancelled.CancelledReason).ShouldBe(("cancelled", "customer cancelled"));
        refused.Status.ShouldBe(ResultStatus.Conflict);
        deleted.IsSuccess.ShouldBeTrue();
        (await list.Handle(new ListWorkOrdersQuery("HQ", "cancelled", null), Ct)).Value.Select(o => o.Number).ShouldBe(["WO-2027-000002"]);
        (await list.Handle(new ListWorkOrdersQuery("HQ", "draft", null), Ct)).Value.Count.ShouldBe(0);
        (await list.Handle(new ListWorkOrdersQuery("HQ", "released", "book"), Ct)).Value.Count.ShouldBe(0);
    }

    private static IntegrationEnvelope Envelope(WarehouseChanged w) =>
        new(Guid.NewGuid(), ManufacturingEvents.WarehouseChanged, "copy", $"warehouse:{w.CompanyCode}:{w.Code}", DateTimeOffset.UnixEpoch, "test", "erp-inventory",
            System.Text.Json.JsonSerializer.SerializeToElement(w, IntegrationEnvelope.JsonOptions));

    [Fact]
    public async Task TheWarehouseHandlerMakesTheCopyUpdatesItAndIgnoresAnOlderVersionAndTheListFollows()
    {
        await using var context = database.For("wo7");
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        await context.SaveChangesAsync(Ct);
        var handler = new WarehouseChangedHandler(Repo<WarehouseCopy>(context));

        foreach (var w in new[] { new WarehouseChanged("hq", "main", "Main", "الرئيسي", true, 1), new WarehouseChanged("HQ", "MAIN", "Main store", "المخزن", true, 3),
                                  new WarehouseChanged("HQ", "MAIN", "Old", "قديم", false, 2), new WarehouseChanged("HQ", "OLD", "Old", "قديم", false, 1) })
        {
            await handler.HandleAsync(Envelope(w), Ct);
            await context.SaveChangesAsync(Ct);
        }
        var list = new ListWarehousesHandler(Companies(context), Repo<WarehouseCopy>(context));

        var all = (await list.Handle(new ListWarehousesQuery("hq", false), Ct)).Value;
        var active = (await list.Handle(new ListWarehousesQuery("hq", true), Ct)).Value;

        all.Select(w => (w.Code, w.NameEn, w.IsActive)).ShouldBe([("MAIN", "Main store", true), ("OLD", "Old", false)]);
        active.Select(w => w.Code).ShouldBe(["MAIN"]);
    }

    // ---- M3: requests to Inventory and its answers ----

    private static IntegrationEvents<ManufacturingDbContext> Events(ManufacturingDbContext c) =>
        new(c, new IntegrationEventContext(), new IntegrationEventsSettings<ManufacturingDbContext>(new IntegrationEventsOptions { Source = "erp-manufacturing" }));

    private static async Task<WorkOrderDto> ReleasedAsync(ManufacturingDbContext c, int bomId, decimal quantity = 100)
    {
        var made = (await CreateAsync(c, Input(bomId, quantity))).Value;
        return (await MoveAsync(c, made, WorkOrderStep.Release)).Value;
    }

    private static Task<Result<WorkOrderDto>> IssueAsync(ManufacturingDbContext c, WorkOrderDto order, params IssueInput[] lines) =>
        new IssueMaterialsHandler(Repo<WorkOrder>(c), Repo<Bom>(c), Repo<WarehouseCopy>(c), Repo<ItemCopy>(c), Repo<ItemCostCopy>(c), Companies(c), Events(c), new Access("cy"), new Clock())
            .Handle(new IssueMaterialsCommand(order.CompanyCode, order.Id, order.Version, lines, null), Ct).AsTask();

    private static Task<Result<WorkOrderDto>> ReceiveAsync(ManufacturingDbContext c, WorkOrderDto order, decimal quantity) =>
        new ReceiveGoodsHandler(Repo<WorkOrder>(c), Repo<Bom>(c), Repo<WarehouseCopy>(c), Repo<ItemCopy>(c), Repo<ItemCostCopy>(c), Companies(c), Events(c), new Access("cy"), new Clock())
            .Handle(new ReceiveGoodsCommand(order.CompanyCode, order.Id, order.Version, quantity, null, null, null, null), Ct).AsTask();

    /// <summary>Inventory's answer arriving as the inbox delivers it: the handler changes the tracked order and the platform saves.</summary>
    private static async Task AnswerAsync(ManufacturingDbContext c, ProductionAnswered answer)
    {
        c.ChangeTracker.Clear();
        var envelope = new IntegrationEnvelope(Guid.NewGuid(), ManufacturingEvents.ProductionAnswered, "t", "answer", DateTimeOffset.UnixEpoch, "x", "erp-inventory",
            JsonSerializer.SerializeToElement(answer, IntegrationEnvelope.JsonOptions));
        await new ProductionAnsweredHandler(Repo<WorkOrder>(c), Repo<CompanyCopy>(c), Events(c), new Clock()).HandleAsync(envelope, Ct);
        await c.SaveChangesAsync(Ct);
        c.ChangeTracker.Clear();
    }

    private static async Task<List<T>> PublishedAsync<T>(ManufacturingDbContext c, string type) =>
        [.. (await c.Set<OutboxMessage>().Where(m => m.TenantId == c.CurrentTenantId && m.Type == type).ToListAsync(Ct))
            .Select(m => JsonSerializer.Deserialize<IntegrationEnvelope>(m.Envelope, IntegrationEnvelope.JsonOptions)!.DataAs<T>())];

    [Fact]
    public async Task AnIssuePublishesTheRequestWithTheOrdersWarehouseAndKeepsItPendingUntilInventoryAnswers()
    {
        var (context, bomId) = await SeededAsync(database, "wo8");
        await using var _ = context;
        var order = await ReleasedAsync(context, bomId);

        var asked = (await IssueAsync(context, order, new IssueInput("paper", 100), new IssueInput("INK", 2.5m))).Value;

        var sent = (await PublishedAsync<IssueRequested>(context, ManufacturingEvents.IssueRequested)).Single();
        (sent.CompanyCode, sent.RequestId, sent.OrderNumber, sent.WarehouseCode).ShouldBe(("HQ", $"{order.Number}:1", order.Number, "MAIN"));
        sent.Lines.Select(l => (l.ItemCode, l.Quantity)).ShouldBe([("PAPER", 100m), ("INK", 2.5m)]);
        asked.HasPendingRequest.ShouldBeTrue();
        asked.Requests.Single().ShouldSatisfyAllConditions(r => r.Status.ShouldBe("pending"), r => r.Kind.ShouldBe("issue"), r => r.Summary.ShouldBe("PAPER 100, INK 2.5"));
        await Should.ThrowAsync<DomainException>(async () => await IssueAsync(context, asked, new IssueInput("PAPER", 1))); // one request waits at a time
    }

    [Fact]
    public async Task APostedAnswerMovesTheOrderToInProgressWithTheIssuedQuantityAndValueAndARefusedOneKeepsTheReason()
    {
        var (context, bomId) = await SeededAsync(database, "wo9");
        await using var _ = context;
        var order = await ReleasedAsync(context, bomId);
        await Should.ThrowAsync<DomainException>(async () => await IssueAsync(context, order, new IssueInput("PAPER", 500))); // more than the order needs

        var first = (await IssueAsync(context, order, new IssueInput("PAPER", 210))).Value;
        await AnswerAsync(context, new ProductionAnswered("HQ", $"{order.Number}:1", order.Number, "issue", false, null, "PAPER has 5 at MAIN in MAIN, not enough for 210.", []));
        var get = new GetWorkOrderHandler(Repo<WorkOrder>(context), Companies(context), Repo<ItemCopy>(context), Repo<ItemCostCopy>(context), Repo<WarehouseCopy>(context), Repo<Bom>(context));
        var refused = (await get.Handle(new GetWorkOrderQuery("HQ", order.Id), Ct)).Value;

        var second = (await IssueAsync(context, refused, new IssueInput("PAPER", 210))).Value;
        await AnswerAsync(context, new ProductionAnswered("HQ", $"{order.Number}:2", order.Number, "issue", true, "ISS-2027-000007", null, [new ProductionMoved("PAPER", "", 210m, 630m)]));
        var posted = (await get.Handle(new GetWorkOrderQuery("HQ", order.Id), Ct)).Value;

        first.Requests.Single().Number.ShouldBe(1);
        (refused.Status, refused.HasPendingRequest, refused.Requests.Single().Status, refused.Requests.Single().Reason).ShouldBe(("released", false, "refused", "PAPER has 5 at MAIN in MAIN, not enough for 210."));
        second.Requests.Select(r => r.Number).ShouldBe([1, 2]);
        (posted.Status, posted.HasPendingRequest, posted.Version).ShouldBe(("in-progress", false, second.Version + 1));
        var paper = posted.Components.Single(c => c.ItemCode == "PAPER");
        (paper.IssuedQuantity, paper.IssuedValue, paper.Remaining).ShouldBe((210m, 630m, 0m));
        posted.Requests[1].DocumentNumber.ShouldBe("ISS-2027-000007");
        posted.IssuedMaterialsValue.ShouldBe(630m);
    }

    [Fact]
    public async Task AReceiptRequestCarriesTheUnitCostAndTheOrderIsCompletedWhenAllIsReceived()
    {
        var (context, bomId) = await SeededAsync(database, "wo10");
        await using var _ = context;
        var order = await ReleasedAsync(context, bomId);
        await IssueAsync(context, order, new IssueInput("PAPER", 210), new IssueInput("INK", 2.5m));
        await AnswerAsync(context, new ProductionAnswered("HQ", $"{order.Number}:1", order.Number, "issue", true, "ISS-1", null, [new("PAPER", "", 210m, 630m), new("INK", "", 2.5m, 20m)]));
        var get = new GetWorkOrderHandler(Repo<WorkOrder>(context), Companies(context), Repo<ItemCopy>(context), Repo<ItemCostCopy>(context), Repo<WarehouseCopy>(context), Repo<Bom>(context));
        var running = (await get.Handle(new GetWorkOrderQuery("HQ", order.Id), Ct)).Value;

        var asked = (await ReceiveAsync(context, running, 100)).Value;
        await AnswerAsync(context, new ProductionAnswered("HQ", $"{order.Number}:2", order.Number, "receipt", true, "RCV-1", null, [new("BOOK", "", 100m, 830m)]));
        var done = (await get.Handle(new GetWorkOrderQuery("HQ", order.Id), Ct)).Value;

        var sent = (await PublishedAsync<ReceiptRequested>(context, ManufacturingEvents.ReceiptRequested)).Single();
        sent.Lines.Single().ShouldBe(new ReceiptLine("BOOK", 100m, 8.3m)); // (630 + 20 + 180 for the printing) / 100
        (asked.UnitCost, asked.HasPendingRequest).ShouldBe((8.3m, true));
        (done.Status, done.ReceivedQuantity, done.ReceivedValue).ShouldBe(("completed", 100m, 830m));
    }

    [Fact]
    public async Task ACompletedOrReleasedOrderIsNotCancelledWhileARequestWaitsAndMoreThanIsStillToMakeIsRefused()
    {
        var (context, bomId) = await SeededAsync(database, "wo11");
        await using var _ = context;
        var order = await ReleasedAsync(context, bomId);
        var asked = (await IssueAsync(context, order, new IssueInput("PAPER", 10))).Value;

        (await MoveAsync(context, asked, WorkOrderStep.Cancel, "stop")).Status.ShouldBe(ResultStatus.Conflict);
        await Should.ThrowAsync<DomainException>(async () => await ReceiveAsync(context, asked, 1)); // not in progress yet
        (await context.WorkOrders.CountAsync(o => o.Id == order.Id, Ct)).ShouldBe(1);
    }

    // ---- M4: time, the frozen plan, the completion entry and the reports ----

    private static GetWorkOrderHandler Getter(ManufacturingDbContext c) =>
        new(Repo<WorkOrder>(c), Companies(c), Repo<ItemCopy>(c), Repo<ItemCostCopy>(c), Repo<WarehouseCopy>(c), Repo<Bom>(c));

    private static async Task<WorkOrderDto> ReloadAsync(ManufacturingDbContext c, WorkOrderDto order) => (await Getter(c).Handle(new GetWorkOrderQuery("HQ", order.Id), Ct)).Value;

    /// <summary>A released order (plan frozen: paper 210 at 40 and ink 2.5 at 8), issued (630 + 20), 40 minutes booked less than planned... then all 100 received at 830 and completed by Inventory's answer.</summary>
    private static async Task<WorkOrderDto> FinishedAsync(ManufacturingDbContext c, int bomId, decimal? minutes = 100m, string finishedLot = "B1", string paperLot = "P-77")
    {
        var order = await ReleasedAsync(c, bomId);
        await IssueAsync(c, order, new IssueInput("PAPER", 210), new IssueInput("INK", 2.5m));
        await AnswerAsync(c, new ProductionAnswered("HQ", $"{order.Number}:1", order.Number, "issue", true, "ISS-1", null, [new("PAPER", paperLot, 210m, 630m), new("INK", "", 2.5m, 20m)]));
        var running = await ReloadAsync(c, order);
        if (minutes is { } m)
            running = (await new BookTimeHandler(Repo<WorkOrder>(c), Repo<Bom>(c), Repo<WarehouseCopy>(c), Repo<ItemCopy>(c), Repo<ItemCostCopy>(c), Companies(c), Events(c))
                .Handle(new BookTimeCommand("HQ", order.Id, running.Version, [new OperationTime(1, m)]), Ct)).Value;
        await ReceiveAsync(c, running, 100);
        await AnswerAsync(c, new ProductionAnswered("HQ", $"{order.Number}:2", order.Number, "receipt", true, "RCV-1", null, [new("BOOK", finishedLot, 100m, 830m)]));
        return await ReloadAsync(c, order);
    }

    private static async Task AnswerFromFinanceAsync<T>(ManufacturingDbContext c, string type, T answer, IIntegrationEventHandler handler)
    {
        c.ChangeTracker.Clear();
        await handler.HandleAsync(new IntegrationEnvelope(Guid.NewGuid(), type, "t", "answer", DateTimeOffset.UnixEpoch, "x", "erp-finance", JsonSerializer.SerializeToElement(answer, IntegrationEnvelope.JsonOptions)), Ct);
        await c.SaveChangesAsync(Ct);
        c.ChangeTracker.Clear();
    }

    [Fact]
    public async Task ReleasingFreezesThePlanForTheMaterialsAndBookedTimeIsCostedAtTheOrdersRate()
    {
        var (context, bomId) = await SeededAsync(database, "wo12");
        await using var _ = context;
        var noCost = await ReleasedAsync(context, bomId); // ink has no cost yet: the plan stays unknown
        context.Add(ItemCostCopy.Create("HQ", "INK", 8m, new DateOnly(2027, 3, 1)));
        await context.SaveChangesAsync(Ct);

        var order = await ReleasedAsync(context, bomId);
        var booked = (await new BookTimeHandler(Repo<WorkOrder>(context), Repo<Bom>(context), Repo<WarehouseCopy>(context), Repo<ItemCopy>(context), Repo<ItemCostCopy>(context), Companies(context), Events(context))
            .Handle(new BookTimeCommand("HQ", order.Id, order.Version, [new OperationTime(1, 100m)]), Ct)).Value;

        noCost.PlannedMaterials.ShouldBeNull();
        order.PlannedMaterials.ShouldBe(8420m); // 210 x 40 + 2.5 x 8
        booked.Operations.Single().ShouldSatisfyAllConditions(o => o.ActualMinutes.ShouldBe(100m), o => o.ActualCost.ShouldBe(200m), o => o.Cost.ShouldBe(180m));
        booked.ActualOperationsCost.ShouldBe(200m);
        await Should.ThrowAsync<DomainException>(async () => await new BookTimeHandler(Repo<WorkOrder>(context), Repo<Bom>(context), Repo<WarehouseCopy>(context), Repo<ItemCopy>(context), Repo<ItemCostCopy>(context), Companies(context), Events(context))
            .Handle(new BookTimeCommand("HQ", order.Id, booked.Version, [new OperationTime(1, -5m)]), Ct));
    }

    [Fact]
    public async Task TheLastReceiptCompletesTheOrderAndSendsItsEntryToFinanceWhichFinanceAnswers()
    {
        var (context, bomId) = await SeededAsync(database, "wo13");
        await using var _ = context;

        var done = await FinishedAsync(context, bomId); // issued 650, received 830, operations booked 200

        var sent = (await PublishedAsync<PostingRequested>(context, ManufacturingEvents.PostingRequested)).Single();
        (sent.Document.DocumentType, sent.Document.DocumentId, sent.Document.Version, sent.CompanyCode, sent.Currency).ShouldBe(("production-completion", $"HQ:{done.Number}", 1, "HQ", "EGP"));
        sent.Lines.Select(l => (l.Role, l.Amount)).ShouldBe([("work-in-progress", 180m), ("labour-absorbed", 200m), ("production-variance", 20m)]);
        (done.Status, done.LedgerStatus).ShouldBe(("completed", "pending"));

        await AnswerFromFinanceAsync(context, ManufacturingEvents.EntryPosted, new EntryPosted(sent.Document, "HQ", "JE-2027-000009", new DateOnly(2027, 3, 15)), new EntryPostedHandler(Repo<WorkOrder>(context)));
        var booked = await ReloadAsync(context, done);
        (booked.LedgerStatus, booked.LedgerEntry).ShouldBe(("posted", "JE-2027-000009"));
    }

    [Fact]
    public async Task AnEntryFinanceRefusesShowsWhyAndIsSentAgainWithTheNextAttemptAndAnOtherModulesAnswerIsIgnored()
    {
        var (context, bomId) = await SeededAsync(database, "wo14");
        await using var _ = context;
        var done = await FinishedAsync(context, bomId);
        var sent = (await PublishedAsync<PostingRequested>(context, ManufacturingEvents.PostingRequested)).Single();

        await AnswerFromFinanceAsync(context, ManufacturingEvents.PostingRejected, new PostingRejected(new DocumentRef("erp-expenses", "production-completion", sent.Document.DocumentId, 1), "HQ", "x", "not ours"), new PostingRejectedHandler(Repo<WorkOrder>(context)));
        (await ReloadAsync(context, done)).LedgerStatus.ShouldBe("pending");

        await AnswerFromFinanceAsync(context, ManufacturingEvents.PostingRejected, new PostingRejected(sent.Document, "HQ", "no-rule", "No posting rule for production-completion."), new PostingRejectedHandler(Repo<WorkOrder>(context)));
        var rejected = await ReloadAsync(context, done);
        (rejected.LedgerStatus, rejected.LedgerCode, rejected.LedgerReason).ShouldBe(("rejected", "no-rule", "No posting rule for production-completion."));

        var again = (await new SendOrderToLedgerHandler(Repo<WorkOrder>(context), Repo<Bom>(context), Repo<WarehouseCopy>(context), Repo<ItemCopy>(context), Repo<ItemCostCopy>(context), Companies(context), Events(context))
            .Handle(new SendOrderToLedgerCommand("HQ", done.Id, rejected.Version), Ct)).Value;
        again.LedgerStatus.ShouldBe("pending");
        (await PublishedAsync<PostingRequested>(context, ManufacturingEvents.PostingRequested)).Select(p => p.Document.Version).ShouldBe([1, 2]);
    }

    [Fact]
    public async Task AnOrderClosedByHandSendsItsEntryToo()
    {
        var (context, bomId) = await SeededAsync(database, "wo15");
        await using var _ = context;
        var order = await ReleasedAsync(context, bomId);
        await IssueAsync(context, order, new IssueInput("PAPER", 105), new IssueInput("INK", 1.25m));
        await AnswerAsync(context, new ProductionAnswered("HQ", $"{order.Number}:1", order.Number, "issue", true, "ISS-1", null, [new("PAPER", "", 105m, 315m), new("INK", "", 1.25m, 10m)]));
        var running = await ReloadAsync(context, order);
        await ReceiveAsync(context, running, 50);
        await AnswerAsync(context, new ProductionAnswered("HQ", $"{order.Number}:2", order.Number, "receipt", true, "RCV-1", null, [new("BOOK", "", 50m, 415m)]));

        var closed = (await MoveAsync(context, await ReloadAsync(context, order), WorkOrderStep.Complete)).Value;

        (closed.Status, closed.LedgerStatus).ShouldBe(("completed", "pending"));
        (await PublishedAsync<PostingRequested>(context, ManufacturingEvents.PostingRequested)).Single().Lines.Select(l => l.Role).ShouldBe(["work-in-progress", "production-variance"]); // no time booked: no labour absorbed
    }

    [Fact]
    public async Task TheVarianceReportListsCompletedOrdersOfThePeriodPlannedAgainstActual()
    {
        var (context, bomId) = await SeededAsync(database, "wo16");
        await using var _ = context;
        context.Add(ItemCostCopy.Create("HQ", "INK", 8m, new DateOnly(2027, 3, 1)));
        await context.SaveChangesAsync(Ct);
        var done = await FinishedAsync(context, bomId);
        await ReleasedAsync(context, bomId); // a released one is not in the report
        var handler = new GetVarianceHandler(Repo<WorkOrder>(context), Repo<ItemCopy>(context), Companies(context), new Clock());

        var report = (await handler.Handle(new GetVarianceQuery("hq", new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 31)), Ct)).Value;
        var elsewhere = (await handler.Handle(new GetVarianceQuery("hq", new DateOnly(2027, 4, 1), new DateOnly(2027, 4, 30)), Ct)).Value;

        var row = report.Rows.Single();
        (row.Number, row.PlannedMaterials, row.ActualMaterials, row.MaterialsVariance).ShouldBe((done.Number, 8420m, 650m, -7770m));
        (row.PlannedOperations, row.ActualOperations, row.OperationsVariance, row.TotalVariance).ShouldBe((180m, 200m, 20m, -7750m));
        (report.Currency, report.TotalVariance, report.WithoutPlan).ShouldBe(("EGP", -7750m, 0));
        elsewhere.Rows.ShouldBeEmpty();
        (await handler.Handle(new GetVarianceQuery("hq", new DateOnly(2027, 5, 1), new DateOnly(2027, 4, 1)), Ct)).Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task TheTraceFindsTheOrderThatMadeAFinishedBatchAndTheOrdersThatUsedAComponentBatchAndExportsToExcel()
    {
        var (context, bomId) = await SeededAsync(database, "wo17");
        await using var _ = context;
        var done = await FinishedAsync(context, bomId, finishedLot: "B-100", paperLot: "P-77");
        var trace = new GetTraceHandler(Repo<WorkOrder>(context), Repo<ItemCopy>(context), Companies(context));

        var made = (await trace.Handle(new GetTraceQuery("HQ", "book", "B-100"), Ct)).Value;
        var used = (await trace.Handle(new GetTraceQuery("HQ", "PAPER", "P-77"), Ct)).Value;
        var none = (await trace.Handle(new GetTraceQuery("HQ", "PAPER", "P-99"), Ct)).Value;

        made.Produced.Single().ShouldSatisfyAllConditions(o => o.Number.ShouldBe(done.Number), o => o.Consumed.Select(l => (l.ItemCode, l.Lot, l.Quantity)).ShouldBe([("INK", "", 2.5m), ("PAPER", "P-77", 210m)]));
        made.UsedIn.ShouldBeEmpty();
        used.UsedIn.Single().Made.Select(l => (l.ItemCode, l.Lot, l.Quantity, l.Value)).ShouldBe([("BOOK", "B-100", 100m, 830m)]);
        (none.Produced.Count, none.UsedIn.Count).ShouldBe((0, 0));
        (await trace.Handle(new GetTraceQuery("HQ", "PAPER", " "), Ct)).Status.ShouldBe(ResultStatus.Invalid);

        var sheet = Reports.TraceSheets(made, true).Single();
        sheet.Rows.Count.ShouldBe(3 + 3); // title, blank, headings, then 1 made and 2 used
        WorkbookWriter.Write(Reports.TraceSheets(made, false), false).Length.ShouldBeGreaterThan(500);
    }

    // ---- M5: order-changed events and replay ----

    [Fact]
    public async Task EveryMoveOfAnOrderPublishesItsTotalsWithItsVersionAndADraftPublishesNothing()
    {
        var (context, bomId) = await SeededAsync(database, "wo18");
        await using var _ = context;
        context.Add(ItemCostCopy.Create("HQ", "INK", 8m, new DateOnly(2027, 3, 1)));
        await context.SaveChangesAsync(Ct);
        var draft = (await CreateAsync(context, Input(bomId))).Value;
        (await PublishedAsync<OrderChanged>(context, ManufacturingEvents.OrderChanged)).ShouldBeEmpty();
        var done = await FinishedAsync(context, bomId);

        var sent = await PublishedAsync<OrderChanged>(context, ManufacturingEvents.OrderChanged);
        var mine = sent.Where(e => e.Number == done.Number).ToList();

        mine.Select(e => e.Status).ShouldBe(["released", "in-progress", "in-progress", "completed"]); // release, issue answer, time booked, the last receipt answer
        mine.Select(e => e.Version).ShouldBe([.. mine.Select(e => e.Version).OrderBy(v => v)]);
        mine.Select(e => e.Version).Distinct().Count().ShouldBe(mine.Count);
        var last = mine[^1];
        (last.CompanyCode, last.Currency, last.IssuedMaterials, last.ActualOperations, last.ReceivedQuantity, last.Quantity).ShouldBe(("HQ", "EGP", 650m, 200m, 100m, 100m));
        last.CompletedOn.ShouldBe(new DateOnly(2027, 3, 15));
    }

    [Fact]
    public async Task TheReplaySendsEveryOrderThatLeftDraftOnceAndChangesNothing()
    {
        var (context, bomId) = await SeededAsync(database, "wo19");
        await using var _ = context;
        await CreateAsync(context, Input(bomId)); // a draft stays home
        var released = await ReleasedAsync(context, bomId);
        var before = (await PublishedAsync<OrderChanged>(context, ManufacturingEvents.OrderChanged)).Count;

        var result = (await new ReplayHandler(Repo<WorkOrder>(context), Companies(context), Events(context)).Handle(new ReplayCommand("hq"), Ct)).Value;

        result.ShouldBe(new ReplayDto("HQ", 1));
        var sent = await PublishedAsync<OrderChanged>(context, ManufacturingEvents.OrderChanged);
        sent.Count.ShouldBe(before + 1);
        sent[^1].ShouldSatisfyAllConditions(e => e.Number.ShouldBe(released.Number), e => e.Status.ShouldBe("released"), e => e.Version.ShouldBe(released.Version));
    }
}
