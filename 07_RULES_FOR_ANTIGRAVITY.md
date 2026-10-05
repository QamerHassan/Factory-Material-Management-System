# Rules for Antigravity

These rules are intended to reduce repeated context and unnecessary token usage.

## RULE 1 — Read the specs first
Before implementing any feature, read:
- 00_MASTER_SPEC.md
- 01_ARCHITECTURE.md
- 02_DATABASE_SCHEMA.md
- 03_API_SPEC.md
- 04_UI_SPEC.md
- 06_TASKS_AND_ORDER.md

After that, only read the specific files needed for the current task.

## RULE 2 — Do not redesign
Do not:
- switch .NET to another backend
- switch PostgreSQL
- switch Next.js
- replace FastAPI
- create a different architecture
unless explicitly instructed.

## RULE 3 — Work phase by phase
Implement one phase/task at a time.
Do not generate the entire application in one giant response/change.

## RULE 4 — Inspect before editing
Before changing code:
- inspect existing structure
- identify related files
- reuse existing components/services
- avoid duplicate implementations

## RULE 5 — Keep business logic in backend
Frontend is not trusted.

Critical rules must be enforced in .NET:
- status transitions
- role permissions
- approval requirements
- gate validation
- stock availability
- duplicate completion prevention

## RULE 6 — Inventory safety
Never update stock when:
- request is merely created
- request is submitted
- checker verifies
- manager approves

Stock changes only at successful gate confirmation.

Use a database transaction for:
GateTransaction + InventoryTransaction + InventoryStock update + request completion.

## RULE 7 — No fake data in production code
Seed/demo data may exist separately.
Do not hardcode fake stock or fake approval results into application logic.

## RULE 8 — No secrets
Never commit:
- DB passwords
- JWT secrets
- API keys
- production credentials

Use environment variables.

## RULE 9 — Error handling
Every API should return useful HTTP status codes and safe error messages.
Frontend should show friendly errors.

## RULE 10 — Database changes
Use EF Core migrations.
Do not manually modify production schema without a migration.

## RULE 11 — Reuse
Create reusable:
- Button
- Modal
- Table
- Form fields
- Status badge
- QR scanner
- API client
- authorization helpers

## RULE 12 — Keep responses concise
When reporting progress:
1. What was changed
2. Files changed
3. Tests/build result
4. Next task

Do not repeat the whole architecture.

## RULE 13 — Test after meaningful changes
At minimum:
- backend build
- frontend build
- relevant API test
- relevant UI test

Fix errors before moving forward.

## RULE 14 — Never silently skip
If a requirement cannot be implemented as specified:
- explain the blocker
- propose the smallest compatible change
- wait for instruction if the change affects architecture/data model.

## RULE 15 — Preserve existing working code
Do not rewrite unrelated modules just to implement a new feature.
