using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Manufacturing.Core;
using ModularBlazor.Module.ERP.Manufacturing.Core.BomAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.ItemAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.WarehouseAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.WorkOrderAggregate;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.Companies;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.WorkOrders;

namespace ModularBlazor.Module.ERP.Manufacturing.UseCases.Ledger;

// The messages as Finance reads and writes them (its own copy of them). A shape never changes.

public sealed record DocumentRef(string SourceModule, string DocumentType, string DocumentId, int Version);

public sealed record PostingLine(string Role, decimal Amount, string? CostCentre = null);

public sealed record PostingRequested(DocumentRef Document, string CompanyCode, DateOnly Date, string Currency, IReadOnlyList<PostingLine> Lines, string? Description = null);

public sealed record EntryPosted(DocumentRef Document, string CompanyCode, string EntryNumber, DateOnly Date);

public sealed record PostingRejected(DocumentRef Document, string CompanyCode, string Code, string Reason);

/// <summary>
/// The completion entry of an order. Inventory's own entries already put the materials into work in progress and the finished goods out of it (at the planned
/// operations' cost per unit); this entry adds the operations really worked as absorbed, and closes what is left of work in progress to the production variance.
/// </summary>
public static class LedgerRequests
{
    public const string SourceModule = "erp-manufacturing";
    public const string CompletionType = "production-completion";
    public const string WorkInProgressRole = "work-in-progress";
    public const string LabourAbsorbedRole = "labour-absorbed";
    public const string VarianceRole = "production-variance";

    public static string IdOf(WorkOrder order) => $"{order.CompanyCode}:{order.Number}";

    /// <summary>
    /// Work in progress stands at issued less received before this entry. Absorbing the operations adds them (debit work in progress, credit labour absorbed), and the
    /// rest, issued less received plus operations, is closed to the variance (debit when the order cost more than the goods were booked in at). Zero lines are left out;
    /// none at all means the order has nothing to book. Negative amounts take back (Finance flips the side).
    /// </summary>
    public static IReadOnlyList<PostingLine> Lines(WorkOrder order)
    {
        var operations = order.ActualOperations;
        var variance = order.IssuedMaterials - order.ReceivedValue + operations;
        var lines = new List<PostingLine>();
        if (order.ReceivedValue - order.IssuedMaterials != 0) lines.Add(new PostingLine(WorkInProgressRole, order.ReceivedValue - order.IssuedMaterials));
        if (operations != 0) lines.Add(new PostingLine(LabourAbsorbedRole, operations));
        if (variance != 0) lines.Add(new PostingLine(VarianceRole, variance));
        return lines;
    }

    public static void Send(IIntegrationEvents events, WorkOrder order, IReadOnlyList<PostingLine> lines, string currency, int attempt) =>
        events.Publish(ManufacturingEvents.PostingRequested,
            new PostingRequested(new DocumentRef(SourceModule, CompletionType, IdOf(order), attempt), order.CompanyCode, order.LedgerDate, currency, lines, $"Work order {order.Number} {order.ItemCode}"),
            $"{CompletionType}:{IdOf(order)}");

    /// <summary>Sends the entry of an order just completed, if it has anything to book. Returns whether it was sent.</summary>
    public static bool SendIfAny(IIntegrationEvents events, WorkOrder order, string currency)
    {
        var lines = Lines(order);
        if (lines.Count == 0) return false;
        Send(events, order, lines, currency, order.SendToLedger());
        return true;
    }
}

public sealed record SendOrderToLedgerCommand(string Company, int Id, int Version) : ICommand<Result<WorkOrderDto>>;

public sealed class SendOrderToLedgerHandler(
    IRepository<WorkOrder> orders, IReadRepository<Bom> boms, IReadRepository<WarehouseCopy> warehouses, IReadRepository<ItemCopy> items, IReadRepository<ItemCostCopy> costs,
    CompanyDirectory companies, IIntegrationEvents events) : ICommandHandler<SendOrderToLedgerCommand, Result<WorkOrderDto>>
{
    public async ValueTask<Result<WorkOrderDto>> Handle(SendOrderToLedgerCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, WorkOrderDto>();
        var order = await orders.FirstOrDefaultAsync(new WorkOrderByIdSpec(company.Value.Code, command.Id), ct);
        if (order is null) return Result<WorkOrderDto>.NotFound($"There is no work order {command.Id} in {command.Company}.");
        if (order.Version != command.Version) return Result<WorkOrderDto>.Conflict(Stale.Message($"The work order {order.Number}"));
        if (order.Status != WorkOrderStatus.Completed) return Result<WorkOrderDto>.Conflict("Only a completed work order is booked in Finance.");
        if (order.LedgerStatus == LedgerStatus.Posted) return Result<WorkOrderDto>.Conflict("The work order is already booked in Finance.");
        if (order.LedgerStatus == LedgerStatus.Pending) return Result<WorkOrderDto>.Conflict("The work order was sent to Finance and is waiting for its answer.");
        if (!LedgerRequests.SendIfAny(events, order, company.Value.BaseCurrency)) return Result<WorkOrderDto>.Conflict("The work order has nothing to book in Finance: no operations were booked and the goods were booked in at what was issued.");
        await orders.UpdateAsync(order, ct);
        return await new WorkOrderReader(items, costs, warehouses, boms).DtoAsync(order, company.Value, ct);
    }
}

/// <summary>Takes <c>erp-finance.entry-posted.v1</c>: the completion entry is written. The platform saves with the inbox row.</summary>
public sealed class EntryPostedHandler(IRepository<WorkOrder> orders) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var answer = envelope.DataAs<EntryPosted>();
        if (await LedgerAnswers.FindAsync(orders, answer.Document, answer.CompanyCode, ct) is { } order) order.LedgerBooked(answer.Document!.Version, answer.EntryNumber);
    }
}

/// <summary>Takes <c>erp-finance.posting-rejected.v1</c>: Finance refused. The order shows why and the entry can be sent again.</summary>
public sealed class PostingRejectedHandler(IRepository<WorkOrder> orders) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var answer = envelope.DataAs<PostingRejected>();
        if (await LedgerAnswers.FindAsync(orders, answer.Document, answer.CompanyCode, ct) is { } order) order.LedgerRefused(answer.Document!.Version, answer.Code, answer.Reason);
    }
}

internal static class LedgerAnswers
{
    /// <summary>The order an answer is about (document id company:number), or null for another module's document, an order that is gone, or a malformed answer.</summary>
    public static async Task<WorkOrder?> FindAsync(IRepository<WorkOrder> orders, DocumentRef? reference, string? company, CancellationToken ct)
    {
        if (reference is null || reference.SourceModule != LedgerRequests.SourceModule || reference.DocumentType != LedgerRequests.CompletionType || string.IsNullOrWhiteSpace(company)) return null;
        var colon = reference.DocumentId?.IndexOf(':') ?? -1;
        if (colon <= 0) return null;
        var code = reference.DocumentId![..colon];
        if (!string.Equals(code, company.Trim(), StringComparison.OrdinalIgnoreCase)) return null;
        return await orders.FirstOrDefaultAsync(new WorkOrderByNumberSpec(code.ToUpperInvariant(), reference.DocumentId[(colon + 1)..]), ct);
    }
}
