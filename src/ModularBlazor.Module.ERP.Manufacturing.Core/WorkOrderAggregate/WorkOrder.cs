using ModularBlazor.Module.ERP.Manufacturing.Core.BomAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.WarehouseAggregate;

namespace ModularBlazor.Module.ERP.Manufacturing.Core.WorkOrderAggregate;

public enum WorkOrderStatus
{
    /// <summary>Being planned; the bill is only looked at, nothing is copied yet.</summary>
    Draft,

    /// <summary>Released: the bill's lines are copied onto the order and no later change of the bill alters them.</summary>
    Released,

    /// <summary>Materials have been issued through Inventory; finished goods may be coming in.</summary>
    InProgress,

    /// <summary>All the finished goods are received, or the order was closed short once some were.</summary>
    Completed,

    /// <summary>Stopped before anything was issued; kept.</summary>
    Cancelled
}

/// <summary>A component line as the order needs it, scaled to the quantity and with scrap included.</summary>
public sealed record OrderComponentDetails(int LineNumber, string ItemCode, decimal Quantity);

/// <summary>An operation line as the order plans it.</summary>
public sealed record OrderOperationDetails(int LineNumber, string Name, decimal Minutes, decimal RatePerHour);

public sealed class WorkOrderComponent
{
    private WorkOrderComponent() { } // EF Core

    internal WorkOrderComponent(int lineNumber, string itemCode, decimal quantity) => (LineNumber, ItemCode, Quantity) = (lineNumber, itemCode, quantity);

    public int Id { get; private set; }
    public int LineNumber { get; private set; }
    public string ItemCode { get; private set; } = "";

    /// <summary>What the order needs of the item, scrap included.</summary>
    public decimal Quantity { get; private set; }

    /// <summary>What Inventory took out for this order so far (net of anything given back), and what it was worth.</summary>
    public decimal IssuedQuantity { get; private set; }

    public decimal IssuedValue { get; private set; }

    public decimal Remaining => Math.Max(Quantity - IssuedQuantity, 0m);

    internal void Issued(decimal quantity, decimal value) => (IssuedQuantity, IssuedValue) = (IssuedQuantity + quantity, IssuedValue + value);
}

public enum ProductionKind { Issue, Receipt }

/// <summary>Where the order's completion entry stands in Finance. None until the order is completed (or when it has nothing to book).</summary>
[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<LedgerStatus>))]
public enum LedgerStatus { None, Pending, Posted, Rejected }

public enum ProductionStatus
{
    /// <summary>Asked of Inventory; no answer yet.</summary>
    Pending,

    /// <summary>Inventory made its stock document.</summary>
    Posted,

    /// <summary>Inventory refused (not enough stock, a tracked item without its batch...); nothing moved. The reason is kept.</summary>
    Refused
}

/// <summary>One request this order made of Inventory, and what became of it.</summary>
public sealed class ProductionRequest
{
    private ProductionRequest() { } // EF Core

    internal ProductionRequest(int number, ProductionKind kind, decimal quantity, string summary, string? user, DateTimeOffset at) =>
        (Number, Kind, Quantity, Summary, RequestedBy, RequestedAt) = (number, kind, quantity, summary, user, at);

    public int Id { get; private set; }

    /// <summary>1, 2, 3... per order; with the order's number it is the request id Inventory keeps.</summary>
    public int Number { get; private set; }

    public ProductionKind Kind { get; private set; }
    public ProductionStatus Status { get; private set; }

    /// <summary>An issue's total quantity of components, or a receipt's finished quantity.</summary>
    public decimal Quantity { get; private set; }

    /// <summary>What was asked for, to read: "PAPER 40, INK 2" or the finished item and quantity.</summary>
    public string Summary { get; private set; } = "";

    public DateTimeOffset RequestedAt { get; private set; }
    public string? RequestedBy { get; private set; }
    public DateTimeOffset? AnsweredAt { get; private set; }

    /// <summary>Inventory's stock document number, once posted.</summary>
    public string? DocumentNumber { get; private set; }

    public string? Reason { get; private set; }

    /// <summary>What Inventory says the move was worth (posted only).</summary>
    public decimal Value { get; private set; }

    internal void Answered(bool posted, string? document, string? reason, decimal value, DateTimeOffset at) =>
        (Status, DocumentNumber, Reason, Value, AnsweredAt) = (posted ? ProductionStatus.Posted : ProductionStatus.Refused, document, Rules.Text(reason, Rules.ReasonMaxLength, "reason"), value, at);
}

/// <summary>One move of a posted request: an item (with its batch or serial number, empty if untracked), a quantity and a value, both positive. A finished batch is traced to its components through these (M4).</summary>
public sealed class ProductionMove
{
    private ProductionMove() { } // EF Core

    internal ProductionMove(int requestNumber, ProductionKind kind, string itemCode, string lot, decimal quantity, decimal value) =>
        (RequestNumber, Kind, ItemCode, Lot, Quantity, Value) = (requestNumber, kind, itemCode, lot, quantity, value);

    public int Id { get; private set; }
    public int RequestNumber { get; private set; }
    public ProductionKind Kind { get; private set; }
    public string ItemCode { get; private set; } = "";
    public string Lot { get; private set; } = "";
    public decimal Quantity { get; private set; }
    public decimal Value { get; private set; }
}

/// <summary>What Inventory reports for one move.</summary>
public sealed record MoveAnswer(string ItemCode, string Lot, decimal Quantity, decimal Value);

public sealed class WorkOrderOperation
{
    private WorkOrderOperation() { } // EF Core

    internal WorkOrderOperation(int lineNumber, string name, decimal minutes, decimal ratePerHour) =>
        (LineNumber, Name, Minutes, RatePerHour) = (lineNumber, name, minutes, ratePerHour);

    public int Id { get; private set; }
    public int LineNumber { get; private set; }
    public string Name { get; private set; } = "";
    public decimal Minutes { get; private set; }
    public decimal RatePerHour { get; private set; }
    public decimal Cost => decimal.Round(Minutes / 60m * RatePerHour, 2, MidpointRounding.AwayFromZero);

    /// <summary>The minutes really worked, typed in on the order; null until booked.</summary>
    public decimal? ActualMinutes { get; private set; }

    /// <summary>What the booked minutes cost at the order's rate (zero until booked).</summary>
    public decimal ActualCost => ActualMinutes is { } m ? decimal.Round(m / 60m * RatePerHour, 2, MidpointRounding.AwayFromZero) : 0m;

    internal void Book(decimal minutes) => ActualMinutes = minutes;
}

/// <summary>
/// An order to make a quantity of one item in a company, from an approved bill of materials, with goods moving through one warehouse. It is numbered per company and year.
/// Draft, then Released (the bill's components and operations are copied, scaled to the quantity), or Cancelled. A draft is changed or deleted; a released order is only
/// cancelled. Moving the goods and finishing the order come in M3.
/// </summary>
public sealed class WorkOrder : AggregateRoot<int>, ITenantOwned
{
    private readonly List<WorkOrderComponent> _components = [];
    private readonly List<WorkOrderOperation> _operations = [];
    private readonly List<ProductionRequest> _requests = [];
    private readonly List<ProductionMove> _moves = [];

    private WorkOrder() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string Number { get; private set; } = "";
    public string ItemCode { get; private set; } = "";

    /// <summary>How much the order makes, in the item's unit.</summary>
    public decimal Quantity { get; private set; }

    public int BomId { get; private set; }

    /// <summary>The bill's name and batch quantity when the order was last saved or released (for people to read; the lines are the copy).</summary>
    public string BomName { get; private set; } = "";

    public decimal BomBatchQuantity { get; private set; }
    public string WarehouseCode { get; private set; } = "";
    public DateOnly PlannedStart { get; private set; }
    public DateOnly? PlannedEnd { get; private set; }
    public WorkOrderStatus Status { get; private set; }

    /// <summary>The lines copied on release; empty while a draft.</summary>
    public IReadOnlyList<WorkOrderComponent> Components => _components;

    public IReadOnlyList<WorkOrderOperation> Operations => _operations;

    /// <summary>What was asked of Inventory, oldest first, and the moves of the posted ones.</summary>
    public IReadOnlyList<ProductionRequest> Requests => _requests;

    public IReadOnlyList<ProductionMove> Moves => _moves;

    /// <summary>Finished goods received so far, and what Inventory booked them in at.</summary>
    public decimal ReceivedQuantity { get; private set; }

    public decimal ReceivedValue { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }
    public string? CompletedBy { get; private set; }

    public bool HasPendingRequest => _requests.Any(r => r.Status == ProductionStatus.Pending);

    /// <summary>What the components were worth when the order was released (quantity times the item's average cost then); null if some item had no cost.</summary>
    public decimal? PlannedMaterials { get; private set; }

    public decimal PlannedOperations => _operations.Sum(o => o.Cost);

    /// <summary>The cost of the minutes booked on the operations.</summary>
    public decimal ActualOperations => _operations.Sum(o => o.ActualCost);

    public decimal IssuedMaterials => _components.Sum(c => c.IssuedValue);

    /// <summary>How much of the order was made: received over ordered, at most one. Plans are compared for this share, so an order closed short is not shown as a saving.</summary>
    public decimal ShareMade => Quantity == 0 ? 0m : Math.Min(ReceivedQuantity / Quantity, 1m);

    /// <summary>Materials issued less the plan for the share made; positive costs more than planned. Null without a frozen plan.</summary>
    public decimal? MaterialsVariance => PlannedMaterials is { } plan ? decimal.Round(IssuedMaterials - plan * ShareMade, 2, MidpointRounding.AwayFromZero) : null;

    /// <summary>Operations booked less the plan for the share made; positive costs more than planned.</summary>
    public decimal OperationsVariance => decimal.Round(ActualOperations - PlannedOperations * ShareMade, 2, MidpointRounding.AwayFromZero);

    public LedgerStatus LedgerStatus { get; private set; }
    public int LedgerAttempt { get; private set; }
    public string? LedgerEntry { get; private set; }
    public string? LedgerCode { get; private set; }
    public string? LedgerReason { get; private set; }

    /// <summary>The entry's date: the day the order was completed.</summary>
    public DateOnly LedgerDate => DateOnly.FromDateTime((CompletedAt ?? CreatedAt).UtcDateTime);

    /// <summary>Marks the completion entry as sent to Finance and returns its attempt number (the document's version). A completed order only; not while waiting or booked.</summary>
    public int SendToLedger()
    {
        if (Status != WorkOrderStatus.Completed) throw new DomainException("Only a completed work order is booked in Finance.");
        if (LedgerStatus == LedgerStatus.Posted) throw new DomainException("The work order is already booked in Finance.");
        if (LedgerStatus == LedgerStatus.Pending) throw new DomainException("The work order was sent to Finance and is waiting for its answer.");
        LedgerAttempt++;
        (LedgerStatus, LedgerEntry, LedgerCode, LedgerReason) = (LedgerStatus.Pending, null, null, null);
        Version++;
        return LedgerAttempt;
    }

    /// <summary>Finance wrote the entry. Ignored (false) if it answers an older attempt.</summary>
    public bool LedgerBooked(int attempt, string entryNumber)
    {
        if (attempt != LedgerAttempt || LedgerStatus != LedgerStatus.Pending) return false;
        (LedgerStatus, LedgerEntry, LedgerCode, LedgerReason) = (LedgerStatus.Posted, Limit(entryNumber, 50), null, null);
        Version++;
        return true;
    }

    /// <summary>Finance refused; the code and reason are kept and the entry can be sent again.</summary>
    public bool LedgerRefused(int attempt, string code, string reason)
    {
        if (attempt != LedgerAttempt || LedgerStatus != LedgerStatus.Pending) return false;
        (LedgerStatus, LedgerEntry, LedgerCode, LedgerReason) = (LedgerStatus.Rejected, null, Limit(code, 50), Limit(reason, 500));
        Version++;
        return true;
    }

    private static string? Limit(string? text, int max) => string.IsNullOrWhiteSpace(text) ? null : text.Trim().Length > max ? text.Trim()[..max] : text.Trim();

    /// <summary>
    /// Books the minutes really worked per operation (replacing what was typed before). A released or in-progress order only; a line that is left out keeps what it had.
    /// Minutes are not negative.
    /// </summary>
    public void BookTime(IReadOnlyList<(int LineNumber, decimal Minutes)> lines)
    {
        if (Status is not (WorkOrderStatus.Released or WorkOrderStatus.InProgress)) throw new DomainException("Only a released or in-progress work order has time booked.");
        if (lines.Count == 0) throw new DomainException("Enter the minutes of at least one operation.");
        var seen = new HashSet<int>();
        foreach (var (number, minutes) in lines)
        {
            if (!seen.Add(number)) throw new DomainException($"Operation {number} is named twice.");
            if (_operations.All(o => o.LineNumber != number)) throw new DomainException($"The order has no operation {number}.");
            if (minutes < 0 || minutes > 1_000_000m) throw new DomainException("Minutes are between 0 and 1,000,000.");
        }
        foreach (var (number, minutes) in lines) _operations.First(o => o.LineNumber == number).Book(decimal.Round(minutes, 4));
        Version++;
    }

    public string RequestId(ProductionRequest request) => $"{Number}:{request.Number}";

    public DateTimeOffset CreatedAt { get; private set; }
    public string? CreatedBy { get; private set; }
    public DateTimeOffset? ReleasedAt { get; private set; }
    public string? ReleasedBy { get; private set; }
    public DateTimeOffset? CancelledAt { get; private set; }
    public string? CancelledBy { get; private set; }
    public string? CancelledReason { get; private set; }
    public int Version { get; private set; }

    /// <summary>The bill's lines scaled to <paramref name="quantity"/> of the item: each is the bill's amount for a batch (scrap included for a component) times quantity over batch.</summary>
    public static (IReadOnlyList<OrderComponentDetails> Components, IReadOnlyList<OrderOperationDetails> Operations) Scale(Bom bom, decimal quantity)
    {
        var factor = quantity / bom.BatchQuantity;
        return ([.. bom.Components.Select(c => new OrderComponentDetails(c.LineNumber, c.ItemCode, decimal.Round(c.QuantityWithScrap * factor, 4, MidpointRounding.AwayFromZero)))],
            [.. bom.Operations.Select(o => new OrderOperationDetails(o.LineNumber, o.Name, decimal.Round(o.Minutes * factor, 4, MidpointRounding.AwayFromZero), o.RatePerHour))]);
    }

    private static void Check(Bom bom, decimal quantity, WarehouseCopy? warehouse, string company, DateOnly start, DateOnly? end)
    {
        if (bom.Status != BomStatus.Approved) throw new DomainException($"The bill {bom.ItemCode} {bom.Name} is not the approved one; pick the item's active bill.");
        Rules.Quantity(quantity, "quantity");
        if (warehouse is not { IsActive: true } || warehouse.CompanyCode != company) throw new DomainException("The warehouse must be an active warehouse of the company.");
        if (end is { } e && e < start) throw new DomainException("The end date is not before the start date.");
    }

    public static WorkOrder Create(string companyCode, string number, Bom bom, decimal quantity, WarehouseCopy? warehouse, DateOnly start, DateOnly? end, string? user, DateTimeOffset at)
    {
        var company = Rules.ItemCode(companyCode);
        Check(bom, quantity, warehouse, company, start, end);
        return new()
        {
            CompanyCode = company, Number = number, ItemCode = bom.ItemCode, Quantity = quantity, BomId = bom.Id, BomName = bom.Name, BomBatchQuantity = bom.BatchQuantity,
            WarehouseCode = warehouse!.Code, PlannedStart = start, PlannedEnd = end, CreatedAt = at, CreatedBy = Rules.Text(user, 100, "user")
        };
    }

    /// <summary>Changes a draft: the bill (of the same item), the quantity, the warehouse and the dates.</summary>
    public void Edit(Bom bom, decimal quantity, WarehouseCopy? warehouse, DateOnly start, DateOnly? end)
    {
        if (Status != WorkOrderStatus.Draft) throw new DomainException("Only a draft work order can be changed.");
        if (bom.ItemCode != ItemCode) throw new DomainException("The item of a work order does not change; make a new order for another item.");
        Check(bom, quantity, warehouse, CompanyCode, start, end);
        (BomId, BomName, BomBatchQuantity, Quantity, WarehouseCode, PlannedStart, PlannedEnd) = (bom.Id, bom.Name, bom.BatchQuantity, quantity, warehouse!.Code, start, end);
        Version++;
    }

    /// <summary>Releases the order: the bill (which must still be the approved one) is scaled to the quantity and copied onto the order.</summary>
    public void Release(Bom bom, string? user, DateTimeOffset at, decimal? plannedMaterials = null)
    {
        if (Status != WorkOrderStatus.Draft) throw new DomainException("Only a draft work order is released.");
        if (bom.Id != BomId) throw new DomainException("The bill is not the one of this order.");
        if (bom.Status != BomStatus.Approved) throw new DomainException($"The bill {bom.ItemCode} {bom.Name} is no longer the approved one; change the order to the item's active bill first.");
        var (components, operations) = Scale(bom, Quantity);
        if (components.Count == 0) throw new DomainException("The bill has no components.");
        _components.Clear();
        _components.AddRange(components.Select(c => new WorkOrderComponent(c.LineNumber, c.ItemCode, c.Quantity)));
        _operations.Clear();
        _operations.AddRange(operations.Select(o => new WorkOrderOperation(o.LineNumber, o.Name, o.Minutes, o.RatePerHour)));
        (BomName, BomBatchQuantity) = (bom.Name, bom.BatchQuantity);
        PlannedMaterials = plannedMaterials is { } planned ? decimal.Round(planned, 2, MidpointRounding.AwayFromZero) : null;
        (Status, ReleasedAt, ReleasedBy) = (WorkOrderStatus.Released, at, Rules.Text(user, 100, "user"));
        Version++;
    }

    /// <summary>A draft or released order that nothing was issued for is stopped, with a reason. It is kept.</summary>
    public void Cancel(string? reason, string? user, DateTimeOffset at)
    {
        if (Status is not (WorkOrderStatus.Draft or WorkOrderStatus.Released)) throw new DomainException("Only a draft or released work order that nothing was issued for is cancelled.");
        if (HasPendingRequest) throw new DomainException("Only an order with no request waiting for Inventory is cancelled; wait for its answer.");
        var text = Rules.Text(reason, Rules.ReasonMaxLength, "reason") ?? throw new DomainException("A cancellation needs a reason.");
        (Status, CancelledAt, CancelledBy, CancelledReason) = (WorkOrderStatus.Cancelled, at, Rules.Text(user, 100, "user"), text);
        Version++;
    }

    /// <summary>
    /// Asks Inventory to issue materials. Released or in progress; one request waits at a time; each line is a component of the order and at most what is
    /// still to issue (a partial issue is allowed). Returns the request (its number is part of the request id).
    /// </summary>
    public ProductionRequest RequestIssue(IReadOnlyList<(string Item, decimal Quantity)> lines, string? user, DateTimeOffset at)
    {
        if (Status is not (WorkOrderStatus.Released or WorkOrderStatus.InProgress)) throw new DomainException("Only a released or in-progress work order has materials issued.");
        if (HasPendingRequest) throw new DomainException("Only an order with no request waiting for Inventory can ask for more; wait for its answer.");
        if (lines.Count == 0) throw new DomainException("Choose at least one component to issue.");
        var seen = new HashSet<string>();
        foreach (var (item, quantity) in lines)
        {
            var code = Rules.ItemCode(item);
            if (!seen.Add(code)) throw new DomainException($"{code} is named twice.");
            var component = _components.FirstOrDefault(c => c.ItemCode == code) ?? throw new DomainException($"{code} is not a component of this order.");
            Rules.Quantity(quantity, "quantity to issue");
            if (quantity > component.Remaining) throw new DomainException($"{code}: {component.Remaining:0.####} left to issue; {quantity:0.####} asked.");
        }
        var request = new ProductionRequest(++_lastRequest, ProductionKind.Issue, lines.Sum(l => l.Quantity),
            string.Join(", ", lines.Select(l => $"{Rules.ItemCode(l.Item)} {l.Quantity:0.####}")), Rules.Text(user, 100, "user"), at);
        _requests.Add(request);
        Version++;
        return request;
    }

    /// <summary>How many units of the finished item the materials issued so far make (the least of the components' share of what they need), at most the order's quantity.</summary>
    public decimal CoveredUnits => _components.Count == 0 ? Quantity : Math.Min(Quantity, _components.Min(c => c.Quantity == 0 ? Quantity : c.IssuedQuantity * Quantity / c.Quantity));

    /// <summary>
    /// What a unit of the finished item costs: the value issued so far spread over the units it makes (<see cref="CoveredUnits"/>; with everything issued, over the
    /// order's quantity), plus the operations' planned cost per unit. Zero issued costs only the operations.
    /// </summary>
    public decimal UnitCost
    {
        get
        {
            var covered = CoveredUnits;
            var materials = covered > 0 ? _components.Sum(c => c.IssuedValue) / covered : 0m;
            return decimal.Round(materials + _operations.Sum(o => o.Cost) / Quantity, 6, MidpointRounding.AwayFromZero);
        }
    }

    /// <summary>
    /// Asks Inventory to receive finished goods, in whole or in part, at <see cref="UnitCost"/>. In progress, nothing else waiting, no more than is still to make,
    /// and not more than the materials issued so far cover.
    /// </summary>
    public ProductionRequest RequestReceive(decimal quantity, string? user, DateTimeOffset at)
    {
        if (Status != WorkOrderStatus.InProgress) throw new DomainException("Only an in-progress work order (materials issued) receives finished goods.");
        if (HasPendingRequest) throw new DomainException("Only an order with no request waiting for Inventory can ask for more; wait for its answer.");
        Rules.Quantity(quantity, "quantity to receive");
        var left = Quantity - ReceivedQuantity;
        if (quantity > left) throw new DomainException($"{left:0.####} left to make; {quantity:0.####} asked.");
        var share = (ReceivedQuantity + quantity) / Quantity;
        foreach (var c in _components)
            if (c.IssuedQuantity < decimal.Round(c.Quantity * share, 4, MidpointRounding.AwayFromZero))
                throw new DomainException($"Only the materials issued so far are made into goods: {c.ItemCode} has {c.IssuedQuantity:0.####} issued, and {decimal.Round(c.Quantity * share, 4, MidpointRounding.AwayFromZero):0.####} is needed for {ReceivedQuantity + quantity:0.####} made. Issue the rest first.");
        var request = new ProductionRequest(++_lastRequest, ProductionKind.Receipt, quantity, $"{ItemCode} {quantity:0.####}", Rules.Text(user, 100, "user"), at);
        _requests.Add(request);
        Version++;
        return request;
    }

    /// <summary>
    /// Inventory's answer to a request. Returns false (and changes nothing) for a request this order does not have or already has the answer of.
    /// A posted issue adds to what was issued and moves a released order to in progress; a posted receipt adds to what was received and completes the order when all is made.
    /// </summary>
    public bool Answer(int requestNumber, bool posted, string? document, string? reason, IReadOnlyList<MoveAnswer> moves, DateTimeOffset at)
    {
        var request = _requests.FirstOrDefault(r => r.Number == requestNumber);
        if (request is null || request.Status != ProductionStatus.Pending) return false;
        var value = posted ? moves.Sum(m => m.Value) : 0m;
        request.Answered(posted, document, reason, value, at);
        if (posted)
        {
            foreach (var move in moves)
            {
                var item = Rules.ItemCode(move.ItemCode);
                _moves.Add(new ProductionMove(request.Number, request.Kind, item, move.Lot ?? "", move.Quantity, move.Value));
                if (request.Kind == ProductionKind.Issue) _components.FirstOrDefault(c => c.ItemCode == item)?.Issued(move.Quantity, move.Value);
            }
            if (request.Kind == ProductionKind.Issue)
            {
                if (Status == WorkOrderStatus.Released) Status = WorkOrderStatus.InProgress;
            }
            else
            {
                (ReceivedQuantity, ReceivedValue) = (ReceivedQuantity + moves.Where(m => m.ItemCode.Trim().ToUpperInvariant() == ItemCode).Sum(m => m.Quantity), ReceivedValue + value);
                if (ReceivedQuantity >= Quantity) (Status, CompletedAt, CompletedBy) = (WorkOrderStatus.Completed, at, "Inventory");
            }
        }
        Version++;
        return true;
    }

    /// <summary>Closes an in-progress order once some finished goods are received, even if less than the order's quantity (the rest is not made).</summary>
    public void Complete(string? user, DateTimeOffset at)
    {
        if (Status != WorkOrderStatus.InProgress || ReceivedQuantity <= 0) throw new DomainException("Only an in-progress work order with finished goods received is completed.");
        if (HasPendingRequest) throw new DomainException("Only an order with no request waiting for Inventory is completed; wait for its answer.");
        (Status, CompletedAt, CompletedBy) = (WorkOrderStatus.Completed, at, Rules.Text(user, 100, "user"));
        Version++;
    }

    private int _lastRequest;

    /// <summary>The number of the last request made (the next is one more).</summary>
    public int LastRequest => _lastRequest;

    public void EnsureDeletable()
    {
        if (Status != WorkOrderStatus.Draft) throw new DomainException("Only a draft work order is deleted; a released, finished or cancelled one is kept.");
    }
}

/// <summary>The numbers of work orders in one year, per company. It only moves inside the transaction that saves the numbered order, so there are no gaps.</summary>
public sealed class WorkOrderCounter : AggregateRoot<int>, ITenantOwned
{
    private WorkOrderCounter() { } // EF Core

    public WorkOrderCounter(string companyCode, int year) => (CompanyCode, Year) = (companyCode, year);

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public int Year { get; private set; }
    public int LastNumber { get; private set; }

    public static string Format(int year, int number) => $"WO-{year}-{number:000000}";
}

public sealed class WorkOrderByIdSpec : SingleResultSpecification<WorkOrder>
{
    public WorkOrderByIdSpec(string company, int id, bool withLines = true)
    {
        Query.Where(o => o.CompanyCode == company && o.Id == id);
        if (withLines) Query.Include(o => o.Components).Include(o => o.Operations).Include(o => o.Requests).Include(o => o.Moves);
    }
}

/// <summary>The orders of a company completed from one day to another (UTC, both included), with their lines.</summary>
public sealed class CompletedOrdersSpec : Specification<WorkOrder>
{
    public CompletedOrdersSpec(string company, DateOnly from, DateOnly to)
    {
        var start = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var end = new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        Query.Where(o => o.CompanyCode == company && o.Status == WorkOrderStatus.Completed && o.CompletedAt >= start && o.CompletedAt < end)
            .OrderBy(o => o.CompletedAt).ThenBy(o => o.Id).Include(o => o.Components).Include(o => o.Operations).AsNoTracking();
    }
}

/// <summary>The orders of a company that moved a lot (a batch or serial number) of an item, in or out.</summary>
public sealed class OrdersWithLotSpec : Specification<WorkOrder>
{
    public OrdersWithLotSpec(string company, string item, string lot) =>
        Query.Where(o => o.CompanyCode == company && o.Moves.Any(m => m.ItemCode == item && m.Lot == lot)).OrderBy(o => o.Id).Include(o => o.Moves).AsNoTracking();
}

/// <summary>The orders of a company that have left draft, with their lines (to send them to Reporting again).</summary>
public sealed class OrdersToReplaySpec : Specification<WorkOrder>
{
    public OrdersToReplaySpec(string company) =>
        Query.Where(o => o.CompanyCode == company && o.Status != WorkOrderStatus.Draft).OrderBy(o => o.Id).Include(o => o.Components).Include(o => o.Operations).AsNoTracking();
}

public sealed class WorkOrderByNumberSpec : SingleResultSpecification<WorkOrder>
{
    public WorkOrderByNumberSpec(string company, string number) =>
        Query.Where(o => o.CompanyCode == company && o.Number == number).Include(o => o.Components).Include(o => o.Operations).Include(o => o.Requests).Include(o => o.Moves);
}

public sealed class WorkOrdersOfCompanySpec : Specification<WorkOrder>
{
    public WorkOrdersOfCompanySpec(string company, WorkOrderStatus? status, string? item)
    {
        Query.Where(o => o.CompanyCode == company);
        if (status is { } s) Query.Where(o => o.Status == s);
        if (!string.IsNullOrWhiteSpace(item)) { var code = Rules.ItemCode(item); Query.Where(o => o.ItemCode == code); }
        Query.OrderByDescending(o => o.Number).AsNoTracking();
    }
}
