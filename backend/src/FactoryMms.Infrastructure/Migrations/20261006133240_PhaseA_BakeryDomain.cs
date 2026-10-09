using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FactoryMms.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PhaseA_BakeryDomain : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ── All DDL is idempotent: IF NOT EXISTS guards throughout ─────────────
            migrationBuilder.Sql(@"
                -- Pre-existing columns (from earlier manual patches)
                ALTER TABLE users             ADD COLUMN IF NOT EXISTS must_change_password boolean NOT NULL DEFAULT FALSE;
                ALTER TABLE units             ADD COLUMN IF NOT EXISTS unit_type varchar(20) NOT NULL DEFAULT 'COUNTED';
                ALTER TABLE qr_codes          ADD COLUMN IF NOT EXISTS token_nonce varchar(16);
                ALTER TABLE materials         ADD COLUMN IF NOT EXISTS gate_variance_tolerance_pct numeric(5,2);
                ALTER TABLE material_requests ADD COLUMN IF NOT EXISTS expires_at timestamptz;
                ALTER TABLE material_requests ADD COLUMN IF NOT EXISTS gate_variance_remarks text;
            ");

            // Widen qr_value if needed (no-op if already >= 512)
            migrationBuilder.Sql(@"
                DO $$
                BEGIN
                  IF EXISTS (
                    SELECT 1 FROM information_schema.columns
                    WHERE table_name='qr_codes' AND column_name='qr_value'
                      AND character_maximum_length IS NOT NULL AND character_maximum_length < 512
                  ) THEN
                    ALTER TABLE qr_codes ALTER COLUMN qr_value TYPE varchar(512);
                  END IF;
                END $$;
            ");

            // ── Phase A: new columns on materials ────────────────────────────────────
            migrationBuilder.Sql(@"
                ALTER TABLE materials ADD COLUMN IF NOT EXISTS is_perishable  boolean NOT NULL DEFAULT FALSE;
                ALTER TABLE materials ADD COLUMN IF NOT EXISTS material_type  varchar(20) NOT NULL DEFAULT 'RAW_MATERIAL';
                ALTER TABLE materials ADD COLUMN IF NOT EXISTS shelf_life_days integer;
                ALTER TABLE materials ADD COLUMN IF NOT EXISTS storage_type   varchar(10) NOT NULL DEFAULT 'DRY';
            ");

            // ── stock_adjustment_requests (may already exist from prior patch) ────────
            migrationBuilder.Sql(@"
                CREATE TABLE IF NOT EXISTS stock_adjustment_requests (
                    id               uuid        NOT NULL DEFAULT gen_random_uuid(),
                    material_id      uuid        NOT NULL,
                    adjustment_type  varchar(10) NOT NULL,
                    quantity         numeric(18,3) NOT NULL,
                    reason           varchar(1000) NOT NULL,
                    status           varchar(20) NOT NULL DEFAULT 'PENDING',
                    created_by       uuid        NOT NULL,
                    created_at       timestamptz NOT NULL DEFAULT now(),
                    decided_by       uuid,
                    decided_at       timestamptz,
                    decision_remarks varchar(1000),
                    CONSTRAINT stock_adjustment_requests_pkey PRIMARY KEY (id),
                    CONSTRAINT fk_stock_adj_material   FOREIGN KEY (material_id)  REFERENCES materials(id),
                    CONSTRAINT fk_stock_adj_created_by FOREIGN KEY (created_by)   REFERENCES users(id),
                    CONSTRAINT fk_stock_adj_decided_by FOREIGN KEY (decided_by)   REFERENCES users(id)
                );
                CREATE INDEX IF NOT EXISTS idx_stock_adjustment_requests_material ON stock_adjustment_requests(material_id);
                CREATE INDEX IF NOT EXISTS idx_stock_adjustment_requests_status   ON stock_adjustment_requests(status);
                CREATE INDEX IF NOT EXISTS IX_stock_adjustment_requests_created_by ON stock_adjustment_requests(created_by);
                CREATE INDEX IF NOT EXISTS IX_stock_adjustment_requests_decided_by ON stock_adjustment_requests(decided_by);
            ");

            // ── Phase A NEW tables ────────────────────────────────────────────────────
            migrationBuilder.Sql(@"
                CREATE TABLE IF NOT EXISTS storage_locations (
                    id           uuid         NOT NULL DEFAULT gen_random_uuid(),
                    code         varchar(50)  NOT NULL,
                    name         varchar(200) NOT NULL,
                    description  varchar(500),
                    storage_type varchar(10)  NOT NULL DEFAULT 'DRY',
                    capacity_kg  numeric(10,2),
                    is_active    boolean      NOT NULL DEFAULT TRUE,
                    created_at   timestamptz  NOT NULL DEFAULT now(),
                    updated_at   timestamptz  NOT NULL DEFAULT now(),
                    CONSTRAINT storage_locations_pkey PRIMARY KEY (id)
                );
                CREATE UNIQUE INDEX IF NOT EXISTS storage_locations_code_key ON storage_locations(code);
            ");

            migrationBuilder.Sql(@"
                CREATE TABLE IF NOT EXISTS material_batches (
                    id                  uuid         NOT NULL DEFAULT gen_random_uuid(),
                    material_id         uuid         NOT NULL,
                    batch_no            varchar(100) NOT NULL,
                    manufactured_date   timestamptz,
                    expiry_date         timestamptz,
                    quantity_in         numeric(18,3) NOT NULL,
                    quantity_remaining  numeric(18,3) NOT NULL,
                    status              varchar(20)  NOT NULL DEFAULT 'AVAILABLE',
                    storage_location_id uuid,
                    source_request_id   uuid,
                    created_at          timestamptz  NOT NULL DEFAULT now(),
                    updated_at          timestamptz  NOT NULL DEFAULT now(),
                    CONSTRAINT material_batches_pkey PRIMARY KEY (id),
                    CONSTRAINT fk_batch_material FOREIGN KEY (material_id)         REFERENCES materials(id),
                    CONSTRAINT fk_batch_location FOREIGN KEY (storage_location_id) REFERENCES storage_locations(id) ON DELETE SET NULL,
                    CONSTRAINT fk_batch_request  FOREIGN KEY (source_request_id)   REFERENCES material_requests(id) ON DELETE SET NULL
                );
                CREATE INDEX        IF NOT EXISTS idx_batches_expiry            ON material_batches(expiry_date);
                CREATE INDEX        IF NOT EXISTS idx_batches_material           ON material_batches(material_id);
                CREATE INDEX        IF NOT EXISTS IX_material_batches_source_request_id  ON material_batches(source_request_id);
                CREATE INDEX        IF NOT EXISTS IX_material_batches_storage_location_id ON material_batches(storage_location_id);
                CREATE UNIQUE INDEX IF NOT EXISTS uq_batch_material_no           ON material_batches(material_id, batch_no);
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "material_batches");

            migrationBuilder.DropTable(
                name: "stock_adjustment_requests");

            migrationBuilder.DropTable(
                name: "storage_locations");

            migrationBuilder.DropColumn(
                name: "must_change_password",
                table: "users");

            migrationBuilder.DropColumn(
                name: "unit_type",
                table: "units");

            migrationBuilder.DropColumn(
                name: "token_nonce",
                table: "qr_codes");

            migrationBuilder.DropColumn(
                name: "gate_variance_tolerance_pct",
                table: "materials");

            migrationBuilder.DropColumn(
                name: "is_perishable",
                table: "materials");

            migrationBuilder.DropColumn(
                name: "material_type",
                table: "materials");

            migrationBuilder.DropColumn(
                name: "shelf_life_days",
                table: "materials");

            migrationBuilder.DropColumn(
                name: "storage_type",
                table: "materials");

            migrationBuilder.DropColumn(
                name: "expires_at",
                table: "material_requests");

            migrationBuilder.DropColumn(
                name: "gate_variance_remarks",
                table: "material_requests");

            migrationBuilder.AlterColumn<string>(
                name: "qr_value",
                table: "qr_codes",
                type: "character varying(150)",
                maxLength: 150,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(512)",
                oldMaxLength: 512);
        }
    }
}
