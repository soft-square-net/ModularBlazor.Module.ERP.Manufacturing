using System.Reflection;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Tenancy;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.Manufacturing.Core.BomAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.WarehouseAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.WorkOrderAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.ItemAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.CompanyAggregate;

namespace ModularBlazor.Module.ERP.Manufacturing.Infrastructure.Data;

/// <summary>
/// The module's tenant data: schema "erp_manufacturing" in each tenant's database (table prefix on engines without schemas). The platform's
/// <see cref="TenantDbContext"/> adds the tenant filter on every <c>ITenantOwned</c> entity, stamps the tenant on save and dispatches domain events.
/// The mappings are the <c>IEntityTypeConfiguration</c> classes in <c>Data/Config</c>; the migrations, one set per engine, are in <c>Data/Migrations/&lt;Provider&gt;</c>.
/// The module publishes no events; the integration tables are here for the inbox the host delivers subscribed events to.
/// </summary>
public sealed class ManufacturingDbContext(DbContextOptions<ManufacturingDbContext> options, ITenantContext tenant) : TenantDbContext(options, tenant)
{
    protected override string Schema => "erp_manufacturing";

    protected override bool UsesIntegrationEvents => true;

    public DbSet<CompanyCopy> Companies => Set<CompanyCopy>();
    public DbSet<ItemCopy> Items => Set<ItemCopy>();
    public DbSet<ItemCostCopy> ItemCosts => Set<ItemCostCopy>();
    public DbSet<Bom> Boms => Set<Bom>();
    public DbSet<WarehouseCopy> Warehouses => Set<WarehouseCopy>();
    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();
    public DbSet<WorkOrderCounter> WorkOrderCounters => Set<WorkOrderCounter>();

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
}
