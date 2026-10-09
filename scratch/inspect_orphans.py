import os
import psycopg2

conn = psycopg2.connect(host='localhost', port=5432, dbname='FactoryManagementSystem', user='postgres', password=os.getenv('DB_PASSWORD'))
cur = conn.cursor()
cur.execute("""
    SELECT count(distinct r.id), min(r.created_at), max(r.created_at)
    FROM material_requests r
    WHERE r.status = 'COMPLETED'
      AND NOT EXISTS (SELECT 1 FROM inventory_transactions t WHERE t.request_id = r.id);
""")
print("Range of orphaned requests:", cur.fetchone())

cur.execute("""
    SELECT count(distinct r.id), min(r.created_at), max(r.created_at)
    FROM material_requests r
    JOIN inventory_transactions t ON t.request_id = r.id;
""")
print("Range of ledger-linked requests:", cur.fetchone())
conn.close()
