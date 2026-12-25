using ModularBlazor.Module.ERP.Manufacturing.UseCases;

namespace ModularBlazor.Module.ERP.Manufacturing.UnitTests;

public sealed class PermissionsAndEvents
{
    [Fact]
    public void ThePermissionsAreUnderThePrefix()
    {
        ManufacturingPermissions.All.Select(p => p.Name).ShouldBe(["erp-manufacturing.read", "erp-manufacturing.boms.read", "erp-manufacturing.boms.write", "erp-manufacturing.boms.approve"]);
        ManufacturingPermissions.All.ShouldAllBe(p => p.Name.StartsWith("erp-manufacturing."));
    }

    [Fact]
    public void TheCompanyItemAndStockEventsAreRead() =>
        ManufacturingEvents.Subscriptions.ShouldBe(["erp-masterdata.company-changed.v1", "erp-masterdata.item-changed.v1", "erp-inventory.stock-posted.v1"]);
}
