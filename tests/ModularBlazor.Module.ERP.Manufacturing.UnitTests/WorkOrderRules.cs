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
}
