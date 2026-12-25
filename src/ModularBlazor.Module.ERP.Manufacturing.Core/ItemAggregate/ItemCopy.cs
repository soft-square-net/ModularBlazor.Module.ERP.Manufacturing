namespace ModularBlazor.Module.ERP.Manufacturing.Core.ItemAggregate;

/// <summary>
/// This module's copy of a MasterData item, kept from <c>erp-masterdata.item-changed.v1</c>: what a bill of materials needs to pick an item (code, names, unit, whether it is stocked,
/// how it is tracked, whether it is active). Items belong to the tenant, not to a company. MasterData owns them; an older version than the copy's is ignored.
/// </summary>
public sealed class ItemCopy : AggregateRoot<int>, ITenantOwned
{
    private ItemCopy() { } // EF Core

    public string TenantId { get; set; } = "";
    public string Code { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";
    public string UnitCode { get; private set; } = "";

    /// <summary>A service is not stocked: it cannot be made or used as a component.</summary>
    public bool IsStockable { get; private set; }

    /// <summary>MasterData's word: None, Batch or Serial.</summary>
    public string Tracking { get; private set; } = "None";

    public bool IsActive { get; private set; }

    /// <summary>The version of MasterData's item this copy was made from.</summary>
    public int SourceVersion { get; private set; }

    /// <summary>Only a stocked, active item is made or used as a component.</summary>
    public bool CanBeUsed => IsStockable && IsActive;

    public static ItemCopy Create(string code, string nameEn, string nameAr, string unitCode, bool isStockable, string? tracking, bool isActive, int version)
    {
        var copy = new ItemCopy { Code = Rules.ItemCode(code), SourceVersion = -1 };
        copy.Apply(nameEn, nameAr, unitCode, isStockable, tracking, isActive, version);
        return copy;
    }

    /// <returns>False when the version is not newer than the copy's.</returns>
    public bool Apply(string nameEn, string nameAr, string unitCode, bool isStockable, string? tracking, bool isActive, int version)
    {
        if (version <= SourceVersion) return false;
        (NameEn, NameAr, UnitCode, IsStockable, Tracking, IsActive, SourceVersion) =
            (nameEn ?? "", nameAr ?? "", (unitCode ?? "").Trim(), isStockable, string.IsNullOrWhiteSpace(tracking) ? "None" : tracking.Trim(), isActive, version);
        return true;
    }
}

public sealed class ItemCopyByCodeSpec : SingleResultSpecification<ItemCopy>
{
    public ItemCopyByCodeSpec(string code) => Query.Where(i => i.Code == code);
}

/// <summary>The items with these codes, untracked.</summary>
public sealed class ItemCopiesByCodesSpec : Specification<ItemCopy>
{
    public ItemCopiesByCodesSpec(IReadOnlyCollection<string> codes) => Query.Where(i => codes.Contains(i.Code)).AsNoTracking();
}

/// <summary>The items a bill of materials may name, by code; <paramref name="usableOnly"/> keeps only the stocked, active ones.</summary>
public sealed class ItemCopiesSpec : Specification<ItemCopy>
{
    public ItemCopiesSpec(string? search, bool usableOnly, int take)
    {
        if (usableOnly) Query.Where(i => i.IsStockable && i.IsActive);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim().ToLower();
            Query.Where(i => i.Code.ToLower().Contains(text) || i.NameEn.ToLower().Contains(text) || i.NameAr.ToLower().Contains(text));
        }
        Query.OrderBy(i => i.Code).Take(take).AsNoTracking();
    }
}
