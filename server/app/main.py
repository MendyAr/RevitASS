"""
Structor Cloud API Server - Main Entry Point
"""
import logging
from contextlib import asynccontextmanager

from fastapi import FastAPI, Request
from fastapi.responses import HTMLResponse

from .config import settings
from .api.v1.router import api_router
from .core.middleware import setup_middleware
from .core.exceptions import setup_exception_handlers
from .core.request_context import RequestContextMiddleware, setup_structured_logging
from .services.telemetry import init_telemetry
from .dependencies import startup_dependencies, shutdown_dependencies

# Configure structured logging with context support
setup_structured_logging(settings.LOG_LEVEL)
logger = logging.getLogger(__name__)


@asynccontextmanager
async def lifespan(app: FastAPI):
    """Application lifespan manager"""
    # Startup
    logger.info("Starting Structor Cloud API Server...")
    
    # Initialize telemetry
    init_telemetry(service_name="structor-api", enable_console=settings.LOG_LEVEL == "DEBUG")
    
    await startup_dependencies()
    logger.info(f"Server ready on {settings.HOST}:{settings.PORT}")
    yield
    # Shutdown
    logger.info("Shutting down...")
    await shutdown_dependencies()
    logger.info("Shutdown complete")


# Create FastAPI application
app = FastAPI(
    title="Structor AI API",
    description="Cloud API for Revit AI Assistant",
    version="1.0.0",
    lifespan=lifespan
)

# Setup middleware
setup_middleware(app)

# Add request context middleware for correlation IDs
app.add_middleware(RequestContextMiddleware)

# Setup exception handlers
setup_exception_handlers(app)

# Include API routes
app.include_router(api_router, prefix="/api/v1")


@app.get("/auth/confirm", include_in_schema=False)
async def auth_confirm(_: Request) -> HTMLResponse:
    html = """
<!doctype html>
<html lang="en">
  <head>
    <meta charset="utf-8" />
    <meta name="viewport" content="width=device-width, initial-scale=1" />
    <title>Structor - Email Confirmation</title>
    <style>
      :root {
        color-scheme: light dark;
      }
      body {
        margin: 0;
        font-family: "Segoe UI", Arial, sans-serif;
        background: #0f0f0f;
        color: #fafafa;
        display: flex;
        min-height: 100vh;
        align-items: center;
        justify-content: center;
        padding: 24px;
      }
      .card {
        max-width: 520px;
        width: 100%;
        background: #151515;
        border: 1px solid #262626;
        border-radius: 16px;
        padding: 28px;
        box-shadow: 0 20px 60px rgba(0, 0, 0, 0.35);
      }
      .title {
        font-size: 20px;
        font-weight: 600;
        margin: 0 0 8px 0;
      }
      .status {
        font-size: 16px;
        margin: 0 0 6px 0;
      }
      .muted {
        color: #a1a1aa;
        font-size: 13px;
        line-height: 1.5;
        margin: 0;
      }
      .pill {
        display: inline-block;
        padding: 6px 10px;
        border-radius: 999px;
        font-size: 12px;
        font-weight: 600;
        background: #1f1f1f;
        border: 1px solid #2a2a2a;
        color: #cbd5f5;
        margin-bottom: 12px;
      }
    </style>
  </head>
  <body>
    <div class="card">
      <div class="pill">Structor</div>
      <h1 class="title">Email confirmation</h1>
      <p id="status" class="status">Processing your confirmation...</p>
      <p id="detail" class="muted">You can close this tab and return to Structor.</p>
    </div>
    <script>
      (function () {
        function parseParams(source) {
          if (!source) return new URLSearchParams("");
          var cleaned = source.replace(/^#/, "").replace(/\\+/g, "%20");
          return new URLSearchParams(cleaned);
        }
        var hashParams = parseParams(window.location.hash || "");
        var queryParams = parseParams(window.location.search || "");

        var error = hashParams.get("error") || queryParams.get("error");
        var errorDesc = hashParams.get("error_description") || queryParams.get("error_description");
        var accessToken = hashParams.get("access_token");

        var statusEl = document.getElementById("status");
        var detailEl = document.getElementById("detail");

        if (error || errorDesc) {
          statusEl.textContent = "Confirmation failed";
          detailEl.textContent = errorDesc || "Please try again or contact support.";
          return;
        }

        if (accessToken) {
          statusEl.textContent = "Email confirmed";
          detailEl.textContent = "You can close this tab and return to Structor.";
          return;
        }

        statusEl.textContent = "Confirmation complete";
        detailEl.textContent = "If your account is confirmed, you can sign in now.";
      })();
    </script>
  </body>
</html>
"""
    return HTMLResponse(content=html, headers={"Cache-Control": "no-store"})


if __name__ == "__main__":
    import uvicorn
    uvicorn.run(
        "app.main:app",
        host=settings.HOST,
        port=settings.PORT,
        reload=True
    )
