"""The HTTP client itself, with the network replaced by an httpx mock transport."""

from datetime import date

import httpx

from fair_price.tools import dambulla_source


def fake_api(monkeypatch, handler):
    real_client = httpx.Client
    monkeypatch.setattr(
        dambulla_source.httpx,
        "Client",
        lambda **kwargs: real_client(transport=httpx.MockTransport(handler), **kwargs),
    )


def test_fetch_follows_pagination_within_the_api_limit(monkeypatch):
    def handler(request):
        assert int(request.url.params["limit"]) <= 100
        page = int(request.url.params["page"])
        return httpx.Response(200, json={"data": [{"id": page}], "pagination": {"hasNextPage": page < 3}})

    fake_api(monkeypatch, handler)
    assert dambulla_source._fetch_by_date(date(2026, 1, 1)) == [{"id": 1}, {"id": 2}, {"id": 3}]


def test_error_response_means_no_data(monkeypatch):
    fake_api(monkeypatch, lambda request: httpx.Response(400, json={"message": "nope"}))
    assert dambulla_source._fetch_by_date(date(2026, 1, 1)) is None


def test_failed_refresh_keeps_the_last_good_snapshot(monkeypatch):
    monkeypatch.undo()  # use the real snapshot function
    good = [dambulla_source.SnapshotEntry(1, "Tomato", None, 1, 2, "2026-01-01")]
    monkeypatch.setitem(dambulla_source._snapshot_cache, "entries", good)
    monkeypatch.setitem(dambulla_source._snapshot_cache, "expires_at", 0.0)
    monkeypatch.setattr(dambulla_source, "_fetch_by_date", lambda day: None)

    assert dambulla_source.get_latest_snapshot() == good
