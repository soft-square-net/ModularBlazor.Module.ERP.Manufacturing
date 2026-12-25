using System.Globalization;
using ModularBlazor.Module.ERP.Manufacturing.Core;
using ModularBlazor.Module.ERP.Manufacturing.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.ItemAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.WorkOrderAggregate;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.Companies;
using ModularBlazor.Module.ERP.Manufacturing.UseCases.WorkOrders;

namespace ModularBlazor.Module.ERP.Manufacturing.UseCases.Reports;

public sealed record ExportDto(string FileName, byte[] Content);

/// <summary>
/// One completed order, planned against actual. The plan is for the share that was made (so an order closed short is not a saving). A positive variance cost more than planned.
/// Planned and variance of the materials are null when an item had no cost at release.
/// </summary>
public sealed record VarianceRowDto(
    string Number, string ItemCode, string NameEn, string NameAr, string UnitCode, decimal Quantity, decimal ReceivedQuantity, DateOnly CompletedOn,
    decimal? PlannedMaterials, decimal ActualMaterials, decimal? MaterialsVariance, decimal PlannedOperations, decimal ActualOperations, decimal OperationsVariance,
    decimal? TotalVariance, decimal? VariancePercent, string LedgerStatus);

public sealed record VarianceReportDto(
    string CompanyCode, string NameEn, string NameAr, string Currency, DateOnly From, DateOnly To, IReadOnlyList<VarianceRowDto> Rows,
    decimal PlannedMaterials, decimal ActualMaterials, decimal MaterialsVariance, decimal PlannedOperations, decimal ActualOperations, decimal OperationsVariance, decimal TotalVariance,
    int WithoutPlan);

public sealed record TraceLotDto(string ItemCode, string NameEn, string NameAr, string Lot, decimal Quantity, decimal Value);

public sealed record TraceOrderDto(
    string Number, string ItemCode, string NameEn, string NameAr, string Status, DateOnly? CompletedOn, IReadOnlyList<TraceLotDto> Made, IReadOnlyList<TraceLotDto> Consumed);

/// <summary>Where a lot came from and where it went. <c>Produced</c>: the orders that made it; <c>UsedIn</c>: the orders that used it as a component. Each shows the order's whole issue and receipt.</summary>
public sealed record TraceDto(string CompanyCode, string ItemCode, string NameEn, string NameAr, string Lot, IReadOnlyList<TraceOrderDto> Produced, IReadOnlyList<TraceOrderDto> UsedIn);

public static class Reports
{
    public static VarianceRowDto Row(WorkOrder o, ItemCopy? item)
    {
        var share = o.ShareMade;
        var plannedMaterials = o.PlannedMaterials is { } p ? decimal.Round(p * share, 2, MidpointRounding.AwayFromZero) : (decimal?)null;
        var plannedOperations = decimal.Round(o.PlannedOperations * share, 2, MidpointRounding.AwayFromZero);
        var materialsVariance = o.MaterialsVariance;
        decimal? total = materialsVariance is { } m ? m + o.OperationsVariance : null;
        var basis = (plannedMaterials ?? 0m) + plannedOperations;
        decimal? percent = total is { } t && plannedMaterials is not null && basis != 0 ? decimal.Round(t / basis * 100m, 2, MidpointRounding.AwayFromZero) : null;
        return new VarianceRowDto(o.Number, o.ItemCode, item?.NameEn ?? o.ItemCode, item?.NameAr ?? o.ItemCode, item?.UnitCode ?? "", o.Quantity, o.ReceivedQuantity,
            DateOnly.FromDateTime((o.CompletedAt ?? o.CreatedAt).UtcDateTime), plannedMaterials, o.IssuedMaterials, materialsVariance, plannedOperations, o.ActualOperations,
            o.OperationsVariance, total, percent, o.LedgerStatus.ToString().ToLowerInvariant());
    }

    public static VarianceReportDto Variance(CompanyCopy company, DateOnly from, DateOnly to, IReadOnlyList<VarianceRowDto> rows) =>
        new(company.Code, company.NameEn, company.NameAr, company.BaseCurrency, from, to, rows,
            rows.Sum(r => r.PlannedMaterials ?? 0m), rows.Sum(r => r.ActualMaterials), rows.Sum(r => r.MaterialsVariance ?? 0m), rows.Sum(r => r.PlannedOperations), rows.Sum(r => r.ActualOperations),
            rows.Sum(r => r.OperationsVariance), rows.Sum(r => r.TotalVariance ?? 0m), rows.Count(r => r.PlannedMaterials is null));

    /// <summary>Moves of one kind added up per item and lot, in item then lot order.</summary>
    public static IReadOnlyList<TraceLotDto> Lots(WorkOrder order, ProductionKind kind, IReadOnlyDictionary<string, ItemCopy> items) =>
        [.. order.Moves.Where(m => m.Kind == kind).GroupBy(m => (m.ItemCode, m.Lot)).OrderBy(g => g.Key.ItemCode).ThenBy(g => g.Key.Lot, StringComparer.Ordinal).Select(g =>
        {
            items.TryGetValue(g.Key.ItemCode, out var item);
            return new TraceLotDto(g.Key.ItemCode, item?.NameEn ?? g.Key.ItemCode, item?.NameAr ?? g.Key.ItemCode, g.Key.Lot, g.Sum(m => m.Quantity), g.Sum(m => m.Value));
        })];

    public static TraceDto Trace(string company, string itemCode, ItemCopy? item, string lot, IReadOnlyList<WorkOrder> orders, IReadOnlyDictionary<string, ItemCopy> items)
    {
        TraceOrderDto Of(WorkOrder o)
        {
            items.TryGetValue(o.ItemCode, out var finished);
            return new TraceOrderDto(o.Number, o.ItemCode, finished?.NameEn ?? o.ItemCode, finished?.NameAr ?? o.ItemCode, WorkOrderWords.Name(o.Status),
                o.CompletedAt is { } at ? DateOnly.FromDateTime(at.UtcDateTime) : null, Lots(o, ProductionKind.Receipt, items), Lots(o, ProductionKind.Issue, items));
        }
        bool Has(WorkOrder o, ProductionKind kind) => o.Moves.Any(m => m.Kind == kind && m.ItemCode == itemCode && m.Lot == lot);
        return new TraceDto(company, itemCode, item?.NameEn ?? itemCode, item?.NameAr ?? itemCode, lot,
            [.. orders.Where(o => Has(o, ProductionKind.Receipt)).Select(Of)], [.. orders.Where(o => Has(o, ProductionKind.Issue)).Select(Of)]);
    }

    public static IReadOnlyList<Sheet> VarianceSheets(VarianceReportDto r, bool arabic)
    {
        string T(string en, string ar) => arabic ? ar : en;
        string D(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var rows = new List<SheetRow>
        {
            new([$"{T("Production cost variance", "انحراف تكلفة الإنتاج")} - {r.CompanyCode} - {D(r.From)} / {D(r.To)} - {r.Currency}"], true), new([]),
            new([T("Order", "الأمر"), T("Item", "الصنف"), T("Name", "الاسم"), T("Made", "المنتج"), T("Completed", "اكتمل"), T("Planned materials", "الخامات المخططة"), T("Actual materials", "الخامات الفعلية"),
                T("Materials variance", "انحراف الخامات"), T("Planned operations", "العمليات المخططة"), T("Actual operations", "العمليات الفعلية"), T("Operations variance", "انحراف العمليات"),
                T("Total variance", "إجمالي الانحراف"), T("Percent", "النسبة"), T("Finance", "المالية")], true)
        };
        rows.AddRange(r.Rows.Select(x => new SheetRow([x.Number, x.ItemCode, arabic ? x.NameAr : x.NameEn, x.ReceivedQuantity, D(x.CompletedOn), x.PlannedMaterials, x.ActualMaterials, x.MaterialsVariance,
            x.PlannedOperations, x.ActualOperations, x.OperationsVariance, x.TotalVariance, x.VariancePercent, x.LedgerStatus])));
        rows.Add(new([T("Total", "الإجمالي"), null, null, null, null, r.PlannedMaterials, r.ActualMaterials, r.MaterialsVariance, r.PlannedOperations, r.ActualOperations, r.OperationsVariance, r.TotalVariance, null, null], true));
        return [new(T("Variance", "الانحراف"), rows)];
    }

    public static IReadOnlyList<Sheet> TraceSheets(TraceDto r, bool arabic)
    {
        string T(string en, string ar) => arabic ? ar : en;
        string D(DateOnly? d) => d?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";
        var rows = new List<SheetRow>
        {
            new([$"{T("Batch trace", "تتبع التشغيلة")} - {r.CompanyCode} - {r.ItemCode} {r.Lot}"], true), new([]),
            new([T("Direction", "الاتجاه"), T("Order", "الأمر"), T("Finished item", "الصنف المنتج"), T("Completed", "اكتمل"), T("Kind", "النوع"), T("Item", "الصنف"), T("Name", "الاسم"), T("Lot", "التشغيلة"),
                T("Quantity", "الكمية"), T("Value", "القيمة")], true)
        };
        void Add(string direction, IEnumerable<TraceOrderDto> orders)
        {
            foreach (var o in orders)
            {
                foreach (var l in o.Made) rows.Add(new([direction, o.Number, o.ItemCode, D(o.CompletedOn), T("Made", "منتج"), l.ItemCode, arabic ? l.NameAr : l.NameEn, l.Lot, l.Quantity, l.Value]));
                foreach (var l in o.Consumed) rows.Add(new([direction, o.Number, o.ItemCode, D(o.CompletedOn), T("Used", "مستخدم"), l.ItemCode, arabic ? l.NameAr : l.NameEn, l.Lot, l.Quantity, l.Value]));
            }
        }
        Add(T("Produced by", "أنتجه"), r.Produced);
        Add(T("Used in", "استخدم في"), r.UsedIn);
        return [new(T("Trace", "التتبع"), rows)];
    }
}

internal static class ReportKeys
{
    /// <summary>The period of a report: left out, the year so far; and from is not after to.</summary>
    public static (DateOnly From, DateOnly To, ValidationError? Problem) Period(DateOnly? from, DateOnly? to, TimeProvider clock)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var start = from ?? new DateOnly(today.Year, 1, 1);
        var end = to ?? today;
        return (start, end, end < start ? new ValidationError("to", "The period ends before it starts.") : null);
    }
}

public sealed record GetVarianceQuery(string Company, DateOnly? From, DateOnly? To) : IQuery<Result<VarianceReportDto>>;

public sealed class GetVarianceHandler(IReadRepository<WorkOrder> orders, IReadRepository<ItemCopy> items, CompanyDirectory companies, TimeProvider clock) : IQueryHandler<GetVarianceQuery, Result<VarianceReportDto>>
{
    public async ValueTask<Result<VarianceReportDto>> Handle(GetVarianceQuery query, CancellationToken ct)
    {
        var (from, to, problem) = ReportKeys.Period(query.From, query.To, clock);
        if (problem is not null) return Result<VarianceReportDto>.Invalid(problem);
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, VarianceReportDto>();
        var found = await orders.ListAsync(new CompletedOrdersSpec(company.Value.Code, from, to), ct);
        var byCode = (await items.ListAsync(new ItemCopiesByCodesSpec([.. found.Select(o => o.ItemCode).Distinct()]), ct)).ToDictionary(i => i.Code);
        return Reports.Variance(company.Value, from, to, [.. found.Select(o => Reports.Row(o, byCode.GetValueOrDefault(o.ItemCode)))]);
    }
}

public sealed record GetTraceQuery(string Company, string Item, string Lot) : IQuery<Result<TraceDto>>;

public sealed class GetTraceHandler(IReadRepository<WorkOrder> orders, IReadRepository<ItemCopy> items, CompanyDirectory companies) : IQueryHandler<GetTraceQuery, Result<TraceDto>>
{
    public async ValueTask<Result<TraceDto>> Handle(GetTraceQuery query, CancellationToken ct)
    {
        var item = Rules.ItemCode(query.Item);
        var lot = (query.Lot ?? "").Trim();
        if (lot.Length == 0) return Result<TraceDto>.Invalid(new ValidationError("lot", "Enter the batch or serial number to trace."));
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, TraceDto>();
        var found = await orders.ListAsync(new OrdersWithLotSpec(company.Value.Code, item, lot), ct);
        var codes = found.SelectMany(o => o.Moves.Select(m => m.ItemCode)).Append(item).Concat(found.Select(o => o.ItemCode)).Distinct().ToList();
        var byCode = (await items.ListAsync(new ItemCopiesByCodesSpec(codes), ct)).ToDictionary(i => i.Code);
        return Reports.Trace(company.Value.Code, item, byCode.GetValueOrDefault(item), lot, found, byCode);
    }
}

public sealed record ExportVarianceQuery(string Company, DateOnly? From, DateOnly? To, bool Arabic) : IQuery<Result<ExportDto>>;

public sealed class ExportVarianceHandler(ISender sender) : IQueryHandler<ExportVarianceQuery, Result<ExportDto>>
{
    public async ValueTask<Result<ExportDto>> Handle(ExportVarianceQuery query, CancellationToken ct)
    {
        var report = await sender.Send(new GetVarianceQuery(query.Company, query.From, query.To), ct);
        if (!report.IsSuccess) return report.As<VarianceReportDto, ExportDto>();
        var r = report.Value;
        return new ExportDto($"production-variance-{r.CompanyCode}-{r.From:yyyyMMdd}-{r.To:yyyyMMdd}.xlsx", WorkbookWriter.Write(Reports.VarianceSheets(r, query.Arabic), query.Arabic));
    }
}

public sealed record ExportTraceQuery(string Company, string Item, string Lot, bool Arabic) : IQuery<Result<ExportDto>>;

public sealed class ExportTraceHandler(ISender sender) : IQueryHandler<ExportTraceQuery, Result<ExportDto>>
{
    public async ValueTask<Result<ExportDto>> Handle(ExportTraceQuery query, CancellationToken ct)
    {
        var report = await sender.Send(new GetTraceQuery(query.Company, query.Item, query.Lot), ct);
        if (!report.IsSuccess) return report.As<TraceDto, ExportDto>();
        var r = report.Value;
        var safe = new string([.. r.Lot.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '_')]);
        return new ExportDto($"trace-{r.CompanyCode}-{r.ItemCode}-{safe}.xlsx", WorkbookWriter.Write(Reports.TraceSheets(r, query.Arabic), query.Arabic));
    }
}
