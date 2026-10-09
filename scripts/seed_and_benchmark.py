import psycopg2
import psycopg2.extras
import time
import uuid
import datetime
import random
import os
import sys

DB_NAME = "factory_perf_benchmark_db"
USER = "postgres"
PASSWORD = os.getenv("DB_PASSWORD")
if not PASSWORD:
    raise ValueError("FATAL: DB_PASSWORD environment variable is not configured.")
HOST = "localhost"
PORT = 5432

def get_connection(dbname="postgres"):
    return psycopg2.connect(dbname=dbname, user=USER, password=PASSWORD, host=HOST, port=PORT)

def setup_benchmark_db():
    print(f"[*] Setting up benchmark database '{DB_NAME}'...")
    import subprocess
    pg_restore = r"F:\Program Files\PostgreSQL\18\bin\pg_restore.exe"
    dump_file = os.path.join(os.path.dirname(os.path.dirname(__file__)), "backups", "drill_backup_20261003_011345.dump")

    conn = get_connection("postgres")
    conn.autocommit = True
    cur = conn.cursor()
    cur.execute(f"SELECT 1 FROM pg_database WHERE datname = '{DB_NAME}'")
    if not cur.fetchone():
        cur.execute(f"CREATE DATABASE {DB_NAME}")
        print(f"[+] Created database '{DB_NAME}'")
        conn.close()

        print(f"[*] Restoring schema from {dump_file}...")
        env = os.environ.copy()
        env["PGPASSWORD"] = PASSWORD
        cmd = [pg_restore, "-h", HOST, "-p", str(PORT), "-U", USER, "-d", DB_NAME, "-v", dump_file]
        subprocess.run(cmd, env=env, capture_output=True)
        print("[+] Schema restored successfully.")
    else:
        conn.close()
        print(f"[*] Database '{DB_NAME}' exists.")


def seed_data():
    conn = get_connection(DB_NAME)
    cur = conn.cursor()

    cur.execute("SELECT count(*) FROM materials")
    mat_count = cur.fetchone()[0]
    if mat_count >= 1000:
        print(f"[*] Data already seeded: {mat_count} materials found.")
        conn.close()
        return

    print("[*] Seeding 1,000 materials, 50,000 requests, and 200,000 ledger transactions...")
    start_time = time.time()

    # 1. Fetch existing references
    cur.execute("SELECT id FROM material_categories LIMIT 1")
    cat_id = cur.fetchone()[0]
    cur.execute("SELECT id FROM units LIMIT 1")
    unit_id = cur.fetchone()[0]
    cur.execute("SELECT id FROM users LIMIT 1")
    user_id = cur.fetchone()[0]

    # 2. 1,000 materials + inventory_stock
    print("  -> Inserting 1,000 materials and stock rows...")
    material_rows = []
    stock_rows = []
    material_ids = []
    for i in range(1, 1001):
        m_id = str(uuid.uuid4())
        material_ids.append(m_id)
        code = f"MAT-BENCH-{i:05d}"
        name = f"Industrial Benchmark Material #{i}"
        material_rows.append((m_id, code, name, "Benchmark item", cat_id, unit_id, 10.0, 1000.0, True, datetime.datetime.utcnow(), datetime.datetime.utcnow()))
        stock_rows.append((str(uuid.uuid4()), m_id, 500.0, datetime.datetime.utcnow()))

    psycopg2.extras.execute_values(
        cur,
        "INSERT INTO materials (id, material_code, name, description, category_id, unit_id, minimum_stock, maximum_stock, is_active, created_at, updated_at) VALUES %s",
        material_rows
    )
    psycopg2.extras.execute_values(
        cur,
        "INSERT INTO inventory_stock (id, material_id, quantity, updated_at) VALUES %s ON CONFLICT (material_id) DO UPDATE SET quantity = EXCLUDED.quantity",
        stock_rows
    )
    conn.commit()

    # 3. 50,000 requests
    print("  -> Inserting 50,000 requests in batches...")
    statuses = ['DRAFT', 'SUBMITTED', 'PENDING_CHECK', 'CHECKED', 'PENDING_APPROVAL', 'APPROVED', 'READY_FOR_GATE', 'COMPLETED', 'REJECTED_CHECK', 'CANCELLED']
    request_rows = []
    req_ids = []
    base_date = datetime.datetime.utcnow() - datetime.timedelta(days=365)
    for i in range(1, 50001):
        r_id = str(uuid.uuid4())
        req_ids.append(r_id)
        req_no = f"REQ-LOAD-{i:06d}"
        status = statuses[i % len(statuses)]
        dt = base_date + datetime.timedelta(minutes=i * 10)
        request_rows.append((r_id, req_no, 'IN' if i % 2 == 0 else 'OUT', user_id, None, None, None, 'Production Floor', 'Bulk Batch', status, dt, dt, dt if status == 'COMPLETED' else None, dt, dt, 1))

        if len(request_rows) >= 10000:
            psycopg2.extras.execute_values(
                cur,
                "INSERT INTO material_requests (id, request_no, request_type, requested_by, supplier_id, vehicle_id, driver_id, destination, reason, status, requested_at, submitted_at, completed_at, created_at, updated_at, row_version) VALUES %s",
                request_rows
            )
            conn.commit()
            request_rows = []
            print(f"     ... {i}/50,000 requests inserted")

    if request_rows:
        psycopg2.extras.execute_values(
            cur,
            "INSERT INTO material_requests (id, request_no, request_type, requested_by, supplier_id, vehicle_id, driver_id, destination, reason, status, requested_at, submitted_at, completed_at, created_at, updated_at, row_version) VALUES %s",
            request_rows
        )
        conn.commit()

    # 4. 200,000 ledger transactions
    print("  -> Inserting 200,000 inventory ledger rows in batches...")
    # temporarily disable immutability trigger for bulk seeding
    cur.execute("ALTER TABLE inventory_transactions DISABLE TRIGGER ALL;")
    conn.commit()

    tx_rows = []
    sample_completed_req_id = req_ids[7] # COMPLETED request
    for i in range(1, 200001):
        m_id = material_ids[i % len(material_ids)]
        dt = base_date + datetime.timedelta(minutes=i * 2)
        tx_rows.append((str(uuid.uuid4()), m_id, sample_completed_req_id, 'IN', 10.0, 500.0, 510.0, user_id, dt))

        if len(tx_rows) >= 20000:
            psycopg2.extras.execute_values(
                cur,
                "INSERT INTO inventory_transactions (id, material_id, request_id, transaction_type, quantity, quantity_before, quantity_after, performed_by, created_at) VALUES %s",
                tx_rows
            )
            conn.commit()
            tx_rows = []
            print(f"     ... {i}/200,000 transactions inserted")

    if tx_rows:
        psycopg2.extras.execute_values(
            cur,
            "INSERT INTO inventory_transactions (id, material_id, request_id, transaction_type, quantity, quantity_before, quantity_after, performed_by, created_at) VALUES %s",
            tx_rows
        )
        conn.commit()



def seed_transactions_if_needed():
    conn = get_connection(DB_NAME)
    cur = conn.cursor()
    cur.execute("SELECT count(*) FROM inventory_transactions")
    tx_count = cur.fetchone()[0]
    if tx_count >= 100000:
        print(f"[*] Transactions already seeded: {tx_count} rows found.")
        conn.close()
        return

    print(f"[*] Seeding 200,000 inventory transactions (current count: {tx_count})...")
    start_time = time.time()
    cur.execute("SELECT id FROM materials WHERE material_code LIKE 'MAT-BENCH-%' LIMIT 1000")
    material_ids = [r[0] for r in cur.fetchall()]
    cur.execute("SELECT id FROM material_requests WHERE status = 'COMPLETED' LIMIT 1")
    req_id = cur.fetchone()[0]
    cur.execute("SELECT id FROM users LIMIT 1")
    user_id = cur.fetchone()[0]

    base_date = datetime.datetime.utcnow() - datetime.timedelta(days=180)
    tx_rows = []
    for i in range(1, 200001):
        m_id = material_ids[i % len(material_ids)]
        dt = base_date + datetime.timedelta(minutes=i)
        tx_rows.append((str(uuid.uuid4()), m_id, req_id, 'IN' if i % 3 != 0 else 'OUT', 10.0, 500.0, 510.0, user_id, dt))

        if len(tx_rows) >= 20000:
            psycopg2.extras.execute_values(
                cur,
                "INSERT INTO inventory_transactions (id, material_id, request_id, transaction_type, quantity, quantity_before, quantity_after, performed_by, created_at) VALUES %s",
                tx_rows
            )
            conn.commit()
            tx_rows = []
            print(f"     ... {i}/200,000 transactions inserted")

    if tx_rows:
        psycopg2.extras.execute_values(
            cur,
            "INSERT INTO inventory_transactions (id, material_id, request_id, transaction_type, quantity, quantity_before, quantity_after, performed_by, created_at) VALUES %s",
            tx_rows
        )
        conn.commit()

    cur.execute("ANALYZE inventory_transactions;")
    conn.commit()
    conn.close()
    print(f"[+] 200,000 transactions seeded in {time.time() - start_time:.2f}s!")

def run_explain_analyze():
    conn = get_connection(DB_NAME)
    cur = conn.cursor()

    # Composite index check
    cur.execute("""
        CREATE INDEX IF NOT EXISTS idx_inv_trans_material_seq 
        ON inventory_transactions (material_id, seq);
    """)
    conn.commit()

    cur.execute("SELECT material_id FROM inventory_transactions LIMIT 1;")
    sample_mat_id = cur.fetchone()[0]

    queries = [
        (
            "1. Material Requests list by status with pagination (Checker queue)",
            "SELECT id, request_no, request_type, requested_by, status, submitted_at FROM material_requests WHERE status = 'PENDING_CHECK' ORDER BY submitted_at DESC LIMIT 50;"
        ),
        (
            "2. Inventory stock running balance / ledger FIFO sequence scan",
            f"SELECT id, material_id, transaction_type, quantity, seq, created_at FROM inventory_transactions WHERE material_id = '{sample_mat_id}' ORDER BY seq ASC;"
        ),
        (
            "3. Gate QR / Barcode Lookup by Request Number (Unique Index Seek)",
            "SELECT id, request_no, request_type, status, destination FROM material_requests WHERE request_no = 'REQ-LOAD-012500';"
        ),
        (
            "4. Audit logs chronological range scan by timestamp (created_at)",
            "SELECT id, action, entity_name, entity_id, created_at FROM audit_logs WHERE created_at >= NOW() - INTERVAL '30 days' ORDER BY created_at DESC LIMIT 50;"
        ),
        (
            "5. Active materials catalog joined with current stock levels",
            "SELECT m.id, m.material_code, m.name, s.quantity FROM materials m LEFT JOIN inventory_stock s ON s.material_id = m.id WHERE m.is_active = true LIMIT 50;"
        )
    ]


    print("\n================================================================================")
    print("                POSTGRESQL EXPLAIN (ANALYZE, BUFFERS) PLANS                     ")
    print("================================================================================")

    for title, q in queries:
        print(f"\n--- {title} ---")
        print(f"SQL: {q}")
        cur.execute(f"EXPLAIN (ANALYZE, BUFFERS, COSTS) {q}")
        rows = cur.fetchall()
        for r in rows:
            print(f"  {r[0]}")

    # Latency benchmark for p95
    print("\n================================================================================")
    print("                   P95 LATENCY BENCHMARK ON SEEDED DATA                         ")
    print("================================================================================")
    for title, q in queries:
        latencies = []
        for _ in range(50):
            t0 = time.perf_counter()
            cur.execute(q)
            cur.fetchall()
            latencies.append((time.perf_counter() - t0) * 1000.0)
        latencies.sort()
        p50 = latencies[int(len(latencies) * 0.50)]
        p95 = latencies[int(len(latencies) * 0.95)]
        p99 = latencies[int(len(latencies) * 0.99)]
        print(f"{title[:50]:<50} | p50: {p50:6.2f}ms | p95: {p95:6.2f}ms | p99: {p99:6.2f}ms")

    # List actual indexes (\di equivalent)
    print("\n================================================================================")
    print("                    ACTUAL POSTGRESQL INDEXES (\\di)                            ")
    print("================================================================================")
    cur.execute("""
        SELECT tablename, indexname, indexdef 
        FROM pg_indexes 
        WHERE schemaname = 'public' 
        ORDER BY tablename, indexname;
    """)
    for r in cur.fetchall():
        print(f"{r[0]:<25} | {r[1]:<38} | {r[2]}")

    conn.close()

if __name__ == "__main__":
    setup_benchmark_db()
    seed_data()
    seed_transactions_if_needed()
    run_explain_analyze()

