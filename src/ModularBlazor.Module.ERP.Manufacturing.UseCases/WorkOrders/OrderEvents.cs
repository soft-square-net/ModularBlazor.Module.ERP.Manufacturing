using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.Companies;
using ModularBlazor.Module.ERP.Manufacturing.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.WorkOrderAggregate;

namespace ModularBlazor.Module.ERP.Manufacturing.UseCases.WorkOrders;

/// <summary>
/// <c>erp-manufacturing.order-changed.v1</c>: an order after a move (release, cancel, complete, an answer from Inventory, time booked), totals only: never a line, a lot or a person.
/// <c>Version</c> is the order's own version, so a receiver ignores an older or repeated send. Money is in the company's currency.
/// </summary>
public sealed record OrderChanged(
    string CompanyCode, int OrderId, string Number, string ItemCode, decimal Quantity, string Status, decimal ReceivedQuantity, decimal IssuedMaterials, decimal ActualOperations,
    string Currency, DateOnly PlannedStart, DateOnly? CompletedOn, int Version);

public static class OrderEvents
{
    /// <summary>Publishes the order as it is now. The platform saves it with the order (or the replay's save), so call it before the repository's update.</summary>
    public static void Publish(IIntegrationEvents events, WorkOrder order, string currency) =>
        events.Publish(ManufacturingEvents.OrderChanged,
            new OrderChanged(order.CompanyCode, order.Id, order.Number, order.ItemCode, order.Quantity, WorkOrderWords.Name(order.Status), order.ReceivedQuantity, order.IssuedMaterials,
                order.ActualOperations, currency, order.PlannedStart, order.CompletedAt is { } at ? DateOnly.FromDateTime(at.UtcDateTime) : null, order.Version),
            $"order-changed:{order.CompanyCode}:{order.Number}");
}

public sealed record ReplayDto(string Company, int Orders);

public sealed record ReplayCommand(string Company) : ICommand<Result<ReplayDto>>;

/// <summary>Sends every order that has left draft to Reporting again, for a module added later or a tile that missed events. Nothing changes here.</summary>
public sealed class ReplayHandler(IRepository<WorkOrder> orders, CompanyDirectory companies, IIntegrationEvents events) : ICommandHandler<ReplayCommand, Result<ReplayDto>>
{
    public async ValueTask<Result<ReplayDto>> Handle(ReplayCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, ReplayDto>();
        var found = await orders.ListAsync(new OrdersToReplaySpec(company.Value.Code), ct);
        foreach (var order in found) OrderEvents.Publish(events, order, company.Value.BaseCurrency);
        await orders.SaveChangesAsync(ct); // publishing writes outbox rows into the context; no order changed
        return new ReplayDto(company.Value.Code, found.Count);
    }
}
