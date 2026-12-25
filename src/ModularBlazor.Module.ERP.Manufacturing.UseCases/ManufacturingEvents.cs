namespace ModularBlazor.Module.ERP.Manufacturing.UseCases;

/// <summary>The events this module reads. It publishes none yet (M3 adds the stock requests, M5 the order event for Reporting).</summary>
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

    /// <summary>The patterns this module handles (the manifest's <c>Subscriptions</c>).</summary>
    public static IReadOnlyList<string> Subscriptions { get; } = [CompanyChanged, ItemChanged, StockPosted, WarehouseChanged];
}
