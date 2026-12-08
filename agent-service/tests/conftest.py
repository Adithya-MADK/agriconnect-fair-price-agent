"""Shared fixtures. No test touches the network: Dambulla DEC is always faked."""

from datetime import date, timedelta

import pytest

from fair_price.tools import dambulla_source

TOMATO_ID = 101


def day(offset: int) -> str:
    return (date.today() - timedelta(days=offset)).isoformat()


@pytest.fixture(autouse=True)
def offline(monkeypatch):
    """Default: the live source is unreachable and the LLM is mocked."""
    monkeypatch.setenv("LLM_PROVIDER", "mock")
    monkeypatch.delenv("INTERNAL_API_SECRET", raising=False)
    monkeypatch.setattr(dambulla_source, "get_latest_snapshot", lambda: [])
    monkeypatch.setattr(dambulla_source, "get_price_history", lambda product_id, days=30: None)


@pytest.fixture
def live_tomato(monkeypatch):
    """Tomato trading at LKR 180-220 (midpoint 200), flat for the last 10 days."""
    snapshot = [dambulla_source.SnapshotEntry(TOMATO_ID, "Tomato", "Vegetable", 180.0, 220.0, day(0))]
    history = [dambulla_source.HistoryPoint(day(i), 180.0, 220.0) for i in range(9, -1, -1)]
    monkeypatch.setattr(dambulla_source, "get_latest_snapshot", lambda: snapshot)
    monkeypatch.setattr(dambulla_source, "get_price_history", lambda product_id, days=30: history)
