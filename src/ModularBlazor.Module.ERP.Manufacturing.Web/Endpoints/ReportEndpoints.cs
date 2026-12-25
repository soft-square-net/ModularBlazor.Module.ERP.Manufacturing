using ModularBlazor.Module.ERP.Manufacturing.UseCases.Reports;

namespace ModularBlazor.Module.ERP.Manufacturing.Web.Endpoints;

/// <summary>Cost variance of completed orders and the trace of a batch or serial number, each also as Excel (English or Arabic).</summary>
public static class ReportEndpoints
{
    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}/variance", VarianceAsync).RequirePermission(ManufacturingPermissions.ReportsRead).WithName("Manufacturing_GetVariance");
        group.MapGet("/{company}/variance/export", ExportVarianceAsync).RequirePermission(ManufacturingPermissions.ReportsExport).WithName("Manufacturing_ExportVariance");
        group.MapGet("/{company}/trace", TraceAsync).RequirePermission(ManufacturingPermissions.ReportsRead).WithName("Manufacturing_GetTrace");
        group.MapGet("/{company}/trace/export", ExportTraceAsync).RequirePermission(ManufacturingPermissions.ReportsExport).WithName("Manufacturing_ExportTrace");
    }

    private static async Task<Results<Ok<VarianceReportDto>, ProblemHttpResult>> VarianceAsync(string company, ISender sender, CancellationToken ct, DateOnly? from = null, DateOnly? to = null) =>
        (await sender.Send(new GetVarianceQuery(company, from, to), ct)).ToOkResult();

    private static async Task<Results<Ok<ExportDto>, ProblemHttpResult>> ExportVarianceAsync(string company, ISender sender, CancellationToken ct, DateOnly? from = null, DateOnly? to = null, bool arabic = false) =>
        (await sender.Send(new ExportVarianceQuery(company, from, to, arabic), ct)).ToOkResult();

    private static async Task<Results<Ok<TraceDto>, ProblemHttpResult>> TraceAsync(string company, string item, string lot, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetTraceQuery(company, item, lot), ct)).ToOkResult();

    private static async Task<Results<Ok<ExportDto>, ProblemHttpResult>> ExportTraceAsync(string company, string item, string lot, ISender sender, CancellationToken ct, bool arabic = false) =>
        (await sender.Send(new ExportTraceQuery(company, item, lot, arabic), ct)).ToOkResult();
}
