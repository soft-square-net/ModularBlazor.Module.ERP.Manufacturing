namespace ModularBlazor.Module.ERP.Manufacturing.UseCases;

public static class ManufacturingPermissions
{
    public const string Read = "erp-manufacturing.read";
    public const string BomsRead = "erp-manufacturing.boms.read";
    public const string BomsWrite = "erp-manufacturing.boms.write";
    public const string BomsApprove = "erp-manufacturing.boms.approve";
    public const string OrdersRead = "erp-manufacturing.orders.read";
    public const string OrdersWrite = "erp-manufacturing.orders.write";
    public const string OrdersProduce = "erp-manufacturing.orders.produce";
    public const string Replay = "erp-manufacturing.replay";
    public const string ReportsRead = "erp-manufacturing.reports.read";
    public const string ReportsExport = "erp-manufacturing.reports.export";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(Read, "View the manufacturing dashboard and the items a bill of materials may name, for the companies the user may see"),
        new(BomsRead, "View bills of materials and what they cost"),
        new(BomsWrite, "Write, change, copy, submit and delete bills of materials"),
        new(BomsApprove, "Approve or reject a submitted bill of materials (not the person who submitted it)"),
        new(OrdersRead, "View work orders, for the companies the user may see"),
        new(OrdersWrite, "Make, change, release, cancel and delete work orders"),
        new(OrdersProduce, "Issue materials to a work order, receive its finished goods and complete it (the stock moves are Inventory's), book the time worked on its operations and send its completion entry to Finance"),
        new(Replay, "Send the orders to Reporting again, for a module added later"),
        new(ReportsRead, "View the cost variance and the batch trace reports, for the companies the user may see"),
        new(ReportsExport, "Download the cost variance and the batch trace reports as Excel")
    ];
}
