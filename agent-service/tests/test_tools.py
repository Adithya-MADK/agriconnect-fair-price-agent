from fair_price.tools import dambulla_source
from fair_price.tools.historical_trend_tool import HistoricalTrendTool
from fair_price.tools.market_price_tool import MarketPriceLookupTool


def test_market_lookup_uses_live_midpoint(live_tomato):
    res = MarketPriceLookupTool.run("Tomato", "Dambulla")
    assert res["wholesale_benchmark_lkr"] == 200.0
    assert res["data_source"] == "dambulla_dec_live"


def test_market_lookup_offline_uses_static_matrix():
    res = MarketPriceLookupTool.run("Rice", "Anuradhapura")
    assert res["wholesale_benchmark_lkr"] == 210.0
    assert res["data_source"] == "static_benchmark_matrix"


def test_recent_sales_are_blended_65_35():
    res = MarketPriceLookupTool.run("Rice", "Anuradhapura", recent_sales=[100, {"price": 100}])
    assert res["wholesale_benchmark_lkr"] == round(210 * 0.65 + 100 * 0.35, 2)


def test_trend_from_flat_history_is_stable_and_low(live_tomato):
    res = HistoricalTrendTool.run("Tomato", "Dambulla", 200.0)
    assert (res["moving_average_7d_lkr"], res["momentum_7d_percent"]) == (200.0, 0.0)
    assert (res["trend_direction"], res["volatility"]) == ("Stable", "Low")


def test_unreachable_api_returns_empty_snapshot(monkeypatch):
    monkeypatch.undo()  # restore the real functions, then break only the HTTP layer
    monkeypatch.setattr(dambulla_source, "_fetch_by_date", lambda d: None)
    monkeypatch.setitem(dambulla_source._snapshot_cache, "expires_at", 0.0)
    monkeypatch.setitem(dambulla_source._snapshot_cache, "entries", [])
    assert dambulla_source.get_latest_snapshot() == []
