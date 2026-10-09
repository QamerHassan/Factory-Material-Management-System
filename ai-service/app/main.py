"""
Factory Material AI Service — main entry point.

Architecture:
  Frontend → .NET API → FastAPI (this service)
  The browser NEVER calls this service directly.

This service is advisory only:
- It never writes to any database.
- It never creates, modifies, or confirms any business transaction.
- All advisory output must be clearly labelled as such in every response.
"""

import hmac
import os
import uuid
from dotenv import load_dotenv
from fastapi import FastAPI

load_dotenv()  # Load .env file if present (no-op if missing)
from fastapi.middleware.cors import CORSMiddleware
from app.routers.ai_router import router as ai_router

# ─── Create app ───────────────────────────────────────────────────────────────

app = FastAPI(
    title="Factory Material AI Service",
    description=(
        "Advisory AI service for the Factory Material Management System. "
        "Provides demand forecasting, anomaly detection, reorder suggestions, "
        "and request hints. "
        "ADVISORY ONLY — never changes inventory stock or approves transactions."
    ),
    version="1.0.0",
    docs_url="/docs",
    redoc_url="/redoc",
)

# ─── Correlation ID Middleware ────────────────────────────────────────────────
@app.middleware("http")
async def correlation_id_middleware(request, call_next):
    corr_id = request.headers.get("X-Correlation-Id") or request.headers.get("x-correlation-id") or str(uuid.uuid4())
    response = await call_next(request)
    response.headers["X-Correlation-Id"] = corr_id
    return response

# ─── CORS: only allow the .NET backend (not the browser) ─────────────────────
# In production, restrict to the backend's internal host/port.
allowed_origins = os.getenv("ALLOWED_ORIGINS", "http://localhost:5000,http://localhost:5001,http://localhost:7000").split(",")

app.add_middleware(
    CORSMiddleware,
    allow_origins=allowed_origins,
    allow_credentials=False,
    allow_methods=["GET", "POST"],
    allow_headers=["Content-Type", "X-Api-Key", "X-AI-Service-Key"],
)

ENV = os.getenv("ENVIRONMENT", os.getenv("ENV", "development")).lower()
AI_SERVICE_API_KEY = os.getenv("AI_SERVICE_API_KEY")

if not AI_SERVICE_API_KEY or AI_SERVICE_API_KEY.strip() == "":
    raise RuntimeError(
        "FATAL: AI_SERVICE_API_KEY environment variable is required in all environments."
    )

if ENV == "production":
    if AI_SERVICE_API_KEY in ["secret", "default", "changeme"] or len(AI_SERVICE_API_KEY) < 32:
        raise RuntimeError(
            "FATAL: AI_SERVICE_API_KEY must be at least 32 characters and cannot use default/trivial secrets in Production."
        )


@app.middleware("http")
async def verify_internal_api_key(request, call_next):
    # Allow health checks and OpenAPI docs without internal API key
    if request.url.path in ["/", "/health", "/docs", "/redoc", "/openapi.json"]:
        return await call_next(request)
    
    provided_key = request.headers.get("X-AI-Service-Key") or request.headers.get("X-Api-Key")
    expected_key = AI_SERVICE_API_KEY
    
    if not provided_key or not hmac.compare_digest(provided_key, expected_key):
        from fastapi.responses import JSONResponse
        return JSONResponse(
            status_code=401,
            content={"detail": "Unauthorized: Invalid or missing X-AI-Service-Key header."}
        )
    
    return await call_next(request)

# ─── Routers ──────────────────────────────────────────────────────────────────

app.include_router(ai_router)


# ─── Root / Health ────────────────────────────────────────────────────────────

@app.get("/", tags=["Health"], summary="Service root")
def root():
    return {
        "service": "Factory Material AI Service",
        "status": "running",
        "version": "1.0.0",
        "advisory_note": "This service provides advisory insights only. It never modifies inventory.",
    }


@app.get("/health", tags=["Health"], summary="Liveness probe")
def health():
    return {"status": "healthy", "version": "1.0.0"}