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

/// <summary>What this module reads of <c>erp-inventory.stock-posted.v1</c>: the document's date and its moves.</summary>
public sealed record StockMoved(string ItemCode, decimal Quantity, decimal Value);

public sealed record StockPosted(string CompanyCode, DateOnly Date, string? Reverses, IReadOnlyList<StockMoved> Moves);

/// <summary>
/// Keeps the last cost of each item a document moved: its value over its quantity. A reversal is skipped (it only undoes a document). The platform saves with the inbox row, so the handler
/// never saves. When a document moves an item twice the later move counts.
/// </summary>
public sealed class StockPostedHandler(IRepository<ItemCostCopy> costs) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var e = envelope.DataAs<StockPosted>();
        if (!string.IsNullOrWhiteSpace(e.Reverses)) return;
        var company = Rules.ItemCode(e.CompanyCode);
        if (company.Length == 0) return;
        var last = new Dictionary<string, decimal>();
        foreach (var move in e.Moves ?? [])
            if (ItemCostCopy.CostOf(move.Quantity, move.Value) is { } cost) last[Rules.ItemCode(move.ItemCode)] = cost;
        foreach (var (item, cost) in last)
        {
            if (item.Length == 0) continue;
            if (await costs.FirstOrDefaultAsync(new ItemCostByCodeSpec(company, item), ct) is { } copy) copy.Apply(cost, e.Date);
            else await costs.AddAsync(ItemCostCopy.Create(company, item, cost, e.Date), ct);
        }
    }
}
