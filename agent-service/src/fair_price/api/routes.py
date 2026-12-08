"""
HTTP routes: a one-off fair-price estimate, and the approval workflow (start, inspect, approve, reject).
This service is internal: only the C# API calls it.
"""

import os
from functools import lru_cache
from typing import Any

from fastapi import APIRouter, Depends, Header, HTTPException
from pydantic import BaseModel, Field

from ..agents.fair_price_agent import FairPriceEstimationAgent
from ..orchestration.checkpointer import create_checkpointer
from ..orchestration.graph import LangGraphCoordinator, WorkflowConflictError, WorkflowNotFoundError


def verify_internal_secret(x_internal_api_secret: str | None = Header(default=None)):
    """
    This service is internal-only, but anyone who can reach its URL could call it.
    Require a shared secret header, set via INTERNAL_API_SECRET, from the .NET
    backend on every call. If INTERNAL_API_SECRET isn't configured (e.g. a bare
    local dev run), the check is skipped so `uv run uvicorn ...` still works
    out of the box — set it in any shared/deployed environment.
    """
    expected = os.getenv("INTERNAL_API_SECRET")
    if not expected:
        return
    if x_internal_api_secret != expected:
        raise HTTPException(status_code=401, detail="Missing or invalid internal API secret.")


router = APIRouter(dependencies=[Depends(verify_internal_secret)])

# Singletons for agent and coordinator
fair_price_agent = FairPriceEstimationAgent()


@lru_cache
def get_coordinator() -> LangGraphCoordinator:
    """Built on first use, so importing the app never needs a database."""
    return LangGraphCoordinator(create_checkpointer())


# --- Pydantic Request / Response Models ---
class FairPriceRequest(BaseModel):
    cropId: str = Field(..., description="Unique ID or name of the crop")
    regionId: str = Field(..., description="Unique ID or name of the region")
    quantity: float = Field(..., gt=0, description="Quantity in designated unit")
    claimedGrade: str = Field(default="A", description="Claimed quality grade (A, B, C)")
    recentSaleData: list[Any] | None = Field(default=[], description="Recent transaction prices or sale records")
    cropName: str | None = None
    regionName: str | None = None


class ListingContext(BaseModel):
    cropName: str = Field(..., min_length=1)
    regionName: str = Field(..., min_length=1)
    quantity: float = Field(..., gt=0)
    claimedGrade: str = "B"
    cropId: str | None = None
    regionId: str | None = None
    recentSaleData: list[Any] = Field(default_factory=list)


class StartWorkflowRequest(BaseModel):
    threadId: str = Field(..., min_length=1, description="Caller-chosen id used to resume later")
    objectiveText: str = "Propose a fair price for a new listing"
    triggerEntityId: str | None = None
    listingContext: ListingContext


class ApproveRequest(BaseModel):
    officerId: str = Field(..., min_length=1)
    reason: str | None = None


class RejectRequest(BaseModel):
    officerId: str = Field(..., min_length=1)
    reason: str = Field(..., min_length=1)


@router.post("/agents/fair-price")
def get_fair_price_estimation(request: FairPriceRequest):
    """
    Component A: Fair-Price Estimation Agent endpoint.
    Contract:
      Input: { cropId, regionId, quantity, claimedGrade, recentSaleData[] }
      Output: { suggestedPriceMin, suggestedPriceMax, confidence, reasoningSummary }
    """
    try:
        result = fair_price_agent.estimate_price(
            crop_id=request.cropId,
            region_id=request.regionId,
            quantity=request.quantity,
            claimed_grade=request.claimedGrade,
            recent_sale_data=request.recentSaleData,
            crop_name=request.cropName,
            region_name=request.regionName,
        )
        return {
            "cropId": request.cropId,
            "regionId": request.regionId,
            "claimedGrade": request.claimedGrade,
            "suggestedPriceMin": result["suggestedPriceMin"],
            "suggestedPriceMax": result["suggestedPriceMax"],
            "confidence": result["confidence"],
            "reasoningSummary": result["reasoningSummary"],
            "benchmarkWholesale": result["benchmarkWholesale"],
            "farmgateBaseline": result["farmgateBaseline"],
            "momentumPercent": result["momentumPercent"],
            "trendDirection": result["trendDirection"],
            "dataSource": result["dataSource"],
            "benchmarkBasis": result["benchmarkBasis"],
            "matchedProduct": result["matchedProduct"],
            "matchMethod": result["matchMethod"],
            "change24hPercent": result["change24hPercent"],
            "toolCallLog": result["toolCallLog"],
        }
    except Exception as e:
        raise HTTPException(status_code=500, detail=f"Fair-Price Agent error: {e}") from e


@router.post("/workflows", status_code=201)
def start_workflow(request: StartWorkflowRequest):
    """Runs the graph until it pauses for the officer (or a guardrail rejects the range)."""
    try:
        return get_coordinator().start(
            thread_id=request.threadId,
            objective_text=request.objectiveText,
            listing_context=request.listingContext.model_dump(),
            trigger_entity_id=request.triggerEntityId,
        )
    except WorkflowConflictError as e:
        raise HTTPException(status_code=409, detail=str(e)) from e


@router.get("/workflows/{thread_id}")
def get_workflow(thread_id: str):
    try:
        return get_coordinator().get(thread_id)
    except WorkflowNotFoundError as e:
        raise HTTPException(status_code=404, detail=str(e)) from e


def _resume(thread_id: str, action: str, officer_id: str, reason: str | None):
    try:
        return get_coordinator().resume(thread_id, action, officer_id, reason)
    except WorkflowNotFoundError as e:
        raise HTTPException(status_code=404, detail=str(e)) from e
    except WorkflowConflictError as e:
        raise HTTPException(status_code=409, detail=str(e)) from e


@router.post("/workflows/{thread_id}/approve")
def approve_workflow(thread_id: str, request: ApproveRequest):
    return _resume(thread_id, "approve", request.officerId, request.reason)


@router.post("/workflows/{thread_id}/reject")
def reject_workflow(thread_id: str, request: RejectRequest):
    return _resume(thread_id, "reject", request.officerId, request.reason)
