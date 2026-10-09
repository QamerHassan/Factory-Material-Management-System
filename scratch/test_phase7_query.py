import os
import psycopg2

conn = psycopg2.connect(host='localhost', port=5432, dbname='FactoryManagementSystem', user='postgres', password=os.getenv('DB_PASSWORD'))
cur = conn.cursor()
cur.execute("""
    SELECT count(*)
    FROM inventory_transactions t
    JOIN material_requests r ON t.request_id = r.id
    WHERE r.status != 'COMPLETED';
""")
print("Ledger transactions referencing non-completed requests:", cur.fetchone()[0])

cur.execute("""
    SELECT count(*)
    FROM material_requests r
    WHERE r.status = 'COMPLETED'
      AND r.created_at >= (SELECT MIN(created_at) FROM inventory_transactions WHERE request_id IS NOT NULL)
      AND NOT EXISTS (
          SELECT 1 FROM inventory_transactions t WHERE t.request_id = r.id
      );
""")
print("Completed requests since ledger activation missing ledger entries:", cur.fetchone()[0])
conn.close()
