using System.Globalization;
using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Manufacturing.Core;
using ModularBlazor.Module.ERP.Manufacturing.Core.BomAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.ItemAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.WarehouseAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.WorkOrderAggregate;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Manufacturing.UseCases.WorkOrders;

/// <summary>One component to issue and how much.</summary>
public sealed record IssueInput(string ItemCode, decimal Quantity);

public sealed record IssueMaterialsCommand(string Company, int Id, int Version, IReadOnlyList<IssueInput> Lines, DateOnly? Date) : ICommand<Result<WorkOrderDto>>;

/// <summary>
/// Asks Inventory to take components out of the order's warehouse. Nothing moves here: the order keeps a pending request and the answer (Inventory's stock
/// document, or the reason it refused) arrives as an event. The request is published before the order is saved, in the same save.
/// </summary>
public sealed class IssueMaterialsHandler(
    IRepository<WorkOrder> orders, IReadRepository<Bom> boms, IReadRepository<WarehouseCopy> warehouses, IReadRepository<ItemCopy> items, IReadRepository<ItemCostCopy> costs,
    CompanyDirectory companies, IIntegrationEvents events, IAccessScopes access, TimeProvider clock) : ICommandHandler<IssueMaterialsCommand, Result<WorkOrderDto>>
{
    public async ValueTask<Result<WorkOrderDto>> Handle(IssueMaterialsCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, WorkOrderDto>();
        var order = await orders.FirstOrDefaultAsync(new WorkOrderByIdSpec(company.Value.Code, command.Id), ct);
        if (order is null) return Result<WorkOrderDto>.NotFound($"There is no work order {command.Id} in {command.Company}.");
        if (order.Version != command.Version) return Result<WorkOrderDto>.Conflict(Stale.Message($"The work order {order.Number}"));

        var now = clock.GetUtcNow();
        var request = order.RequestIssue([.. command.Lines.Select(l => (l.ItemCode, l.Quantity))], access.UserId, now);
        events.Publish(ManufacturingEvents.IssueRequested,
            new IssueRequested(order.CompanyCode, order.RequestId(request), order.Number, order.WarehouseCode, command.Date ?? DateOnly.FromDateTime(now.UtcDateTime),
                [.. command.Lines.Select(l => new IssueLine(Rules.ItemCode(l.ItemCode), l.Quantity))]),
            $"request:{order.CompanyCode}:{order.RequestId(request)}");
        await orders.UpdateAsync(order, ct);
        return await new WorkOrderReader(items, costs, warehouses, boms).DtoAsync(order, company.Value, ct);
    }
}

/// <param name="Batch">A batch-tracked finished item: its batch (needed), with <paramref name="Expiry"/> if it expires.</param>
/// <param name="Serials">A serial-tracked item: the serial numbers, one per unit, separated by commas, spaces or new lines (needed).</param>
public sealed record ReceiveGoodsCommand(string Company, int Id, int Version, decimal Quantity, string? Batch, DateOnly? Expiry, string? Serials, DateOnly? Date) : ICommand<Result<WorkOrderDto>>;

/// <summary>Asks Inventory to receive finished goods, in whole or in part, at the cost of what was issued plus the operations (the order's unit cost).</summary>
public sealed class ReceiveGoodsHandler(
    IRepository<WorkOrder> orders, IReadRepository<Bom> boms, IReadRepository<WarehouseCopy> warehouses, IReadRepository<ItemCopy> items, IReadRepository<ItemCostCopy> costs,
    CompanyDirectory companies, IIntegrationEvents events, IAccessScopes access, TimeProvider clock) : ICommandHandler<ReceiveGoodsCommand, Result<WorkOrderDto>>
{
    private static bool Is(ItemCopy? item, string tracking) => string.Equals(item?.Tracking, tracking, StringComparison.OrdinalIgnoreCase);

    public async ValueTask<Result<WorkOrderDto>> Handle(ReceiveGoodsCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, WorkOrderDto>();
        var order = await orders.FirstOrDefaultAsync(new WorkOrderByIdSpec(company.Value.Code, command.Id), ct);
        if (order is null) return Result<WorkOrderDto>.NotFound($"There is no work order {command.Id} in {command.Company}.");
        if (order.Version != command.Version) return Result<WorkOrderDto>.Conflict(Stale.Message($"The work order {order.Number}"));

        var finished = (await items.ListAsync(new ItemCopiesByCodesSpec([order.ItemCode]), ct)).FirstOrDefault();
        var batch = Rules.Text(command.Batch, 100, "batch");
        var serials = Rules.Text(command.Serials, 4000, "serial numbers");
        if (Is(finished, "Batch") && batch is null) throw new DomainException($"{order.ItemCode} is tracked by batch: enter the batch of the goods received.");
        if (Is(finished, "Serial") && serials is null) throw new DomainException($"{order.ItemCode} is tracked by serial number: enter the serial numbers of the goods received.");

        var now = clock.GetUtcNow();
        var request = order.RequestReceive(command.Quantity, access.UserId, now);
        events.Publish(ManufacturingEvents.ReceiptRequested,
            new ReceiptRequested(order.CompanyCode, order.RequestId(request), order.Number, order.WarehouseCode, command.Date ?? DateOnly.FromDateTime(now.UtcDateTime),
                [new ReceiptLine(order.ItemCode, command.Quantity, order.UnitCost, Is(finished, "Batch") ? batch : null, Is(finished, "Batch") ? command.Expiry : null,
                    Is(finished, "Serial") ? serials : null)]),
            $"request:{order.CompanyCode}:{order.RequestId(request)}");
        await orders.UpdateAsync(order, ct);
        return await new WorkOrderReader(items, costs, warehouses, boms).DtoAsync(order, company.Value, ct);
    }
}

/// <summary>
/// Inventory's answer to a request: the order keeps what became of it and, if posted, the moves and what they were worth. It only changes the tracked order
/// (the platform saves with the inbox record); a request this order does not have, or already has the answer of, changes nothing.
/// </summary>
public sealed class ProductionAnsweredHandler(IRepository<WorkOrder> orders, IReadRepository<CompanyCopy> companies, IIntegrationEvents events, TimeProvider clock) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var answer = envelope.DataAs<ProductionAnswered>();
        var colon = answer.RequestId?.LastIndexOf(':') ?? -1;
        if (colon <= 0 || string.IsNullOrWhiteSpace(answer.CompanyCode) || !int.TryParse(answer.RequestId![(colon + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var number)) return;
        var company = Rules.ItemCode(answer.CompanyCode);
        if (await orders.FirstOrDefaultAsync(new WorkOrderByNumberSpec(company, answer.RequestId[..colon]), ct) is not { } order) return; // an answer to another module's request
        var wasCompleted = order.Status == WorkOrderStatus.Completed;
        order.Answer(number, answer.Posted, answer.DocumentNumber, answer.Reason, [.. (answer.Moves ?? []).Select(m => new MoveAnswer(m.ItemCode, m.Lot, m.Quantity, m.Value))], clock.GetUtcNow());
        // The last goods received complete the order: its entry for the operations goes to Finance with the same save as the answer.
        if (await companies.FirstOrDefaultAsync(new CompanyByCodeSpec(company), ct) is not { } copy) return;
        OrderEvents.Publish(events, order, copy.BaseCurrency);
        if (!wasCompleted && order.Status == WorkOrderStatus.Completed) Ledger.LedgerRequests.SendIfAny(events, order, copy.BaseCurrency);
    }
}

public sealed record OperationTime(int LineNumber, decimal Minutes);

public sealed record BookTimeCommand(string Company, int Id, int Version, IReadOnlyList<OperationTime> Lines) : ICommand<Result<WorkOrderDto>>;

public sealed class BookTimeHandler(
    IRepository<WorkOrder> orders, IReadRepository<Bom> boms, IReadRepository<WarehouseCopy> warehouses, IReadRepository<ItemCopy> items, IReadRepository<ItemCostCopy> costs,
    CompanyDirectory companies, IIntegrationEvents events) : ICommandHandler<BookTimeCommand, Result<WorkOrderDto>>
{
    public async ValueTask<Result<WorkOrderDto>> Handle(BookTimeCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, WorkOrderDto>();
        var order = await orders.FirstOrDefaultAsync(new WorkOrderByIdSpec(company.Value.Code, command.Id), ct);
        if (order is null) return Result<WorkOrderDto>.NotFound($"There is no work order {command.Id} in {command.Company}.");
        if (order.Version != command.Version) return Result<WorkOrderDto>.Conflict(Stale.Message($"The work order {order.Number}"));
        order.BookTime([.. command.Lines.Select(l => (l.LineNumber, l.Minutes))]);
        OrderEvents.Publish(events, order, company.Value.BaseCurrency);
        await orders.UpdateAsync(order, ct);
        return await new WorkOrderReader(items, costs, warehouses, boms).DtoAsync(order, company.Value, ct);
    }
}
