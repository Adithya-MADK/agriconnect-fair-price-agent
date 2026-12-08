from fastapi.testclient import TestClient

from fair_price.main import app

client = TestClient(app)

REQUEST = {"cropId": "c1", "cropName": "Tomato", "regionId": "r1", "regionName": "Dambulla", "quantity": 500}


def test_health():
    assert client.get("/health").json() == {"status": "healthy"}


def test_fair_price(live_tomato):
    res = client.post("/agents/fair-price", json={**REQUEST, "claimedGrade": "A"})
    assert res.status_code == 200
    body = res.json()
    assert (body["suggestedPriceMin"], body["dataSource"]) == (184.47, "dambulla_dec_live")


def test_offline_fair_price_invents_no_movement():
    body = client.post("/agents/fair-price", json=REQUEST).json()
    assert body["change24hPercent"] is None and body["trendDirection"] == "Unknown"


def test_internal_secret_is_enforced_when_set(monkeypatch):
    monkeypatch.setenv("INTERNAL_API_SECRET", "s3cret")
    assert client.post("/agents/fair-price", json=REQUEST).status_code == 401
    ok = client.post("/agents/fair-price", json=REQUEST, headers={"X-Internal-Api-Secret": "s3cret"})
    assert ok.status_code == 200
