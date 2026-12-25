using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace ModularBlazor.Module.ERP.Manufacturing.Infrastructure.Data.Migrations.MySql
{
    /// <inheritdoc />
    public partial class Production : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "IssuedQuantity",
                table: "work_order_components",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "IssuedValue",
                table: "work_order_components",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTime>(
                name: "CompletedAt",
                table: "erp_manufacturing_work_orders",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompletedBy",
                table: "erp_manufacturing_work_orders",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LastRequest",
                table: "erp_manufacturing_work_orders",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "ReceivedQuantity",
                table: "erp_manufacturing_work_orders",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ReceivedValue",
                table: "erp_manufacturing_work_orders",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "work_order_moves",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    RequestNumber = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false),
                    ItemCode = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    Lot = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Value = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    WorkOrderId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_order_moves", x => x.Id);
                    table.ForeignKey(
                        name: "FK_work_order_moves_erp_manufacturing_work_orders_WorkOrderId",
                        column: x => x.WorkOrderId,
                        principalTable: "erp_manufacturing_work_orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "work_order_requests",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    Number = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false),
                    Status = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Summary = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false),
                    RequestedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    RequestedBy = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    AnsweredAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    DocumentNumber = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: true),
                    Reason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    Value = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    WorkOrderId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_order_requests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_work_order_requests_erp_manufacturing_work_orders_WorkOrderId",
                        column: x => x.WorkOrderId,
                        principalTable: "erp_manufacturing_work_orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_work_order_moves_ItemCode_Lot",
                table: "work_order_moves",
                columns: new[] { "ItemCode", "Lot" });

            migrationBuilder.CreateIndex(
                name: "IX_work_order_moves_WorkOrderId",
                table: "work_order_moves",
                column: "WorkOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_work_order_requests_WorkOrderId",
                table: "work_order_requests",
                column: "WorkOrderId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "work_order_moves");

            migrationBuilder.DropTable(
                name: "work_order_requests");

            migrationBuilder.DropColumn(
                name: "IssuedQuantity",
                table: "work_order_components");

            migrationBuilder.DropColumn(
                name: "IssuedValue",
                table: "work_order_components");

            migrationBuilder.DropColumn(
                name: "CompletedAt",
                table: "erp_manufacturing_work_orders");

            migrationBuilder.DropColumn(
                name: "CompletedBy",
                table: "erp_manufacturing_work_orders");

            migrationBuilder.DropColumn(
                name: "LastRequest",
                table: "erp_manufacturing_work_orders");

            migrationBuilder.DropColumn(
                name: "ReceivedQuantity",
                table: "erp_manufacturing_work_orders");

            migrationBuilder.DropColumn(
                name: "ReceivedValue",
                table: "erp_manufacturing_work_orders");
        }
    }
}
