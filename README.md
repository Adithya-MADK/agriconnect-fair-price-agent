# AgriConnect Fair-Price Agent

A price proposal for farm produce that is calculated from real market data, checked by fixed rules, and **never final until a person approves it**.

Python (FastAPI, LangGraph) · ASP.NET Core 10 · React · PostgreSQL · Docker

![Today's prices](docs/screenshots/today-prices.png)

## The problem

Smallholder farmers in Sri Lanka often sell without knowing what their produce is worth that day. This service looks up wholesale prices from the Dambulla Dedicated Economic Centre, adjusts them for grade, quantity and momentum, and proposes a fair range. An officer reviews it before it is applied to a listing.

## Run it

You need Docker. No API key is required.

```bash
docker compose up --build
```

Open <http://localhost:3000>.

| Role | Email | Password |
|---|---|---|
| Farmer | `farmer@demo.local` | `demo-password` |
| Officer | `officer@demo.local` | `demo-password` |

1. As the farmer, check **Today's prices**, then **Add a crop**. The estimate updates as you type.
2. Submit the listing. The agent workflow pauses.
3. Sign in as the officer and approve or reject it under **Price approvals**.

These credentials and the defaults in `docker-compose.yml` are for local demos only. To override them, copy `.env.example` to `.env`.

## Architecture

```mermaid
flowchart LR
    U[Farmer / Officer] --> W[React app<br/>nginx]
    W -->|/api, JWT| A[ASP.NET Core API]
    A -->|internal secret| G[Agent service<br/>FastAPI + LangGraph]
    G -->|best effort| D[(Dambulla DEC<br/>public price API)]
    A --> P[(PostgreSQL<br/>listings, proposals)]
    G --> C[(PostgreSQL<br/>workflow checkpoints)]
```

### The LangGraph workflow

```mermaid
flowchart TD
    S([start]) --> PL[planner]
    PL --> FP[fair_price_agent<br/>market + history tools]
    FP --> V{deterministic_validator}
    V -->|hard check failed| R[rejected_by_guardrail]
    V -->|flags or low confidence| AI[anomaly_investigation]
    V -->|clean| H
    AI --> H[[human_approval<br/>interrupt: graph pauses]]
    H -->|officer approves or rejects| F[finalize]
    F --> E([end])
    R --> E
```

## Design decisions

**The LLM never sets the price.** All numbers come from ordinary code. A language model, if configured, only rewrites the explanation. The default `LLM_PROVIDER=mock` uses a template, and any LLM failure falls back to it.

**Deterministic guardrails.** A validator checks every range: positive values, max not below min, within 0.4x to 2.2x of the 7-day average, and no wider than its volatility level justifies. A hard failure never reaches an officer. A softer concern is flagged for extra scrutiny.

**Human-in-the-loop that really pauses.** The graph calls LangGraph's `interrupt()` and its state is saved to PostgreSQL. It resumes only when an officer decides, even after a restart. A listing gets a price only after the agent confirms an approval, and a proposal can be decided once.

**Graceful degradation, labelled honestly.**

| Situation | What you get |
|---|---|
| Live market data | `dambulla_dec_live`, with change and trend computed from price history |
| Crop not traded there, or market API down | `offline_estimate`, lower confidence, change shown as `n/a` |
| No benchmark for the crop at all | Placeholder figure, 40% confidence, and the explanation says so |
| Agent service down | Estimates show `api_fallback` at 30% confidence; no approval proposal is created |

**Curated crop mapping.** Name similarity matched "Coconut" to "King Coconut" (a drinking coconut) and "Potatoes" to the imported line. Known crops now map to an exact product. Fuzzy matching is only a logged fallback for unknown crops, and it lowers confidence.

## Worked example: 500 kg of Grade A tomatoes

Suppose Dambulla lists tomatoes at LKR 180 to 220, unchanged for ten days.

| Step | Calculation | Result |
|---|---|---|
| Wholesale benchmark | midpoint of 180 and 220 | 200.00 |
| Farmgate baseline | 200 × 0.88 | 176.00 |
| Grade A premium | × 1.15 | 202.40 |
| 300 kg or more | × 0.98 | 198.35 |
| Momentum | flat, so × (1 + 0% × 0.4) | 198.35 |
| Low volatility band | ± 7% | **LKR 184.47 to 212.24 per kg** |

This is a test: [`test_tomato_worked_example`](agent-service/tests/test_agent.py).

| Live estimate | Officer approval |
|---|---|
| ![Live estimate](docs/screenshots/live-estimate.png) | ![Officer approval](docs/screenshots/officer-approval.png) |

## Tests

```bash
cd agent-service && uv run ruff check . && uv run pytest
cd api && dotnet test
cd web && npm ci && npm test && npm run build
```

No test calls the real market API or an LLM. GitHub Actions runs all three suites on every push.

## Layout

| Folder | Contents |
|---|---|
| `agent-service/` | The price agent, its tools, validator and LangGraph workflow |
| `api/` | Price, listing and approval endpoints, agent client, database |
| `web/` | Today's prices, the add-crop form, the officer dashboard |

## Known limitations

- Authentication is a minimal stub with two seeded users.
- The database is created at startup; there are no migrations.
- The market source covers vegetables and fruit at one economic centre. The region changes only offline figures.
- Units are treated as per kg in the calculation, including coconuts, which are sold per nut.
- The grade, volume and momentum factors are hand-chosen rules and have not been validated against sales outcomes.

## Context

The original pricing component was my individual part of **AgriConnect**, a 4-member SE3090 team project at SLIIT. The rest of the system (matching, logistics, quality grading, analytics and the mobile app) was built by my teammates and is not included here.

For this standalone version I used Claude Code as an AI pair-programmer for the refactor, bug fixes, human-in-the-loop workflow, tests and Docker setup. I directed the design decisions and reviewed the code.

Changes from the original component:

- Replaced the status-only checkpoint with a real `interrupt()` and resume flow, with approve and reject in the UI.
- Fixed a spread bug where "Medium-High" volatility was treated as "High", and a validator flag that could never trigger.
- Fixed market lookups that had stopped working because the API reduced its page size limit.
- Replaced hard-coded price changes with values computed from history.
- Added the curated crop mapping, a smaller API and database, tests, Docker and CI.
