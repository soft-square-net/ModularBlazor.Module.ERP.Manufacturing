using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.Manufacturing.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class WorkOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "erp_manufacturing_warehouses",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Code = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    NameEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    IsActive = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    SourceVersion = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_manufacturing_warehouses", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_manufacturing_work_order_counters",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Year = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LastNumber = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_manufacturing_work_order_counters", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_manufacturing_work_orders",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Number = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    ItemCode = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    Quantity = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    BomId = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    BomName = table.Column<string>(type: "NVARCHAR2(60)", maxLength: 60, nullable: false),
                    BomBatchQuantity = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    WarehouseCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    PlannedStart = table.Column<string>(type: "NVARCHAR2(10)", nullable: false),
                    PlannedEnd = table.Column<string>(type: "NVARCHAR2(10)", nullable: true),
                    Status = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    CreatedBy = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    ReleasedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    ReleasedBy = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    CancelledAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    CancelledBy = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    CancelledReason = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_manufacturing_work_orders", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "work_order_components",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    LineNumber = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ItemCode = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    Quantity = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    WorkOrderId = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_order_components", x => x.Id);
                    table.ForeignKey(
                        name: "FK_work_order_components_erp_manufacturing_work_orders_WorkOrderId",
                        column: x => x.WorkOrderId,
                        principalTable: "erp_manufacturing_work_orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "work_order_operations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    LineNumber = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Name = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    Minutes = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    RatePerHour = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    WorkOrderId = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_order_operations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_work_order_operations_erp_manufacturing_work_orders_WorkOrderId",
                        column: x => x.WorkOrderId,
                        principalTable: "erp_manufacturing_work_orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_erp_manufacturing_warehouses_TenantId",
                table: "erp_manufacturing_warehouses",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_manufacturing_warehouses_TenantId_CompanyCode_Code",
                table: "erp_manufacturing_warehouses",
                columns: new[] { "TenantId", "CompanyCode", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_manufacturing_work_order_counters_TenantId",
                table: "erp_manufacturing_work_order_counters",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_manufacturing_work_order_counters_TenantId_CompanyCode_Year",
                table: "erp_manufacturing_work_order_counters",
                columns: new[] { "TenantId", "CompanyCode", "Year" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_manufacturing_work_orders_TenantId",
                table: "erp_manufacturing_work_orders",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_manufacturing_work_orders_TenantId_CompanyCode_Number",
                table: "erp_manufacturing_work_orders",
                columns: new[] { "TenantId", "CompanyCode", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_manufacturing_work_orders_TenantId_CompanyCode_Status",
                table: "erp_manufacturing_work_orders",
                columns: new[] { "TenantId", "CompanyCode", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_work_order_components_WorkOrderId",
                table: "work_order_components",
                column: "WorkOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_work_order_operations_WorkOrderId",
                table: "work_order_operations",
                column: "WorkOrderId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "erp_manufacturing_warehouses");

            migrationBuilder.DropTable(
                name: "erp_manufacturing_work_order_counters");

            migrationBuilder.DropTable(
                name: "work_order_components");

            migrationBuilder.DropTable(
                name: "work_order_operations");

            migrationBuilder.DropTable(
                name: "erp_manufacturing_work_orders");
        }
    }
}
