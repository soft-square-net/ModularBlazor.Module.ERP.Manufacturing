namespace ModularBlazor.Module.ERP.Manufacturing.Core.WarehouseAggregate;

/// <summary>
/// This module's copy of an Inventory warehouse, kept from <c>erp-inventory.warehouse-changed.v1</c>: what a work order needs to name the warehouse its goods move through.
/// Inventory owns it; an older version than the copy's is ignored.
/// </summary>
public sealed class WarehouseCopy : AggregateRoot<int>, ITenantOwned
{
    private WarehouseCopy() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string Code { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";
    public bool IsActive { get; private set; }
    public int SourceVersion { get; private set; }

    public static WarehouseCopy Create(string companyCode, string code, string nameEn, string nameAr, bool isActive, int version)
    {
        var copy = new WarehouseCopy { CompanyCode = Rules.ItemCode(companyCode), Code = Rules.ItemCode(code), SourceVersion = -1 };
        copy.Apply(nameEn, nameAr, isActive, version);
        return copy;
    }

    /// <returns>False when the version is not newer than the copy's.</returns>
    public bool Apply(string nameEn, string nameAr, bool isActive, int version)
    {
        if (version <= SourceVersion) return false;
        (NameEn, NameAr, IsActive, SourceVersion) = (nameEn ?? "", nameAr ?? "", isActive, version);
        return true;
    }
}

public sealed class WarehouseCopyByCodeSpec : SingleResultSpecification<WarehouseCopy>
{
    public WarehouseCopyByCodeSpec(string company, string code) => Query.Where(w => w.CompanyCode == company && w.Code == code);
}

/// <summary>A company's warehouses by code, untracked; <paramref name="activeOnly"/> leaves out the switched-off ones.</summary>
public sealed class WarehouseCopiesSpec : Specification<WarehouseCopy>
{
    public WarehouseCopiesSpec(string company, bool activeOnly)
    {
        Query.Where(w => w.CompanyCode == company);
        if (activeOnly) Query.Where(w => w.IsActive);
        Query.OrderBy(w => w.Code).AsNoTracking();
    }
}
