using ModularBlazor.Module.ERP.Manufacturing.UseCases.Items;

namespace ModularBlazor.Module.ERP.Manufacturing.Web.Endpoints;

/// <summary>The items from this module's copy of MasterData's, to pick from.</summary>
public static class ItemEndpoints
{
    public static void Map(IEndpointRouteBuilder group) =>
        group.MapGet("/", ListAsync).RequirePermission(ManufacturingPermissions.Read).WithName("Manufacturing_ListItems");

    private static async Task<Results<Ok<IReadOnlyList<ItemDto>>, ProblemHttpResult>> ListAsync(ISender sender, CancellationToken ct, string? search = null, bool usableOnly = false) =>
        (await sender.Send(new ListItemsQuery(search, usableOnly), ct)).ToOkResult();
}
