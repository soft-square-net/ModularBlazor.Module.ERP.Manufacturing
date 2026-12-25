using ModularBlazor.Module.ERP.Manufacturing.Core;
using ModularBlazor.Module.ERP.Manufacturing.Core.BomAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.ItemAggregate;

namespace ModularBlazor.Module.ERP.Manufacturing.UnitTests;

public sealed class BomRules
{
    private static readonly DateTimeOffset Now = new(2027, 1, 10, 9, 0, 0, TimeSpan.Zero);

    private static ItemCopy Item(string code, bool stockable = true, bool active = true) => ItemCopy.Create(code, code, code, "PCS", stockable, "None", active, 1);

    private static readonly ItemCopy[] Items = [Item("BOOK"), Item("PAPER"), Item("INK"), Item("SERVICE", stockable: false), Item("OLD", active: false)];

    private static Bom NewBom(string name = "V1") => Bom.Create(Items[0], name, 100, "ann", Now);

    private static Bom Filled()
    {
        var b = NewBom();
        b.Edit("V1", 100, [new("paper", 200, 5), new("INK", 2.5m, 0)], [new("Print", 90, 120), new("Bind", 30, 80)], Items);
        return b;
    }

    [Fact]
    public void ABillIsMadeForAStockedActiveItemUnderANameWithABatchQuantity()
    {
        var b = NewBom();

        (b.ItemCode, b.Name, b.BatchQuantity, b.Status, b.Version).ShouldBe(("BOOK", "V1", 100m, BomStatus.Draft, 0));
        Should.Throw<DomainException>(() => Bom.Create(Items[3], "V1", 1, null, Now)); // a service
        Should.Throw<DomainException>(() => Bom.Create(Items[4], "V1", 1, null, Now)); // inactive
        Should.Throw<DomainException>(() => Bom.Create(Items[0], " ", 1, null, Now));
        Should.Throw<DomainException>(() => Bom.Create(Items[0], "V1", 0, null, Now));
        Should.Throw<DomainException>(() => Bom.Create(Items[0], "V1", 1.00001m, null, Now));
    }

    [Fact]
    public void EditKeepsTheLinesNumberedAndScrapRaisesTheQuantityToTake()
    {
        var b = Filled();

        b.Components.Select(c => (c.LineNumber, c.ItemCode, c.Quantity, c.QuantityWithScrap)).ShouldBe([(1, "PAPER", 200m, 210m), (2, "INK", 2.5m, 2.5m)]);
        b.Operations.Select(o => (o.Name, o.Cost)).ShouldBe([("Print", 180m), ("Bind", 40m)]);
        b.Version.ShouldBe(1);
    }

    [Fact]
    public void AComponentMustBeAStockedActiveItemNotTheFinishedOneAndNamedOnce()
    {
        var b = NewBom();

        Should.Throw<DomainException>(() => b.Edit("V1", 1, [new("BOOK", 1, 0)], [], Items)).Message.ShouldContain("itself");
        Should.Throw<DomainException>(() => b.Edit("V1", 1, [new("PAPER", 1, 0), new("paper", 2, 0)], [], Items)).Message.ShouldContain("twice");
        Should.Throw<DomainException>(() => b.Edit("V1", 1, [new("SERVICE", 1, 0)], [], Items)).Message.ShouldContain("stocked");
        Should.Throw<DomainException>(() => b.Edit("V1", 1, [new("OLD", 1, 0)], [], Items));
        Should.Throw<DomainException>(() => b.Edit("V1", 1, [new("NOPE", 1, 0)], [], Items));
        Should.Throw<DomainException>(() => b.Edit("V1", 1, [new("PAPER", 0, 0)], [], Items));
        Should.Throw<DomainException>(() => b.Edit("V1", 1, [new("PAPER", 1, 101)], [], Items));
        Should.Throw<DomainException>(() => b.Edit("V1", 1, [new("PAPER", 1, 0)], [new(" ", 10, 5)], Items));
        Should.Throw<DomainException>(() => b.Edit("V1", 1, [new("PAPER", 1, 0)], [new("Print", 0, 5)], Items));
        Should.Throw<DomainException>(() => b.Edit("V1", 1, [new("PAPER", 1, 0)], [new("Print", 10, -1)], Items));
        b.Components.Count.ShouldBe(0); // a refused edit changes nothing
        b.Version.ShouldBe(0);
    }

    [Fact]
    public void ASecondPersonApprovesAndTheSubmitterCannot()
    {
        var b = Filled();

        Should.Throw<DomainException>(() => b.Approve("bob", Now)).Message.ShouldContain("Only a submitted");
        b.Submit("ann", Now, Items);
        Should.Throw<DomainException>(() => b.Approve("ann", Now)).Message.ShouldContain("cannot");
        Should.Throw<DomainException>(() => b.Reject("why", "ann", Now)).Message.ShouldContain("cannot");
        b.Approve("bob", Now);

        (b.Status, b.DecidedBy, b.SubmittedBy).ShouldBe((BomStatus.Approved, "bob", "ann"));
        Should.Throw<DomainException>(() => b.Edit("V1", 1, [], [], Items)).Message.ShouldContain("Only a draft");
        Should.Throw<DomainException>(() => b.EnsureDeletable());
    }

    [Fact]
    public void ABillWithoutComponentsIsNotSubmittedAndAComponentSwitchedOffBlocksIt()
    {
        Should.Throw<DomainException>(() => NewBom().Submit("ann", Now, Items)).Message.ShouldContain("at least one component");

        var b = Filled();
        var switchedOff = new[] { Items[0], Item("PAPER", active: false), Items[2] };
        Should.Throw<DomainException>(() => b.Submit("ann", Now, switchedOff)).Message.ShouldContain("PAPER");
    }

    [Fact]
    public void ARejectionNeedsAReasonAndARejectedBillReopensAsADraft()
    {
        var b = Filled();
        b.Submit("ann", Now, Items);

        Should.Throw<DomainException>(() => b.Reject(" ", "bob", Now)).Message.ShouldContain("reason");
        b.Reject("scrap too low", "bob", Now);
        b.Status.ShouldBe(BomStatus.Rejected);
        b.RejectedReason.ShouldBe("scrap too low");
        b.Reopen();
        (b.Status, b.SubmittedBy, b.DecidedBy).ShouldBe((BomStatus.Draft, null, null));
        Should.Throw<DomainException>(() => b.Reopen());
    }

    [Fact]
    public void OnlyAnApprovedBillIsRetired()
    {
        var b = Filled();

        Should.Throw<DomainException>(() => b.Retire());
        b.Submit("ann", Now, Items);
        b.Approve("bob", Now);
        b.Retire();
        b.Status.ShouldBe(BomStatus.Retired);
    }

    [Fact]
    public void ACopyIsADraftWithTheSameLinesUnderAnotherName()
    {
        var b = Filled();
        b.Submit("ann", Now, Items);
        b.Approve("bob", Now);

        var copy = b.CopyTo("V2", "cy", Now);

        (copy.Status, copy.Name, copy.CopiedFrom, copy.BatchQuantity, copy.CreatedBy).ShouldBe((BomStatus.Draft, "V2", "V1", 100m, "cy"));
        copy.Components.Select(c => c.ItemCode).ShouldBe(["PAPER", "INK"]);
        copy.Operations.Count.ShouldBe(2);
    }

    [Fact]
    public void OnlyADraftIsDeleted()
    {
        Should.NotThrow(() => NewBom().EnsureDeletable());
    }
}
