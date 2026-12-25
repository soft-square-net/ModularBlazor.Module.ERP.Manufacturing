using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Manufacturing.Core;
using ModularBlazor.Module.ERP.Manufacturing.Core.WarehouseAggregate;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Manufacturing.UseCases.Warehouses;

/// <summary>What this module reads of <c>erp-inventory.warehouse-changed.v1</c> (the event carries more).</summary>
public sealed record WarehouseChanged(string CompanyCode, string Code, string NameEn, string NameAr, bool IsActive, int Version);

/// <summary>Keeps the warehouse copy. The platform saves with the inbox row, so the handler never saves; an older version than the copy's is ignored.</summary>
public sealed class WarehouseChangedHandler(IRepository<WarehouseCopy> copies) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var e = envelope.DataAs<WarehouseChanged>();
        var company = Rules.ItemCode(e.CompanyCode);
        var code = Rules.ItemCode(e.Code);
        if (company.Length == 0 || code.Length == 0) return;
        if (await copies.FirstOrDefaultAsync(new WarehouseCopyByCodeSpec(company, code), ct) is { } copy) copy.Apply(e.NameEn, e.NameAr, e.IsActive, e.Version);
        else await copies.AddAsync(WarehouseCopy.Create(company, code, e.NameEn, e.NameAr, e.IsActive, e.Version), ct);
    }
}

public sealed record WarehouseDto(string CompanyCode, string Code, string NameEn, string NameAr, bool IsActive)
{
    public static WarehouseDto From(WarehouseCopy w) => new(w.CompanyCode, w.Code, w.NameEn, w.NameAr, w.IsActive);
}

/// <summary>The company's warehouses from the copy, to pick from. <paramref name="ActiveOnly"/> leaves out the switched-off ones.</summary>
public sealed record ListWarehousesQuery(string Company, bool ActiveOnly) : IQuery<Result<IReadOnlyList<WarehouseDto>>>;

public sealed class ListWarehousesHandler(CompanyDirectory companies, IReadRepository<WarehouseCopy> warehouses) : IQueryHandler<ListWarehousesQuery, Result<IReadOnlyList<WarehouseDto>>>
{
    public async ValueTask<Result<IReadOnlyList<WarehouseDto>>> Handle(ListWarehousesQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<Core.CompanyAggregate.CompanyCopy, IReadOnlyList<WarehouseDto>>();
        return Result<IReadOnlyList<WarehouseDto>>.Success([.. (await warehouses.ListAsync(new WarehouseCopiesSpec(company.Value.Code, query.ActiveOnly), ct)).Select(WarehouseDto.From)]);
    }
}
