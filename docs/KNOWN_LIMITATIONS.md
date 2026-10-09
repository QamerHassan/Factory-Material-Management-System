# Known Limitations & Explicit Out-of-Scope Items

This document provides a transparent record of current architectural boundaries, design constraints, and deliberately deferred features in Factory MMS.

---

## 1. Single-Location / Single-Warehouse Scope
- **Current Architecture**: The system tracks inventory globally within a single factory premises.
- **Limitation**: Multi-warehouse partitioning (e.g. Warehouse A vs Warehouse B or aisle/bin level tracking) is not supported in the current data model.
- **Future Roadmap**: Addressed in Prompt E5 (Multi-Location / Multi-Warehouse).

---

## 2. Controlled Manual Stock Adjustments Disabled
- **Current Behavior**: Direct manual stock quantity overrides in `inventory_stock` are strictly disabled. The only mechanism that changes stock is a verified Gate Confirmation (`CONFIRM` transaction).
- **Rationale**: Prevents un-audited ledger drift, reconciliation mismatches, and operator fraud.
- **Future Roadmap**: Controlled two-person approved adjustments with mandatory audit trails are planned for Prompt E1.

---

## 3. Offline Gate Operations (PWA Sync)
- **Current Behavior**: The Gate Operator portal requires live network connectivity to the backend API to query gate passes and confirm transactions.
- **Limitation**: Offline caching of confirmations is deliberately not supported because offline gate confirmations could introduce race conditions, negative inventory states, or duplicate material dispatches.
- **Future Roadmap**: Addressed in Prompt E7 with cryptographic local queuing if required.

---

## 4. Optical Character Recognition (OCR) for Invoices
- **Current Behavior**: Delivery notes, invoice numbers, vehicle numbers, and driver details must be manually entered by the requester.
- **Limitation**: Direct image/PDF parsing for draft auto-completion is not active.
- **Future Roadmap**: Planned for Prompt E2 (human-in-the-loop review of draft requests only).

---

## 5. External Messaging Notifications (WhatsApp / SMS)
- **Current Behavior**: In-app notifications are delivered via polling and persisted in PostgreSQL.
- **Limitation**: External SMS, WhatsApp, and SMTP email delivery bridges are not configured.
- **Future Roadmap**: Planned for Prompt E3.

---

## 6. Units of Measure Conversion
- **Current Behavior**: Each material possesses a single fixed base unit of measure (e.g., KG, PCS, LTR).
- **Limitation**: Automatic cross-unit conversions (e.g. converting 1 Box of 50 Pieces into individual pieces) are not automated; cross-unit aggregation is strictly blocked across reports.

---

## 7. Token Storage & Session Architecture
- **Current Behavior**: JWT access tokens and refresh tokens are stored in browser `localStorage` (`accessToken`, `refreshToken`) and held in React runtime state (`AuthContext.tsx`).
- **Communication Channel**: Tokens are attached strictly via the `Authorization: Bearer <token>` HTTP header by Axios request interceptors. No authentication cookies (`Set-Cookie`) are issued or stored by the backend.
- **Limitation**: If an XSS vulnerability occurs, tokens in `localStorage` can theoretically be accessed by malicious client scripts. HttpOnly SameSite cookies with CSRF tokens are an alternative architecture planned for high-security enterprise deployments in Prompt C.

---

## 8. Content Security Policy (CSP) and 'unsafe-inline' Note
- **Current Behavior**: The Content Security Policy defined in `next.config.ts` includes `'unsafe-inline'` for `style-src` and `script-src`, along with `'unsafe-eval'`.
- **Rationale & Limitation**: Next.js runtime page hydration, emotion/styled dynamic stylesheet injection, and Next.js client router bundles require inline script execution. Strict nonce-based CSP headers with per-request nonce generation require Next.js middleware at edge proxy/CDN layer (Prompt C).

