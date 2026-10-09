# UI Guide — Factory MMS (Phase 10.5)

> **Phase 10.5 adds:** Recharts dashboard charts · Dark/Light/System theme · Working notifications for all roles · Custom 404/500 pages · Per-role nav audit

---

## Table of Contents
1. [Theme System](#1-theme-system)
2. [Navigation Layout](#2-navigation-layout)
3. [Admin Dashboard](#3-admin-dashboard)
4. [Manager Dashboard](#4-manager-dashboard)
5. [Checker Dashboard](#5-checker-dashboard)
6. [Employee Dashboard](#6-employee-dashboard)
7. [Gate Dashboard](#7-gate-dashboard)
8. [Chart Components Reference](#8-chart-components-reference)
9. [Error Pages](#9-error-pages)
10. [Responsive Behavior](#10-responsive-behavior)

---

## 1. Theme System

### Toggle Location
The **theme toggle button** is in the top-right header bar, to the left of the notification bell. It cycles:

```
Dark Mode 🌙  →  Light Mode ☀️  →  System Default 💻  →  Dark Mode…
```

### Implementation Details
| Item | Detail |
|------|--------|
| Library | `next-themes` v0.4+ |
| Storage | `localStorage` key: `fmms-theme` |
| HTML attribute | `class="dark"` / `class="light"` on `<html>` |
| FOUC prevention | `suppressHydrationWarning` on `<html>` via `next-themes` |
| Token system | CSS variables on `:root` / `.light` in `globals.css` |

### Key CSS Variables
```css
/* Backgrounds */
--bg-base, --bg-surface, --bg-elevated, --bg-overlay

/* Text */
--text-primary, --text-secondary, --text-muted

/* Brand */
--color-primary (#06b6d4), --color-primary-fg

/* Status (used by charts) */
--status-ok, --status-low, --status-out, --status-overstock

/* Chart series */
--chart-in, --chart-out, --chart-pending, --chart-approved, --chart-rejected
```

---

## 2. Navigation Layout

### Desktop Sidebar (≥1024px)
- Fixed 256px left sidebar with brand, user card, nav links, sign-out.
- Active link: `rgba(6,182,212,0.1)` background + cyan left indicator.
- All links use real routes — **no `href="#"` anywhere**.

### Mobile Header (< 1024px)
- Hamburger → slide-down mobile menu showing all nav links.
- Notification bell always links to role-specific notifications page.

### Per-Role Navigation Map

| Role | Dashboard | Special Pages |
|------|-----------|--------------|
| ADMIN | `/admin` | `/admin/ai`, `/admin/audit`, `/admin/reports`, `/admin/notifications` |
| MANAGER | `/manager` | `/manager/reports`, `/admin/ai` (read-only), `/manager/notifications` |
| CHECKER | `/checker` | `/checker/pending`, `/checker/history`, `/checker/notifications` |
| EMPLOYEE | `/employee` | `/employee/requests/new?type=IN`, `/employee/notifications` |
| GATE | `/gate` | `/gate/scan`, `/gate/lookup`, `/gate/notifications` |

> **Note:** Notification bell for every role now links to a working notifications page. Gate operators have `/gate/notifications`.

---

## 3. Admin Dashboard

### Charts (all read-only, no business logic)

| Chart | Type | Data Source | Click Action |
|-------|------|-------------|-------------|
| Requests by Status | Donut | `/api/v1/reports/dashboard` | Navigates to `/admin/requests?status=…` |
| 7-Day Movement Volume | Line | `/api/v1/reports/dashboard` | None (read-only trend) |
| Stock Status Distribution | Donut | `/api/v1/reports/dashboard` | Navigates to `/admin/inventory?status=…` |
| Workflow Bottlenecks | Bar | `/api/v1/reports/dashboard` | None |
| Top 10 Materials This Month | Horizontal Bar | `/api/v1/reports/dashboard` | None |

> **Important:** The 7-Day chart shows **movement counts** (IN/OUT transactions), never cross-unit quantity sums.
> Top Materials shows **movement count** per material. Each label includes the unit abbreviation for reference only.

### KPI Cards
All 6 KPI cards at the top are clickable `<Link>` elements with `id` attributes for Playwright targeting.

---

## 4. Manager Dashboard

### Charts

| Chart | Type | Click Action |
|-------|------|-------------|
| Today's Approval Breakdown | Donut | Pending → `/manager/pending`; Approved/Rejected → `/manager/history?action=…` |
| 7-Day Movement Activity | Line | None (read-only) |
| Stock Alert Distribution | Bar (conditional) | Shown only if any alert count > 0 |

---

## 5. Checker Dashboard

### Charts

| Chart | Type | Notes |
|-------|------|-------|
| Today's Check Results | Donut | Accepted / Rejected / Pending. Click → /checker/history or /checker/pending |
| Inspection Counts — Today | Bar | Pending / Accepted / Rejected counts from CheckSummary |

---

## 6. Employee Dashboard

### Chart

| Chart | Type | Click Action |
|-------|------|-------------|
| My Requests by Status | Donut | Each slice navigates to `/employee/requests?status=…` |

### KPI Cards
All 6 status cards (Draft, In Check, In Approval, Ready, Completed, Cancelled) are clickable links with `?status=` query parameters.

---

## 7. Gate Dashboard

### Charts

| Chart | Type | Notes |
|-------|------|-------|
| Today's Gate Activity | Donut | IN (received) vs OUT (dispatch) confirmed today |
| Ready Queue vs Avg Time | Bar | Queue size and processing speed side by side |

> Gate charts only appear when the `GateSummary` API call succeeds. If AI service or backend is down, charts are hidden and workflow tabs still function.

### QR Pass Print
QR pass is always rendered **dark text on white background** regardless of theme, enforced by:
```css
@media print {
  body, .qr-print-area { background: #ffffff !important; color: #000000 !important; }
}
```

---

## 8. Chart Components Reference

### `ChartCard` (`components/charts/ChartCard.tsx`)

| Prop | Type | Description |
|------|------|-------------|
| `title` | string | Card title (always shown) |
| `subtitle` | string? | Secondary description |
| `loading` | boolean | Shows animated skeleton |
| `error` | string? | Shows error state with retry |
| `onRetry` | () => void | Retry callback for error state |
| `empty` | boolean | Shows empty state illustration |
| `emptyMessage` | string? | Custom empty state text |
| `showDateRange` | boolean | Shows 7d/30d/90d pill buttons |
| `dateRange` | 7\|30\|90 | Current selection |
| `onDateRangeChange` | fn | Callback when range changes |
| `height` | number | Minimum chart height (px) |
| `ariaLabel` | string | `role="img" aria-label` for screen readers |

### Chart Primitives (`components/charts/ChartPrimitives.tsx`)
- **`BarChartViz`** — vertical or horizontal bars, multiple series, stack support
- **`LineChartViz`** — multi-series line chart with dots and dashes
- **`DonutChartViz`** — donut with center label/value, percentage labels, optional click handler

All primitives use CSS variable colors, so they update automatically with theme changes.

---

## 9. Error Pages

| Page | File | Triggers |
|------|------|---------|
| 404 Not Found | `app/not-found.tsx` | Any unmatched route |
| 500 Global Error | `app/global-error.tsx` | Uncaught React render error |

Both pages include **Go Home** and **Go Back** (or Try Again) actions.

---

## 10. Responsive Behavior

| Breakpoint | Layout |
|-----------|--------|
| < 640px (mobile) | Single column, hamburger nav, chart height reduced |
| 640–1024px (tablet) | 2-column grids, no sidebar |
| ≥ 1024px (desktop) | Sidebar + main content, 3-column KPI grids |

Charts use `ResponsiveContainer` (Recharts) so they fill their parent correctly at all widths.

---

*Generated: Phase 10.5 — UI/UX Enhancement*
