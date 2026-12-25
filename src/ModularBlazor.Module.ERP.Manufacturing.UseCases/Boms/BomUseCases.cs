using ModularBlazor.Module.ERP.Manufacturing.Core;
using ModularBlazor.Module.ERP.Manufacturing.Core.BomAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.ItemAggregate;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.Companies;

namespace ModularBlazor.Module.ERP.Manufacturing.UseCases.Boms;

/// <summary>The words the API uses for a bill's status.</summary>
public static class BomWords
{
    public static string Name(BomStatus status) => status.ToString().ToLowerInvariant();

    /// <summary>The status a list is filtered by, checked; null for all.</summary>
    public static BomStatus? StatusFilter(string? word) => string.IsNullOrWhiteSpace(word) ? null : word.Trim().ToLowerInvariant() switch
    {
        "draft" => BomStatus.Draft,
        "submitted" => BomStatus.Submitted,
        "approved" => BomStatus.Approved,
        "rejected" => BomStatus.Rejected,
        "retired" => BomStatus.Retired,
        _ => throw new DomainException("The status is draft, submitted, approved, rejected or retired.")
    };
}

public sealed record BomComponentDto(int LineNumber, string ItemCode, string NameEn, string NameAr, string UnitCode, decimal Quantity, decimal ScrapPercent, decimal QuantityWithScrap);

public sealed record BomOperationDto(int LineNumber, string Name, decimal Minutes, decimal RatePerHour, decimal Cost);

public sealed record BomSummaryDto(int Id, string ItemCode, string NameEn, string NameAr, string Name, string Status, decimal BatchQuantity, string UnitCode, int Components, int Operations, DateTimeOffset CreatedAt);

/// <summary>A bill with its lines. <c>IsActive</c> is true for the approved version of its item. <c>CanBeDecidedByMe</c> is false for the person who submitted it.</summary>
public sealed record BomDto(
    int Id, string ItemCode, string NameEn, string NameAr, string UnitCode, string Name, string Status, bool IsActive, decimal BatchQuantity,
    IReadOnlyList<BomComponentDto> Components, IReadOnlyList<BomOperationDto> Operations,
    DateTimeOffset CreatedAt, string? CreatedBy, DateTimeOffset? SubmittedAt, string? SubmittedBy, DateTimeOffset? DecidedAt, string? DecidedBy, string? RejectedReason,
    string? CopiedFrom, bool CanBeDecidedByMe, int Version)
{
    internal static BomDto Of(Bom b, IReadOnlyDictionary<string, ItemCopy> items, string? me)
    {
        items.TryGetValue(b.ItemCode, out var finished);
        return new BomDto(b.Id, b.ItemCode, finished?.NameEn ?? b.ItemCode, finished?.NameAr ?? b.ItemCode, finished?.UnitCode ?? "", b.Name, BomWords.Name(b.Status),
            b.Status == BomStatus.Approved, b.BatchQuantity,
            [.. b.Components.Select(c =>
            {
                items.TryGetValue(c.ItemCode, out var item);
                return new BomComponentDto(c.LineNumber, c.ItemCode, item?.NameEn ?? c.ItemCode, item?.NameAr ?? c.ItemCode, item?.UnitCode ?? "", c.Quantity, c.ScrapPercent, c.QuantityWithScrap);
            })],
            [.. b.Operations.Select(o => new BomOperationDto(o.LineNumber, o.Name, o.Minutes, o.RatePerHour, o.Cost))],
            b.CreatedAt, b.CreatedBy, b.SubmittedAt, b.SubmittedBy, b.DecidedAt, b.DecidedBy, b.RejectedReason, b.CopiedFrom,
            b.Status == BomStatus.Submitted && (me is null || me != b.SubmittedBy), b.Version);
    }
}

public sealed record BomComponentInput(string? ItemCode, decimal Quantity, decimal? ScrapPercent)
{
    internal BomComponentDetails ToDetails() => new(ItemCode ?? "", Quantity, ScrapPercent ?? 0);
}

public sealed record BomOperationInput(string? Name, decimal Minutes, decimal RatePerHour)
{
    internal BomOperationDetails ToDetails() => new(Name ?? "", Minutes, RatePerHour);
}

public sealed record BomInput(string? ItemCode, string? Name, decimal BatchQuantity, IReadOnlyList<BomComponentInput>? Components, IReadOnlyList<BomOperationInput>? Operations);

internal sealed class BomReader(IReadRepository<ItemCopy> items, IAccessScopes access)
{
    public async Task<Dictionary<string, ItemCopy>> ItemsAsync(IEnumerable<string> codes, CancellationToken ct) =>
        (await items.ListAsync(new ItemCopiesByCodesSpec([.. codes.Distinct()]), ct)).ToDictionary(i => i.Code);

    public async Task<BomDto> DtoAsync(Bom bom, CancellationToken ct) =>
        BomDto.Of(bom, await ItemsAsync(Codes(bom), ct), access.UserId);

    public static IEnumerable<string> Codes(Bom bom) => bom.Components.Select(c => c.ItemCode).Append(bom.ItemCode);
}

internal static class BomNames
{
    /// <summary>A second bill of the same item under the same name is refused.</summary>
    public static async Task<bool> TakenAsync(IRepository<Bom> boms, string item, string name, int? exceptId, CancellationToken ct) =>
        await boms.FirstOrDefaultAsync(new BomByNameSpec(item, name), ct) is { } other && other.Id != exceptId;
}

public sealed record ListBomsQuery(string? Item, string? Status) : IQuery<Result<IReadOnlyList<BomSummaryDto>>>;

public sealed class ListBomsHandler(IReadRepository<Bom> boms, IReadRepository<ItemCopy> items) : IQueryHandler<ListBomsQuery, Result<IReadOnlyList<BomSummaryDto>>>
{
    public async ValueTask<Result<IReadOnlyList<BomSummaryDto>>> Handle(ListBomsQuery query, CancellationToken ct)
    {
        var found = await boms.ListAsync(new BomsSpec(query.Item, BomWords.StatusFilter(query.Status)), ct);
        var byCode = (await items.ListAsync(new ItemCopiesByCodesSpec([.. found.Select(b => b.ItemCode).Distinct()]), ct)).ToDictionary(i => i.Code);
        return Result<IReadOnlyList<BomSummaryDto>>.Success([.. found.Select(b =>
        {
            byCode.TryGetValue(b.ItemCode, out var item);
            return new BomSummaryDto(b.Id, b.ItemCode, item?.NameEn ?? b.ItemCode, item?.NameAr ?? b.ItemCode, b.Name, BomWords.Name(b.Status), b.BatchQuantity, item?.UnitCode ?? "",
                b.Components.Count, b.Operations.Count, b.CreatedAt);
        })]);
    }
}

public sealed record GetBomQuery(int Id) : IQuery<Result<BomDto>>;

public sealed class GetBomHandler(IReadRepository<Bom> boms, IReadRepository<ItemCopy> items, IAccessScopes access) : IQueryHandler<GetBomQuery, Result<BomDto>>
{
    public async ValueTask<Result<BomDto>> Handle(GetBomQuery query, CancellationToken ct) =>
        await boms.FirstOrDefaultAsync(new BomByIdSpec(query.Id), ct) is { } bom
            ? await new BomReader(items, access).DtoAsync(bom, ct)
            : Result<BomDto>.NotFound($"There is no bill of materials {query.Id}.");
}

public sealed record CreateBomCommand(BomInput Input) : ICommand<Result<BomDto>>;

/// <summary>Opens a draft bill for an item under a version name; lines may come now or later.</summary>
public sealed class CreateBomHandler(IRepository<Bom> boms, IReadRepository<ItemCopy> items, IAccessScopes access, TimeProvider clock) : ICommandHandler<CreateBomCommand, Result<BomDto>>
{
    public async ValueTask<Result<BomDto>> Handle(CreateBomCommand command, CancellationToken ct)
    {
        var input = command.Input;
        var reader = new BomReader(items, access);
        var itemCode = Rules.ItemCode(input.ItemCode);
        var codes = (input.Components ?? []).Select(c => Rules.ItemCode(c.ItemCode)).Append(itemCode).ToList();
        var byCode = await reader.ItemsAsync(codes, ct);
        if (!byCode.TryGetValue(itemCode, out var finished)) return Result<BomDto>.NotFound($"There is no item {itemCode}.");
        var bom = Bom.Create(finished, input.Name, input.BatchQuantity, access.UserId, clock.GetUtcNow());
        if (await BomNames.TakenAsync(boms, bom.ItemCode, bom.Name, null, ct))
            return Result<BomDto>.Conflict($"There is already a bill \"{bom.Name}\" for {bom.ItemCode}.");
        bom.Edit(bom.Name, input.BatchQuantity, [.. (input.Components ?? []).Select(c => c.ToDetails())], [.. (input.Operations ?? []).Select(o => o.ToDetails())], byCode.Values);
        await boms.AddAsync(bom, ct);
        return BomDto.Of(bom, byCode, access.UserId);
    }
}

public sealed record UpdateBomCommand(int Id, int Version, BomInput Input) : ICommand<Result<BomDto>>;

/// <summary>Changes a draft: its name, batch quantity and all its lines. The item does not change (make a new bill for another item).</summary>
public sealed class UpdateBomHandler(IRepository<Bom> boms, IReadRepository<ItemCopy> items, IAccessScopes access) : ICommandHandler<UpdateBomCommand, Result<BomDto>>
{
    public async ValueTask<Result<BomDto>> Handle(UpdateBomCommand command, CancellationToken ct)
    {
        var bom = await boms.FirstOrDefaultAsync(new BomByIdSpec(command.Id), ct);
        if (bom is null) return Result<BomDto>.NotFound($"There is no bill of materials {command.Id}.");
        if (bom.Version != command.Version) return Result<BomDto>.Conflict(Stale.Message($"The bill {bom.ItemCode} {bom.Name}"));
        if (bom.Status != BomStatus.Draft) return Result<BomDto>.Conflict("Only a draft bill of materials can be changed.");
        var input = command.Input;
        if (!string.IsNullOrWhiteSpace(input.ItemCode) && Rules.ItemCode(input.ItemCode) != bom.ItemCode)
            return Result<BomDto>.Invalid(new ValidationError("itemCode", "The item of a bill does not change; make a new bill for another item."));
        var name = Rules.BomName(input.Name);
        if (await BomNames.TakenAsync(boms, bom.ItemCode, name, bom.Id, ct))
            return Result<BomDto>.Conflict($"There is already a bill \"{name}\" for {bom.ItemCode}.");
        var byCode = await new BomReader(items, access).ItemsAsync((input.Components ?? []).Select(c => Rules.ItemCode(c.ItemCode)).Append(bom.ItemCode), ct);
        bom.Edit(name, input.BatchQuantity, [.. (input.Components ?? []).Select(c => c.ToDetails())], [.. (input.Operations ?? []).Select(o => o.ToDetails())], byCode.Values);
        await boms.UpdateAsync(bom, ct);
        return BomDto.Of(bom, byCode, access.UserId);
    }
}

public enum BomStep { Submit, Approve, Reject, Reopen }

public sealed record MoveBomCommand(int Id, int Version, BomStep Step, string? Reason = null) : ICommand<Result<BomDto>>;

/// <summary>
/// Submit, approve, reject or reopen a bill. The person who submitted a bill cannot approve or reject it. Approving makes the bill the item's active one and retires the one
/// that was.
/// </summary>
public sealed class MoveBomHandler(IRepository<Bom> boms, IReadRepository<ItemCopy> items, IAccessScopes access, TimeProvider clock) : ICommandHandler<MoveBomCommand, Result<BomDto>>
{
    public async ValueTask<Result<BomDto>> Handle(MoveBomCommand command, CancellationToken ct)
    {
        var bom = await boms.FirstOrDefaultAsync(new BomByIdSpec(command.Id), ct);
        if (bom is null) return Result<BomDto>.NotFound($"There is no bill of materials {command.Id}.");
        if (bom.Version != command.Version) return Result<BomDto>.Conflict(Stale.Message($"The bill {bom.ItemCode} {bom.Name}"));
        var reader = new BomReader(items, access);
        var byCode = await reader.ItemsAsync(BomReader.Codes(bom), ct);
        var now = clock.GetUtcNow();
        try
        {
            switch (command.Step)
            {
                case BomStep.Submit: bom.Submit(access.UserId, now, byCode.Values); break;
                case BomStep.Approve: bom.Approve(access.UserId, now); break;
                case BomStep.Reject: bom.Reject(command.Reason, access.UserId, now); break;
                default: bom.Reopen(); break;
            }
        }
        catch (DomainException ex) when (ex.Message.StartsWith("Only a", StringComparison.Ordinal) || ex.Message.Contains("cannot", StringComparison.Ordinal))
        {
            // A move the bill's state does not allow, or the same person deciding, conflicts with how things stand; a bad value (no reason, no components) stays a bad request.
            return Result<BomDto>.Conflict(ex.Message);
        }
        await boms.UpdateAsync(bom, ct);
        if (command.Step == BomStep.Approve)
            foreach (var other in (await boms.ListAsync(new ApprovedBomsOfItemSpec(bom.ItemCode), ct)).Where(b => b.Id != bom.Id))
            {
                other.Retire();
                await boms.UpdateAsync(other, ct);
            }
        return BomDto.Of(bom, byCode, access.UserId);
    }
}

public sealed record DeleteBomCommand(int Id) : ICommand<Result>;

public sealed class DeleteBomHandler(IRepository<Bom> boms) : ICommandHandler<DeleteBomCommand, Result>
{
    public async ValueTask<Result> Handle(DeleteBomCommand command, CancellationToken ct)
    {
        var bom = await boms.FirstOrDefaultAsync(new BomByIdSpec(command.Id, false), ct);
        if (bom is null) return Result.NotFound($"There is no bill of materials {command.Id}.");
        if (bom.Status != BomStatus.Draft) return Result.Conflict("Only a draft bill of materials is deleted; a submitted, approved, rejected or retired one is kept.");
        await boms.DeleteAsync(bom, ct);
        return Result.Success();
    }
}

public sealed record CopyBomCommand(int Id, string? Name) : ICommand<Result<BomDto>>;

/// <summary>A new draft from a bill in any status (the way to change an approved one).</summary>
public sealed class CopyBomHandler(IRepository<Bom> boms, IReadRepository<ItemCopy> items, IAccessScopes access, TimeProvider clock) : ICommandHandler<CopyBomCommand, Result<BomDto>>
{
    public async ValueTask<Result<BomDto>> Handle(CopyBomCommand command, CancellationToken ct)
    {
        var source = await boms.FirstOrDefaultAsync(new BomByIdSpec(command.Id), ct);
        if (source is null) return Result<BomDto>.NotFound($"There is no bill of materials {command.Id}.");
        var copy = source.CopyTo(command.Name, access.UserId, clock.GetUtcNow());
        if (await BomNames.TakenAsync(boms, copy.ItemCode, copy.Name, null, ct))
            return Result<BomDto>.Conflict($"There is already a bill \"{copy.Name}\" for {copy.ItemCode}.");
        await boms.AddAsync(copy, ct);
        return await new BomReader(items, access).DtoAsync(copy, ct);
    }
}

public sealed record BomCostComponentDto(int LineNumber, string ItemCode, string NameEn, string NameAr, string UnitCode, decimal QuantityWithScrap, decimal? UnitCost, decimal? Cost);

/// <summary>
/// What one batch of a bill costs in a company, today: each component's quantity (scrap included) at the item's last cost there, plus the operations. A component with no cost
/// known (no stock document has moved it in the company yet) is counted in <c>MissingCosts</c> and adds nothing, so the total is then a floor, not the cost.
/// </summary>
public sealed record BomCostDto(
    int BomId, string CompanyCode, string Currency, string ItemCode, string Name, decimal BatchQuantity, IReadOnlyList<BomCostComponentDto> Components, IReadOnlyList<BomOperationDto> Operations,
    decimal MaterialsCost, decimal OperationsCost, decimal TotalCost, decimal UnitCost, int MissingCosts);

public sealed record GetBomCostQuery(int Id, string Company) : IQuery<Result<BomCostDto>>;

public sealed class GetBomCostHandler(IReadRepository<Bom> boms, IReadRepository<ItemCopy> items, IReadRepository<ItemCostCopy> costs, CompanyDirectory companies, IAccessScopes access)
    : IQueryHandler<GetBomCostQuery, Result<BomCostDto>>
{
    public async ValueTask<Result<BomCostDto>> Handle(GetBomCostQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, BomCostDto>();
        var bom = await boms.FirstOrDefaultAsync(new BomByIdSpec(query.Id), ct);
        if (bom is null) return Result<BomCostDto>.NotFound($"There is no bill of materials {query.Id}.");
        var byCode = await new BomReader(items, access).ItemsAsync(BomReader.Codes(bom), ct);
        var unitCosts = (await costs.ListAsync(new ItemCostsSpec(company.Value.Code, [.. bom.Components.Select(c => c.ItemCode)]), ct)).ToDictionary(c => c.ItemCode, c => c.UnitCost);
        var lines = bom.Components.Select(c =>
        {
            byCode.TryGetValue(c.ItemCode, out var item);
            decimal? unit = unitCosts.TryGetValue(c.ItemCode, out var u) ? u : null;
            return new BomCostComponentDto(c.LineNumber, c.ItemCode, item?.NameEn ?? c.ItemCode, item?.NameAr ?? c.ItemCode, item?.UnitCode ?? "", c.QuantityWithScrap, unit,
                unit is { } x ? decimal.Round(c.QuantityWithScrap * x, 2, MidpointRounding.AwayFromZero) : null);
        }).ToList();
        var materials = lines.Sum(l => l.Cost ?? 0);
        var operations = bom.Operations.Sum(o => o.Cost);
        var total = materials + operations;
        return new BomCostDto(bom.Id, company.Value.Code, company.Value.BaseCurrency, bom.ItemCode, bom.Name, bom.BatchQuantity, lines,
            [.. bom.Operations.Select(o => new BomOperationDto(o.LineNumber, o.Name, o.Minutes, o.RatePerHour, o.Cost))], materials, operations, total,
            decimal.Round(total / bom.BatchQuantity, 4, MidpointRounding.AwayFromZero), lines.Count(l => l.UnitCost is null));
    }
}
