using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.Manufacturing.Infrastructure.Data.Migrations.Oracle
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
                type: "DECIMAL(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "IssuedValue",
                table: "work_order_components",
                type: "DECIMAL(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CompletedAt",
                table: "erp_manufacturing_work_orders",
                type: "TIMESTAMP(7) WITH TIME ZONE",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompletedBy",
                table: "erp_manufacturing_work_orders",
                type: "NVARCHAR2(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LastRequest",
                table: "erp_manufacturing_work_orders",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "ReceivedQuantity",
                table: "erp_manufacturing_work_orders",
                type: "DECIMAL(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ReceivedValue",
                table: "erp_manufacturing_work_orders",
                type: "DECIMAL(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "work_order_moves",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    RequestNumber = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Kind = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    ItemCode = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    Lot = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    Quantity = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    Value = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    WorkOrderId = table.Column<int>(type: "NUMBER(10)", nullable: false)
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
                });

            migrationBuilder.CreateTable(
                name: "work_order_requests",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    Number = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Kind = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    Status = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    Quantity = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    Summary = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: false),
                    RequestedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    RequestedBy = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    AnsweredAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    DocumentNumber = table.Column<string>(type: "NVARCHAR2(40)", maxLength: 40, nullable: true),
                    Reason = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
                    Value = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    WorkOrderId = table.Column<int>(type: "NUMBER(10)", nullable: false)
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
                });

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
