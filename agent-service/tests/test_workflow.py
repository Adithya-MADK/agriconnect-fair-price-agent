"""Graph routing and the pause / approve / reject cycle."""

import pytest
from fastapi.testclient import TestClient
from langgraph.checkpoint.memory import MemorySaver

from fair_price.main import app
from fair_price.orchestration.graph import (
    PENDING,
    LangGraphCoordinator,
    WorkflowConflictError,
    WorkflowNotFoundError,
)

CONTEXT = {"cropName": "Tomato", "regionName": "Dambulla", "quantity": 500, "claimedGrade": "A"}


def start(coordinator, thread_id="t1"):
    return coordinator.start(thread_id, "price it", dict(CONTEXT))


def test_run_pauses_at_human_approval(live_tomato):
    coordinator = LangGraphCoordinator()
    result = start(coordinator)

    assert result["status"] == PENDING
    assert result["decision"] is None
    assert result["anomalyInvestigation"] is None  # confident and clean: standard route
    assert coordinator.graph.get_state(coordinator._config("t1")).next == ("human_approval",)


@pytest.mark.parametrize("action,status", [("approve", "Approved"), ("reject", "Rejected")])
def test_officer_decision_resumes_the_run(live_tomato, action, status):
    coordinator = LangGraphCoordinator()
    before = start(coordinator)
    after = coordinator.resume("t1", action, "officer-1", "checked")

    assert after["status"] == status
    assert after["decision"] == {"action": action, "officerId": "officer-1", "reason": "checked"}
    assert after["proposal"] == before["proposal"]  # the decision never changes the price


def test_paused_run_survives_a_new_coordinator(live_tomato):
    """Same checkpoint store, fresh process objects: what a service restart looks like."""
    store = MemorySaver()
    start(LangGraphCoordinator(store))
    assert LangGraphCoordinator(store).resume("t1", "approve", "officer-1")["status"] == "Approved"


def test_a_proposal_is_decided_only_once(live_tomato):
    coordinator = LangGraphCoordinator()
    start(coordinator)
    coordinator.resume("t1", "approve", "officer-1")
    with pytest.raises(WorkflowConflictError):
        coordinator.resume("t1", "reject", "officer-2", "late")
    with pytest.raises(WorkflowConflictError):
        start(coordinator)
    with pytest.raises(WorkflowNotFoundError):
        coordinator.resume("nope", "approve", "officer-1")


def test_low_confidence_is_escalated_but_still_waits_for_an_officer():
    result = start(LangGraphCoordinator())  # offline: placeholder benchmark
    assert result["status"] == PENDING
    assert "Low estimator confidence" in result["anomalyInvestigation"]["reasons"][-1]


def test_failed_validation_never_reaches_the_officer(live_tomato, monkeypatch):
    coordinator = LangGraphCoordinator()
    real = coordinator.fair_price_agent.estimate_price

    def absurd(**kwargs):
        return {**real(**kwargs), "suggestedPriceMin": 5000.0, "suggestedPriceMax": 6000.0}

    monkeypatch.setattr(coordinator.fair_price_agent, "estimate_price", absurd)
    result = start(coordinator)

    assert result["status"] == "RejectedByValidation"
    with pytest.raises(WorkflowConflictError):
        coordinator.resume("t1", "approve", "officer-1")


def test_workflow_endpoints(live_tomato):
    client = TestClient(app)
    body = {"threadId": "api-1", "listingContext": CONTEXT}

    assert client.post("/workflows", json=body).json()["status"] == PENDING
    assert client.post("/workflows", json=body).status_code == 409
    assert client.get("/workflows/api-1").json()["status"] == PENDING
    assert client.post("/workflows/api-1/reject", json={"officerId": "o"}).status_code == 422  # reason required
    assert client.post("/workflows/api-1/approve", json={"officerId": "o"}).json()["status"] == "Approved"
    assert client.post("/workflows/api-1/approve", json={"officerId": "o"}).status_code == 409
    assert client.get("/workflows/missing").status_code == 404
