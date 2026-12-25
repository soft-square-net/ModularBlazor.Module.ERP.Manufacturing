namespace ModularBlazor.Module.ERP.Manufacturing.UseCases;

public static class ManufacturingPermissions
{
    public const string Read = "erp-manufacturing.read";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(Read, "View the manufacturing dashboard and the items a bill of materials may name, for the companies the user may see")
    ];
}
