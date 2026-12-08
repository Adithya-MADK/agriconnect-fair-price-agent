"""
Deterministic Price Bounds Validation.
Ensures AI-suggested fair price ranges fall within sane bounds of historical data
and economic consistency before any proposal is handed off to an officer.
"""

from typing import Any

from ..bands import spread_for

# How far above its volatility band a range may be before it is flagged.
SPREAD_TOLERANCE = 0.02
# Widest max/min ratio allowed at any volatility (the widest normal band, ±12%, is 1.27x).
MAX_SPREAD_RATIO = 1.30


class PriceBoundsValidator:
    """Validates suggested price range against historical data and business rules."""

    @staticmethod
    def validate(
        suggested_min: float,
        suggested_max: float,
        historical_ma_7d: float,
        claimed_grade: str,
        quantity: float,
        volatility: str | None = None,
    ) -> dict[str, Any]:
        passed = True
        failed_checks: list[str] = []
        flags: list[str] = []

        # Check 1: Non-negative and positive price values
        if suggested_min <= 0 or suggested_max <= 0:
            passed = False
            failed_checks.append("Suggested price values must be strictly greater than 0.")

        # Check 2: Max >= Min
        if suggested_max < suggested_min:
            passed = False
            failed_checks.append("Suggested maximum price cannot be lower than minimum price.")

        # Check 3: the range must not be wider than its volatility level justifies.
        # A flag (not a failure): the officer sees it and decides.
        if 0 < suggested_min <= suggested_max:
            half_spread = (suggested_max - suggested_min) / (suggested_max + suggested_min)
            ratio = suggested_max / suggested_min
            allowed = spread_for(volatility) + SPREAD_TOLERANCE if volatility else None
            if ratio > MAX_SPREAD_RATIO or (allowed is not None and half_spread > allowed + 1e-6):
                flags.append(
                    f"Price spread is wide (±{half_spread:.1%}, {ratio:.2f}x) for "
                    f"{volatility or 'unknown'} volatility. Officer review advised."
                )

        # Check 4: Historical sanity bounds (reject severe outliers: < 40% or > 220% of 7d MA)
        if historical_ma_7d > 0:
            lower_sane_bound = historical_ma_7d * 0.40
            upper_sane_bound = historical_ma_7d * 2.20

            if suggested_min < lower_sane_bound:
                passed = False
                failed_checks.append(
                    f"Outlier rejected: Minimum price LKR {suggested_min:.2f} is below sane historical floor "
                    f"(LKR {lower_sane_bound:.2f})."
                )

            if suggested_max > upper_sane_bound:
                passed = False
                failed_checks.append(
                    f"Outlier rejected: Maximum price LKR {suggested_max:.2f} exceeds sane historical ceiling "
                    f"(LKR {upper_sane_bound:.2f})."
                )

        # Check 5: Quantity positive check
        if quantity <= 0:
            passed = False
            failed_checks.append("Quantity must be greater than zero.")

        # Check 6: Grade premium check
        normalized_grade = claimed_grade.upper().strip()
        if normalized_grade not in ["A", "B", "C"]:
            flags.append(f"Non-standard grade '{claimed_grade}' provided. Baseline B assumed.")

        checks_performed = [
            "Positive price bounds check",
            "Max >= Min range consistency",
            "Spread width check against volatility band (cap 1.30x)",
            "Historical 7-day MA sanity bound (0.4x - 2.2x)",
            "Quantity validation",
            "Grade classification check",
        ]

        return {
            "passed": passed,
            "failed_checks": failed_checks,
            "flags": flags,
            "checks_performed": checks_performed,
            "summary": "Validation PASSED: Price range conforms to historical market bounds."
            if passed
            else f"Validation FAILED: {'; '.join(failed_checks)}",
        }
