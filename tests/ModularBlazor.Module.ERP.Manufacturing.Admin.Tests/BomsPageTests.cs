using ModularBlazor.Module.ERP.Manufacturing.Admin.Pages;

namespace ModularBlazor.Module.ERP.Manufacturing.Admin.Tests;

public sealed class BomsPageTests : ManufacturingTestContext
{
    private IRenderedComponent<Boms> Render()
    {
        var page = Render<Boms>();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-manufacturing/boms")));
        page.WaitForAssertion(() => page.Find("#rp-count"));
        return page;
    }

    private static void Open(IRenderedComponent<Boms> page)
    {
        // The list is a MudTail table; the card opens as the table reports a row click, which the page handles by id.
        page.InvokeAsync(() => page.Instance.GetType().GetMethod("OpenAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(page.Instance, ["7"]));
        page.WaitForAssertion(() => page.Find("#rp-bom-card"));
    }

    [Fact]
    public void ItListsTheBillsAndCountsThem()
    {
        var page = Render();

        page.Find("#rp-count").TextContent.ShouldContain("1");
        page.FindAll("#rp-f-status option").Select(o => o.GetAttribute("value")).ShouldBe(["", "draft", "submitted", "approved", "rejected", "retired"]);
    }

    [Fact]
    public void ANewBillOffersTheUsableItemsAndOneEmptyComponentRow()
    {
        var page = Render();

        page.Find("#rp-new").Click();
        page.WaitForAssertion(() => page.Find("#rp-bom-form"));

        page.FindAll("#rp-b-item option").Select(o => o.GetAttribute("value")).ShouldBe(["", "BOOK", "PAPER", "INK"]);
        page.FindAll("#rp-form-components .rp-form-row").Count.ShouldBe(1);
        page.FindAll("#rp-form-operations .rp-form-row").Count.ShouldBe(0);
        Api.Calls.ShouldContain(("GET", "/api/erp-manufacturing/items"));
    }

    [Fact]
    public void AComponentCannotBeTheFinishedItemNorPickedTwice()
    {
        var page = Render();
        page.Find("#rp-new").Click();
        page.WaitForAssertion(() => page.Find("#rp-bom-form"));

        page.Find("#rp-b-item").Change("BOOK");
        page.Find("#rp-add-component").Click();
        page.FindAll(".rp-c-item")[0].Change("PAPER");

        page.FindAll(".rp-c-item")[1].QuerySelectorAll("option").Select(o => o.GetAttribute("value")).ShouldBe(["", "INK"]);
    }

    [Fact]
    public void LinesAreAddedAndRemoved()
    {
        var page = Render();
        page.Find("#rp-new").Click();
        page.WaitForAssertion(() => page.Find("#rp-bom-form"));

        page.Find("#rp-add-component").Click();
        page.Find("#rp-add-operation").Click();
        page.FindAll("#rp-form-components .rp-form-row").Count.ShouldBe(2);
        page.FindAll("#rp-form-operations .rp-form-row").Count.ShouldBe(1);
        page.FindAll(".rp-c-remove")[0].Click();
        page.FindAll(".rp-o-remove")[0].Click();

        page.FindAll("#rp-form-components .rp-form-row").Count.ShouldBe(1);
        page.FindAll("#rp-form-operations .rp-form-row").Count.ShouldBe(0);
    }

    [Fact]
    public void SavingANewBillPostsTheItemNameBatchComponentsAndOperationsAndShowsTheCard()
    {
        Api.Created.Add("/api/erp-manufacturing/boms");
        Api.Answers["POST /api/erp-manufacturing/boms"] = FakeApi.Bom("draft", 1, true);
        var page = Render();
        page.Find("#rp-new").Click();
        page.WaitForAssertion(() => page.Find("#rp-bom-form"));

        page.Find("#rp-b-item").Change("BOOK");
        page.Find("#rp-b-name").Change("V1");
        page.Find("#rp-b-batch").Change("100");
        page.Find(".rp-c-item").Change("PAPER");
        page.Find(".rp-c-qty").Change("200");
        page.Find(".rp-c-scrap").Change("5");
        page.Find("#rp-add-operation").Click();
        page.Find(".rp-o-name").Change("Print");
        page.Find(".rp-o-minutes").Change("90");
        page.Find(".rp-o-rate").Change("120");
        page.Find("#rp-bom-form").Submit();
        page.WaitForAssertion(() => page.Find("#rp-bom-card"));

        var body = Api.Bodies["POST /api/erp-manufacturing/boms"];
        body.ShouldContain("\"itemCode\":\"BOOK\"");
        body.ShouldContain("\"batchQuantity\":100");
        body.ShouldContain("\"scrapPercent\":5");
        body.ShouldContain("\"name\":\"Print\"");
        page.FindAll("#rp-bom-components tbody tr").Count.ShouldBe(2);
        page.FindAll("#rp-bom-operations tbody tr").Count.ShouldBe(1);
    }

    [Fact]
    public void ADraftCardShowsItsLinesAndTheDraftMoves()
    {
        var page = Render();
        Open(page);

        page.FindAll("#rp-bom-components tbody tr").Select(r => r.GetAttribute("data-item")).ShouldBe(["PAPER", "INK"]);
        page.Find("#rp-bom-batch").TextContent.ShouldContain("100");
        page.FindAll("#rp-edit, #rp-submit, #rp-delete, #rp-copy").Count.ShouldBe(4);
        page.FindAll("#rp-approve").Count.ShouldBe(0);
    }

    [Fact]
    public void ASubmittedBillIsDecidedByASecondPersonOnly()
    {
        Api.Answers["/api/erp-manufacturing/boms/7"] = FakeApi.Bom("submitted", 4, canDecide: false);
        var page = Render();
        Open(page);

        page.FindAll("#rp-approve").Count.ShouldBe(0);
        page.Find("#rp-second-person").TextContent.ShouldContain("second person");

        Api.Answers["/api/erp-manufacturing/boms/7"] = FakeApi.Bom("submitted", 4, canDecide: true);
        var again = Render();
        Open(again);
        again.FindAll("#rp-approve, #rp-reject").Count.ShouldBe(2);
    }

    [Fact]
    public void ApprovingPostsTheVersionTheCardShowed()
    {
        Api.Answers["/api/erp-manufacturing/boms/7"] = FakeApi.Bom("submitted", 4, canDecide: true);
        Api.Answers["POST /api/erp-manufacturing/boms/7/approve"] = FakeApi.Bom("approved", 5, canDecide: false);
        var page = Render();
        Open(page);

        page.Find("#rp-approve").Click();
        page.WaitForAssertion(() => page.Find("#rp-bom-active").TextContent.ShouldBe("Yes"));

        Api.Bodies["POST /api/erp-manufacturing/boms/7/approve"].ShouldContain("\"version\":4");
    }

    [Fact]
    public void RejectingNeedsAReasonAndPostsIt()
    {
        Api.Answers["/api/erp-manufacturing/boms/7"] = FakeApi.Bom("submitted", 4, canDecide: true);
        Api.Answers["POST /api/erp-manufacturing/boms/7/reject"] = FakeApi.Bom("rejected", 5, canDecide: false);
        var page = Render();
        Open(page);

        page.Find("#rp-reject").Click();
        page.Find("#rp-reject-reason").Change("scrap too low");
        page.Find("#rp-reject-form").Submit();
        page.WaitForAssertion(() => page.Find("#rp-reopen"));

        Api.Bodies["POST /api/erp-manufacturing/boms/7/reject"].ShouldContain("scrap too low");
    }

    [Fact]
    public void TheCostOfABatchIsShownWithAWarningForAComponentWithoutACost()
    {
        var page = Render();
        Open(page);

        page.Find("#rp-cost-form").Submit();
        page.WaitForAssertion(() => page.Find("#rp-cost"));

        page.Find("#rp-cost-materials").TextContent.ShouldContain("8,400.00");
        page.Find("#rp-cost-operations").TextContent.ShouldContain("180.00");
        page.Find("#rp-cost-total").TextContent.ShouldContain("8,580.00");
        page.Find("#rp-cost-unit").TextContent.ShouldContain("85.8");
        page.Find("#rp-cost-missing").TextContent.ShouldContain("1");
        Api.Calls.ShouldContain(("GET", "/api/erp-manufacturing/boms/7/cost/HQ"));
    }

    [Fact]
    public void CopyingPostsTheNewVersionName()
    {
        Api.Created.Add("/api/erp-manufacturing/boms/7/copy");
        Api.Answers["POST /api/erp-manufacturing/boms/7/copy"] = FakeApi.Bom("draft", 1, true);
        var page = Render();
        Open(page);

        page.Find("#rp-copy").Click();
        page.Find("#rp-copy-name").Change("V2");
        page.Find("#rp-copy-form").Submit();
        page.WaitForAssertion(() => Api.Bodies.ContainsKey("POST /api/erp-manufacturing/boms/7/copy").ShouldBeTrue());

        Api.Bodies["POST /api/erp-manufacturing/boms/7/copy"].ShouldContain("\"name\":\"V2\"");
    }
}
