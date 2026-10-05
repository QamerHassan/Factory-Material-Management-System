# Environment and Run Guide

## Backend

Location:
backend/FactoryAPI

Run:
dotnet restore
dotnet ef database update
dotnet run

Typical local URL:
http://localhost:5000

If the generated .NET port differs, keep the generated launch settings or explicitly configure it.

## Frontend

Location:
frontend

Install:
npm install

Run:
npm run dev

Typical:
http://localhost:3000

Environment example:

NEXT_PUBLIC_API_URL=http://localhost:5000/api

Do not put private secrets in NEXT_PUBLIC variables.

## AI

Location:
ai-service

Windows:
venv\Scripts\activate

Run:
uvicorn main:app --reload --port 8000

Typical:
http://localhost:8000

## PostgreSQL

Recommended local database:
factory_material_db

Example connection variable:

ConnectionStrings__DefaultConnection=Host=localhost;Port=5432;Database=factory_material_db;Username=postgres;Password=CHANGE_ME

Never commit the real password.

## Docker Future

Services:
- frontend
- backend
- ai-service
- postgres

Production:
- HTTPS
- reverse proxy
- persistent PostgreSQL volume
- backups
- environment secrets
