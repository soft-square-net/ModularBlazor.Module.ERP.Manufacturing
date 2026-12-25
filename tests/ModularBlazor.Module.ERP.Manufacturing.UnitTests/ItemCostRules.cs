using ModularBlazor.Module.ERP.Manufacturing.Core.ItemAggregate;

namespace ModularBlazor.Module.ERP.Manufacturing.UnitTests;

public sealed class ItemCostRules
{
    [Theory]
    [InlineData(10, 25, 2.5)]
    [InlineData(-4, -10, 2.5)]
    [InlineData(3, 10, 3.3333)]
    public void TheCostOfAMoveIsItsValueOverItsQuantity(double quantity, double value, double expected) =>
        ItemCostCopy.CostOf((decimal)quantity, (decimal)value).ShouldBe((decimal)expected);

    [Theory]
    [InlineData(0, 10)]
    [InlineData(5, 0)]
    public void NoCostCanBeToldFromAZeroQuantityOrValue(double quantity, double value) =>
        ItemCostCopy.CostOf((decimal)quantity, (decimal)value).ShouldBeNull();

    [Fact]
    public void AnOlderDocumentChangesNothingAndASameDayOneReplaces()
    {
        var c = ItemCostCopy.Create("hq", "paper", 2m, new DateOnly(2027, 1, 10));

        c.Apply(9m, new DateOnly(2027, 1, 9)).ShouldBeFalse();
        c.UnitCost.ShouldBe(2m);
        c.Apply(3m, new DateOnly(2027, 1, 10)).ShouldBeTrue();
        c.Apply(4m, new DateOnly(2027, 2, 1)).ShouldBeTrue();
        (c.CompanyCode, c.ItemCode, c.UnitCost, c.AsOf).ShouldBe(("HQ", "PAPER", 4m, new DateOnly(2027, 2, 1)));
    }
}
