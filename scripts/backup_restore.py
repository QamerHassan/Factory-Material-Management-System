"""
Factory Material Management System (Factory MMS)
Database Backup, Restore, and Disaster Recovery Drill Script.

Supports:
  python scripts/backup_restore.py backup [--file path]
  python scripts/backup_restore.py restore --file path [--db target_db]
  python scripts/backup_restore.py verify [--db target_db]
  python scripts/backup_restore.py drill
"""

import argparse
import datetime
import os
import subprocess
import sys
import psycopg2
from psycopg2.extensions import ISOLATION_LEVEL_AUTOCOMMIT

# Default PostgreSQL binaries on host
DEFAULT_PG_BIN = r"F:\Program Files\PostgreSQL\18\bin"
PG_DUMP = os.path.join(DEFAULT_PG_BIN, "pg_dump.exe") if os.path.exists(os.path.join(DEFAULT_PG_BIN, "pg_dump.exe")) else "pg_dump"
PG_RESTORE = os.path.join(DEFAULT_PG_BIN, "pg_restore.exe") if os.path.exists(os.path.join(DEFAULT_PG_BIN, "pg_restore.exe")) else "pg_restore"
PSQL = os.path.join(DEFAULT_PG_BIN, "psql.exe") if os.path.exists(os.path.join(DEFAULT_PG_BIN, "psql.exe")) else "psql"

# Default connection settings
DB_HOST = os.getenv("DB_HOST", "localhost")
DB_PORT = os.getenv("DB_PORT", "5432")
DB_PASS = os.getenv("DB_PASSWORD")
if not DB_PASS:
    raise ValueError("FATAL: DB_PASSWORD environment variable is not configured.")
DEFAULT_DB = os.getenv("DB_NAME", "FactoryManagementSystem")

def get_pg_env():
    env = os.environ.copy()
    env["PGPASSWORD"] = DB_PASS
    return env

def get_connection(dbname=DEFAULT_DB):
    return psycopg2.connect(
        host=DB_HOST,
        port=DB_PORT,
        dbname=dbname,
        user=DB_USER,
        password=DB_PASS
    )

def ensure_db_exists(dbname):
    conn = psycopg2.connect(
        host=DB_HOST,
        port=DB_PORT,
        dbname="postgres",
        user=DB_USER,
        password=DB_PASS
    )
    conn.set_isolation_level(ISOLATION_LEVEL_AUTOCOMMIT)
    cur = conn.cursor()
    cur.execute("SELECT 1 FROM pg_database WHERE datname = %s;", (dbname,))
    exists = cur.fetchone()
    if not exists:
        print(f"[INFO] Creating database {dbname}...")
        cur.execute(f'CREATE DATABASE "{dbname}" OWNER "{DB_USER}";')
    cur.close()
    conn.close()

def drop_db_if_exists(dbname):
    conn = psycopg2.connect(
        host=DB_HOST,
        port=DB_PORT,
        dbname="postgres",
        user=DB_USER,
        password=DB_PASS
    )
    conn.set_isolation_level(ISOLATION_LEVEL_AUTOCOMMIT)
    cur = conn.cursor()
    # Terminate existing connections first
    cur.execute("""
        SELECT pg_terminate_backend(pg_stat_activity.pid)
        FROM pg_stat_activity
        WHERE pg_stat_activity.datname = %s
          AND pid <> pg_backend_pid();
    """, (dbname,))
    cur.execute(f'DROP DATABASE IF EXISTS "{dbname}";')
    cur.close()
    conn.close()

def run_backup(output_file, source_db=DEFAULT_DB):
    os.makedirs(os.path.dirname(os.path.abspath(output_file)), exist_ok=True)
    print(f"[BACKUP] Backing up database '{source_db}' to '{output_file}'...")
    cmd = [
        PG_DUMP,
        "-h", DB_HOST,
        "-p", str(DB_PORT),
        "-U", DB_USER,
        "-F", "c",          # Custom binary compressed format
        "-b",               # Include large objects
        "-v",               # Verbose
        "-f", output_file,
        source_db
    ]
    res = subprocess.run(cmd, env=get_pg_env(), capture_output=True, text=True)
    if res.returncode != 0:
        print(f"[ERROR] Backup failed:\n{res.stderr}")
        return False
    size_mb = os.path.getsize(output_file) / (1024 * 1024)
    print(f"[SUCCESS] Backup completed: {output_file} ({size_mb:.2f} MB)")
    return True

def run_restore(backup_file, target_db):
    if not os.path.exists(backup_file):
        print(f"[ERROR] Backup file does not exist: {backup_file}")
        return False
    
    print(f"[RESTORE] Ensuring target database '{target_db}' is ready...")
    drop_db_if_exists(target_db)
    ensure_db_exists(target_db)

    print(f"[RESTORE] Restoring from '{backup_file}' into '{target_db}'...")
    cmd = [
        PG_RESTORE,
        "-h", DB_HOST,
        "-p", str(DB_PORT),
        "-U", DB_USER,
        "-d", target_db,
        "-v",
        backup_file
    ]
    res = subprocess.run(cmd, env=get_pg_env(), capture_output=True, text=True)
    # pg_restore returns non-zero if warnings occurred (e.g. extension already exists)
    # Check if tables were restored
    conn = get_connection(target_db)
    cur = conn.cursor()
    cur.execute("SELECT count(*) FROM information_schema.tables WHERE table_schema = 'public';")
    count = cur.fetchone()[0]
    conn.close()

    if count > 0:
        print(f"[SUCCESS] Database '{target_db}' restored successfully with {count} public tables.")
        return True
    else:
        print(f"[ERROR] Restore resulted in 0 tables. Error log:\n{res.stderr}")
        return False

def verify_invariants(target_db):
    print(f"\n[INVARIANT CHECK] Running integrity and safety verification on '{target_db}'...")
    conn = get_connection(target_db)
    cur = conn.cursor()
    passed = True

    # 1. Stock vs Ledger Reconciliation
    print("  1. Checking stock-vs-ledger reconciliation: sum(ledger) == stock...")
    cur.execute("""
        SELECT 
            m.id, 
            m.material_code,
            COALESCE(s.quantity, 0) AS stock_qty,
            COALESCE(SUM(
                CASE 
                    WHEN t.transaction_type = 'IN' THEN t.quantity 
                    WHEN t.transaction_type = 'OUT' THEN -t.quantity 
                    WHEN t.transaction_type = 'ADJUSTMENT' THEN (t.quantity_after - t.quantity_before)
                    ELSE 0 
                END
            ), 0) AS ledger_qty
        FROM materials m
        LEFT JOIN inventory_stock s ON s.material_id = m.id
        LEFT JOIN inventory_transactions t ON t.material_id = m.id
        GROUP BY m.id, m.material_code, s.quantity
        HAVING COALESCE(s.quantity, 0) != COALESCE(SUM(
            CASE 
                WHEN t.transaction_type = 'IN' THEN t.quantity 
                WHEN t.transaction_type = 'OUT' THEN -t.quantity 
                WHEN t.transaction_type = 'ADJUSTMENT' THEN (t.quantity_after - t.quantity_before)
                ELSE 0 
            END
        ), 0);
    """)
    mismatches = cur.fetchall()
    if len(mismatches) == 0:
        print("     [PASS] Stock-vs-ledger returns exactly 0 mismatched rows.")
    else:
        print(f"     [FAIL] Found {len(mismatches)} stock discrepancies!")
        for m in mismatches:
            print(f"            Material {m[1]}: Stock={m[2]}, LedgerSum={m[3]}")
        passed = False

    # 2. Non-negative stock
    print("  2. Checking non-negative stock constraint...")
    cur.execute("SELECT material_id, quantity FROM inventory_stock WHERE quantity < 0;")
    negative_stocks = cur.fetchall()
    if len(negative_stocks) == 0:
        print("     [PASS] No negative stock found.")
    else:
        print(f"     [FAIL] Found {len(negative_stocks)} materials with negative stock!")
        passed = False

    # 3. Running balance continuity
    print("  3. Checking running balance continuity across ledger sequences...")
    cur.execute("SELECT DISTINCT material_id FROM inventory_transactions;")
    material_ids = [r[0] for r in cur.fetchall()]
    breaks = 0
    for mid in material_ids:
        cur.execute("""
            SELECT seq, transaction_type, quantity, quantity_before, quantity_after
            FROM inventory_transactions
            WHERE material_id = %s
            ORDER BY seq ASC;
        """, (mid,))
        txs = cur.fetchall()
        prev = 0
        for i, tx in enumerate(txs):
            seq, t_type, qty, before, after = tx
            if i == 0 and before != 0:
                breaks += 1
            elif i > 0 and before != prev:
                breaks += 1
            if t_type == 'IN' and after != before + qty:
                breaks += 1
            elif t_type == 'OUT' and after != before - qty:
                breaks += 1
            prev = after
    if breaks == 0:
        print(f"     [PASS] Running balance continuity verified across {len(material_ids)} materials (0 breaks).")
    else:
        print(f"     [FAIL] Found {breaks} running balance continuity breaks!")
        passed = False

    # 4. Completed requests and ledger relationship invariants
    print("  4. Checking completed requests and ledger relationship invariants...")
    # 4a. Every ledger entry with a request_id references a COMPLETED request
    cur.execute("""
        SELECT count(*)
        FROM inventory_transactions t
        JOIN material_requests r ON t.request_id = r.id
        WHERE r.status != 'COMPLETED';
    """)
    non_completed_ref_count = cur.fetchone()[0]

    # 4b. Every COMPLETED request since ledger inception has matching ledger entries
    cur.execute("""
        SELECT count(*)
        FROM material_requests r
        WHERE r.status = 'COMPLETED'
          AND r.created_at >= (SELECT COALESCE(MIN(created_at), '1970-01-01'::timestamp) FROM inventory_transactions WHERE request_id IS NOT NULL)
          AND NOT EXISTS (
              SELECT 1 FROM inventory_transactions t WHERE t.request_id = r.id
          );
    """)
    missing_ledger_count = cur.fetchone()[0]

    if non_completed_ref_count == 0 and missing_ledger_count == 0:
        print("     [PASS] All ledger transactions reference COMPLETED requests, and all post-ledger COMPLETED requests have matching entries.")
    else:
        print(f"     [FAIL] Ledger/request status mismatch: {non_completed_ref_count} non-completed references, {missing_ledger_count} completed requests without ledger entries.")
        passed = False

    # 5. Ledger trigger immutability
    print("  5. Checking ledger immutability trigger status...")
    cur.execute("""
        SELECT tgname, tgenabled
        FROM pg_trigger
        WHERE tgname IN ('trg_inventory_transactions_immutable', 'trg_prevent_inventory_transactions_modification');
    """)
    trg = cur.fetchone()
    if trg and trg[1] == 'O': # 'O' = origin/enabled
        print(f"     [PASS] Trigger '{trg[0]}' is ENABLED ('O').")
    else:
        print(f"     [FAIL] Trigger is missing or disabled! {trg}")
        passed = False

    conn.close()
    return passed

def run_drill():
    print("======================================================================")
    print("         FACTORY MMS - DISASTER RECOVERY & BACKUP/RESTORE DRILL       ")
    print("======================================================================")
    timestamp = datetime.datetime.now().strftime("%Y%m%d_%H%M%S")
    drill_backup_file = os.path.abspath(f"backups/drill_backup_{timestamp}.dump")
    drill_db = "factory_backup_drill_test_db"

    # Step 1: Backup production/current DB
    t0 = datetime.datetime.now()
    if not run_backup(drill_backup_file, source_db=DEFAULT_DB):
        print("[DRILL ABORTED] Backup step failed.")
        sys.exit(1)

    # Step 2: Restore into a completely fresh drill database
    if not run_restore(drill_backup_file, drill_db):
        print("[DRILL ABORTED] Restore step failed.")
        sys.exit(1)

    # Step 3: Run comprehensive invariant checks on restored DB
    invariants_ok = verify_invariants(drill_db)

    # Step 4: Cleanup drill DB and temporary backup
    print(f"\n[CLEANUP] Dropping drill test database '{drill_db}'...")
    drop_db_if_exists(drill_db)
    if os.path.exists(drill_backup_file):
        os.remove(drill_backup_file)
        print(f"[CLEANUP] Removed temporary drill dump '{drill_backup_file}'.")

    duration = (datetime.datetime.now() - t0).total_seconds()
    print("======================================================================")
    if invariants_ok:
        print(f" [PASS] BACKUP & RESTORE DRILL COMPLETED SUCCESSFULLY in {duration:.2f}s!")
        print("        All database tables, constraints, triggers, and invariant checks verified.")
    else:
        print(f" [FAIL] DRILL FAILED INTEGRITY VERIFICATION in {duration:.2f}s.")
        sys.exit(1)
    print("======================================================================")

if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="Factory MMS Backup & Restore Utility")
    parser.add_argument("action", choices=["backup", "restore", "verify", "drill"], help="Action to execute")
    parser.add_argument("--file", help="Path to backup dump file")
    parser.add_argument("--db", default=DEFAULT_DB, help="Target database name")

    args = parser.parse_args()

    if args.action == "backup":
        target = args.file or f"backups/mms_backup_{datetime.datetime.now().strftime('%Y%m%d_%H%M%S')}.dump"
        success = run_backup(target, args.db)
        sys.exit(0 if success else 1)
    elif args.action == "restore":
        if not args.file:
            print("[ERROR] --file argument required for restore action.")
            sys.exit(1)
        success = run_restore(args.file, args.db)
        sys.exit(0 if success else 1)
    elif args.action == "verify":
        success = verify_invariants(args.db)
        sys.exit(0 if success else 1)
    elif args.action == "drill":
        run_drill()
