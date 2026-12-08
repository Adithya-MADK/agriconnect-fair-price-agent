from fastapi.testclient import TestClient

from fair_price.main import app

client = TestClient(app)


def test_health():
    assert client.get("/health").json() == {"status": "healthy"}


def test_quick_estimate(live_tomato):
    res = client.get("/market/estimate", params={"crop": "Tomato", "region": "Dambulla", "quantity": 500})
    assert res.status_code == 200
    assert res.json()["suggestedPriceMin"] == 184.47


def test_internal_secret_is_enforced_when_set(monkeypatch):
    monkeypatch.setenv("INTERNAL_API_SECRET", "s3cret")
    params = {"crop": "Tomato", "region": "Dambulla"}
    assert client.get("/market/estimate", params=params).status_code == 401
    ok = client.get("/market/estimate", params=params, headers={"X-Internal-Api-Secret": "s3cret"})
    assert ok.status_code == 200


def test_today_prices_has_no_invented_changes_when_offline():
    body = client.get("/market/today-prices").json()
    assert body["totalCrops"] == 20 and body["liveItems"] == 0
    assert all(item["change24h"] is None and item["trend"] == "unknown" for item in body["items"])
