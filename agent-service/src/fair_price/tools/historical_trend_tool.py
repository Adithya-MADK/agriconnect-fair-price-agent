"""
Historical Trend Tool (Read-only, scoped to Crop & Region).
Primary source: real historical daily price points from Dambulla DEC
(see dambulla_source.py), from which genuine 7/14/30-day moving averages and
momentum are computed. Reports an "unknown" trend when no
live product/history exists for the crop (e.g. rice, tea, cinnamon — staples
not traded at Dambulla DEC — or the live API is unreachable).
"""

from datetime import UTC, datetime
from typing import Any

from . import dambulla_source


def _moving_average(points: list[dambulla_source.HistoryPoint], window_days: int, latest_date: str) -> float | None:
    cutoff = _shift_iso_date(latest_date, -window_days)
    window = [p for p in points if cutoff <= p.date <= latest_date]
    if not window:
        return None
    avg = sum((p.min_price + p.max_price) / 2 for p in window) / len(window)
    return round(avg, 2)


def _shift_iso_date(iso_date: str, days: int) -> str:
    from datetime import date, timedelta

    y, m, d = (int(x) for x in iso_date.split("-"))
    return (date(y, m, d) + timedelta(days=days)).isoformat()


def _trend_direction(momentum_pct: float) -> str:
    return "Rising" if momentum_pct > 1.5 else ("Falling" if momentum_pct < -1.5 else "Stable")


def _change_since_previous_day(points: list[dambulla_source.HistoryPoint]) -> float | None:
    """Percent change between the last two published market days."""
    if len(points) < 2:
        return None
    previous = (points[-2].min_price + points[-2].max_price) / 2
    latest = (points[-1].min_price + points[-1].max_price) / 2
    return round((latest - previous) / previous * 100, 2) if previous else None


def _offline_trend(crop_name: str, current_benchmark_lkr: float) -> dict[str, Any]:
    """
    Used when there is no price history. It reports no movement because none was
    observed. Volatility is an assumption by crop category, used only to pick a range width.
    """
    crop_lower = crop_name.lower().strip()
    if any(k in crop_lower for k in ["tomato", "chili", "carrot", "leek", "cabbage"]):
        volatility = "Medium-High"
    elif any(k in crop_lower for k in ["rice", "tea", "coconut"]):
        volatility = "Low"
    else:
        volatility = "Medium"

    return {
        "moving_average_7d_lkr": current_benchmark_lkr,
        "moving_average_14d_lkr": current_benchmark_lkr,
        "moving_average_30d_lkr": current_benchmark_lkr,
        "momentum_7d_percent": 0.0,
        "change_24h_percent": None,
        "trend_direction": "Unknown",
        "volatility": volatility,
        "data_source": "offline_estimate",
    }


class HistoricalTrendTool:
    """Allow-listed read-only tool to look up historical trends and momentum."""

    name = "HistoricalTrendTool"
    description = (
        "Analyzes 7, 14 and 30 day moving averages, seasonal variance and price momentum for a given crop and region."
    )

    @staticmethod
    def run(crop_name: str, region_name: str, current_benchmark_lkr: float) -> dict[str, Any]:
        """
        Calculates moving averages and volatility for fair price anchoring, from
        real Dambulla DEC history when available, otherwise a labeled heuristic.
        """
        match = dambulla_source.find_product(crop_name)
        history = dambulla_source.get_price_history(match.entry.product_id, days=30) if match else None

        if history:
            latest_date = history[-1].date
            latest_mid = (history[-1].min_price + history[-1].max_price) / 2

            ma_7d = _moving_average(history, 7, latest_date) or current_benchmark_lkr
            ma_14d = _moving_average(history, 14, latest_date) or ma_7d
            ma_30d = _moving_average(history, 30, latest_date) or ma_14d

            momentum_pct = round(((latest_mid - ma_7d) / ma_7d) * 100, 2) if ma_7d else 0.0

            # Volatility from the coefficient of variation of the last 14 days of midpoints
            recent_mids = [
                (p.min_price + p.max_price) / 2 for p in history if p.date >= _shift_iso_date(latest_date, -14)
            ]
            if len(recent_mids) >= 3:
                mean_mid = sum(recent_mids) / len(recent_mids)
                variance = sum((m - mean_mid) ** 2 for m in recent_mids) / len(recent_mids)
                cv = (variance**0.5) / mean_mid if mean_mid else 0.0
                volatility = (
                    "High" if cv > 0.12 else ("Medium-High" if cv > 0.07 else ("Medium" if cv > 0.03 else "Low"))
                )
            else:
                volatility = "Medium"

            return {
                "crop": crop_name,
                "region": region_name,
                "moving_average_7d_lkr": ma_7d,
                "moving_average_14d_lkr": ma_14d,
                "moving_average_30d_lkr": ma_30d,
                "momentum_7d_percent": momentum_pct,
                "trend_direction": _trend_direction(momentum_pct),
                "change_24h_percent": _change_since_previous_day(history),
                "volatility": volatility,
                "data_source": "dambulla_dec_live",
                "data_points_used": len(history),
                "as_of_date": latest_date,
                "analysis_timestamp": datetime.now(UTC).isoformat(),
            }

        return {
            "crop": crop_name,
            "region": region_name,
            **_offline_trend(crop_name, current_benchmark_lkr),
            "analysis_timestamp": datetime.now(UTC).isoformat(),
        }
