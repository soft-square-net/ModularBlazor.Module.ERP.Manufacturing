using ModularBlazor.Module.ERP.Manufacturing.Core.ItemAggregate;

namespace ModularBlazor.Module.ERP.Manufacturing.UnitTests;

public sealed class ItemCopyRules
{
    private static ItemCopy Paper(int version = 1) => ItemCopy.Create("paper", "Paper", "ورق", "ROLL", true, "Batch", true, version);

    [Fact]
    public void ACopyKeepsWhatItWasMadeFromWithTheCodeInUpperCase()
    {
        var i = ItemCopy.Create(" paper ", "Paper", "ورق", " ROLL ", true, "Batch", true, 3);

        (i.Code, i.NameEn, i.UnitCode, i.IsStockable, i.Tracking, i.IsActive, i.SourceVersion).ShouldBe(("PAPER", "Paper", "ROLL", true, "Batch", true, 3));
    }

    [Fact]
    public void NoTrackingWordMeansNone()
    {
        ItemCopy.Create("X", "x", "x", "PCS", true, null, true, 1).Tracking.ShouldBe("None");
        ItemCopy.Create("X", "x", "x", "PCS", true, "  ", true, 1).Tracking.ShouldBe("None");
    }

    [Fact]
    public void ANewerVersionReplacesTheValuesAndAnOlderOrTheSameOneChangesNothing()
    {
        var i = Paper(2);

        i.Apply("Old", "قديم", "BOX", false, "None", false, 2).ShouldBeFalse();
        i.Apply("Old", "قديم", "BOX", false, "None", false, 1).ShouldBeFalse();
        (i.NameEn, i.UnitCode, i.IsStockable).ShouldBe(("Paper", "ROLL", true));

        i.Apply("Paper A4", "ورق أ4", "REAM", true, "Batch", true, 3).ShouldBeTrue();
        (i.NameEn, i.UnitCode, i.SourceVersion).ShouldBe(("Paper A4", "REAM", 3));
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void OnlyAStockedActiveItemCanBeMadeOrUsedAsAComponent(bool stockable, bool active, bool expected) =>
        ItemCopy.Create("X1", "x", "x", "PCS", stockable, "None", active, 1).CanBeUsed.ShouldBe(expected);
}
