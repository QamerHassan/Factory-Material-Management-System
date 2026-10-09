using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FactoryMms.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PhaseB1_BatchPerLocation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_stock_material",
                table: "inventory_stock");

            migrationBuilder.DropForeignKey(
                name: "fk_batch_location",
                table: "material_batches");

            migrationBuilder.Sql("ALTER TABLE inventory_stock DROP CONSTRAINT IF EXISTS inventory_stock_material_id_key;");
            migrationBuilder.Sql("DROP INDEX IF EXISTS \"IX_material_batches_storage_location_id\";");
            migrationBuilder.Sql("DROP INDEX IF EXISTS \"inventory_stock_material_id_key\";");
            migrationBuilder.Sql("DROP INDEX IF EXISTS \"uq_inventory_stock_material_id\";");

            migrationBuilder.DropColumn(
                name: "quantity_in",
                table: "material_batches");

            migrationBuilder.DropColumn(
                name: "quantity_remaining",
                table: "material_batches");

            migrationBuilder.DropColumn(
                name: "storage_location_id",
                table: "material_batches");

            migrationBuilder.AddColumn<string>(
                name: "supplier_batch_ref",
                table: "material_batches",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            // Step 1: Add batch_id as nullable first
            migrationBuilder.AddColumn<Guid>(
                name: "batch_id",
                table: "inventory_transactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "location_id",
                table: "inventory_transactions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "batch_id",
                table: "inventory_stock",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "location_id",
                table: "inventory_stock",
                type: "uuid",
                nullable: true);

            // Step 2: Legacy data migration
            // Create one LEGACY-OPENING batch per material
            migrationBuilder.Sql(@"
                INSERT INTO material_batches (id, material_id, batch_no, status, created_at, updated_at)
                SELECT 
                    gen_random_uuid(),
                    m.id,
                    'LEGACY-' || m.material_code,
                    'LEGACY',
                    NOW(),
                    NOW()
                FROM materials m
                WHERE NOT EXISTS (
                    SELECT 1 FROM material_batches b WHERE b.material_id = m.id AND b.status = 'LEGACY'
                );
            ");

            // Update inventory_stock rows to point to the legacy batch
            migrationBuilder.Sql(@"
                UPDATE inventory_stock s
                SET batch_id = b.id
                FROM material_batches b
                WHERE s.material_id = b.material_id
                  AND b.status = 'LEGACY'
                  AND s.batch_id IS NULL;
            ");

            // Update inventory_transactions rows to point to the legacy batch
            // Temporarily disable the immutable ledger trigger for this one-time schema backfill
            migrationBuilder.Sql(@"
                ALTER TABLE inventory_transactions DISABLE TRIGGER ALL;

                UPDATE inventory_transactions t
                SET batch_id = b.id
                FROM material_batches b
                WHERE t.material_id = b.material_id
                  AND b.status = 'LEGACY'
                  AND t.batch_id IS NULL;

                DO $$
                DECLARE
                    r RECORD;
                    new_b_id uuid;
                BEGIN
                    FOR r IN SELECT DISTINCT material_id FROM inventory_stock WHERE batch_id IS NULL
                    LOOP
                        new_b_id := gen_random_uuid();
                        INSERT INTO material_batches (id, material_id, batch_no, status, created_at, updated_at)
                        VALUES (new_b_id, r.material_id, 'LEGACY-FALLBACK', 'LEGACY', NOW(), NOW());

                        UPDATE inventory_stock SET batch_id = new_b_id WHERE material_id = r.material_id AND batch_id IS NULL;
                        UPDATE inventory_transactions SET batch_id = new_b_id WHERE material_id = r.material_id AND batch_id IS NULL;
                    END LOOP;
                END $$;

                ALTER TABLE inventory_transactions ENABLE TRIGGER ALL;
            ");

            // Step 3: Now alter columns to NOT NULL
            migrationBuilder.AlterColumn<Guid>(
                name: "batch_id",
                table: "inventory_stock",
                type: "uuid",
                nullable: false);

            migrationBuilder.AlterColumn<Guid>(
                name: "batch_id",
                table: "inventory_transactions",
                type: "uuid",
                nullable: false);

            // Step 4: Create indexes and foreign keys
            migrationBuilder.CreateIndex(
                name: "IX_inventory_transactions_batch_id",
                table: "inventory_transactions",
                column: "batch_id");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_transactions_location_id",
                table: "inventory_transactions",
                column: "location_id");

            migrationBuilder.CreateIndex(
                name: "idx_stock_batch",
                table: "inventory_stock",
                column: "batch_id");

            migrationBuilder.CreateIndex(
                name: "idx_stock_material",
                table: "inventory_stock",
                column: "material_id");

            migrationBuilder.CreateIndex(
                name: "IX_inventory_stock_location_id",
                table: "inventory_stock",
                column: "location_id");

            migrationBuilder.CreateIndex(
                name: "uq_stock_mat_batch_loc",
                table: "inventory_stock",
                columns: new[] { "material_id", "batch_id", "location_id" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_stock_batch",
                table: "inventory_stock",
                column: "batch_id",
                principalTable: "material_batches",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_stock_location",
                table: "inventory_stock",
                column: "location_id",
                principalTable: "storage_locations",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "fk_stock_material",
                table: "inventory_stock",
                column: "material_id",
                principalTable: "materials",
                principalColumn: "id");

            migrationBuilder.AddForeignKey(
                name: "fk_trans_batch",
                table: "inventory_transactions",
                column: "batch_id",
                principalTable: "material_batches",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "fk_trans_location",
                table: "inventory_transactions",
                column: "location_id",
                principalTable: "storage_locations",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_stock_batch",
                table: "inventory_stock");

            migrationBuilder.DropForeignKey(
                name: "fk_stock_location",
                table: "inventory_stock");

            migrationBuilder.DropForeignKey(
                name: "fk_stock_material",
                table: "inventory_stock");

            migrationBuilder.DropForeignKey(
                name: "fk_trans_batch",
                table: "inventory_transactions");

            migrationBuilder.DropForeignKey(
                name: "fk_trans_location",
                table: "inventory_transactions");

            migrationBuilder.DropIndex(
                name: "IX_inventory_transactions_batch_id",
                table: "inventory_transactions");

            migrationBuilder.DropIndex(
                name: "IX_inventory_transactions_location_id",
                table: "inventory_transactions");

            migrationBuilder.DropIndex(
                name: "idx_stock_batch",
                table: "inventory_stock");

            migrationBuilder.DropIndex(
                name: "idx_stock_material",
                table: "inventory_stock");

            migrationBuilder.DropIndex(
                name: "IX_inventory_stock_location_id",
                table: "inventory_stock");

            migrationBuilder.DropIndex(
                name: "uq_stock_mat_batch_loc",
                table: "inventory_stock");

            migrationBuilder.DropColumn(
                name: "supplier_batch_ref",
                table: "material_batches");

            migrationBuilder.DropColumn(
                name: "batch_id",
                table: "inventory_transactions");

            migrationBuilder.DropColumn(
                name: "location_id",
                table: "inventory_transactions");

            migrationBuilder.DropColumn(
                name: "batch_id",
                table: "inventory_stock");

            migrationBuilder.DropColumn(
                name: "location_id",
                table: "inventory_stock");

            migrationBuilder.AddColumn<decimal>(
                name: "quantity_in",
                table: "material_batches",
                type: "numeric(18,3)",
                precision: 18,
                scale: 3,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "quantity_remaining",
                table: "material_batches",
                type: "numeric(18,3)",
                precision: 18,
                scale: 3,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<Guid>(
                name: "storage_location_id",
                table: "material_batches",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_material_batches_storage_location_id",
                table: "material_batches",
                column: "storage_location_id");

            migrationBuilder.CreateIndex(
                name: "inventory_stock_material_id_key",
                table: "inventory_stock",
                column: "material_id",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_stock_material",
                table: "inventory_stock",
                column: "material_id",
                principalTable: "materials",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "fk_batch_location",
                table: "material_batches",
                column: "storage_location_id",
                principalTable: "storage_locations",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }
    }
}
