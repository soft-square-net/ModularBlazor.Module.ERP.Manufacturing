using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.Manufacturing.Infrastructure.Data.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Costing : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LedgerAttempt",
                schema: "erp_manufacturing",
                table: "work_orders",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "LedgerCode",
                schema: "erp_manufacturing",
                table: "work_orders",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LedgerEntry",
                schema: "erp_manufacturing",
                table: "work_orders",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LedgerReason",
                schema: "erp_manufacturing",
                table: "work_orders",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LedgerStatus",
                schema: "erp_manufacturing",
                table: "work_orders",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "None");

            migrationBuilder.AddColumn<decimal>(
                name: "PlannedMaterials",
                schema: "erp_manufacturing",
                table: "work_orders",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ActualMinutes",
                schema: "erp_manufacturing",
                table: "work_order_operations",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LedgerAttempt",
                schema: "erp_manufacturing",
                table: "work_orders");

            migrationBuilder.DropColumn(
                name: "LedgerCode",
                schema: "erp_manufacturing",
                table: "work_orders");

            migrationBuilder.DropColumn(
                name: "LedgerEntry",
                schema: "erp_manufacturing",
                table: "work_orders");

            migrationBuilder.DropColumn(
                name: "LedgerReason",
                schema: "erp_manufacturing",
                table: "work_orders");

            migrationBuilder.DropColumn(
                name: "LedgerStatus",
                schema: "erp_manufacturing",
                table: "work_orders");

            migrationBuilder.DropColumn(
                name: "PlannedMaterials",
                schema: "erp_manufacturing",
                table: "work_orders");

            migrationBuilder.DropColumn(
                name: "ActualMinutes",
                schema: "erp_manufacturing",
                table: "work_order_operations");
        }
    }
}
