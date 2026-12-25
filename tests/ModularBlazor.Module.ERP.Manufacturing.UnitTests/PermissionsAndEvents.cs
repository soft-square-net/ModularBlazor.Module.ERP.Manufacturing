using ModularBlazor.Module.ERP.Manufacturing.UseCases;

namespace ModularBlazor.Module.ERP.Manufacturing.UnitTests;

public sealed class PermissionsAndEvents
{
    [Fact]
    public void ThePermissionsAreUnderThePrefix()
    {
        ManufacturingPermissions.All.Select(p => p.Name).ShouldBe(["erp-manufacturing.read"]);
        ManufacturingPermissions.All.ShouldAllBe(p => p.Name.StartsWith("erp-manufacturing."));
    }

    [Fact]
    public void TheCompanyAndItemEventsAreRead() =>
        ManufacturingEvents.Subscriptions.ShouldBe(["erp-masterdata.company-changed.v1", "erp-masterdata.item-changed.v1"]);
}
