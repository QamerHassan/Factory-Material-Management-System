# Database Management Strategy & Schema Evolution

This document outlines the database schema evolution strategy for Factory Material Management & Tracking System (Factory MMS).

## 1. Migration Approach: Additive SQL Migration Runner

Factory MMS employs a **Baseline + Additive SQL Migration Runner** approach:
- Initial state was established from `01_DATABASE_SCHEMA.sql` baseline.
- Schema evolutions, new tables, indexes, and data seeds that require specific PostgreSQL capabilities (e.g. `UPDATE ... RETURNING`, transactional sequence counters, custom composite indexes) are managed via idempotent `.sql` migration files in `backend/migrations/`.
- On application startup (`Program.cs`), `SqlMigrationRunner` runs all pending migration files from `backend/migrations/`.

### Migration Execution Rules
1. **Naming Convention:** Scripts are ordered chronologically by filename (e.g., `01_...`, `Phase3_...`, `Phase4_...`). `Array.Sort` guarantees execution in filename order.
2. **Idempotency:** Every script MUST be safe to re-run:
   - Use `CREATE TABLE IF NOT EXISTS`
   - Use `CREATE INDEX IF NOT EXISTS`
   - Use `DO $$ BEGIN ... EXCEPTION WHEN duplicate_column THEN ... END $$;` for additive columns
   - Use `ON CONFLICT DO NOTHING` or `ON CONFLICT (...) DO UPDATE` for reference seeds
3. **Execution Tracking:** Applied scripts are tracked in `public._sql_migrations` table (`name VARCHAR(255) PRIMARY KEY, applied_at TIMESTAMPTZ`). If a script has been executed, it is skipped on subsequent application boots.
4. **Safety & Stability:** Existing tables and data are NEVER dropped or recreated in production/development runs. All changes are strictly additive.

---

## 2. Optimistic Concurrency Control

Factory MMS uses optimistic concurrency control to prevent lost updates:
- Table `material_requests` has column `row_version INT NOT NULL DEFAULT 0`.
- Configured in EF Core as `IsConcurrencyToken()`.
- On every transition in `RequestWorkflowService`, `request.RowVersion++` is executed.
- If two concurrent requests attempt to transition or mutate the same record, EF Core detects the version mismatch and throws `DbUpdateConcurrencyException`.
- `GlobalExceptionMiddleware` catches `DbUpdateConcurrencyException` and maps it to HTTP `409 CONFLICT` with a clear user-facing message: `"The record was modified or transitioned by another transaction. Please reload and try again."`

---

## 3. History & Audit Tables

- `request_status_history`: Tracks all status transitions (`from_status`, `to_status`, `changed_by`, `comment`, `changed_at`).
- `audit_logs`: JSONB snapshot audit logging tracking before/after mutations, user id, action, entity name, entity id, and client IP.
- `inspections`: One inspection per material request (`result`, `remarks`, `checked_by`, `checked_at`).
- `number_sequences`: Atomic integer counter for zero-padded sequential request numbering (`REQ-IN-NNNNNN`, `REQ-OUT-NNNNNN`).

---

## 4. Inventory Ledger Immutability & Ordering

- `inventory_transactions`: Strictly append-only ledger of physical material movements.
- **Immutability Trigger:** Enforced at the PostgreSQL level via trigger `trg_inventory_transactions_immutable` (function `trg_fn_prevent_inventory_transaction_modifications()`). Any `UPDATE` or `DELETE` statement is rejected with an exception:
  `"inventory_transactions is an immutable append-only ledger. UPDATE and DELETE operations are not permitted. Corrections must be recorded as new ADJUSTMENT transactions."`
- **Deterministic Ordering:** Uses `seq BIGINT GENERATED ALWAYS AS IDENTITY` to provide strict, monotonic ordering across concurrent transactions.
- **Stock Balance Snapshot:** `inventory_stock` maintains a cached current balance per material, updated atomically in the same database transaction as new append-only ledger entries.

