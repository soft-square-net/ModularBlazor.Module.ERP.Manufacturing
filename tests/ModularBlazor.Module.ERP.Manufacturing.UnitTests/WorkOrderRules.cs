using ModularBlazor.Module.ERP.Manufacturing.Core;
using ModularBlazor.Module.ERP.Manufacturing.Core.BomAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.ItemAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.WarehouseAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.WorkOrderAggregate;

namespace ModularBlazor.Module.ERP.Manufacturing.UnitTests;

public sealed class WorkOrderRules
{
    private static readonly DateTimeOffset Now = new(2027, 1, 10, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Start = new(2027, 1, 12);

    private static ItemCopy Item(string code) => ItemCopy.Create(code, code, code, "PCS", true, "None", true, 1);

    private static readonly ItemCopy[] Items = [Item("BOOK"), Item("PAPER"), Item("INK")];

    private static readonly WarehouseCopy Warehouse = WarehouseCopy.Create("hq", "main", "Main", "الرئيسي", true, 1);

    /// <summary>A bill for 100 books: 200 paper with 5 percent scrap (210 to take), 2.5 ink; print for 90 minutes at 120 an hour.</summary>
    private static Bom ApprovedBom()
    {
        var b = Bom.Create(Items[0], "V1", 100, "ann", Now);
        b.Edit("V1", 100, [new("PAPER", 200, 5), new("INK", 2.5m, 0)], [new("Print", 90, 120)], Items);
        b.Submit("ann", Now, Items);
        b.Approve("bob", Now);
        return b;
    }

    private static WorkOrder NewOrder(decimal quantity = 250) => WorkOrder.Create("hq", "WO-2027-000001", ApprovedBom(), quantity, Warehouse, Start, null, "ann", Now);

    [Fact]
    public void ADraftOrderKeepsTheItemQuantityWarehouseAndDatesAndHasNoLinesYet()
    {
        var o = NewOrder();

        (o.CompanyCode, o.Number, o.ItemCode, o.Quantity, o.WarehouseCode, o.PlannedStart, o.Status, o.BomName).ShouldBe(("HQ", "WO-2027-000001", "BOOK", 250m, "MAIN", Start, WorkOrderStatus.Draft, "V1"));
        o.Components.Count.ShouldBe(0);
    }

    [Fact]
    public void TheBillIsScaledByQuantityOverBatchWithScrapIncluded()
    {
        var (components, operations) = WorkOrder.Scale(ApprovedBom(), 250);

        components.Select(c => (c.ItemCode, c.Quantity)).ShouldBe([("PAPER", 525m), ("INK", 6.25m)]); // 210 and 2.5 per 100, times 2.5
        operations.Select(o => (o.Name, o.Minutes, o.RatePerHour)).ShouldBe([("Print", 225m, 120m)]);
    }

    [Fact]
    public void ReleasingCopiesTheScaledLinesAndALaterChangeOfTheBillLeavesThemAlone()
    {
        var bom = ApprovedBom();
        var o = WorkOrder.Create("HQ", "WO-1", bom, 50, Warehouse, Start, null, "ann", Now);

        o.Release(bom, "cy", Now);

        o.Status.ShouldBe(WorkOrderStatus.Released);
        (o.ReleasedBy, o.Version).ShouldBe(("cy", 1));
        o.Components.Select(c => (c.LineNumber, c.ItemCode, c.Quantity)).ShouldBe([(1, "PAPER", 105m), (2, "INK", 1.25m)]);
        o.Operations.Select(x => (x.Name, x.Minutes, x.Cost)).ShouldBe([("Print", 45m, 90m)]);
        bom.Retire(); // a later change of the bill: the copy stays
        o.Components[0].Quantity.ShouldBe(105m);
    }

    [Fact]
    public void ADraftIsEditedButNotItsItemAndAReleasedOrderIsNot()
    {
        var bom = ApprovedBom();
        var o = WorkOrder.Create("HQ", "WO-1", bom, 50, Warehouse, Start, null, "ann", Now);

        o.Edit(bom, 75, Warehouse, Start.AddDays(1), Start.AddDays(5));
        (o.Quantity, o.PlannedStart, o.PlannedEnd, o.Version).ShouldBe((75m, Start.AddDays(1), (DateOnly?)Start.AddDays(5), 1));
        var other = Bom.Create(Items[1], "P1", 1, null, Now);
        Should.Throw<DomainException>(() => o.Edit(other, 75, Warehouse, Start, null)).Message.ShouldContain("does not change");
        o.Release(bom, null, Now);
        Should.Throw<DomainException>(() => o.Edit(bom, 75, Warehouse, Start, null)).Message.ShouldContain("Only a draft");
    }

    [Fact]
    public void TheBillMustBeApprovedTheQuantityPositiveTheWarehouseActiveAndTheDatesInOrder()
    {
        var bom = ApprovedBom();
        var draft = Bom.Create(Items[0], "V2", 10, null, Now);
        var off = WarehouseCopy.Create("HQ", "OLD", "Old", "قديم", false, 1);
        var elsewhere = WarehouseCopy.Create("OTH", "MAIN", "Main", "الرئيسي", true, 1);

        Should.Throw<DomainException>(() => WorkOrder.Create("HQ", "WO-1", draft, 5, Warehouse, Start, null, null, Now)).Message.ShouldContain("approved");
        Should.Throw<DomainException>(() => WorkOrder.Create("HQ", "WO-1", bom, 0, Warehouse, Start, null, null, Now));
        Should.Throw<DomainException>(() => WorkOrder.Create("HQ", "WO-1", bom, 5, off, Start, null, null, Now)).Message.ShouldContain("warehouse");
        Should.Throw<DomainException>(() => WorkOrder.Create("HQ", "WO-1", bom, 5, elsewhere, Start, null, null, Now)).Message.ShouldContain("warehouse");
        Should.Throw<DomainException>(() => WorkOrder.Create("HQ", "WO-1", bom, 5, null, Start, null, null, Now));
        Should.Throw<DomainException>(() => WorkOrder.Create("HQ", "WO-1", bom, 5, Warehouse, Start, Start.AddDays(-1), null, Now)).Message.ShouldContain("end date");
    }

    [Fact]
    public void ABillRetiredBeforeReleaseBlocksIt()
    {
        var bom = ApprovedBom();
        var o = WorkOrder.Create("HQ", "WO-1", bom, 50, Warehouse, Start, null, null, Now);
        bom.Retire();

        Should.Throw<DomainException>(() => o.Release(bom, null, Now)).Message.ShouldContain("no longer");
        o.Status.ShouldBe(WorkOrderStatus.Draft);
    }

    [Fact]
    public void CancellingNeedsAReasonAndOnlyADraftOrReleasedOrderIsCancelled()
    {
        var bom = ApprovedBom();
        var o = WorkOrder.Create("HQ", "WO-1", bom, 50, Warehouse, Start, null, null, Now);
        o.Release(bom, null, Now);

        Should.Throw<DomainException>(() => o.Cancel(" ", "ann", Now)).Message.ShouldContain("reason");
        o.Cancel("customer cancelled", "ann", Now);
        (o.Status, o.CancelledReason, o.CancelledBy).ShouldBe((WorkOrderStatus.Cancelled, "customer cancelled", "ann"));
        Should.Throw<DomainException>(() => o.Cancel("again", "ann", Now)).Message.ShouldContain("Only a draft or released");
        Should.Throw<DomainException>(() => o.Release(bom, null, Now)).Message.ShouldContain("Only a draft");
    }

    [Fact]
    public void OnlyADraftIsDeletedAndNumbersAreFormattedByYear()
    {
        var bom = ApprovedBom();
        var o = WorkOrder.Create("HQ", "WO-1", bom, 50, Warehouse, Start, null, null, Now);

        Should.NotThrow(() => o.EnsureDeletable());
        o.Release(bom, null, Now);
        Should.Throw<DomainException>(() => o.EnsureDeletable());
        WorkOrderCounter.Format(2027, 42).ShouldBe("WO-2027-000042");
    }

    [Fact]
    public void AWarehouseCopyIgnoresAnOlderVersion()
    {
        var w = WarehouseCopy.Create("hq", "main", "Main", "الرئيسي", true, 3);

        w.Apply("Old", "قديم", false, 2).ShouldBeFalse();
        w.Apply("Main store", "المخزن", false, 4).ShouldBeTrue();
        (w.NameEn, w.IsActive, w.SourceVersion).ShouldBe(("Main store", false, 4));
    }

    // ---- M3: materials issued and goods received through Inventory ----

    private static WorkOrder Released(decimal quantity = 100)
    {
        var o = NewOrder(quantity);
        o.Release(ApprovedBom(), "ann", Now);
        return o;
    }

    private static MoveAnswer[] Moved(params (string Item, decimal Quantity, decimal Value)[] moves) => [.. moves.Select(m => new MoveAnswer(m.Item, "", m.Quantity, m.Value))];

    /// <summary>100 books need 210 paper and 2.5 ink; the order is released, its first issue asked and answered.</summary>
    private static WorkOrder InProgress(decimal paper = 210, decimal ink = 2.5m)
    {
        var o = Released();
        var r = o.RequestIssue([("PAPER", paper), ("INK", ink)], "cy", Now);
        o.Answer(r.Number, true, "ISS-2027-000001", null, Moved(("PAPER", paper, paper * 3m), ("INK", ink, ink * 8m)), Now);
        return o;
    }

    [Fact]
    public void AnIssueIsPendingUntilInventoryAnswersAndOnlyOneRequestWaitsAtATime()
    {
        var o = Released();

        var request = o.RequestIssue([("paper", 100)], "cy", Now);

        (request.Number, request.Kind, request.Status, request.Summary).ShouldBe((1, ProductionKind.Issue, ProductionStatus.Pending, "PAPER 100"));
        o.RequestId(request).ShouldBe("WO-2027-000001:1");
        o.HasPendingRequest.ShouldBeTrue();
        Should.Throw<DomainException>(() => o.RequestIssue([("INK", 1)], "cy", Now)).Message.ShouldContain("waiting for Inventory");
        Should.Throw<DomainException>(() => o.Cancel("no", "cy", Now)).Message.ShouldContain("waiting for Inventory");
        o.Status.ShouldBe(WorkOrderStatus.Released);
    }

    [Fact]
    public void IssueLinesAreComponentsOfTheOrderAtMostWhatIsLeftAndNotRepeated()
    {
        var o = Released();

        Should.Throw<DomainException>(() => o.RequestIssue([("GLUE", 1)], "cy", Now)).Message.ShouldContain("not a component");
        Should.Throw<DomainException>(() => o.RequestIssue([("PAPER", 211)], "cy", Now)).Message.ShouldContain("210 left to issue");
        Should.Throw<DomainException>(() => o.RequestIssue([("PAPER", 1), ("paper", 2)], "cy", Now)).Message.ShouldContain("twice");
        Should.Throw<DomainException>(() => o.RequestIssue([("PAPER", 0)], "cy", Now));
        Should.Throw<DomainException>(() => o.RequestIssue([], "cy", Now));
        Should.Throw<DomainException>(() => NewOrder().RequestIssue([("PAPER", 1)], "cy", Now)).Message.ShouldContain("released or in-progress");
        o.Requests.Count.ShouldBe(0);
    }

    [Fact]
    public void APostedIssueMovesTheOrderToInProgressAndKeepsWhatWasTakenAndItsValue()
    {
        var o = Released();
        var r = o.RequestIssue([("PAPER", 100)], "cy", Now);

        var changed = o.Answer(r.Number, true, "ISS-2027-000001", null, Moved(("PAPER", 100, 300)), Now);

        changed.ShouldBeTrue();
        (o.Status, r.Status, r.DocumentNumber, r.Value).ShouldBe((WorkOrderStatus.InProgress, ProductionStatus.Posted, "ISS-2027-000001", 300m));
        var paper = o.Components.Single(c => c.ItemCode == "PAPER");
        (paper.IssuedQuantity, paper.IssuedValue, paper.Remaining).ShouldBe((100m, 300m, 110m));
        o.Moves.Select(m => (m.RequestNumber, m.Kind, m.ItemCode, m.Quantity, m.Value)).ShouldBe([(1, ProductionKind.Issue, "PAPER", 100m, 300m)]);
        o.HasPendingRequest.ShouldBeFalse();
    }

    [Fact]
    public void ARefusedIssueKeepsTheReasonAndChangesNothingElseSoItCanBeAskedAgain()
    {
        var o = Released();
        var r = o.RequestIssue([("PAPER", 100)], "cy", Now);

        o.Answer(r.Number, false, null, "PAPER has 5 at MAIN in W1, not enough for 100.", [], Now);

        (r.Status, r.Reason, o.Status, o.Components.Sum(c => c.IssuedQuantity)).ShouldBe((ProductionStatus.Refused, "PAPER has 5 at MAIN in W1, not enough for 100.", WorkOrderStatus.Released, 0m));
        o.RequestIssue([("PAPER", 5)], "cy", Now).Number.ShouldBe(2); // a new request, a new number
    }

    [Fact]
    public void ThePartialIssueIsAllowedAndAnAnswerIsTakenOnlyOnce()
    {
        var o = Released();
        var r = o.RequestIssue([("PAPER", 100)], "cy", Now);
        var version = o.Version;

        o.Answer(r.Number, true, "ISS-1", null, Moved(("PAPER", 100, 300)), Now).ShouldBeTrue();
        o.Answer(r.Number, true, "ISS-1", null, Moved(("PAPER", 100, 300)), Now).ShouldBeFalse(); // delivered twice
        o.Answer(9, true, "ISS-9", null, Moved(("PAPER", 1, 3)), Now).ShouldBeFalse(); // not a request of this order

        o.Components.Single(c => c.ItemCode == "PAPER").IssuedQuantity.ShouldBe(100m);
        o.Version.ShouldBe(version + 1);
    }

    [Fact]
    public void GoodsAreReceivedOnlyOnceMaterialsWereIssuedAndOnlyWhatTheyCover()
    {
        Should.Throw<DomainException>(() => Released().RequestReceive(10, "cy", Now)).Message.ShouldContain("in-progress");

        var half = InProgress(paper: 105, ink: 1.25m); // enough for 50 of the 100
        half.RequestReceive(50, "cy", Now).Kind.ShouldBe(ProductionKind.Receipt);
        var other = InProgress(paper: 105, ink: 1.25m);
        Should.Throw<DomainException>(() => other.RequestReceive(51, "cy", Now)).Message.ShouldContain("Issue the rest first");
        Should.Throw<DomainException>(() => InProgress().RequestReceive(101, "cy", Now)).Message.ShouldContain("100 left to make");
    }

    [Fact]
    public void TheUnitCostIsWhatWasIssuedPlusTheOperationsOverTheQuantityTheOrderMakes()
    {
        var o = InProgress(); // paper 210 x 3 = 630, ink 2.5 x 8 = 20, print 90 min x 120 = 180

        o.UnitCost.ShouldBe(8.3m); // 830 / 100
    }

    [Fact]
    public void AHalfIssueCostsAUnitTheSameAsAFullOneBecauseTheValueIsSpreadOverWhatItMakes()
    {
        var half = InProgress(paper: 105, ink: 1.25m); // paper 315 + ink 10 = 325 makes 50 books: 6.5 each, plus printing 1.8 each

        half.CoveredUnits.ShouldBe(50m);
        half.UnitCost.ShouldBe(8.3m);
        Released().UnitCost.ShouldBe(1.8m); // nothing issued: only the operations
    }

    [Fact]
    public void ReceivingAllCompletesTheOrderAndReceivingPartAllowsClosingItShort()
    {
        var o = InProgress();
        var first = o.RequestReceive(60, "cy", Now);
        o.Answer(first.Number, true, "RCV-1", null, [new MoveAnswer("BOOK", "B1", 60, 498)], Now);

        (o.Status, o.ReceivedQuantity, o.ReceivedValue).ShouldBe((WorkOrderStatus.InProgress, 60m, 498m));
        o.Moves.Last().Lot.ShouldBe("B1");

        var second = o.RequestReceive(40, "cy", Now);
        o.Answer(second.Number, true, "RCV-2", null, [new MoveAnswer("BOOK", "B2", 40, 332)], Now);
        (o.Status, o.ReceivedQuantity, o.CompletedBy).ShouldBe((WorkOrderStatus.Completed, 100m, "Inventory"));

        var shorter = InProgress();
        var r = shorter.RequestReceive(30, "cy", Now);
        shorter.Answer(r.Number, true, "RCV-3", null, [new MoveAnswer("BOOK", "", 30, 249)], Now);
        shorter.Complete("cy", Now);
        (shorter.Status, shorter.CompletedBy).ShouldBe((WorkOrderStatus.Completed, "cy"));
    }

    [Fact]
    public void AnOrderWithNothingReceivedIsNotCompletedAndAnInProgressOneIsNotCancelled()
    {
        var o = InProgress();

        Should.Throw<DomainException>(() => o.Complete("cy", Now)).Message.ShouldContain("finished goods received");
        Should.Throw<DomainException>(() => o.Cancel("changed our mind", "cy", Now)).Message.ShouldContain("nothing was issued");
    }

    // ---- M4: time booked, variance and the completion entry ----

    /// <summary>Released with a frozen plan for the materials of 700; paper 210 (630) and ink 2.5 (20) issued, 100 books received at <paramref name="receivedValue"/>, completed by Inventory.</summary>
    private static WorkOrder Finished(decimal receivedValue = 830m, decimal? bookedMinutes = 100m)
    {
        var o = NewOrder(100);
        o.Release(ApprovedBom(), "ann", Now, 700m);
        var issue = o.RequestIssue([("PAPER", 210), ("INK", 2.5m)], "cy", Now);
        o.Answer(issue.Number, true, "ISS-1", null, Moved(("PAPER", 210, 630m), ("INK", 2.5m, 20m)), Now);
        if (bookedMinutes is { } minutes) o.BookTime([(1, minutes)]);
        var receipt = o.RequestReceive(100, "cy", Now);
        o.Answer(receipt.Number, true, "RCV-1", null, [new MoveAnswer("BOOK", "", 100, receivedValue)], Now);
        return o;
    }

    [Fact]
    public void MinutesWorkedAreBookedPerOperationAndCostedAtTheOrdersRate()
    {
        var o = Released();
        var version = o.Version;

        o.BookTime([(1, 100m)]);

        o.Operations.Single().ActualMinutes.ShouldBe(100m);
        (o.ActualOperations, o.PlannedOperations, o.Version).ShouldBe((200m, 180m, version + 1)); // 100 min at 120 an hour
        Released().ActualOperations.ShouldBe(0m); // nothing typed in, nothing booked
    }

    [Fact]
    public void TimeIsBookedOnlyOnAReleasedOrInProgressOrderForRealOperationsAndNotNegative()
    {
        Should.Throw<DomainException>(() => NewOrder().BookTime([(1, 5m)])).Message.ShouldContain("released or in-progress");
        Should.Throw<DomainException>(() => Finished().BookTime([(1, 5m)])).Message.ShouldContain("released or in-progress");
        Should.Throw<DomainException>(() => Released().BookTime([])).Message.ShouldContain("at least one");
        Should.Throw<DomainException>(() => Released().BookTime([(9, 5m)])).Message.ShouldContain("no operation 9");
        Should.Throw<DomainException>(() => Released().BookTime([(1, -1m)])).Message.ShouldContain("between 0 and 1,000,000");
        Should.Throw<DomainException>(() => Released().BookTime([(1, 5m), (1, 6m)])).Message.ShouldContain("twice");
    }

    [Fact]
    public void TheVarianceIsActualAgainstThePlanForWhatWasMadeAndPositiveCostsMore()
    {
        var o = Finished(); // plan: materials 700, operations 180; actual: materials 650, operations 200

        (o.PlannedMaterials, o.IssuedMaterials, o.MaterialsVariance, o.OperationsVariance, o.ShareMade).ShouldBe((700m, 650m, -50m, 20m, 1m));
    }

    [Fact]
    public void AnOrderClosedShortIsComparedWithTheShareMadeNotTheWholePlan()
    {
        var o = NewOrder(100);
        o.Release(ApprovedBom(), "ann", Now, 700m);
        var issue = o.RequestIssue([("PAPER", 105), ("INK", 1.25m)], "cy", Now);
        o.Answer(issue.Number, true, "ISS-1", null, Moved(("PAPER", 105, 315m), ("INK", 1.25m, 10m)), Now);
        var receipt = o.RequestReceive(50, "cy", Now);
        o.Answer(receipt.Number, true, "RCV-1", null, [new MoveAnswer("BOOK", "", 50, 415m)], Now);
        o.Complete("cy", Now);

        (o.ShareMade, o.MaterialsVariance).ShouldBe((0.5m, -25m)); // 325 issued against half of 700
    }

    [Fact]
    public void WithoutAFrozenPlanTheMaterialsVarianceIsUnknown() =>
        Released().MaterialsVariance.ShouldBeNull();

    [Fact]
    public void TheCompletionEntryAbsorbsTheOperationsAndClosesWorkInProgressToTheVarianceAndBalances()
    {
        var lines = UseCases.Ledger.LedgerRequests.Lines(Finished()); // issued 650, received 830, operations 200

        lines.Select(l => (l.Role, l.Amount)).ShouldBe([("work-in-progress", 180m), ("labour-absorbed", 200m), ("production-variance", 20m)]);
        (lines[0].Amount + lines[2].Amount).ShouldBe(lines[1].Amount); // debits equal the credit
    }

    [Fact]
    public void AnOrderThatCostWhatItWasBookedInAtHasNothingToBook()
    {
        var o = Finished(receivedValue: 650m, bookedMinutes: null);

        UseCases.Ledger.LedgerRequests.Lines(o).ShouldBeEmpty();
    }

    [Fact]
    public void TheCompletionEntryIsSentOnceAnAttemptAtATimeAndAnOldAnswerIsIgnored()
    {
        Should.Throw<DomainException>(() => Released().SendToLedger()).Message.ShouldContain("completed");
        var o = Finished();

        var first = o.SendToLedger();
        Should.Throw<DomainException>(() => o.SendToLedger()).Message.ShouldContain("waiting");
        o.LedgerRefused(first, "no-rule", "No posting rule for production-completion.").ShouldBeTrue();
        (o.LedgerStatus, o.LedgerCode).ShouldBe((LedgerStatus.Rejected, "no-rule"));

        var second = o.SendToLedger();
        o.LedgerBooked(first, "JE-OLD").ShouldBeFalse();
        o.LedgerBooked(second, "JE-1").ShouldBeTrue();
        (first, second, o.LedgerStatus, o.LedgerEntry).ShouldBe((1, 2, LedgerStatus.Posted, "JE-1"));
        Should.Throw<DomainException>(() => o.SendToLedger()).Message.ShouldContain("already");
    }
}
