"""
Single source of truth for how wide a price range should be.

The agent uses it to build the range and the validator uses it to check the range,
so the two can never silently disagree.
"""

# Half-width of the suggested range, as a fraction of its centre, per volatility level.
SPREAD_BY_VOLATILITY: dict[str, float] = {
    "Low": 0.07,
    "Medium": 0.09,
    "Medium-High": 0.10,
    "High": 0.12,
}
DEFAULT_SPREAD = SPREAD_BY_VOLATILITY["Medium"]


def spread_for(volatility: str) -> float:
    return SPREAD_BY_VOLATILITY.get(volatility, DEFAULT_SPREAD)
