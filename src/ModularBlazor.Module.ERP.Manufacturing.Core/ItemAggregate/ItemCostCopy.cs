namespace ModularBlazor.Module.ERP.Manufacturing.Core.ItemAggregate;

/// <summary>
/// The last cost of an item in a company, from Inventory's stock documents (<c>erp-inventory.stock-posted.v1</c>): the value of a move over its quantity, in the company's currency.
/// A receipt gives what was paid; an issue gives the average cost the item had then. It is a planning figure, not a ledger one: Inventory's own value is the book value. An older
/// document than the one the copy holds changes nothing.
/// </summary>
public sealed class ItemCostCopy : AggregateRoot<int>, ITenantOwned
{
    private ItemCostCopy() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string ItemCode { get; private set; } = "";
    public decimal UnitCost { get; private set; }

    /// <summary>The date of the stock document the cost comes from.</summary>
    public DateOnly AsOf { get; private set; }

    public static ItemCostCopy Create(string companyCode, string itemCode, decimal unitCost, DateOnly asOf) =>
        new() { CompanyCode = Rules.ItemCode(companyCode), ItemCode = Rules.ItemCode(itemCode), UnitCost = unitCost, AsOf = asOf };

    /// <returns>False when the document is older than the one the copy holds.</returns>
    public bool Apply(decimal unitCost, DateOnly asOf)
    {
        if (asOf < AsOf) return false;
        (UnitCost, AsOf) = (unitCost, asOf);
        return true;
    }

    /// <summary>The unit cost of a move: its value over its quantity, four decimals; null when either is zero (no cost can be told).</summary>
    public static decimal? CostOf(decimal quantity, decimal value) =>
        quantity == 0 || value == 0 ? null : decimal.Round(Math.Abs(value / quantity), 4, MidpointRounding.AwayFromZero);
}

public sealed class ItemCostByCodeSpec : SingleResultSpecification<ItemCostCopy>
{
    public ItemCostByCodeSpec(string company, string item) => Query.Where(c => c.CompanyCode == company && c.ItemCode == item);
}

/// <summary>The costs of a company's items with these codes, untracked.</summary>
public sealed class ItemCostsSpec : Specification<ItemCostCopy>
{
    public ItemCostsSpec(string company, IReadOnlyCollection<string> codes) => Query.Where(c => c.CompanyCode == company && codes.Contains(c.ItemCode)).AsNoTracking();
}
