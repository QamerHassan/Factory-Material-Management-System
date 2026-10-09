import os
import pytest

# Ensure AI_SERVICE_API_KEY is configured before importing app
os.environ["AI_SERVICE_API_KEY"] = "test-ai-key-secure-random-32-chars-long-2026"
os.environ["ENVIRONMENT"] = "test"
