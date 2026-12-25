using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.Manufacturing.Core;
using ModularBlazor.Module.ERP.Manufacturing.Core.ItemAggregate;

namespace ModularBlazor.Module.ERP.Manufacturing.UseCases.Items;

/// <summary>What this module reads of <c>erp-masterdata.item-changed.v1</c> (the event carries more).</summary>
public sealed record ItemChanged(string Code, string NameEn, string NameAr, string UnitCode, bool IsStockable, string? Tracking, bool IsActive, int Version);

/// <summary>Keeps the item copy. The platform saves with the inbox row, so the handler never saves; an older version than the copy's is ignored.</summary>
public sealed class ItemChangedHandler(IRepository<ItemCopy> copies) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var e = envelope.DataAs<ItemChanged>();
        var code = Rules.ItemCode(e.Code);
        if (code.Length == 0) return;
        if (await copies.FirstOrDefaultAsync(new ItemCopyByCodeSpec(code), ct) is { } copy)
            copy.Apply(e.NameEn, e.NameAr, e.UnitCode, e.IsStockable, e.Tracking, e.IsActive, e.Version);
        else
            await copies.AddAsync(ItemCopy.Create(code, e.NameEn, e.NameAr, e.UnitCode, e.IsStockable, e.Tracking, e.IsActive, e.Version), ct);
    }
}

public sealed record ItemDto(string Code, string NameEn, string NameAr, string UnitCode, bool IsStockable, string Tracking, bool IsActive, bool CanBeUsed)
{
    public static ItemDto From(ItemCopy i) => new(i.Code, i.NameEn, i.NameAr, i.UnitCode, i.IsStockable, i.Tracking, i.IsActive, i.CanBeUsed);
}

/// <summary>The items from the copy, to pick from. <paramref name="UsableOnly"/> keeps the stocked, active ones a bill of materials may name.</summary>
public sealed record ListItemsQuery(string? Search, bool UsableOnly) : IQuery<Result<IReadOnlyList<ItemDto>>>;

public sealed class ListItemsHandler(IReadRepository<ItemCopy> items) : IQueryHandler<ListItemsQuery, Result<IReadOnlyList<ItemDto>>>
{
    internal const int Limit = 500;

    public async ValueTask<Result<IReadOnlyList<ItemDto>>> Handle(ListItemsQuery query, CancellationToken ct) =>
        Result<IReadOnlyList<ItemDto>>.Success([.. (await items.ListAsync(new ItemCopiesSpec(query.Search, query.UsableOnly, Limit), ct)).Select(ItemDto.From)]);
}
