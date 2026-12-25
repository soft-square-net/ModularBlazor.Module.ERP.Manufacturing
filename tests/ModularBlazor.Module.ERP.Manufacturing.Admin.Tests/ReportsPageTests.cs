using ModularBlazor.Module.ERP.Manufacturing.Admin.Pages;

namespace ModularBlazor.Module.ERP.Manufacturing.Admin.Tests;

public sealed class ReportsPageTests : ManufacturingTestContext
{
    private IRenderedComponent<Reports> Render()
    {
        var page = Render<Reports>();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-manufacturing/reports/HQ/variance")));
        page.WaitForAssertion(() => page.Find("#rp-variance"));
        return page;
    }

    [Fact]
    public void ItShowsTheVarianceOfTheYearSoFarWithItsTotals()
    {
        var page = Render();

        page.FindAll("#rp-variance tbody tr").Select(r => r.GetAttribute("data-order")).ShouldBe(["WO-2027-000001"]);
        page.Find("#rp-variance-total").TextContent.ShouldBe("-30.00");
        page.FindAll("#rp-variance-noplan").Count.ShouldBe(0);
        page.FindAll("#rp-variance tbody td").Last().TextContent.ShouldContain("-3.41");
    }

    [Fact]
    public void TracingALotShowsTheOrderTheComponentLotsAndOffersTheExcelFile()
    {
        var page = Render();

        page.Find("#rp-trace-item").Change("BOOK");
        page.Find("#rp-trace-lot").Change("B-100");
        page.Find("#rp-trace-form").Submit();
        page.WaitForAssertion(() => page.Find("#rp-trace-produced"));

        page.FindAll("#rp-trace-produced tbody tr").Select(r => r.GetAttribute("data-kind")).ShouldBe(["made", "used"]);
        page.Find("#rp-trace-produced tbody").TextContent.ShouldContain("P-77");
        page.FindAll("#rp-trace-used").Count.ShouldBe(0); // nothing used this lot as a component
        page.FindAll(".rp-export-button").Count.ShouldBe(2); // the variance report and the trace
    }
}
