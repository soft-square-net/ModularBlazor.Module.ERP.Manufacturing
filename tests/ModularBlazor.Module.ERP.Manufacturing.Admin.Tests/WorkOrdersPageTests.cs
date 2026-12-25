using ModularBlazor.Module.ERP.Manufacturing.Admin.Pages;

namespace ModularBlazor.Module.ERP.Manufacturing.Admin.Tests;

public sealed class WorkOrdersPageTests : ManufacturingTestContext
{
    private IRenderedComponent<WorkOrders> Render()
    {
        var page = Render<WorkOrders>();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-manufacturing/orders/HQ")));
        page.WaitForAssertion(() => page.Find("#rp-count"));
        return page;
    }

    private static void Open(IRenderedComponent<WorkOrders> page)
    {
        // The list is a MudTail table; the card opens as the table reports a row click, which the page handles by id.
        page.InvokeAsync(() => page.Instance.GetType().GetMethod("OpenAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(page.Instance, ["9"]));
        page.WaitForAssertion(() => page.Find("#rp-order-card"));
    }

    [Fact]
    public void ItListsTheOrdersOfTheFirstCompanyAndCountsThem()
    {
        var page = Render();

        page.Find("#rp-count").TextContent.ShouldContain("1");
        page.FindAll("#rp-company option").Select(o => o.GetAttribute("value")).ShouldBe(["HQ"]);
        page.FindAll("#rp-f-status option").Select(o => o.GetAttribute("value")).ShouldBe(["", "draft", "released", "in-progress", "completed", "cancelled"]);
    }

    [Fact]
    public void ANewOrderOffersTheApprovedBillsAndTheCompanysActiveWarehouses()
    {
        var page = Render();

        page.Find("#rp-new").Click();
        page.WaitForAssertion(() => page.Find("#rp-order-form"));

        page.FindAll("#rp-o-bom option").Select(o => o.GetAttribute("value")).ShouldBe(["0", "7"]);
        page.FindAll("#rp-o-warehouse option").Select(o => o.GetAttribute("value")).ShouldBe(["", "MAIN", "ANNEX"]);
        Api.Calls.ShouldContain(("GET", "/api/erp-manufacturing/orders/warehouses/HQ"));
    }

    [Fact]
    public void SavingANewOrderPostsTheBillQuantityWarehouseAndDatesAndShowsTheCard()
    {
        Api.Created.Add("/api/erp-manufacturing/orders/HQ");
        Api.Answers["POST /api/erp-manufacturing/orders/HQ"] = FakeApi.Order("draft", 1);
        var page = Render();
        page.Find("#rp-new").Click();
        page.WaitForAssertion(() => page.Find("#rp-order-form"));

        page.Find("#rp-o-bom").Change("7");
        page.Find("#rp-o-quantity").Change("250");
        page.Find("#rp-o-warehouse").Change("MAIN");
        page.Find("#rp-o-start").Change("2027-03-20");
        page.Find("#rp-o-end").Change("2027-03-25");
        page.Find("#rp-order-form").Submit();
        page.WaitForAssertion(() => page.Find("#rp-order-card"));

        var body = Api.Bodies["POST /api/erp-manufacturing/orders/HQ"];
        body.ShouldContain("\"bomId\":7");
        body.ShouldContain("\"quantity\":250");
        body.ShouldContain("\"warehouseCode\":\"MAIN\"");
        body.ShouldContain("\"plannedStart\":\"2027-03-20\"");
        page.Find("#rp-order-number").TextContent.ShouldBe("WO-2027-000001");
    }

    [Fact]
    public void ADraftCardShowsThePreviewTheCostAndTheDraftMoves()
    {
        var page = Render();
        Open(page);

        page.FindAll("#rp-order-preview").Count.ShouldBe(1);
        page.FindAll("#rp-order-components tbody tr").Select(r => r.GetAttribute("data-item")).ShouldBe(["PAPER", "INK"]);
        page.Find("#rp-order-total").TextContent.ShouldContain("21,450.00");
        page.Find("#rp-order-missing").TextContent.ShouldContain("1");
        page.FindAll("#rp-edit, #rp-release, #rp-delete, #rp-cancel").Count.ShouldBe(4);
    }

    [Fact]
    public void ReleasingPostsTheVersionTheCardShowedAndTheCopyHasNoPreviewNote()
    {
        Api.Answers["POST /api/erp-manufacturing/orders/HQ/9/release"] = FakeApi.Order("released", 4);
        var page = Render();
        Open(page);

        page.Find("#rp-release").Click();
        page.WaitForAssertion(() => page.FindAll("#rp-order-preview").Count.ShouldBe(0));

        Api.Bodies["POST /api/erp-manufacturing/orders/HQ/9/release"].ShouldContain("\"version\":3");
        page.FindAll("#rp-edit, #rp-release, #rp-delete").Count.ShouldBe(0);
        page.FindAll("#rp-cancel").Count.ShouldBe(1);
    }

    [Fact]
    public void CancellingNeedsAReasonAndPostsIt()
    {
        Api.Answers["POST /api/erp-manufacturing/orders/HQ/9/cancel"] = FakeApi.Order("cancelled", 4).Replace("\"cancelledReason\": null", "\"cancelledReason\": \"customer cancelled\"");
        var page = Render();
        Open(page);

        page.Find("#rp-cancel").Click();
        page.Find("#rp-cancel-reason").Change("customer cancelled");
        page.Find("#rp-cancel-form").Submit();
        page.WaitForAssertion(() => page.Find("#rp-order-reason").TextContent.ShouldBe("customer cancelled"));

        Api.Bodies["POST /api/erp-manufacturing/orders/HQ/9/cancel"].ShouldContain("customer cancelled");
        page.FindAll("#rp-cancel").Count.ShouldBe(0);
    }

    [Fact]
    public void EditingAnOrderKeepsItsBillAndPutsWithTheVersion()
    {
        Api.Answers["PUT /api/erp-manufacturing/orders/HQ/9"] = FakeApi.Order("draft", 4);
        var page = Render();
        Open(page);

        page.Find("#rp-edit").Click();
        page.WaitForAssertion(() => page.Find("#rp-order-form"));
        page.Find("#rp-o-quantity").Change("300");
        page.Find("#rp-order-form").Submit();
        page.WaitForAssertion(() => Api.Bodies.ContainsKey("PUT /api/erp-manufacturing/orders/HQ/9").ShouldBeTrue());

        var body = Api.Bodies["PUT /api/erp-manufacturing/orders/HQ/9"];
        body.ShouldContain("\"version\":3");
        body.ShouldContain("\"quantity\":300");
        body.ShouldContain("\"bomId\":7");
    }
}
