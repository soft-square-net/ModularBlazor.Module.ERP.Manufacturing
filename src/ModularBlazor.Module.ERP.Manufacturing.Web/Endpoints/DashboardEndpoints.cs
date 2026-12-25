using ModularBlazor.Module.ERP.Manufacturing.UseCases.Dashboard;

namespace ModularBlazor.Module.ERP.Manufacturing.Web.Endpoints;

/// <summary>The owner dashboard of a company.</summary>
public static class DashboardEndpoints
{
    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", GetAsync).RequirePermission(ManufacturingPermissions.Read).WithName("Manufacturing_GetDashboard");
    }

    private static async Task<Results<Ok<DashboardDto>, ProblemHttpResult>> GetAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetDashboardQuery(company), ct)).ToOkResult();
}
