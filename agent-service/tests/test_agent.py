import pytest

from fair_price.agents.fair_price_agent import FairPriceEstimationAgent
from fair_price.agents.llm_reasoning import _extract_text
from fair_price.llm.provider import get_chat_model


def estimate(**overrides):
    args = dict(crop_id="Tomato", region_id="Dambulla", quantity=500, claimed_grade="A")
    return FairPriceEstimationAgent().estimate_price(**{**args, **overrides})


def test_tomato_worked_example(live_tomato):
    """
    wholesale 200.00 -> farmgate 200 * 0.88 = 176.00
    centre = 176 * 1.15 (grade A) * 0.98 (>=300 kg) * 1.0 (flat) = 198.35
    flat history -> Low volatility -> +/-7%  =>  184.47 to 212.24
    """
    result = estimate()

    assert result["benchmarkWholesale"] == 200.0
    assert result["farmgateBaseline"] == 176.0
    assert (result["suggestedPriceMin"], result["suggestedPriceMax"]) == (184.47, 212.24)
    assert result["dataSource"] == "dambulla_dec_live"
    assert result["confidence"] == 0.97
    assert "[deterministic estimate, dambulla_dec_live data]" in result["reasoningSummary"]


def test_offline_estimate_is_labelled_and_less_confident():
    result = estimate()
    assert result["dataSource"] == "offline_estimate"
    assert result["confidence"] < 0.75


def test_mock_provider_creates_no_model():
    assert get_chat_model() is None


def test_llm_never_sets_the_price(live_tomato, monkeypatch):
    class FakeModel:
        def invoke(self, prompt):
            return type("R", (), {"content": "Charge LKR 9999."})()

    monkeypatch.setattr("fair_price.agents.llm_reasoning.get_chat_model", lambda: FakeModel())
    result = estimate()
    assert result["reasoningSummary"] == "Charge LKR 9999."
    assert (result["suggestedPriceMin"], result["suggestedPriceMax"]) == (184.47, 212.24)


def test_llm_failure_falls_back_to_template(monkeypatch):
    def broken():
        raise RuntimeError("quota exceeded")

    monkeypatch.setattr("fair_price.agents.llm_reasoning.get_chat_model", broken)
    assert "deterministic estimate" in estimate()["reasoningSummary"]


def test_extract_text_handles_block_content():
    assert _extract_text([{"type": "text", "text": "hi "}, "there"]) == "hi there"
    assert _extract_text(None) is None


@pytest.mark.parametrize("volatility,half", [("Low", 0.07), ("Medium", 0.09), ("Medium-High", 0.10), ("High", 0.12)])
def test_spread_follows_volatility_level(monkeypatch, volatility, half):
    def trend(**kwargs):
        return {
            "volatility": volatility,
            "momentum_7d_percent": 0.0,
            "trend_direction": "Stable",
            "change_24h_percent": 0.0,
            "moving_average_7d_lkr": 220.0,
            "data_source": "offline_estimate",
        }

    agent = FairPriceEstimationAgent()
    monkeypatch.setattr(agent.trend_tool, "run", trend)
    result = agent.estimate_price(crop_id="x", region_id="y", quantity=100, claimed_grade="B")
    centre = result["farmgateBaseline"]
    assert result["suggestedPriceMax"] == round(centre * (1 + half), 2)
    assert result["suggestedPriceMin"] == round(centre * (1 - half), 2)
