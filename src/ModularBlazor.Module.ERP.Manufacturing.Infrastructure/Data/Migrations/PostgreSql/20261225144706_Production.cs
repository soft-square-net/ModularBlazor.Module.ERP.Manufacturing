using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ModularBlazor.Module.ERP.Manufacturing.Infrastructure.Data.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Production : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CompletedAt",
                schema: "erp_manufacturing",
                table: "work_orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CompletedBy",
                schema: "erp_manufacturing",
                table: "work_orders",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "LastRequest",
                schema: "erp_manufacturing",
                table: "work_orders",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "ReceivedQuantity",
                schema: "erp_manufacturing",
                table: "work_orders",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ReceivedValue",
                schema: "erp_manufacturing",
                table: "work_orders",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "IssuedQuantity",
                schema: "erp_manufacturing",
                table: "work_order_components",
                type: "numeric(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "IssuedValue",
                schema: "erp_manufacturing",
                table: "work_order_components",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "work_order_moves",
                schema: "erp_manufacturing",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RequestNumber = table.Column<int>(type: "integer", nullable: false),
                    Kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    ItemCode = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Lot = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Value = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    WorkOrderId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_order_moves", x => x.Id);
                    table.ForeignKey(
                        name: "FK_work_order_moves_work_orders_WorkOrderId",
                        column: x => x.WorkOrderId,
                        principalSchema: "erp_manufacturing",
                        principalTable: "work_orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "work_order_requests",
                schema: "erp_manufacturing",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Number = table.Column<int>(type: "integer", nullable: false),
                    Kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Status = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    RequestedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    RequestedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    AnsweredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DocumentNumber = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Value = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    WorkOrderId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_work_order_requests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_work_order_requests_work_orders_WorkOrderId",
                        column: x => x.WorkOrderId,
                        principalSchema: "erp_manufacturing",
                        principalTable: "work_orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_work_order_moves_ItemCode_Lot",
                schema: "erp_manufacturing",
                table: "work_order_moves",
                columns: new[] { "ItemCode", "Lot" });

            migrationBuilder.CreateIndex(
                name: "IX_work_order_moves_WorkOrderId",
                schema: "erp_manufacturing",
                table: "work_order_moves",
                column: "WorkOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_work_order_requests_WorkOrderId",
                schema: "erp_manufacturing",
                table: "work_order_requests",
                column: "WorkOrderId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "work_order_moves",
                schema: "erp_manufacturing");

            migrationBuilder.DropTable(
                name: "work_order_requests",
                schema: "erp_manufacturing");

            migrationBuilder.DropColumn(
                name: "CompletedAt",
                schema: "erp_manufacturing",
                table: "work_orders");

            migrationBuilder.DropColumn(
                name: "CompletedBy",
                schema: "erp_manufacturing",
                table: "work_orders");

            migrationBuilder.DropColumn(
                name: "LastRequest",
                schema: "erp_manufacturing",
                table: "work_orders");

            migrationBuilder.DropColumn(
                name: "ReceivedQuantity",
                schema: "erp_manufacturing",
                table: "work_orders");

            migrationBuilder.DropColumn(
                name: "ReceivedValue",
                schema: "erp_manufacturing",
                table: "work_orders");

            migrationBuilder.DropColumn(
                name: "IssuedQuantity",
                schema: "erp_manufacturing",
                table: "work_order_components");

            migrationBuilder.DropColumn(
                name: "IssuedValue",
                schema: "erp_manufacturing",
                table: "work_order_components");
        }
    }
}
