-- ═══════════════════════════════════════════════════════════════════════
-- Phase C1: Recipe (BOM) & Production Role
-- Idempotent — safe to run multiple times.
-- ═══════════════════════════════════════════════════════════════════════

-- 1. Create recipes table
CREATE TABLE IF NOT EXISTS recipes (
    id                  UUID            PRIMARY KEY DEFAULT gen_random_uuid(),
    product_id          UUID            NOT NULL REFERENCES materials(id) ON DELETE RESTRICT,
    name                VARCHAR(200)    NOT NULL,
    description         VARCHAR(1000),
    output_quantity     NUMERIC(18,3)   NOT NULL CHECK (output_quantity > 0),
    output_unit_id      UUID            NOT NULL REFERENCES units(id) ON DELETE RESTRICT,
    expected_yield      NUMERIC(18,2)   NOT NULL DEFAULT 100.00 CHECK (expected_yield > 0),
    version             INT             NOT NULL DEFAULT 1 CHECK (version >= 1),
    status              VARCHAR(20)     NOT NULL DEFAULT 'DRAFT'
                            CHECK (status IN ('DRAFT', 'ACTIVE', 'RETIRED')),
    created_at          TIMESTAMPTZ     NOT NULL DEFAULT now(),
    updated_at          TIMESTAMPTZ     NOT NULL DEFAULT now()
);

-- Indexes for recipes
CREATE INDEX IF NOT EXISTS idx_recipes_product_id
    ON recipes (product_id);

CREATE INDEX IF NOT EXISTS idx_recipes_status
    ON recipes (status);

-- Physical DB enforcement: Only one ACTIVE version per product at any time
CREATE UNIQUE INDEX IF NOT EXISTS idx_recipes_single_active_per_product
    ON recipes (product_id)
    WHERE status = 'ACTIVE';

-- 2. Create recipe_lines table
CREATE TABLE IF NOT EXISTS recipe_lines (
    id                  UUID            PRIMARY KEY DEFAULT gen_random_uuid(),
    recipe_id           UUID            NOT NULL REFERENCES recipes(id) ON DELETE CASCADE,
    material_id         UUID            NOT NULL REFERENCES materials(id) ON DELETE RESTRICT,
    quantity            NUMERIC(18,3)   NOT NULL CHECK (quantity > 0),
    unit_id             UUID            NOT NULL REFERENCES units(id) ON DELETE RESTRICT,
    allowed_wastage_pct NUMERIC(5,2)    NOT NULL DEFAULT 0.00 CHECK (allowed_wastage_pct >= 0 AND allowed_wastage_pct <= 100),
    notes               VARCHAR(500)
);

-- Indexes for recipe_lines
CREATE INDEX IF NOT EXISTS idx_recipe_lines_recipe_id
    ON recipe_lines (recipe_id);

CREATE INDEX IF NOT EXISTS idx_recipe_lines_material_id
    ON recipe_lines (material_id);

-- 3. Startup migration for Permissions & Production Role
DO $$
DECLARE
    v_admin_role_id UUID;
    v_prod_role_id UUID;
    v_perm_recipe_manage_id UUID;
    v_perm_prod_create_id UUID;
    v_perm_prod_view_id UUID;
    v_perm_inv_view_id UUID;
BEGIN
    -- Insert new permissions idempotently
    INSERT INTO permissions (id, name, description, created_at)
    VALUES 
        (gen_random_uuid(), 'recipe.manage', 'Create, edit, activate, and retire product recipes (BOM)', now()),
        (gen_random_uuid(), 'production.create', 'Create and execute production orders', now()),
        (gen_random_uuid(), 'production.view', 'View production orders and recipe requirements', now())
    ON CONFLICT (name) DO NOTHING;

    -- Retrieve permission IDs
    SELECT id INTO v_perm_recipe_manage_id FROM permissions WHERE name = 'recipe.manage';
    SELECT id INTO v_perm_prod_create_id FROM permissions WHERE name = 'production.create';
    SELECT id INTO v_perm_prod_view_id FROM permissions WHERE name = 'production.view';
    SELECT id INTO v_perm_inv_view_id FROM permissions WHERE name = 'inventory.view_stock';

    -- Retrieve or create PRODUCTION role
    SELECT id INTO v_prod_role_id FROM roles WHERE name = 'PRODUCTION';
    IF v_prod_role_id IS NULL THEN
        v_prod_role_id := gen_random_uuid();
        INSERT INTO roles (id, name, description, created_at)
        VALUES (v_prod_role_id, 'PRODUCTION', 'Production floor operator and planner', now());
    END IF;

    -- Assign permissions to PRODUCTION role
    IF v_prod_role_id IS NOT NULL THEN
        IF v_perm_prod_create_id IS NOT NULL THEN
            INSERT INTO role_permissions (role_id, permission_id)
            VALUES (v_prod_role_id, v_perm_prod_create_id)
            ON CONFLICT DO NOTHING;
        END IF;

        IF v_perm_prod_view_id IS NOT NULL THEN
            INSERT INTO role_permissions (role_id, permission_id)
            VALUES (v_prod_role_id, v_perm_prod_view_id)
            ON CONFLICT DO NOTHING;
        END IF;

        IF v_perm_inv_view_id IS NOT NULL THEN
            INSERT INTO role_permissions (role_id, permission_id)
            VALUES (v_prod_role_id, v_perm_inv_view_id)
            ON CONFLICT DO NOTHING;
        END IF;
    END IF;

    -- Retrieve ADMIN role and assign recipe.manage
    SELECT id INTO v_admin_role_id FROM roles WHERE name = 'ADMIN';
    IF v_admin_role_id IS NOT NULL AND v_perm_recipe_manage_id IS NOT NULL THEN
        INSERT INTO role_permissions (role_id, permission_id)
        VALUES (v_admin_role_id, v_perm_recipe_manage_id)
        ON CONFLICT DO NOTHING;

        -- Segregation of Duties: ADMIN must NOT have production.create
        IF v_perm_prod_create_id IS NOT NULL THEN
            DELETE FROM role_permissions
            WHERE role_id = v_admin_role_id AND permission_id = v_perm_prod_create_id;
        END IF;
    END IF;
END;
$$;
