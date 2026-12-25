using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.Manufacturing.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Costing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ActualMinutes",
                table: "work_order_operations",
                type: "DECIMAL(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LedgerAttempt",
                table: "erp_manufacturing_work_orders",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "LedgerCode",
                table: "erp_manufacturing_work_orders",
                type: "NVARCHAR2(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LedgerEntry",
                table: "erp_manufacturing_work_orders",
                type: "NVARCHAR2(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LedgerReason",
                table: "erp_manufacturing_work_orders",
                type: "NVARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LedgerStatus",
                table: "erp_manufacturing_work_orders",
                type: "NVARCHAR2(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "None");

            migrationBuilder.AddColumn<decimal>(
                name: "PlannedMaterials",
                table: "erp_manufacturing_work_orders",
                type: "DECIMAL(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ActualMinutes",
                table: "work_order_operations");

            migrationBuilder.DropColumn(
                name: "LedgerAttempt",
                table: "erp_manufacturing_work_orders");

            migrationBuilder.DropColumn(
                name: "LedgerCode",
                table: "erp_manufacturing_work_orders");

            migrationBuilder.DropColumn(
                name: "LedgerEntry",
                table: "erp_manufacturing_work_orders");

            migrationBuilder.DropColumn(
                name: "LedgerReason",
                table: "erp_manufacturing_work_orders");

            migrationBuilder.DropColumn(
                name: "LedgerStatus",
                table: "erp_manufacturing_work_orders");

            migrationBuilder.DropColumn(
                name: "PlannedMaterials",
                table: "erp_manufacturing_work_orders");
        }
    }
}
