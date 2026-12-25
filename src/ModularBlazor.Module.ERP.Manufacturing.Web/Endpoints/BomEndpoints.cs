using ModularBlazor.Module.ERP.Manufacturing.UseCases.Boms;

namespace ModularBlazor.Module.ERP.Manufacturing.Web.Endpoints;

/// <summary>Bills of materials: write, copy, submit, approve or reject, and what one costs.</summary>
public static class BomEndpoints
{
    public sealed record NewBom(BomInput Input);
    public sealed record BomEdit(int Version, BomInput Input);

    /// <param name="Version">The bill's version, as the page showed it.</param>
    public sealed record VersionBody(int Version);

    public sealed record RejectBody(int Version, string? Reason);

    public sealed record CopyBody(string? Name);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/", ListAsync).RequirePermission(ManufacturingPermissions.BomsRead).WithName("Manufacturing_ListBoms");
        group.MapGet("/{id:int}", GetAsync).RequirePermission(ManufacturingPermissions.BomsRead).WithName("Manufacturing_GetBom");
        group.MapGet("/{id:int}/cost/{company}", CostAsync).RequirePermission(ManufacturingPermissions.BomsRead).WithName("Manufacturing_GetBomCost");
        group.MapPost("/", CreateAsync).RequirePermission(ManufacturingPermissions.BomsWrite).WithName("Manufacturing_CreateBom");
        group.MapPut("/{id:int}", UpdateAsync).RequirePermission(ManufacturingPermissions.BomsWrite).WithName("Manufacturing_UpdateBom");
        group.MapDelete("/{id:int}", DeleteAsync).RequirePermission(ManufacturingPermissions.BomsWrite).WithName("Manufacturing_DeleteBom");
        group.MapPost("/{id:int}/copy", CopyAsync).RequirePermission(ManufacturingPermissions.BomsWrite).WithName("Manufacturing_CopyBom");
        group.MapPost("/{id:int}/submit", SubmitAsync).RequirePermission(ManufacturingPermissions.BomsWrite).WithName("Manufacturing_SubmitBom");
        group.MapPost("/{id:int}/reopen", ReopenAsync).RequirePermission(ManufacturingPermissions.BomsWrite).WithName("Manufacturing_ReopenBom");
        group.MapPost("/{id:int}/approve", ApproveAsync).RequirePermission(ManufacturingPermissions.BomsApprove).WithName("Manufacturing_ApproveBom");
        group.MapPost("/{id:int}/reject", RejectAsync).RequirePermission(ManufacturingPermissions.BomsApprove).WithName("Manufacturing_RejectBom");
    }

    private static async Task<Results<Ok<IReadOnlyList<BomSummaryDto>>, ProblemHttpResult>> ListAsync(ISender sender, CancellationToken ct, string? item = null, string? status = null) =>
        (await sender.Send(new ListBomsQuery(item, status), ct)).ToOkResult();

    private static async Task<Results<Ok<BomDto>, ProblemHttpResult>> GetAsync(int id, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetBomQuery(id), ct)).ToOkResult();

    private static async Task<Results<Ok<BomCostDto>, ProblemHttpResult>> CostAsync(int id, string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetBomCostQuery(id, company), ct)).ToOkResult();

    private static async Task<Results<Created<BomDto>, ProblemHttpResult>> CreateAsync(NewBom b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateBomCommand(b.Input), ct)).ToCreatedResult(x => $"boms/{x.Id}");

    private static async Task<Results<Ok<BomDto>, ProblemHttpResult>> UpdateAsync(int id, BomEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateBomCommand(id, b.Version, b.Input), ct)).ToOkResult();

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteAsync(int id, ISender sender, CancellationToken ct) =>
        (await sender.Send(new DeleteBomCommand(id), ct)).ToNoContentResult();

    private static async Task<Results<Created<BomDto>, ProblemHttpResult>> CopyAsync(int id, CopyBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CopyBomCommand(id, b.Name), ct)).ToCreatedResult(x => $"boms/{x.Id}");

    private static async Task<Results<Ok<BomDto>, ProblemHttpResult>> SubmitAsync(int id, VersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveBomCommand(id, b.Version, BomStep.Submit), ct)).ToOkResult();

    private static async Task<Results<Ok<BomDto>, ProblemHttpResult>> ReopenAsync(int id, VersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveBomCommand(id, b.Version, BomStep.Reopen), ct)).ToOkResult();

    private static async Task<Results<Ok<BomDto>, ProblemHttpResult>> ApproveAsync(int id, VersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveBomCommand(id, b.Version, BomStep.Approve), ct)).ToOkResult();

    private static async Task<Results<Ok<BomDto>, ProblemHttpResult>> RejectAsync(int id, RejectBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveBomCommand(id, b.Version, BomStep.Reject, b.Reason), ct)).ToOkResult();
}
