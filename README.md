<div align="center">

<img src="docs/assets/factory-mms-banner.svg" alt="Factory MMS — materials in motion, under control" width="100%" />

<h1>Factory Material Management System</h1>

<p><strong>One accountable path from material request to verified stock movement.</strong></p>

<p>
  <img alt="Next.js" src="https://img.shields.io/badge/Next.js-16-black?logo=next.js" />
  <img alt=".NET 8" src="https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet" />
  <img alt="PostgreSQL" src="https://img.shields.io/badge/PostgreSQL-16-4169E1?logo=postgresql&logoColor=white" />
  <img alt="Python" src="https://img.shields.io/badge/Python-FastAPI-009688?logo=fastapi&logoColor=white" />
</p>

</div>

Factory MMS is a role-aware operations platform for managing factory materials. It connects request approvals, physical checks, gate verification, and inventory accounting in a traceable workflow, with optional AI assistance for forecasting and anomaly detection.

## At a glance

- **Controlled workflows:** inbound and outbound requests move through inspection, approval, and gate confirmation.
- **Reliable stock records:** movements are recorded in an inventory ledger; gate confirmation is the stock-changing step.
- **Role-aware operations:** dedicated experiences for employees, checkers, managers, gate operators, and administrators.
- **Useful visibility:** inventory views, movement reports, audit history, notifications, and CSV exports.
- **Optional AI support:** forecasting, reorder suggestions, and anomaly detection run as an advisory service.

## System map

```mermaid
flowchart LR
    U[Desktop or mobile browser] --> W[Next.js web app]
    W --> A[.NET 8 API]
    A --> P[(PostgreSQL)]
    A -. optional, advisory .-> I[Python FastAPI AI service]
```

## Technology

| Area | Stack |
| --- | --- |
| Web | Next.js App Router, React, TypeScript, Tailwind CSS |
| API | .NET 8, ASP.NET Core, Entity Framework Core |
| Data | PostgreSQL |
| AI service | Python, FastAPI, scikit-learn |
| Quality | .NET integration tests, Python tests, Playwright end-to-end tests |

## Repository layout

```text
frontend/     Next.js application
backend/      .NET solution (API, application, domain, infrastructure, tests)
ai-service/   Optional forecasting and anomaly service
docs/         Architecture, operations, API, and workflow guides
scripts/      Database backup and maintenance utilities
```

## Run locally

### Requirements

- .NET 8 SDK
- Node.js and npm
- Python 3.11 or compatible
- PostgreSQL

Configure the backend using environment variables or local user secrets. Set a PostgreSQL connection string and a strong JWT signing secret; never commit actual credentials. The AI service requires an `AI_SERVICE_API_KEY` of at least 32 characters. See [environment and run guide](08_ENV_AND_RUN.md), [operations guide](docs/OPERATIONS.md), and [database guide](docs/DB.md).

### Start the API

```powershell
cd backend
dotnet restore
dotnet run --project src/FactoryMms.Api
```

### Start the web app

```powershell
cd frontend
npm.cmd install
npm.cmd run dev
```

Open `http://localhost:3000`. Configure the frontend API base URL for your local API as described in the run guide.

### Start the AI service (optional)

```powershell
cd ai-service
python -m venv .venv
.venv\Scripts\Activate.ps1
pip install -r requirements.txt
$env:AI_SERVICE_API_KEY = "replace-with-a-random-secret-of-at-least-32-characters"
python -m uvicorn app.main:app --host 127.0.0.1 --port 8000
```

The application remains usable when the advisory AI service is unavailable.

### Docker Compose

`docker-compose.yml` starts the API, web app, and AI service. PostgreSQL is managed separately; configure the backend environment and database before starting the stack.

## Request lifecycle

1. An employee creates and submits an inbound or outbound material request.
2. A checker records the physical inspection and any quantity variance.
3. A manager reviews the request and approves or rejects it.
4. A gate operator verifies the approved request and confirms the physical movement.
5. The system records the resulting inventory transaction and exposes the updated balance and history.

## Documentation

- [Architecture](01_ARCHITECTURE.md)
- [API guide](docs/API.md)
- [Workflow guide](docs/WORKFLOW.md)
- [Security guide](docs/SECURITY.md)
- [Operations guide](docs/OPERATIONS.md)
- [Manual test guide](docs/MANUAL_TEST.md)
- [Known limitations](docs/KNOWN_LIMITATIONS.md)

## Project status

This repository contains the implemented material tracking workflows and ongoing production planning work. Consult the project docs and current source for the latest implementation details. To contribute, create a focused branch, make the change, and open a pull request with a description of the behavior affected.

## Security

Do not use demo or test credentials outside a local test environment. Configure unique secrets for each deployment, restrict database access, and rotate any credential that may have been exposed. See [security guidance](docs/SECURITY.md).

<div align="center"><sub>Built for clear ownership, accountable movements, and dependable factory operations.</sub></div>

<div align="center"><sub>Made with love by Qamer Hassan</sub></div>
