using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FactoryMms.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PhaseC2_ProductionOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "production_orders",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    order_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    recipe_id = table.Column<Guid>(type: "uuid", nullable: false),
                    recipe_version = table.Column<int>(type: "integer", nullable: false),
                    planned_output_quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    planned_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, defaultValue: "DRAFT"),
                    created_by_id = table.Column<Guid>(type: "uuid", nullable: false),
                    approved_by_id = table.Column<Guid>(type: "uuid", nullable: true),
                    started_by_id = table.Column<Guid>(type: "uuid", nullable: true),
                    remarks = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    approved_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    started_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    cancelled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    rejected_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    row_version = table.Column<int>(type: "integer", nullable: false, defaultValue: 0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("production_orders_pkey", x => x.id);
                    table.CheckConstraint("chk_po_diff_users", "approved_by_id IS NULL OR approved_by_id <> created_by_id");
                    table.CheckConstraint("chk_po_status", "status IN ('DRAFT', 'PENDING_APPROVAL', 'APPROVED', 'IN_PRODUCTION', 'COMPLETED', 'REJECTED', 'CANCELLED')");
                    table.ForeignKey(
                        name: "fk_po_approved_by",
                        column: x => x.approved_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_po_created_by",
                        column: x => x.created_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_po_recipe",
                        column: x => x.recipe_id,
                        principalTable: "recipes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_po_started_by",
                        column: x => x.started_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "production_order_status_history",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    production_order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    to_status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    changed_by_id = table.Column<Guid>(type: "uuid", nullable: true),
                    changed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    remarks = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("production_order_status_history_pkey", x => x.id);
                    table.ForeignKey(
                        name: "fk_posh_order",
                        column: x => x.production_order_id,
                        principalTable: "production_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_posh_user",
                        column: x => x.changed_by_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "production_order_batch_allocations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    production_order_id = table.Column<Guid>(type: "uuid", nullable: false),
                    recipe_line_id = table.Column<Guid>(type: "uuid", nullable: true),
                    material_id = table.Column<Guid>(type: "uuid", nullable: false),
                    batch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stock_id = table.Column<Guid>(type: "uuid", nullable: true),
                    location_id = table.Column<Guid>(type: "uuid", nullable: true),
                    quantity = table.Column<decimal>(type: "numeric(18,4)", precision: 18, scale: 4, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "ACTIVE"),
                    allocated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    released_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    release_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("production_order_batch_allocations_pkey", x => x.id);
                    table.ForeignKey(
                        name: "fk_poba_batch",
                        column: x => x.batch_id,
                        principalTable: "material_batches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_poba_location",
                        column: x => x.location_id,
                        principalTable: "storage_locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_poba_material",
                        column: x => x.material_id,
                        principalTable: "materials",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_poba_order",
                        column: x => x.production_order_id,
                        principalTable: "production_orders",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_poba_recipe_line",
                        column: x => x.recipe_line_id,
                        principalTable: "recipe_lines",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_poba_stock",
                        column: x => x.stock_id,
                        principalTable: "inventory_stock",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "idx_poba_batch_id",
                table: "production_order_batch_allocations",
                column: "batch_id");

            migrationBuilder.CreateIndex(
                name: "idx_poba_material_id",
                table: "production_order_batch_allocations",
                column: "material_id");

            migrationBuilder.CreateIndex(
                name: "idx_poba_order_id",
                table: "production_order_batch_allocations",
                column: "production_order_id");

            migrationBuilder.CreateIndex(
                name: "idx_poba_status",
                table: "production_order_batch_allocations",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "idx_poba_stock_id",
                table: "production_order_batch_allocations",
                column: "stock_id");

            migrationBuilder.CreateIndex(
                name: "IX_production_order_batch_allocations_location_id",
                table: "production_order_batch_allocations",
                column: "location_id");

            migrationBuilder.CreateIndex(
                name: "IX_production_order_batch_allocations_recipe_line_id",
                table: "production_order_batch_allocations",
                column: "recipe_line_id");

            migrationBuilder.CreateIndex(
                name: "idx_posh_order_id",
                table: "production_order_status_history",
                column: "production_order_id");

            migrationBuilder.CreateIndex(
                name: "IX_production_order_status_history_changed_by_id",
                table: "production_order_status_history",
                column: "changed_by_id");

            migrationBuilder.CreateIndex(
                name: "idx_production_orders_created_by",
                table: "production_orders",
                column: "created_by_id");

            migrationBuilder.CreateIndex(
                name: "idx_production_orders_recipe_id",
                table: "production_orders",
                column: "recipe_id");

            migrationBuilder.CreateIndex(
                name: "idx_production_orders_status",
                table: "production_orders",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_production_orders_approved_by_id",
                table: "production_orders",
                column: "approved_by_id");

            migrationBuilder.CreateIndex(
                name: "IX_production_orders_started_by_id",
                table: "production_orders",
                column: "started_by_id");

            migrationBuilder.CreateIndex(
                name: "production_orders_order_number_key",
                table: "production_orders",
                column: "order_number",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "production_order_batch_allocations");

            migrationBuilder.DropTable(
                name: "production_order_status_history");

            migrationBuilder.DropTable(
                name: "production_orders");
        }
    }
}
