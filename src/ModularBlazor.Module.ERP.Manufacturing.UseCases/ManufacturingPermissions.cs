namespace ModularBlazor.Module.ERP.Manufacturing.UseCases;

public static class ManufacturingPermissions
{
    public const string Read = "erp-manufacturing.read";
    public const string BomsRead = "erp-manufacturing.boms.read";
    public const string BomsWrite = "erp-manufacturing.boms.write";
    public const string BomsApprove = "erp-manufacturing.boms.approve";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(Read, "View the manufacturing dashboard and the items a bill of materials may name, for the companies the user may see"),
        new(BomsRead, "View bills of materials and what they cost"),
        new(BomsWrite, "Write, change, copy, submit and delete bills of materials"),
        new(BomsApprove, "Approve or reject a submitted bill of materials (not the person who submitted it)")
    ];
}
