import logging

import pytest

from fair_price.tools import dambulla_source
from fair_price.tools.crop_mapping import CROP_TO_PRODUCT

NAMES = ["King Coconut", "Coconut", "Potatoes - Import", "Potatoes - Nuwaraeliya", "Big Onion Import", "Lime"]


@pytest.fixture
def market(monkeypatch):
    snapshot = [dambulla_source.SnapshotEntry(i, n, None, 100, 120, "2026-01-01") for i, n in enumerate(NAMES)]
    monkeypatch.setattr(dambulla_source, "get_latest_snapshot", lambda: snapshot)


@pytest.mark.parametrize("crop,product", [("Coconut", "Coconut"), ("Potatoes", "Potatoes - Nuwaraeliya")])
def test_curated_mapping_beats_look_alikes(market, crop, product):
    match = dambulla_source.find_product(crop)
    assert (match.entry.name, match.method) == (product, "curated")


def test_mapped_product_missing_today_is_not_substituted(market):
    """Big Onion Lanka is absent: do not price it as the imported onion."""
    assert dambulla_source.find_product("Onions") is None


def test_crops_not_traded_there_are_never_guessed(market):
    assert CROP_TO_PRODUCT["tea (bop)"] is None
    assert dambulla_source.find_product("Tea (BOP)") is None


def test_unknown_crop_uses_logged_fuzzy_fallback(market, caplog):
    with caplog.at_level(logging.WARNING):
        match = dambulla_source.find_product("Sweet Lime")
    assert (match.entry.name, match.method) == ("Lime", "fuzzy_fallback")
    assert "Fuzzy-matched" in caplog.text
