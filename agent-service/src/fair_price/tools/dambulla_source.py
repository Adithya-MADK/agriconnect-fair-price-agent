"""
Live market data source: Dambulla Dedicated Economic Centre (DEC) public price API.

Dambulla DEC publishes real daily wholesale min/max prices for ~90 vegetable
and fruit lines at https://dambulladec.com/home-dailyprice. Its backend exposes
two public (unauthenticated) endpoints that this module wraps:

  GET /api/prices/by-date/{YYYY-MM-DD}      -> today's/a day's price snapshot
  GET /api/prices/product/{id}/chart        -> full historical time series for one product

Both are best-effort: network failures, rate limits, or an unpublished day
must never crash a price estimate. Every public function here returns None
on failure so callers can fall back to the static heuristic benchmarks.
"""

from __future__ import annotations

import logging
import time
from concurrent.futures import ThreadPoolExecutor
from dataclasses import dataclass
from datetime import date, timedelta

import httpx

from .crop_mapping import CROP_TO_PRODUCT

logger = logging.getLogger(__name__)

BASE_URL = "https://api.dambulladec.com/api"
PAGE_SIZE = 100  # the API rejects anything larger
MAX_PAGES = 5
HISTORY_WORKERS = 8
REQUEST_TIMEOUT_SECONDS = 4.0
SNAPSHOT_LOOKBACK_DAYS = 10  # how far back to search for the last published market day
SNAPSHOT_CACHE_TTL_SECONDS = 6 * 60 * 60  # 6 hours
FAILURE_CACHE_TTL_SECONDS = 60  # retry soon after an outage
HISTORY_CACHE_TTL_SECONDS = 6 * 60 * 60

_HEADERS = {"User-Agent": "fair-price-agent/1.0 (market data client)"}


@dataclass
class SnapshotEntry:
    product_id: int
    name: str
    product_type: str | None
    min_price: float
    max_price: float
    as_of_date: str


@dataclass
class ProductMatch:
    entry: SnapshotEntry
    method: str  # "curated" or "fuzzy_fallback"


@dataclass
class HistoryPoint:
    date: str
    min_price: float
    max_price: float


# ── Tiny in-process TTL caches (no external cache infra needed for this scale) ──
_snapshot_cache: dict[str, object] = {"expires_at": 0.0, "entries": []}
_history_cache: dict[int, dict[str, object]] = {}


def _normalize(text: str | None) -> str:
    if not text:
        return ""
    return text.lower().strip().replace("-", " ").replace("_", " ")


def _fetch_by_date(day: date) -> list[dict] | None:
    """All of one day's records, following the API's pagination (max 100 per page)."""
    records: list[dict] = []
    try:
        with httpx.Client(timeout=REQUEST_TIMEOUT_SECONDS, headers=_HEADERS) as client:
            for page in range(1, MAX_PAGES + 1):
                resp = client.get(
                    f"{BASE_URL}/prices/by-date/{day.isoformat()}", params={"limit": PAGE_SIZE, "page": page}
                )
                if resp.status_code != 200:
                    logger.warning("Dambulla DEC returned HTTP %s for %s", resp.status_code, day)
                    return None
                body = resp.json()
                data = body.get("data", [])
                if not isinstance(data, list):
                    return None
                records.extend(data)
                if not (body.get("pagination") or {}).get("hasNextPage"):
                    break
    except (httpx.HTTPError, ValueError) as err:
        logger.warning("Dambulla DEC unreachable: %s", err)
        return None
    return records


def get_latest_snapshot() -> list[SnapshotEntry]:
    """
    Returns the most recently published day's price list across all Dambulla DEC
    products, walking backward up to SNAPSHOT_LOOKBACK_DAYS if today isn't published
    yet (the market publishes prices with a delay and skips non-trading days).
    Cached in-process for SNAPSHOT_CACHE_TTL_SECONDS. Returns [] if the live source
    is unreachable or has no recent data — callers must treat that as "no live data".
    """
    now = time.time()
    if now < _snapshot_cache["expires_at"]:
        return _snapshot_cache["entries"]  # type: ignore[return-value]

    entries: list[SnapshotEntry] = []
    today = date.today()
    for offset in range(SNAPSHOT_LOOKBACK_DAYS):
        day = today - timedelta(days=offset)
        records = _fetch_by_date(day)
        if records is None:
            break  # source is down: do not spend a timeout on every earlier day
        if not records:
            continue
        for rec in records:
            product = rec.get("product") or {}
            pid = product.get("id")
            min_p = rec.get("min_price")
            max_p = rec.get("max_price")
            if pid is None or min_p is None or max_p is None:
                continue
            entries.append(
                SnapshotEntry(
                    product_id=pid,
                    name=(product.get("name") or "").strip(),
                    product_type=product.get("type"),
                    min_price=float(min_p),
                    max_price=float(max_p),
                    as_of_date=rec.get("date") or day.isoformat(),
                )
            )
        if entries:
            break  # found the most recent published market day

    _snapshot_cache["entries"] = entries
    ttl = SNAPSHOT_CACHE_TTL_SECONDS if entries else FAILURE_CACHE_TTL_SECONDS
    _snapshot_cache["expires_at"] = now + ttl
    return entries


def _singularize(word: str) -> str:
    """Cheap English de-pluralization — good enough for produce names
    ("Carrots" -> "Carrot", "Tomatoes" -> "Tomatoe"[sic, still matches "tomato"
    via substring below], "Potatoes" -> "Potatoe")."""
    if len(word) > 3 and word.endswith("es"):
        return word[:-2]
    if len(word) > 3 and word.endswith("s") and not word.endswith("ss"):
        return word[:-1]
    return word


def _tokens(text: str) -> list[str]:
    return [t for t in text.replace("-", " ").split(" ") if t]


def find_product(crop_name: str) -> ProductMatch | None:
    """
    Resolves a crop to a product in the latest snapshot.

    Crops in CROP_TO_PRODUCT use exactly that product, or nothing. Only unknown
    crops fall back to name similarity, which is logged and reported to the caller.
    """
    c_key = _normalize(crop_name)
    snapshot = get_latest_snapshot()
    if not c_key or not snapshot:
        return None

    if c_key in CROP_TO_PRODUCT:
        wanted = CROP_TO_PRODUCT[c_key]
        if wanted is None:
            return None
        entry = next((e for e in snapshot if _normalize(e.name) == _normalize(wanted)), None)
        return ProductMatch(entry, "curated") if entry else None

    entry = _fuzzy_match(c_key, snapshot)
    if entry is None:
        return None
    logger.warning("Fuzzy-matched unmapped crop %r to Dambulla product %r", crop_name, entry.name)
    return ProductMatch(entry, "fuzzy_fallback")


def _fuzzy_match(c_key: str, snapshot: list[SnapshotEntry]) -> SnapshotEntry | None:
    """Whole-string containment first, then any shared de-pluralised word."""
    for entry in snapshot:
        e_key = _normalize(entry.name)
        if e_key and (e_key in c_key or c_key in e_key):
            return entry

    c_tokens = {_singularize(t) for t in _tokens(c_key)}
    for entry in snapshot:
        if c_tokens & {_singularize(t) for t in _tokens(_normalize(entry.name))}:
            return entry
    return None


def get_price_history(product_id: int, days: int = 30) -> list[HistoryPoint] | None:
    """
    Fetches the full price history for a Dambulla DEC product and returns the
    most recent `days` calendar days' worth of points, sorted oldest-to-newest.
    Cached per product for HISTORY_CACHE_TTL_SECONDS. Returns None on network
    failure (distinct from "[]", which means the product genuinely has no history).
    """
    now = time.time()
    cached = _history_cache.get(product_id)
    if cached and now < cached["expires_at"]:  # type: ignore[index]
        return cached["points"]  # type: ignore[index]

    try:
        with httpx.Client(timeout=REQUEST_TIMEOUT_SECONDS, headers=_HEADERS) as client:
            resp = client.get(f"{BASE_URL}/prices/product/{product_id}/chart")
            if resp.status_code != 200:
                return None
            raw = resp.json()
            if not isinstance(raw, list):
                return None
    except (httpx.HTTPError, ValueError):
        return None

    points: list[HistoryPoint] = []
    for rec in raw:
        d = rec.get("date")
        min_p = rec.get("min_price")
        max_p = rec.get("max_price")
        if d is None or min_p is None or max_p is None:
            continue
        points.append(HistoryPoint(date=d, min_price=float(min_p), max_price=float(max_p)))

    points.sort(key=lambda p: p.date)

    cutoff = (date.today() - timedelta(days=days)).isoformat()
    recent = [p for p in points if p.date >= cutoff]

    _history_cache[product_id] = {"points": recent, "expires_at": now + HISTORY_CACHE_TTL_SECONDS}
    return recent


def prefetch_histories(crop_names: list[str], days: int = 30) -> None:
    """Warms the history cache in parallel, so a many-crop page is not fetched one by one."""
    ids = {match.entry.product_id for name in crop_names if (match := find_product(name))}
    if ids:
        with ThreadPoolExecutor(max_workers=HISTORY_WORKERS) as pool:
            list(pool.map(lambda product_id: get_price_history(product_id, days), ids))
