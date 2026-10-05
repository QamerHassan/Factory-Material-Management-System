# Architecture

## High-Level

Mobile/Desktop Browser
        |
        v
Next.js Frontend
        |
       HTTPS
        |
        v
.NET 8 Web API
   |          |
   |          +--> Python FastAPI AI Service
   |
   v
PostgreSQL

## Project Structure

FactoryMaterialSystem/
├── frontend/
│   ├── src/
│   │   ├── app/
│   │   ├── components/
│   │   ├── lib/
│   │   ├── services/
│   │   ├── hooks/
│   │   ├── store/
│   │   ├── types/
│   │   └── utils/
│   └── public/
├── backend/
│   └── FactoryAPI/
│       ├── Controllers/
│       ├── Data/
│       ├── Models/
│       ├── DTOs/
│       ├── Services/
│       ├── Repositories/
│       ├── Middleware/
│       ├── Helpers/
│       └── Migrations/
├── ai-service/
│   ├── routers/
│   ├── services/
│   ├── models/
│   ├── utils/
│   ├── data/
│   └── main.py
├── database/
│   ├── migrations/
│   └── seed/
├── docs/
└── docker-compose.yml

## Backend Layers

Controller
-> DTO validation
-> Service / business logic
-> Repository / EF Core
-> PostgreSQL

Do not put business rules directly in controllers.

## Frontend Rules

Use:
- Reusable components
- Typed API responses
- Central API client
- Auth state
- Protected routes
- Role-aware navigation
- Loading/error/empty states

Do not duplicate API calls across many components.

## Security

- Passwords must be hashed.
- JWT must be used for authentication.
- Authorization must be enforced on backend, not only hidden in UI.
- Validate all request IDs and quantities server-side.
- Never trust role/status/quantity values sent by browser.
- Never expose database credentials to frontend.
- Use environment variables for secrets.
