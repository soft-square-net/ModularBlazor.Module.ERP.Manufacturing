namespace ModularBlazor.Module.ERP.Manufacturing.UseCases;

/// <summary>The events this module reads and publishes (M3: the two stock requests; M5 adds the order event for Reporting).</summary>
public static class ManufacturingEvents
{
    /// <summary>MasterData's companies, to keep this module's copies.</summary>
    public const string CompanyChanged = "erp-masterdata.company-changed.v1";

    /// <summary>MasterData's items, to keep the copy a bill of materials names.</summary>
    public const string ItemChanged = "erp-masterdata.item-changed.v1";

    /// <summary>Inventory's warehouses, to keep the copy a work order names.</summary>
    public const string WarehouseChanged = "erp-inventory.warehouse-changed.v1";

    /// <summary>Inventory's posted stock documents, to keep the last cost of each item.</summary>
    public const string StockPosted = "erp-inventory.stock-posted.v1";

    /// <summary>Inventory's answer to each stock request this module makes.</summary>
    public const string ProductionAnswered = "erp-inventory.production-answered.v1";

    /// <summary>Published: take these components out of the warehouse for a work order, and receive its finished goods. Inventory makes the stock documents.</summary>
    public const string IssueRequested = "erp-manufacturing.issue-requested.v1";

    public const string ReceiptRequested = "erp-manufacturing.receipt-requested.v1";

    /// <summary>Published to Finance (the completion entry of an order); Finance answers with the two events after it.</summary>
    /// <summary>Published after an order moves (totals only), for Reporting's production tile.</summary>
    public const string OrderChanged = "erp-manufacturing.order-changed.v1";

    public const string PostingRequested = "erp-manufacturing.posting-requested.v1";

    public const string EntryPosted = "erp-finance.entry-posted.v1";

    public const string PostingRejected = "erp-finance.posting-rejected.v1";

    /// <summary>The patterns this module handles (the manifest's <c>Subscriptions</c>).</summary>
    public static IReadOnlyList<string> Subscriptions { get; } = [CompanyChanged, ItemChanged, StockPosted, WarehouseChanged, ProductionAnswered, EntryPosted, PostingRejected];
}

/// <summary>One component to take out. A batch or serial numbers may be named (not from the screen yet); otherwise Inventory takes the batches that expire first and the oldest serial numbers.</summary>
public sealed record IssueLine(string ItemCode, decimal Quantity, string? Batch = null, string? Serials = null);

/// <summary><c>erp-manufacturing.issue-requested.v1</c>. The request id is the order's number and the request's number (<c>WO-2027-000001:3</c>): the same request sent again is answered again, never posted twice.</summary>
public sealed record IssueRequested(string CompanyCode, string RequestId, string OrderNumber, string WarehouseCode, DateOnly Date, IReadOnlyList<IssueLine> Lines);

/// <summary>Finished goods to receive at the unit cost this module worked out; a tracked item names its batch (with expiry) or serial numbers.</summary>
public sealed record ReceiptLine(string ItemCode, decimal Quantity, decimal UnitCost, string? Batch = null, DateOnly? Expiry = null, string? Serials = null);

/// <summary><c>erp-manufacturing.receipt-requested.v1</c>.</summary>
public sealed record ReceiptRequested(string CompanyCode, string RequestId, string OrderNumber, string WarehouseCode, DateOnly Date, IReadOnlyList<ReceiptLine> Lines);

/// <summary>What one move was worth, positive. <c>Lot</c> is the batch or serial number, empty for an untracked item.</summary>
public sealed record ProductionMoved(string ItemCode, string Lot, decimal Quantity, decimal Value);

/// <summary>This module's copy of <c>erp-inventory.production-answered.v1</c>: posted (with the stock document's number and the moves) or refused (with the reason).</summary>
public sealed record ProductionAnswered(
    string CompanyCode, string RequestId, string OrderNumber, string Kind, bool Posted, string? DocumentNumber, string? Reason, IReadOnlyList<ProductionMoved>? Moves);
