using ModularBlazor.Module.ERP.Manufacturing.UseCases.Ledger;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.Warehouses;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.WorkOrders;

namespace ModularBlazor.Module.ERP.Manufacturing.Web.Endpoints;

/// <summary>A company's work orders: make, change, release, cancel, delete; and the warehouses to pick from.</summary>
public static class WorkOrderEndpoints
{
    public sealed record NewOrder(WorkOrderInput Input);
    public sealed record OrderEdit(int Version, WorkOrderInput Input);

    /// <param name="Version">The order's version, as the page showed it.</param>
    public sealed record OrderVersionBody(int Version);

    public sealed record CancelBody(int Version, string? Reason);

    /// <param name="Lines">The components and how much of each (at most what is still to issue).</param>
    /// <param name="Date">The stock document's date; left out, today.</param>
    public sealed record IssueBody(int Version, IReadOnlyList<IssueInput> Lines, DateOnly? Date);

    /// <param name="Batch">The finished item's batch if it is tracked by batch, with <paramref name="Expiry"/>; <paramref name="Serials"/> if tracked by serial number.</param>
    public sealed record TimeBody(int Version, IReadOnlyList<OperationTime> Lines);

    public sealed record ReceiveBody(int Version, decimal Quantity, string? Batch, DateOnly? Expiry, string? Serials, DateOnly? Date);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/warehouses/{company}", WarehousesAsync).RequirePermission(ManufacturingPermissions.OrdersRead).WithName("Manufacturing_ListWarehouses");
        group.MapGet("/{company}", ListAsync).RequirePermission(ManufacturingPermissions.OrdersRead).WithName("Manufacturing_ListOrders");
        group.MapGet("/{company}/{id:int}", GetAsync).RequirePermission(ManufacturingPermissions.OrdersRead).WithName("Manufacturing_GetOrder");
        group.MapPost("/{company}", CreateAsync).RequirePermission(ManufacturingPermissions.OrdersWrite).WithName("Manufacturing_CreateOrder");
        group.MapPut("/{company}/{id:int}", UpdateAsync).RequirePermission(ManufacturingPermissions.OrdersWrite).WithName("Manufacturing_UpdateOrder");
        group.MapDelete("/{company}/{id:int}", DeleteAsync).RequirePermission(ManufacturingPermissions.OrdersWrite).WithName("Manufacturing_DeleteOrder");
        group.MapPost("/{company}/{id:int}/release", ReleaseAsync).RequirePermission(ManufacturingPermissions.OrdersWrite).WithName("Manufacturing_ReleaseOrder");
        group.MapPost("/{company}/{id:int}/issue", IssueAsync).RequirePermission(ManufacturingPermissions.OrdersProduce).WithName("Manufacturing_IssueMaterials");
        group.MapPost("/{company}/{id:int}/receive", ReceiveAsync).RequirePermission(ManufacturingPermissions.OrdersProduce).WithName("Manufacturing_ReceiveGoods");
        group.MapPost("/{company}/{id:int}/complete", CompleteAsync).RequirePermission(ManufacturingPermissions.OrdersProduce).WithName("Manufacturing_CompleteOrder");
        group.MapPost("/{company}/{id:int}/time", BookTimeAsync).RequirePermission(ManufacturingPermissions.OrdersProduce).WithName("Manufacturing_BookTime");
        group.MapPost("/{company}/{id:int}/ledger", SendToLedgerAsync).RequirePermission(ManufacturingPermissions.OrdersProduce).WithName("Manufacturing_SendOrderToLedger");
        group.MapPost("/{company}/{id:int}/cancel", CancelAsync).RequirePermission(ManufacturingPermissions.OrdersWrite).WithName("Manufacturing_CancelOrder");
    }

    private static async Task<Results<Ok<IReadOnlyList<WarehouseDto>>, ProblemHttpResult>> WarehousesAsync(string company, ISender sender, CancellationToken ct, bool activeOnly = false) =>
        (await sender.Send(new ListWarehousesQuery(company, activeOnly), ct)).ToOkResult();

    private static async Task<Results<Ok<IReadOnlyList<WorkOrderSummaryDto>>, ProblemHttpResult>> ListAsync(string company, ISender sender, CancellationToken ct, string? status = null, string? item = null) =>
        (await sender.Send(new ListWorkOrdersQuery(company, status, item), ct)).ToOkResult();

    private static async Task<Results<Ok<WorkOrderDto>, ProblemHttpResult>> GetAsync(string company, int id, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetWorkOrderQuery(company, id), ct)).ToOkResult();

    private static async Task<Results<Created<WorkOrderDto>, ProblemHttpResult>> CreateAsync(string company, NewOrder b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateWorkOrderCommand(company, b.Input), ct)).ToCreatedResult(x => $"orders/{x.CompanyCode}/{x.Id}");

    private static async Task<Results<Ok<WorkOrderDto>, ProblemHttpResult>> UpdateAsync(string company, int id, OrderEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateWorkOrderCommand(company, id, b.Version, b.Input), ct)).ToOkResult();

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteAsync(string company, int id, ISender sender, CancellationToken ct) =>
        (await sender.Send(new DeleteWorkOrderCommand(company, id), ct)).ToNoContentResult();

    private static async Task<Results<Ok<WorkOrderDto>, ProblemHttpResult>> ReleaseAsync(string company, int id, OrderVersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveWorkOrderCommand(company, id, b.Version, WorkOrderStep.Release), ct)).ToOkResult();

    private static async Task<Results<Ok<WorkOrderDto>, ProblemHttpResult>> CancelAsync(string company, int id, CancelBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveWorkOrderCommand(company, id, b.Version, WorkOrderStep.Cancel, b.Reason), ct)).ToOkResult();

    private static async Task<Results<Ok<WorkOrderDto>, ProblemHttpResult>> IssueAsync(string company, int id, IssueBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new IssueMaterialsCommand(company, id, b.Version, b.Lines, b.Date), ct)).ToOkResult();

    private static async Task<Results<Ok<WorkOrderDto>, ProblemHttpResult>> ReceiveAsync(string company, int id, ReceiveBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ReceiveGoodsCommand(company, id, b.Version, b.Quantity, b.Batch, b.Expiry, b.Serials, b.Date), ct)).ToOkResult();

    private static async Task<Results<Ok<WorkOrderDto>, ProblemHttpResult>> BookTimeAsync(string company, int id, TimeBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new BookTimeCommand(company, id, b.Version, b.Lines), ct)).ToOkResult();

    private static async Task<Results<Ok<WorkOrderDto>, ProblemHttpResult>> SendToLedgerAsync(string company, int id, OrderVersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new SendOrderToLedgerCommand(company, id, b.Version), ct)).ToOkResult();

    private static async Task<Results<Ok<WorkOrderDto>, ProblemHttpResult>> CompleteAsync(string company, int id, OrderVersionBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveWorkOrderCommand(company, id, b.Version, WorkOrderStep.Complete), ct)).ToOkResult();
}
