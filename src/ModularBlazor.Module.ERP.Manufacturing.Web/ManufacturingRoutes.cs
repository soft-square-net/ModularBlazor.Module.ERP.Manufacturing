using Carter;
using ModularBlazor.Module.ERP.Manufacturing.Web.Endpoints;

namespace ModularBlazor.Module.ERP.Manufacturing.Web;

public sealed class ManufacturingRoutes : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // Problem details on the module's own groups (module code, unloads with it). One tag keeps one typed client (ManufacturingClient).
        DashboardEndpoints.Map(app.MapGroup("/dashboard").WithTags("Manufacturing").AddEndpointFilter<ManufacturingProblemsFilter>());
        BomEndpoints.Map(app.MapGroup("/boms").WithTags("Manufacturing").AddEndpointFilter<ManufacturingProblemsFilter>());
        WorkOrderEndpoints.Map(app.MapGroup("/orders").WithTags("Manufacturing").AddEndpointFilter<ManufacturingProblemsFilter>());
        ReplayEndpoints.Map(app.MapGroup("/replay").WithTags("Manufacturing").AddEndpointFilter<ManufacturingProblemsFilter>());
        ReportEndpoints.Map(app.MapGroup("/reports").WithTags("Manufacturing").AddEndpointFilter<ManufacturingProblemsFilter>());
        ItemEndpoints.Map(app.MapGroup("/items").WithTags("Manufacturing").AddEndpointFilter<ManufacturingProblemsFilter>());
    }
}
