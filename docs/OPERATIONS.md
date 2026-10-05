# Operational & Disaster Recovery Guide

## 1. Environment Configurations

| Variable | Scope | Description |
| :--- | :--- | :--- |
| `ASPNETCORE_ENVIRONMENT` | Backend | Environment flag: `Development`, `Staging`, or `Production`. |
| `DB_HOST`, `DB_PORT`, `DB_NAME` | Backend | PostgreSQL database connection coordinates. |
| `DB_USER`, `DB_PASSWORD` | Backend | Least-privilege PostgreSQL user credentials. |
| `JWT_SECRET` | Backend | Cryptographic secret for signing tokens (minimum 32 characters in production). |
| `JWT_ISSUER`, `JWT_AUDIENCE` | Backend | Identifiers for valid token authority. |
| `CORS_ALLOWED_ORIGINS` | Backend | Explicit comma-separated origins for web UI. |
| `SWAGGER_ENABLED` | Backend | Controls OpenAPI documentation visibility (`false` in production). |
| `AI_SERVICE_URL` | Backend | Internal URL for the Python FastAPI microservice (`http://127.0.0.1:8000`). |
| `AI_SERVICE_API_KEY` | Backend / AI | Shared secret for backend-to-AI authentication. |
| `NEXT_PUBLIC_API_URL` | Frontend | Base API URL exposed to browser clients. |

---

## 2. Health Monitoring & Diagnostics

### Endpoints
- **API Health & DB Connectivity**: `GET /health` or `GET /api/v1/health`
  - Returns `200 OK` with `{"status": "Healthy", "database": "Connected", "timestamp": "..."}`
  - Returns `503 Service Unavailable` if database connection cannot be established.
- **Detailed Database Health**: `GET /health/db`
  - Returns connection state, database name, and table counts.
- **AI Microservice Health**: `GET http://127.0.0.1:8000/health`
  - Returns `{"status": "healthy", "version": "1.0.0"}`

### Request Tracing & Correlation IDs
Every HTTP request receives an `X-Correlation-Id` header (or generates a GUID). This ID is:
1. Logged in structured Serilog entries.
2. Returned in every HTTP response header.
3. Included in RFC 7807 problem details payloads on errors.
4. Forwarded automatically to the internal AI microservice via `CorrelationIdDelegatingHandler`.

---

## 3. Database Backup & Disaster Recovery Procedures

The system includes an automated backup, restore, and integrity verification utility: `scripts/backup_restore.py`.

### 3.1 Creating a Backup
Creates a compressed, custom-format PostgreSQL dump (`pg_dump -Fc`):
```bash
python scripts/backup_restore.py backup --file backups/mms_prod_backup.dump
```

### 3.2 Restoring from Backup
Restores into a target database and validates table counts:
```bash
python scripts/backup_restore.py restore --file backups/mms_prod_backup.dump --db FactoryManagementSystem
```

### 3.3 Integrity & Invariant Verification
Runs automated SQL verification of all 5 database invariants:
```bash
python scripts/backup_restore.py verify --db FactoryManagementSystem
```
Verification checks:
1. Stock vs Ledger mathematical reconciliation (`stock == sum(ledger)`).
2. Non-negative stock check (`inventory_stock.quantity >= 0`).
3. Running balance continuity across all sequential ledger transactions.
4. Request/ledger bidirectional association (`status == COMPLETED`).
5. Database trigger state (`trg_inventory_transactions_immutable` is enabled).

### 3.4 Automated Disaster Recovery Drill
Executes an end-to-end dry run (backup current DB -> restore to temporary DB -> verify all 5 invariants -> cleanup):
```bash
python scripts/backup_restore.py drill
```

---

## 4. Key Rotation Procedures

### 4.1 Rotating JWT Secret
1. Generate a new 256-bit secret: `openssl rand -base64 32`.
2. Update `JWT_SECRET` in environment variables or key vault.
3. Restart backend service instances.
4. Active access tokens will be invalidated; users will re-authenticate using their refresh tokens or credentials.

### 4.2 Rotating AI Service API Key
1. Generate a new secret: `openssl rand -hex 32`.
2. Update `AI_SERVICE_API_KEY` on both the AI microservice and backend API.
3. Restart the AI service first, followed by the backend API.
4. Confirm connectivity via `GET /api/v1/ai/status`.
