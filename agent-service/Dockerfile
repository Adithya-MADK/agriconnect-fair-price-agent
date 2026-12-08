FROM python:3.12-slim
WORKDIR /app
RUN pip install --no-cache-dir uv
COPY pyproject.toml uv.lock ./
RUN uv sync --frozen --no-dev --extra llm --no-install-project
COPY src ./src
RUN uv sync --frozen --no-dev --extra llm
RUN useradd --create-home app
USER app
EXPOSE 8000
CMD ["/app/.venv/bin/uvicorn", "fair_price.main:app", "--host", "0.0.0.0", "--port", "8000"]
