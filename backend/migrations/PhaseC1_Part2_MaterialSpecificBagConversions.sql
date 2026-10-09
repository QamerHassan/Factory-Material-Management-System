-- ============================================================================
-- Phase C1 Part 2: Material-Specific Packaging Unit Conversions
-- Purpose:
--   1. Remove the global BAG -> KG = 50 conversion (material_id IS NULL) so new
--      materials with unit BAG cannot inherit an unverified 50 kg bag weight.
--   2. Insert material-specific BAG -> KG conversions (Factor = 50.0) strictly
--      for the 4 confirmed commercial bulk commodities:
--        - RM-FLR-001 (Wheat Flour Maida)
--        - RM-FLR-002 (Whole Wheat Atta)
--        - RM-FLR-003 (Semolina Suji)
--        - RM-SUG-001 (Refined White Sugar)
-- ============================================================================

-- 1. Remove global BAG -> KG conversion
DELETE FROM unit_conversions
WHERE material_id IS NULL
  AND from_unit_id IN (SELECT id FROM units WHERE abbreviation = 'BAG')
  AND to_unit_id IN (SELECT id FROM units WHERE abbreviation = 'KG');

-- 2. Insert material-specific conversions for confirmed bulk materials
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
