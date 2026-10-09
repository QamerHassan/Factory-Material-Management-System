using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FactoryMms.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PhaseC1_Part2_MaterialSpecificBagConversions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Remove universal BAG -> KG conversion (material_id IS NULL)
            migrationBuilder.Sql(@"
                DELETE FROM unit_conversions
                WHERE material_id IS NULL
                  AND from_unit_id IN (SELECT id FROM units WHERE abbreviation = 'BAG')
                  AND to_unit_id IN (SELECT id FROM units WHERE abbreviation = 'KG');
            ");

            // 2. Insert material-specific BAG -> KG conversions (Factor = 50.0) strictly for confirmed 50 kg bulk commodities
            migrationBuilder.Sql(@"
                INSERT INTO unit_conversions (id, from_unit_id, to_unit_id, material_id, factor, created_at)
                SELECT
                    gen_random_uuid(),
                    u_bag.id,
                    u_kg.id,
                    m.id,
                    50.000,
                    NOW()
                FROM materials m
                CROSS JOIN (SELECT id FROM units WHERE abbreviation = 'BAG') u_bag
                CROSS JOIN (SELECT id FROM units WHERE abbreviation = 'KG') u_kg
                WHERE m.material_code IN ('RM-FLR-001', 'RM-FLR-002', 'RM-FLR-003', 'RM-SUG-001')
                  AND NOT EXISTS (
                      SELECT 1 FROM unit_conversions uc
                      WHERE uc.material_id = m.id
                        AND uc.from_unit_id = u_bag.id
                        AND uc.to_unit_id = u_kg.id
                  );
            ");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
                DELETE FROM unit_conversions
                WHERE material_id IN (
                    SELECT id FROM materials WHERE material_code IN ('RM-FLR-001', 'RM-FLR-002', 'RM-FLR-003', 'RM-SUG-001')
                )
                AND from_unit_id IN (SELECT id FROM units WHERE abbreviation = 'BAG')
                AND to_unit_id IN (SELECT id FROM units WHERE abbreviation = 'KG');
            ");
        }
    }
}
