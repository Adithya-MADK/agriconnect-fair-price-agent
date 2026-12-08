from conftest import TOMATO_ID, day

from fair_price.agents.fair_price_agent import FairPriceEstimationAgent
from fair_price.tools import dambulla_source
from fair_price.tools.historical_trend_tool import HistoricalTrendTool


def test_change24h_and_trend_come_from_history(live_tomato, monkeypatch):
    history = [dambulla_source.HistoryPoint(day(i), 90, 110) for i in range(5, 0, -1)]
    history.append(dambulla_source.HistoryPoint(day(0), 104, 126))  # midpoint 100 -> 115
    monkeypatch.setattr(
        dambulla_source, "get_price_history", lambda pid, days=30: history if pid == TOMATO_ID else None
    )

    res = HistoricalTrendTool.run("Tomato", "Dambulla", 115.0)

    assert res["change_24h_percent"] == 15.0
    assert res["trend_direction"] == "Rising"


def test_no_history_is_reported_as_unknown_not_invented():
    res = HistoricalTrendTool.run("Tomato", "Dambulla", 220.0)
    assert res["change_24h_percent"] is None
    assert res["momentum_7d_percent"] == 0.0
    assert res["trend_direction"] == "Unknown"


def test_placeholder_benchmark_gets_low_confidence_and_says_so():
    result = FairPriceEstimationAgent().estimate_price("Tomato", "Dambulla", 100, "A")
    assert result["benchmarkBasis"] == "generic_placeholder"
    assert result["confidence"] == 0.40
    assert "placeholder" in result["reasoningSummary"]
