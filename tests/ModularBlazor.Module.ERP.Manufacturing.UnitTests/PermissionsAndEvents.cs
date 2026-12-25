using ModularBlazor.Module.ERP.Manufacturing.UseCases;

namespace ModularBlazor.Module.ERP.Manufacturing.UnitTests;

public sealed class PermissionsAndEvents
{
    [Fact]
    public void ThePermissionsAreUnderThePrefix()
    {
        ManufacturingPermissions.All.Select(p => p.Name).ShouldBe(["erp-manufacturing.read", "erp-manufacturing.boms.read", "erp-manufacturing.boms.write", "erp-manufacturing.boms.approve", "erp-manufacturing.orders.read", "erp-manufacturing.orders.write", "erp-manufacturing.orders.produce", "erp-manufacturing.replay", "erp-manufacturing.reports.read", "erp-manufacturing.reports.export"]);
        ManufacturingPermissions.All.ShouldAllBe(p => p.Name.StartsWith("erp-manufacturing."));
    }

    [Fact]
    public void TheCompanyItemStockWarehouseAndFinanceEventsAreRead() =>
        ManufacturingEvents.Subscriptions.ShouldBe(["erp-masterdata.company-changed.v1", "erp-masterdata.item-changed.v1", "erp-inventory.stock-posted.v1", "erp-inventory.warehouse-changed.v1", "erp-inventory.production-answered.v1", "erp-finance.entry-posted.v1", "erp-finance.posting-rejected.v1"]);
}
