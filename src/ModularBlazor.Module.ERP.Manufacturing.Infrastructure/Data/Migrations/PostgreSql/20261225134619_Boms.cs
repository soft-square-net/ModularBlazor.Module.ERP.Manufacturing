using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ModularBlazor.Module.ERP.Manufacturing.Infrastructure.Data.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Boms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "boms",
                schema: "erp_manufacturing",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    ItemCode = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    BatchQuantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    SubmittedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    DecidedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    RejectedReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CopiedFrom = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    Version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_boms", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "item_costs",
                schema: "erp_manufacturing",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ItemCode = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    UnitCost = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    AsOf = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_item_costs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "bom_components",
                schema: "erp_manufacturing",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LineNumber = table.Column<int>(type: "integer", nullable: false),
                    ItemCode = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    ScrapPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    BomId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_bom_components", x => x.Id);
                    table.ForeignKey(
                        name: "FK_bom_components_boms_BomId",
                        column: x => x.BomId,
                        principalSchema: "erp_manufacturing",
                        principalTable: "boms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "bom_operations",
                schema: "erp_manufacturing",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LineNumber = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Minutes = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    RatePerHour = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    BomId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_bom_operations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_bom_operations_boms_BomId",
                        column: x => x.BomId,
                        principalSchema: "erp_manufacturing",
                        principalTable: "boms",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_bom_components_BomId",
                schema: "erp_manufacturing",
                table: "bom_components",
                column: "BomId");

            migrationBuilder.CreateIndex(
                name: "IX_bom_operations_BomId",
                schema: "erp_manufacturing",
                table: "bom_operations",
                column: "BomId");

            migrationBuilder.CreateIndex(
                name: "IX_boms_TenantId",
                schema: "erp_manufacturing",
                table: "boms",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_boms_TenantId_ItemCode_Name",
                schema: "erp_manufacturing",
                table: "boms",
                columns: new[] { "TenantId", "ItemCode", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_boms_TenantId_ItemCode_Status",
                schema: "erp_manufacturing",
                table: "boms",
                columns: new[] { "TenantId", "ItemCode", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_item_costs_TenantId",
                schema: "erp_manufacturing",
                table: "item_costs",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_item_costs_TenantId_CompanyCode_ItemCode",
                schema: "erp_manufacturing",
                table: "item_costs",
                columns: new[] { "TenantId", "CompanyCode", "ItemCode" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "bom_components",
                schema: "erp_manufacturing");

            migrationBuilder.DropTable(
                name: "bom_operations",
                schema: "erp_manufacturing");

            migrationBuilder.DropTable(
                name: "item_costs",
                schema: "erp_manufacturing");

            migrationBuilder.DropTable(
                name: "boms",
                schema: "erp_manufacturing");
        }
    }
}
