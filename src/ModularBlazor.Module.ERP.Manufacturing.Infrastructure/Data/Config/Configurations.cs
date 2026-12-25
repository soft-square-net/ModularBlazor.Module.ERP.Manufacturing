using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularBlazor.Module.ERP.Manufacturing.Core;
using ModularBlazor.Module.ERP.Manufacturing.Core.BomAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.WarehouseAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.WorkOrderAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.ItemAggregate;
using ModularBlazor.Module.ERP.Manufacturing.Core.CompanyAggregate;

namespace ModularBlazor.Module.ERP.Manufacturing.Infrastructure.Data.Config;

public sealed class CompanyCopyConfiguration : IEntityTypeConfiguration<CompanyCopy>
{
    public void Configure(EntityTypeBuilder<CompanyCopy> company)
    {
        company.ToTable("companies");
        company.Property(c => c.Code).HasMaxLength(Rules.CompanyCodeMaxLength);
        company.Property(c => c.NameEn).HasMaxLength(Rules.NameMaxLength);
        company.Property(c => c.NameAr).HasMaxLength(Rules.NameMaxLength);
        company.Property(c => c.BaseCurrency).HasMaxLength(3);
        company.HasIndex(c => new { c.TenantId, c.Code }).IsUnique();
    }
}

public sealed class ItemCopyConfiguration : IEntityTypeConfiguration<ItemCopy>
{
    public void Configure(EntityTypeBuilder<ItemCopy> item)
    {
        item.ToTable("items");
        item.Property(i => i.Code).HasMaxLength(Rules.ItemCodeMaxLength);
        item.Property(i => i.NameEn).HasMaxLength(Rules.NameMaxLength);
        item.Property(i => i.NameAr).HasMaxLength(Rules.NameMaxLength);
        item.Property(i => i.UnitCode).HasMaxLength(20);
        item.Property(i => i.Tracking).HasMaxLength(10);
        item.Ignore(i => i.CanBeUsed);
        item.HasIndex(i => new { i.TenantId, i.Code }).IsUnique();
    }
}

public sealed class ItemCostCopyConfiguration : IEntityTypeConfiguration<ItemCostCopy>
{
    public void Configure(EntityTypeBuilder<ItemCostCopy> cost)
    {
        cost.ToTable("item_costs");
        cost.Property(c => c.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        cost.Property(c => c.ItemCode).HasMaxLength(Rules.ItemCodeMaxLength);
        cost.Property(c => c.UnitCost).HasPrecision(18, 4);
        cost.HasIndex(c => new { c.TenantId, c.CompanyCode, c.ItemCode }).IsUnique();
    }
}

public sealed class BomConfiguration : IEntityTypeConfiguration<Bom>
{
    public void Configure(EntityTypeBuilder<Bom> bom)
    {
        bom.ToTable("boms");
        bom.Property(b => b.ItemCode).HasMaxLength(Rules.ItemCodeMaxLength);
        bom.Property(b => b.Name).HasMaxLength(Rules.BomNameMaxLength);
        bom.Property(b => b.BatchQuantity).HasPrecision(18, 4);
        bom.Property(b => b.Status).HasConversion<string>().HasMaxLength(20);
        bom.Property(b => b.CreatedBy).HasMaxLength(100);
        bom.Property(b => b.SubmittedBy).HasMaxLength(100);
        bom.Property(b => b.DecidedBy).HasMaxLength(100);
        bom.Property(b => b.RejectedReason).HasMaxLength(Rules.ReasonMaxLength);
        bom.Property(b => b.CopiedFrom).HasMaxLength(Rules.BomNameMaxLength);
        bom.Property(b => b.Version).IsConcurrencyToken();
        bom.HasIndex(b => new { b.TenantId, b.ItemCode, b.Name }).IsUnique();
        bom.HasIndex(b => new { b.TenantId, b.ItemCode, b.Status });
        bom.OwnsMany(b => b.Components, line =>
        {
            line.ToTable("bom_components");
            line.WithOwner().HasForeignKey("BomId");
            line.HasKey(l => l.Id);
            line.Property(l => l.ItemCode).HasMaxLength(Rules.ItemCodeMaxLength);
            line.Property(l => l.Quantity).HasPrecision(18, 4);
            line.Property(l => l.ScrapPercent).HasPrecision(5, 2);
            line.Ignore(l => l.QuantityWithScrap);
        });
        bom.OwnsMany(b => b.Operations, line =>
        {
            line.ToTable("bom_operations");
            line.WithOwner().HasForeignKey("BomId");
            line.HasKey(l => l.Id);
            line.Property(l => l.Name).HasMaxLength(Rules.OperationNameMaxLength);
            line.Property(l => l.Minutes).HasPrecision(18, 4);
            line.Property(l => l.RatePerHour).HasPrecision(18, 2);
            line.Ignore(l => l.Cost);
        });
        bom.Navigation(b => b.Components).UsePropertyAccessMode(PropertyAccessMode.Field);
        bom.Navigation(b => b.Operations).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class WarehouseCopyConfiguration : IEntityTypeConfiguration<WarehouseCopy>
{
    public void Configure(EntityTypeBuilder<WarehouseCopy> warehouse)
    {
        warehouse.ToTable("warehouses");
        warehouse.Property(w => w.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        warehouse.Property(w => w.Code).HasMaxLength(Rules.CodeMaxLength);
        warehouse.Property(w => w.NameEn).HasMaxLength(Rules.NameMaxLength);
        warehouse.Property(w => w.NameAr).HasMaxLength(Rules.NameMaxLength);
        warehouse.HasIndex(w => new { w.TenantId, w.CompanyCode, w.Code }).IsUnique();
    }
}

public sealed class WorkOrderCounterConfiguration : IEntityTypeConfiguration<WorkOrderCounter>
{
    public void Configure(EntityTypeBuilder<WorkOrderCounter> counter)
    {
        counter.ToTable("work_order_counters");
        counter.Property(c => c.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        counter.HasIndex(c => new { c.TenantId, c.CompanyCode, c.Year }).IsUnique();
    }
}

public sealed class WorkOrderConfiguration : IEntityTypeConfiguration<WorkOrder>
{
    public void Configure(EntityTypeBuilder<WorkOrder> order)
    {
        order.ToTable("work_orders");
        order.Property(o => o.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        order.Property(o => o.Number).HasMaxLength(30);
        order.Property(o => o.ItemCode).HasMaxLength(Rules.ItemCodeMaxLength);
        order.Property(o => o.Quantity).HasPrecision(18, 4);
        order.Property(o => o.BomName).HasMaxLength(Rules.BomNameMaxLength);
        order.Property(o => o.BomBatchQuantity).HasPrecision(18, 4);
        order.Property(o => o.WarehouseCode).HasMaxLength(Rules.CodeMaxLength);
        order.Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
        order.Property(o => o.CreatedBy).HasMaxLength(100);
        order.Property(o => o.ReleasedBy).HasMaxLength(100);
        order.Property(o => o.CancelledBy).HasMaxLength(100);
        order.Property(o => o.CancelledReason).HasMaxLength(Rules.ReasonMaxLength);
        order.Property(o => o.Version).IsConcurrencyToken();
        order.HasIndex(o => new { o.TenantId, o.CompanyCode, o.Number }).IsUnique();
        order.HasIndex(o => new { o.TenantId, o.CompanyCode, o.Status });
        order.OwnsMany(o => o.Components, line =>
        {
            line.ToTable("work_order_components");
            line.WithOwner().HasForeignKey("WorkOrderId");
            line.HasKey(l => l.Id);
            line.Property(l => l.ItemCode).HasMaxLength(Rules.ItemCodeMaxLength);
            line.Property(l => l.Quantity).HasPrecision(18, 4);
        });
        order.OwnsMany(o => o.Operations, line =>
        {
            line.ToTable("work_order_operations");
            line.WithOwner().HasForeignKey("WorkOrderId");
            line.HasKey(l => l.Id);
            line.Property(l => l.Name).HasMaxLength(Rules.OperationNameMaxLength);
            line.Property(l => l.Minutes).HasPrecision(18, 4);
            line.Property(l => l.RatePerHour).HasPrecision(18, 2);
            line.Ignore(l => l.Cost);
        });
        order.Navigation(o => o.Components).UsePropertyAccessMode(PropertyAccessMode.Field);
        order.Navigation(o => o.Operations).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
