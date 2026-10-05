# Security Architecture & Hardening Guide

## 1. Threat Model & Mitigations

| Threat | Target / Vector | Mitigation Mechanism |
| :--- | :--- | :--- |
| **Stock Tampering** | Direct database updates to stock | PostgreSQL trigger blocks UPDATE/DELETE on `inventory_transactions`. DB users have least privilege. |
| **Replay Attacks** | Scanning old/completed QR code passes at gate | Single-use gate pass validation; lookup returns 409 Conflict if status != `APPROVED`/`READY_FOR_GATE`. |
| **Race Conditions** | Concurrent gate confirmation of same request | `row_version` optimistic locking + pessimistic `SELECT FOR UPDATE` on material stock rows. |
| **IDOR (Insecure Direct Object Reference)** | Employee guessing other request IDs | `request.view_own` checks `r.RequestedBy == currentUserId`; 403 Forbidden on mismatch. |
| **Brute Force Authentication** | Automated password guessing on `/v1/auth/login` | Sliding-window `ILoginRateLimiter` restricts IP and account attempts; 429 Too Many Requests. |
| **Token Hijacking** | Stolen JWT refresh token | Token revocation blacklist (`ITokenRevocationService`) tracking `issued_at` timestamps on password change/logout. |
| **CSV Formula Injection** | Excel formula injection (`=`, `+`, `-`, `@`, tab, CR) | All CSV fields sanitized via `SanitizeCsvField` prefixing unsafe characters with `'`. |
| **Information Disclosure** | Internal stack traces or SQL errors in responses | `GlobalExceptionMiddleware` scrubs all internal exception details in non-development mode. |
| **Cross-Site Scripting (XSS)** | Injected HTML in remarks/notes | Strict Content-Security-Policy (CSP) headers; Next.js automatic React escaping. |
| **AI Key Compromise** | Exposure of internal AI service key | AI service isolated to `127.0.0.1`; key validated with constant-time `hmac.compare_digest`. |

---

## 2. Role × Endpoint Authorization Matrix

| Controller / Endpoint Area | Method / Path | Anonymous | Employee | Checker | Manager | Gate Operator | Admin |
| :--- | :--- | :---: | :---: | :---: | :---: | :---: | :---: |
| **Authentication** | `POST /v1/auth/login` | Allow | Allow | Allow | Allow | Allow | Allow |
| | `GET /v1/auth/me` | 401 | Allow | Allow | Allow | Allow | Allow |
| | `POST /v1/auth/refresh` | Allow | Allow | Allow | Allow | Allow | Allow |
| | `POST /v1/auth/logout` | 401 | Allow | Allow | Allow | Allow | Allow |
| | `POST /v1/auth/change-password` | 401 | Allow | Allow | Allow | Allow | Allow |
| **Requests** | `POST /v1/requests` | 401 | Allow | 403 | 403 | 403 | Allow |
| | `GET /v1/requests/my` | 401 | Allow | 403 | 403 | 403 | Allow |
| | `GET /v1/requests/{id}` (Own) | 401 | Allow | 403 | Allow | Allow | Allow |
| | `GET /v1/requests/{id}` (Other) | 401 | 403 | 403 | Allow | Allow | Allow |
| | `PUT /v1/requests/{id}` (Draft) | 401 | Allow | 403 | 403 | 403 | Allow |
| | `POST /v1/requests/{id}/cancel` | 401 | Allow | 403 | 403 | 403 | Allow |
| **Physical Check** | `GET /v1/checks/pending` | 401 | 403 | Allow | 403 | 403 | Allow |
| | `POST /v1/checks/{id}` | 401 | 403 | Allow | 403 | 403 | Allow |
| **Manager Approval** | `GET /v1/approvals/pending` | 401 | 403 | 403 | Allow | 403 | Allow |
| | `POST /v1/approvals/{id}/decide` | 401 | 403 | 403 | Allow | 403 | Allow |
| **Gate Operations** | `GET /v1/gate/lookup/{ref}` | 401 | 403 | 403 | 403 | Allow | Allow |
| | `POST /v1/gate/confirm` | 401 | 403 | 403 | 403 | Allow | Allow |
| **Inventory & Stock** | `GET /v1/inventory/stock` | 401 | Allow | Allow | Allow | Allow | Allow |
| | `GET /v1/inventory/ledger` | 401 | 403 | 403 | Allow | 403 | Allow |
| | `POST /v1/inventory/reconcile` | 401 | 403 | 403 | 403 | 403 | Allow |
| **Reports & Export** | `GET /v1/reports/summary` | 401 | 403 | 403 | Allow | 403 | Allow |
| | `GET /v1/reports/export-csv` | 401 | 403 | 403 | Allow | 403 | Allow |
| **Audit Logs** | `GET /v1/audit-logs` | 401 | 403 | 403 | 403 | 403 | Allow |
| **AI Insights** | `GET /v1/ai/status` | 401 | 403 | 403 | Allow | 403 | Allow |
| | `POST /v1/ai/forecast` | 401 | 403 | 403 | Allow | 403 | Allow |
| | `POST /v1/ai/request-hint` | 401 | 403 | Allow | Allow | 403 | Allow |
| **Master Data** | `GET /v1/materials` | 401 | Allow | Allow | Allow | Allow | Allow |
| | `POST/PUT/DELETE /v1/materials` | 401 | 403 | 403 | 403 | 403 | Allow |

---

## 3. Transport Security & HTTP Headers

The application registers strict HTTP response headers on every response:
- `Content-Security-Policy`: `default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; connect-src 'self' http://localhost:* https://*; frame-ancestors 'none';`
- `X-Content-Type-Options`: `nosniff`
- `X-Frame-Options`: `DENY`
- `X-XSS-Protection`: `1; mode=block`
- `Referrer-Policy`: `strict-origin-when-cross-origin`
- `Strict-Transport-Security`: `max-age=31536000; includeSubDomains; preload` (enforced when HTTPS)

---

## 4. Sensitive Field Masking in Audit Logs

The `AuditLogService` scrubs sensitive keys before storing JSON snapshots:
- Keys matched: `Password`, `PasswordHash`, `Token`, `AccessToken`, `RefreshToken`, `Secret`, `ApiKey`, `AI_SERVICE_API_KEY`.
- Masked format: `***REDACTED***`.
