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

    // ---- M3: production ----

    [Fact]
    public void AReleasedOrderOffersToIssueEachComponentWithWhatIsLeftAndPostsTheQuantities()
    {
        Api.Answers["/api/erp-manufacturing/orders/HQ/9"] = FakeApi.Order("released", 4);
        Api.Answers["POST /api/erp-manufacturing/orders/HQ/9/issue"] = FakeApi.Order("released", 5, pending: true, requests: FakeApi.Request(1, "issue", "pending", "PAPER 100"));
        var page = Render();
        Open(page);

        page.FindAll("#rp-issue-form input").Select(i => i.GetAttribute("id")).ShouldBe(["rp-issue-PAPER", "rp-issue-INK"]);
        page.Find("#rp-issue-PAPER").GetAttribute("value").ShouldBe("525");
        page.Find("#rp-issue-PAPER").Change("100");
        page.Find("#rp-issue-INK").Change("0");
        page.Find("#rp-issue-form").Submit();
        page.WaitForAssertion(() => page.Find("#rp-order-pending"));

        var body = Api.Bodies["POST /api/erp-manufacturing/orders/HQ/9/issue"];
        body.ShouldContain("\"version\":4");
        body.ShouldContain("\"itemCode\":\"PAPER\"");
        body.ShouldContain("\"quantity\":100");
        body.ShouldNotContain("INK"); // a zero is not asked for
        page.FindAll("#rp-issue-form").Count.ShouldBe(0); // one request waits at a time
        page.Find("#rp-order-requests tbody tr").GetAttribute("data-status").ShouldBe("pending");
    }

    [Fact]
    public void ARefusedRequestShowsItsReasonAndTheIssueFormComesBack()
    {
        Api.Answers["/api/erp-manufacturing/orders/HQ/9"] = FakeApi.Order("released", 5, requests: FakeApi.Request(1, "issue", "refused", "PAPER 100", reason: "PAPER has 5 at MAIN in MAIN, not enough for 100."));
        var page = Render();
        Open(page);

        page.Find("#rp-order-requests tbody tr").TextContent.ShouldContain("not enough for 100");
        page.FindAll("#rp-issue-form").Count.ShouldBe(1);
    }

    [Fact]
    public void AnInProgressOrderReceivesGoodsAndAFinishedBatchNeedsItsBatchNumber()
    {
        Api.Answers["/api/erp-manufacturing/orders/HQ/9"] = FakeApi.Order("in-progress", 6, tracking: "Batch", issued: 525, requests: FakeApi.Request(1, "issue", "posted", "PAPER 525", "ISS-2027-000001"));
        Api.Answers["POST /api/erp-manufacturing/orders/HQ/9/receive"] = FakeApi.Order("in-progress", 7, pending: true, tracking: "Batch", issued: 525);
        var page = Render();
        Open(page);

        page.Find("#rp-order-issued-value").TextContent.ShouldContain("1,575.00");
        page.FindAll("#rp-complete").Count.ShouldBe(0); // nothing received yet
        page.Find("#rp-receive-quantity").Change("100");
        page.Find("#rp-receive-batch").Change("B-1");
        page.Find("#rp-receive-expiry").Change("2028-01-01");
        page.Find("#rp-receive-form").Submit();
        page.WaitForAssertion(() => page.Find("#rp-order-pending"));

        var body = Api.Bodies["POST /api/erp-manufacturing/orders/HQ/9/receive"];
        body.ShouldContain("\"quantity\":100");
        body.ShouldContain("\"batch\":\"B-1\"");
        body.ShouldContain("\"expiry\":\"2028-01-01\"");
        body.ShouldNotContain("serials\":\"");
    }

    [Fact]
    public void AnOrderWithGoodsReceivedCanBeCompletedAndACompletedOneOffersNoMoreMoves()
    {
        Api.Answers["/api/erp-manufacturing/orders/HQ/9"] = FakeApi.Order("in-progress", 8, issued: 525, received: 60);
        Api.Answers["POST /api/erp-manufacturing/orders/HQ/9/complete"] = FakeApi.Order("completed", 9, issued: 525, received: 60);
        var page = Render();
        Open(page);

        page.Find("#rp-complete").Click();
        page.WaitForAssertion(() => page.Find("#rp-order-status").TextContent.ShouldBe("Completed"));

        Api.Bodies["POST /api/erp-manufacturing/orders/HQ/9/complete"].ShouldContain("\"version\":8");
        page.FindAll("#rp-issue-form, #rp-receive-form, #rp-cancel").Count.ShouldBe(0);
    }

    // ---- M4 ----

    [Fact]
    public void BookingTimePostsTheMinutesOfEachOperationAndTheCardShowsWhatWasWorked()
    {
        Api.Answers["GET /api/erp-manufacturing/orders/HQ/9"] = FakeApi.Order("in-progress", 8, issued: 525);
        Api.Answers["POST /api/erp-manufacturing/orders/HQ/9/time"] = FakeApi.Order("in-progress", 9, issued: 525);
        var page = Render();
        Open(page);

        page.Find("#rp-time-1").GetAttribute("value").ShouldBe("240"); // what was booked, not the plan
        page.Find("#rp-time-1").Change("250");
        page.Find("#rp-time-form").Submit();
        page.WaitForAssertion(() => Api.Bodies.ContainsKey("POST /api/erp-manufacturing/orders/HQ/9/time").ShouldBeTrue());

        var body = Api.Bodies["POST /api/erp-manufacturing/orders/HQ/9/time"];
        body.ShouldContain("\"version\":8");
        body.ShouldContain("\"lineNumber\":1");
        body.ShouldContain("\"minutes\":250");
        page.Find("#rp-order-actual-operations").TextContent.ShouldContain("480.00");
    }

    [Fact]
    public void ACompletedOrderShowsItsVarianceAndWhereItsEntryStandsAndARefusedOneCanBeSentAgain()
    {
        Api.Answers["GET /api/erp-manufacturing/orders/HQ/9"] = FakeApi.Order("completed", 9, issued: 525, received: 250, ledger: "rejected", ledgerReason: "No posting rule for production-completion.");
        Api.Answers["POST /api/erp-manufacturing/orders/HQ/9/ledger"] = FakeApi.Order("completed", 10, issued: 525, received: 250, ledger: "pending");
        var page = Render();
        Open(page);

        page.Find("#rp-order-materials-variance").TextContent.ShouldContain("-300.00");
        page.Find("#rp-order-operations-variance").TextContent.ShouldContain("30.00");
        page.Find("#rp-order-ledger").TextContent.ShouldContain("No posting rule for production-completion.");
        page.FindAll("#rp-time-form").Count.ShouldBe(0); // nothing more is booked once completed

        page.Find("#rp-ledger-send").Click();
        page.WaitForAssertion(() => page.Find("#rp-order-ledger").GetAttribute("data-status").ShouldBe("pending"));

        Api.Bodies["POST /api/erp-manufacturing/orders/HQ/9/ledger"].ShouldContain("\"version\":9");
        page.FindAll("#rp-ledger-send").Count.ShouldBe(0); // waiting for the answer
    }

    [Fact]
    public void ABookedOrderOffersNoSendButton()
    {
        Api.Answers["GET /api/erp-manufacturing/orders/HQ/9"] = FakeApi.Order("completed", 9, issued: 525, received: 250, ledger: "posted");
        var page = Render();
        Open(page);

        page.Find("#rp-order-ledger").TextContent.ShouldContain("JE-1");
        page.FindAll("#rp-ledger-send").Count.ShouldBe(0);
    }
}
