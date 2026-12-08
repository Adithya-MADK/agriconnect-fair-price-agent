from fair_price.validation.price_bounds_validator import PriceBoundsValidator


def validate(**overrides):
    args = dict(suggested_min=90, suggested_max=110, historical_ma_7d=100, claimed_grade="A", quantity=100)
    return PriceBoundsValidator.validate(**{**args, **overrides})


def test_sane_range_passes():
    result = validate()
    assert result["passed"] and not result["flags"]


def test_outliers_and_bad_input_fail():
    assert not validate(suggested_min=30)["passed"]
    assert not validate(suggested_max=230)["passed"]
    assert not validate(suggested_min=120, suggested_max=100)["passed"]
    assert not validate(quantity=0)["passed"]
    assert not validate(suggested_min=0)["passed"]


def test_non_standard_grade_is_flagged():
    assert "Non-standard grade" in validate(claimed_grade="Z")["flags"][0]


def test_wide_spread_flag_can_trigger():
    """±12% on a Medium crop is exactly what the old substring bug could produce."""
    result = validate(suggested_min=88, suggested_max=112, volatility="Medium")
    assert result["passed"]
    assert "Price spread is wide" in result["flags"][0]


def test_range_matching_its_band_is_not_flagged():
    for volatility, half in [("Low", 7), ("Medium", 9), ("Medium-High", 10), ("High", 12)]:
        assert not validate(suggested_min=100 - half, suggested_max=100 + half, volatility=volatility)["flags"]


def test_absolute_ratio_cap_applies_without_volatility():
    assert validate(suggested_min=80, suggested_max=120)["flags"]
