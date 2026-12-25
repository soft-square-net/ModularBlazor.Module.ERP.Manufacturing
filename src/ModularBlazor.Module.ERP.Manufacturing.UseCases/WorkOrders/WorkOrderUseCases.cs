using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Manufacturing.Core;
using ModularBlazor.Module.ERP.Manufacturing.Core.BomAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.ItemAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.WarehouseAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.WorkOrderAggregate;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Manufacturing.UseCases.WorkOrders;

/// <summary>The words the API uses for an order's status.</summary>
public static class WorkOrderWords
{
    public static string Name(WorkOrderStatus status) => status switch
    {
        WorkOrderStatus.InProgress => "in-progress",
        _ => status.ToString().ToLowerInvariant()
    };

    /// <summary>The status a list is filtered by, checked; null for all.</summary>
    public static WorkOrderStatus? StatusFilter(string? word) => string.IsNullOrWhiteSpace(word) ? null : word.Trim().ToLowerInvariant() switch
    {
        "draft" => WorkOrderStatus.Draft,
        "released" => WorkOrderStatus.Released,
        "in-progress" => WorkOrderStatus.InProgress,
        "completed" => WorkOrderStatus.Completed,
        "cancelled" => WorkOrderStatus.Cancelled,
        _ => throw new DomainException("The status is draft, released, in-progress, completed or cancelled.")
    };
}

public sealed record WorkOrderSummaryDto(
    int Id, string CompanyCode, string Number, string ItemCode, string NameEn, string NameAr, string UnitCode, decimal Quantity, string Status, string WarehouseCode, DateOnly PlannedStart, DateOnly? PlannedEnd);

/// <param name="IssuedQuantity">What Inventory has taken out for this order so far.</param>
/// <param name="IssuedValue">What it was worth (Inventory's average cost at the time).</param>
public sealed record WorkOrderComponentDto(
    int LineNumber, string ItemCode, string NameEn, string NameAr, string UnitCode, decimal Quantity, decimal? UnitCost, decimal? Cost, decimal IssuedQuantity, decimal IssuedValue, decimal Remaining);

/// <summary>A request the order made of Inventory: <c>Kind</c> is "issue" or "receipt", <c>Status</c> "pending", "posted" or "refused" (with the reason).</summary>
public sealed record ProductionRequestDto(
    int Number, string Kind, string Status, decimal Quantity, string Summary, DateTimeOffset RequestedAt, string? RequestedBy, DateTimeOffset? AnsweredAt, string? DocumentNumber, string? Reason, decimal Value);

public sealed record WorkOrderOperationDto(int LineNumber, string Name, decimal Minutes, decimal RatePerHour, decimal Cost, decimal? ActualMinutes, decimal ActualCost);

/// <summary>
/// An order with its lines. While a draft the lines are a <c>Preview</c> of the bill scaled to the quantity; once released they are the copy. Costs are the plan: components at the
/// company's last item cost (a component with none is counted in <c>MissingCosts</c> and adds nothing) plus the operations.
/// </summary>
public sealed record WorkOrderDto(
    int Id, string CompanyCode, string Number, string ItemCode, string NameEn, string NameAr, string UnitCode, decimal Quantity, int BomId, string BomName, decimal BomBatchQuantity,
    string WarehouseCode, string WarehouseNameEn, string WarehouseNameAr, DateOnly PlannedStart, DateOnly? PlannedEnd, string Status, bool Preview, string Currency,
    IReadOnlyList<WorkOrderComponentDto> Components, IReadOnlyList<WorkOrderOperationDto> Operations, decimal MaterialsCost, decimal OperationsCost, decimal TotalCost, int MissingCosts,
    DateTimeOffset CreatedAt, string? CreatedBy, DateTimeOffset? ReleasedAt, string? ReleasedBy, DateTimeOffset? CancelledAt, string? CancelledBy, string? CancelledReason, int Version,
    decimal ReceivedQuantity, decimal ReceivedValue, decimal IssuedMaterialsValue, decimal UnitCost, bool HasPendingRequest, string Tracking,
    IReadOnlyList<ProductionRequestDto> Requests, DateTimeOffset? CompletedAt, string? CompletedBy,
    decimal? PlannedMaterials, decimal ActualOperationsCost, decimal? MaterialsVariance, decimal OperationsVariance, string LedgerStatus, string? LedgerEntry, string? LedgerCode, string? LedgerReason);

public sealed record WorkOrderInput(int BomId, decimal Quantity, string? WarehouseCode, DateOnly PlannedStart, DateOnly? PlannedEnd);

internal sealed class WorkOrderReader(
    IReadRepository<ItemCopy> items, IReadRepository<ItemCostCopy> costs, IReadRepository<WarehouseCopy> warehouses, IReadRepository<Bom> boms)
{
    public async Task<WorkOrderDto> DtoAsync(WorkOrder order, CompanyCopy company, CancellationToken ct)
    {
        var preview = order.Status == WorkOrderStatus.Draft;
        IReadOnlyList<OrderComponentDetails> components;
        IReadOnlyList<OrderOperationDetails> operations;
        if (preview)
        {
            var bom = await boms.FirstOrDefaultAsync(new BomByIdSpec(order.BomId), ct);
            (components, operations) = bom is null ? ([], []) : WorkOrder.Scale(bom, order.Quantity);
        }
        else
        {
            components = [.. order.Components.Select(c => new OrderComponentDetails(c.LineNumber, c.ItemCode, c.Quantity))];
            operations = [.. order.Operations.Select(o => new OrderOperationDetails(o.LineNumber, o.Name, o.Minutes, o.RatePerHour))];
        }
        var codes = components.Select(c => c.ItemCode).Append(order.ItemCode).Distinct().ToList();
        var byCode = (await items.ListAsync(new ItemCopiesByCodesSpec(codes), ct)).ToDictionary(i => i.Code);
        var unitCosts = (await costs.ListAsync(new ItemCostsSpec(order.CompanyCode, codes), ct)).ToDictionary(c => c.ItemCode, c => c.UnitCost);
        var lines = components.Select(c =>
        {
            byCode.TryGetValue(c.ItemCode, out var item);
            decimal? unit = unitCosts.TryGetValue(c.ItemCode, out var u) ? u : null;
            var kept = order.Components.FirstOrDefault(k => k.ItemCode == c.ItemCode && k.LineNumber == c.LineNumber);
            return new WorkOrderComponentDto(c.LineNumber, c.ItemCode, item?.NameEn ?? c.ItemCode, item?.NameAr ?? c.ItemCode, item?.UnitCode ?? "", c.Quantity, unit,
                unit is { } x ? decimal.Round(c.Quantity * x, 2, MidpointRounding.AwayFromZero) : null, kept?.IssuedQuantity ?? 0m, kept?.IssuedValue ?? 0m, kept?.Remaining ?? c.Quantity);
        }).ToList();
        var ops = operations.Select(o =>
        {
            var kept = order.Operations.FirstOrDefault(k => k.LineNumber == o.LineNumber);
            return new WorkOrderOperationDto(o.LineNumber, o.Name, o.Minutes, o.RatePerHour, decimal.Round(o.Minutes / 60m * o.RatePerHour, 2, MidpointRounding.AwayFromZero), kept?.ActualMinutes, kept?.ActualCost ?? 0m);
        }).ToList();
        var materials = lines.Sum(l => l.Cost ?? 0);
        var operationsCost = ops.Sum(o => o.Cost);
        byCode.TryGetValue(order.ItemCode, out var finished);
        var warehouse = await warehouses.FirstOrDefaultAsync(new WarehouseCopyByCodeSpec(order.CompanyCode, order.WarehouseCode), ct);
        return new WorkOrderDto(order.Id, order.CompanyCode, order.Number, order.ItemCode, finished?.NameEn ?? order.ItemCode, finished?.NameAr ?? order.ItemCode, finished?.UnitCode ?? "",
            order.Quantity, order.BomId, order.BomName, order.BomBatchQuantity, order.WarehouseCode, warehouse?.NameEn ?? order.WarehouseCode, warehouse?.NameAr ?? order.WarehouseCode,
            order.PlannedStart, order.PlannedEnd, WorkOrderWords.Name(order.Status), preview, company.BaseCurrency, lines, ops, materials, operationsCost, materials + operationsCost,
            lines.Count(l => l.UnitCost is null), order.CreatedAt, order.CreatedBy, order.ReleasedAt, order.ReleasedBy, order.CancelledAt, order.CancelledBy, order.CancelledReason, order.Version,
            order.ReceivedQuantity, order.ReceivedValue, order.Components.Sum(c => c.IssuedValue), order.Status == WorkOrderStatus.Draft ? 0m : order.UnitCost, order.HasPendingRequest,
            finished?.Tracking ?? "None",
            [.. order.Requests.OrderBy(r => r.Number).Select(r => new ProductionRequestDto(r.Number, r.Kind.ToString().ToLowerInvariant(), r.Status.ToString().ToLowerInvariant(), r.Quantity, r.Summary,
                r.RequestedAt, r.RequestedBy, r.AnsweredAt, r.DocumentNumber, r.Reason, r.Value))], order.CompletedAt, order.CompletedBy,
            order.PlannedMaterials, order.ActualOperations, order.MaterialsVariance, order.OperationsVariance, order.LedgerStatus.ToString().ToLowerInvariant(), order.LedgerEntry, order.LedgerCode, order.LedgerReason);
    }
}

public sealed record ListWorkOrdersQuery(string Company, string? Status, string? Item) : IQuery<Result<IReadOnlyList<WorkOrderSummaryDto>>>;

public sealed class ListWorkOrdersHandler(IReadRepository<WorkOrder> orders, IReadRepository<ItemCopy> items, CompanyDirectory companies)
    : IQueryHandler<ListWorkOrdersQuery, Result<IReadOnlyList<WorkOrderSummaryDto>>>
{
    public async ValueTask<Result<IReadOnlyList<WorkOrderSummaryDto>>> Handle(ListWorkOrdersQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, IReadOnlyList<WorkOrderSummaryDto>>();
        var found = await orders.ListAsync(new WorkOrdersOfCompanySpec(company.Value.Code, WorkOrderWords.StatusFilter(query.Status), query.Item), ct);
        var byCode = (await items.ListAsync(new ItemCopiesByCodesSpec([.. found.Select(o => o.ItemCode).Distinct()]), ct)).ToDictionary(i => i.Code);
        return Result<IReadOnlyList<WorkOrderSummaryDto>>.Success([.. found.Select(o =>
        {
            byCode.TryGetValue(o.ItemCode, out var item);
            return new WorkOrderSummaryDto(o.Id, o.CompanyCode, o.Number, o.ItemCode, item?.NameEn ?? o.ItemCode, item?.NameAr ?? o.ItemCode, item?.UnitCode ?? "", o.Quantity,
                WorkOrderWords.Name(o.Status), o.WarehouseCode, o.PlannedStart, o.PlannedEnd);
        })]);
    }
}

public sealed record GetWorkOrderQuery(string Company, int Id) : IQuery<Result<WorkOrderDto>>;

public sealed class GetWorkOrderHandler(
    IReadRepository<WorkOrder> orders, CompanyDirectory companies, IReadRepository<ItemCopy> items, IReadRepository<ItemCostCopy> costs, IReadRepository<WarehouseCopy> warehouses, IReadRepository<Bom> boms)
    : IQueryHandler<GetWorkOrderQuery, Result<WorkOrderDto>>
{
    public async ValueTask<Result<WorkOrderDto>> Handle(GetWorkOrderQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, WorkOrderDto>();
        return await orders.FirstOrDefaultAsync(new WorkOrderByIdSpec(company.Value.Code, query.Id), ct) is { } order
            ? await new WorkOrderReader(items, costs, warehouses, boms).DtoAsync(order, company.Value, ct)
            : Result<WorkOrderDto>.NotFound($"There is no work order {query.Id} in {query.Company}.");
    }
}

public sealed record CreateWorkOrderCommand(string Company, WorkOrderInput Input) : ICommand<Result<WorkOrderDto>>;

/// <summary>Opens a draft order for an approved bill. It is numbered inside one transaction with its saving, so a failed save gives the number back.</summary>
public sealed class CreateWorkOrderHandler(
    IRepository<WorkOrder> orders, IReadRepository<Bom> boms, IReadRepository<WarehouseCopy> warehouses, IReadRepository<ItemCopy> items, IReadRepository<ItemCostCopy> costs,
    CompanyDirectory companies, IWorkOrderNumbers numbers, ITransactions transactions, IAccessScopes access, TimeProvider clock) : ICommandHandler<CreateWorkOrderCommand, Result<WorkOrderDto>>
{
    public async ValueTask<Result<WorkOrderDto>> Handle(CreateWorkOrderCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, WorkOrderDto>();
        var bom = await boms.FirstOrDefaultAsync(new BomByIdSpec(command.Input.BomId), ct);
        if (bom is null) return Result<WorkOrderDto>.NotFound($"There is no bill of materials {command.Input.BomId}.");
        var warehouse = await warehouses.FirstOrDefaultAsync(new WarehouseCopyByCodeSpec(company.Value.Code, Rules.ItemCode(command.Input.WarehouseCode)), ct);
        var now = clock.GetUtcNow();
        var date = DateOnly.FromDateTime(now.UtcDateTime);
        await numbers.EnsureAsync(company.Value.Code, date.Year, ct);
        return await transactions.RunAsync<Result<WorkOrderDto>>(async token =>
        {
            var number = await numbers.NextAsync(company.Value.Code, date, token);
            var order = WorkOrder.Create(company.Value.Code, number, bom, command.Input.Quantity, warehouse, command.Input.PlannedStart, command.Input.PlannedEnd, access.UserId, now);
            await orders.AddAsync(order, token);
            return await new WorkOrderReader(items, costs, warehouses, boms).DtoAsync(order, company.Value, token);
        }, ct);
    }
}

public sealed record UpdateWorkOrderCommand(string Company, int Id, int Version, WorkOrderInput Input) : ICommand<Result<WorkOrderDto>>;

public sealed class UpdateWorkOrderHandler(
    IRepository<WorkOrder> orders, IReadRepository<Bom> boms, IReadRepository<WarehouseCopy> warehouses, IReadRepository<ItemCopy> items, IReadRepository<ItemCostCopy> costs, CompanyDirectory companies)
    : ICommandHandler<UpdateWorkOrderCommand, Result<WorkOrderDto>>
{
    public async ValueTask<Result<WorkOrderDto>> Handle(UpdateWorkOrderCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, WorkOrderDto>();
        var order = await orders.FirstOrDefaultAsync(new WorkOrderByIdSpec(company.Value.Code, command.Id), ct);
        if (order is null) return Result<WorkOrderDto>.NotFound($"There is no work order {command.Id} in {command.Company}.");
        if (order.Version != command.Version) return Result<WorkOrderDto>.Conflict(Stale.Message($"The work order {order.Number}"));
        if (order.Status != WorkOrderStatus.Draft) return Result<WorkOrderDto>.Conflict("Only a draft work order can be changed.");
        var bom = await boms.FirstOrDefaultAsync(new BomByIdSpec(command.Input.BomId), ct);
        if (bom is null) return Result<WorkOrderDto>.NotFound($"There is no bill of materials {command.Input.BomId}.");
        var warehouse = await warehouses.FirstOrDefaultAsync(new WarehouseCopyByCodeSpec(company.Value.Code, Rules.ItemCode(command.Input.WarehouseCode)), ct);
        order.Edit(bom, command.Input.Quantity, warehouse, command.Input.PlannedStart, command.Input.PlannedEnd);
        await orders.UpdateAsync(order, ct);
        return await new WorkOrderReader(items, costs, warehouses, boms).DtoAsync(order, company.Value, ct);
    }
}

public enum WorkOrderStep { Release, Cancel, Complete }

public sealed record MoveWorkOrderCommand(string Company, int Id, int Version, WorkOrderStep Step, string? Reason = null) : ICommand<Result<WorkOrderDto>>;

/// <summary>Release (copy the bill's lines, scaled) or cancel (with a reason) an order.</summary>
public sealed class MoveWorkOrderHandler(
    IRepository<WorkOrder> orders, IReadRepository<Bom> boms, IReadRepository<WarehouseCopy> warehouses, IReadRepository<ItemCopy> items, IReadRepository<ItemCostCopy> costs,
    CompanyDirectory companies, IIntegrationEvents events, IAccessScopes access, TimeProvider clock) : ICommandHandler<MoveWorkOrderCommand, Result<WorkOrderDto>>
{
    public async ValueTask<Result<WorkOrderDto>> Handle(MoveWorkOrderCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, WorkOrderDto>();
        var order = await orders.FirstOrDefaultAsync(new WorkOrderByIdSpec(company.Value.Code, command.Id), ct);
        if (order is null) return Result<WorkOrderDto>.NotFound($"There is no work order {command.Id} in {command.Company}.");
        if (order.Version != command.Version) return Result<WorkOrderDto>.Conflict(Stale.Message($"The work order {order.Number}"));
        var now = clock.GetUtcNow();
        try
        {
            if (command.Step == WorkOrderStep.Release)
            {
                var bom = await boms.FirstOrDefaultAsync(new BomByIdSpec(order.BomId), ct);
                if (bom is null) return Result<WorkOrderDto>.NotFound($"There is no bill of materials {order.BomId}.");
                // The plan for the materials is frozen now, at the items' average cost today; an item without a cost leaves it unknown.
                var (scaled, _) = WorkOrder.Scale(bom, order.Quantity);
                var unitCosts = (await costs.ListAsync(new ItemCostsSpec(order.CompanyCode, [.. scaled.Select(c => c.ItemCode).Distinct()]), ct)).ToDictionary(c => c.ItemCode, c => c.UnitCost);
                decimal? planned = scaled.All(c => unitCosts.ContainsKey(c.ItemCode)) ? scaled.Sum(c => decimal.Round(c.Quantity * unitCosts[c.ItemCode], 2, MidpointRounding.AwayFromZero)) : null;
                order.Release(bom, access.UserId, now, planned);
            }
            else if (command.Step == WorkOrderStep.Complete)
            {
                order.Complete(access.UserId, now);
                Ledger.LedgerRequests.SendIfAny(events, order, company.Value.BaseCurrency);
            }
            else order.Cancel(command.Reason, access.UserId, now);
        }
        catch (DomainException ex) when (ex.Message.StartsWith("Only a", StringComparison.Ordinal) || ex.Message.Contains("no longer", StringComparison.Ordinal))
        {
            // A move the order's state or its bill does not allow conflicts with how things stand; a bad value (no reason, no components) stays a bad request.
            return Result<WorkOrderDto>.Conflict(ex.Message);
        }
        OrderEvents.Publish(events, order, company.Value.BaseCurrency);
        await orders.UpdateAsync(order, ct);
        return await new WorkOrderReader(items, costs, warehouses, boms).DtoAsync(order, company.Value, ct);
    }
}

public sealed record DeleteWorkOrderCommand(string Company, int Id) : ICommand<Result>;

public sealed class DeleteWorkOrderHandler(IRepository<WorkOrder> orders) : ICommandHandler<DeleteWorkOrderCommand, Result>
{
    public async ValueTask<Result> Handle(DeleteWorkOrderCommand command, CancellationToken ct)
    {
        var order = await orders.FirstOrDefaultAsync(new WorkOrderByIdSpec(Rules.ItemCode(command.Company), command.Id, false), ct);
        if (order is null) return Result.NotFound($"There is no work order {command.Id} in {command.Company}.");
        if (order.Status != WorkOrderStatus.Draft) return Result.Conflict("Only a draft work order is deleted; a released, finished or cancelled one is kept.");
        await orders.DeleteAsync(order, ct);
        return Result.Success();
    }
}
