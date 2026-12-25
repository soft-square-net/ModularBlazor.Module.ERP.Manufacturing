using ModularBlazor.Module.ERP.Manufacturing.Core.BomAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.WarehouseAggregate;

namespace ModularBlazor.Module.ERP.Manufacturing.Core.WorkOrderAggregate;

public enum WorkOrderStatus
{
    /// <summary>Being planned; the bill is only looked at, nothing is copied yet.</summary>
    Draft,

    /// <summary>Released: the bill's lines are copied onto the order and no later change of the bill alters them.</summary>
    Released,

    /// <summary>Materials have been issued (from M3).</summary>
    InProgress,

    /// <summary>Finished goods received and the order closed (from M3).</summary>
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
}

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
    public void Release(Bom bom, string? user, DateTimeOffset at)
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
        (Status, ReleasedAt, ReleasedBy) = (WorkOrderStatus.Released, at, Rules.Text(user, 100, "user"));
        Version++;
    }

    /// <summary>A draft or released order that nothing was issued for is stopped, with a reason. It is kept.</summary>
    public void Cancel(string? reason, string? user, DateTimeOffset at)
    {
        if (Status is not (WorkOrderStatus.Draft or WorkOrderStatus.Released)) throw new DomainException("Only a draft or released work order that nothing was issued for is cancelled.");
        var text = Rules.Text(reason, Rules.ReasonMaxLength, "reason") ?? throw new DomainException("A cancellation needs a reason.");
        (Status, CancelledAt, CancelledBy, CancelledReason) = (WorkOrderStatus.Cancelled, at, Rules.Text(user, 100, "user"), text);
        Version++;
    }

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
        if (withLines) Query.Include(o => o.Components).Include(o => o.Operations);
    }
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
