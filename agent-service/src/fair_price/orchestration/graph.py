"""
LangGraph coordinator for one price proposal.

    planner -> fair_price_agent -> deterministic_validator
        validation failed      -> rejected_by_guardrail -> END
        flags / low confidence -> anomaly_investigation -> human_approval
        otherwise              ->                          human_approval -> finalize -> END

human_approval calls interrupt(): the run stops there, its state is saved by the
checkpointer under the thread id, and it continues only when an officer resumes it.
"""

import threading
from datetime import UTC, datetime
from typing import Any, TypedDict

from langgraph.checkpoint.base import BaseCheckpointSaver
from langgraph.checkpoint.memory import MemorySaver
from langgraph.graph import END, StateGraph
from langgraph.types import Command, interrupt

from ..agents.fair_price_agent import FairPriceEstimationAgent
from ..validation.price_bounds_validator import PriceBoundsValidator

PENDING = "PendingOfficerApproval"
APPROVED = "Approved"
REJECTED = "Rejected"
REJECTED_BY_VALIDATION = "RejectedByValidation"
LOW_CONFIDENCE = 0.65


class WorkflowNotFoundError(Exception):
    pass


class WorkflowConflictError(Exception):
    """The workflow exists but is not in a state that allows this action."""


class CoordinatorState(TypedDict, total=False):
    objective_text: str
    trigger_entity_id: str | None
    listing_context: dict[str, Any]
    plan_steps: list[dict[str, Any]]
    tool_call_log: list[dict[str, Any]]
    fair_price_result: dict[str, Any]
    validation_result: dict[str, Any]
    anomaly_investigation: dict[str, Any] | None
    decision: dict[str, Any]
    approval_status: str
    updated_at: str


def _with_step_status(state: CoordinatorState, steps: list[int], status: str) -> list[dict[str, Any]]:
    """A copy of the plan with the given steps (1-based) marked. State is never mutated in place."""
    return [{**s, "status": status} if s["step"] in steps else dict(s) for s in state.get("plan_steps", [])]


class LangGraphCoordinator:
    def __init__(self, checkpointer: BaseCheckpointSaver | None = None):
        self.fair_price_agent = FairPriceEstimationAgent()
        self.validator = PriceBoundsValidator()
        self.graph = self._build_graph(checkpointer or MemorySaver())
        self._lock = threading.Lock()  # one decision at a time, so a proposal is decided once

    def _build_graph(self, checkpointer: BaseCheckpointSaver):
        workflow = StateGraph(CoordinatorState)
        workflow.add_node("planner", self._planner_node)
        workflow.add_node("fair_price_agent", self._fair_price_node)
        workflow.add_node("deterministic_validator", self._validation_node)
        workflow.add_node("anomaly_investigation", self._anomaly_investigation_node)
        workflow.add_node("human_approval", self._human_approval_node)
        workflow.add_node("finalize", self._finalize_node)
        workflow.add_node("rejected_by_guardrail", self._guardrail_rejection_node)

        workflow.set_entry_point("planner")
        workflow.add_edge("planner", "fair_price_agent")
        workflow.add_edge("fair_price_agent", "deterministic_validator")
        workflow.add_conditional_edges(
            "deterministic_validator",
            self._route_after_validation,
            {"failed": "rejected_by_guardrail", "escalate": "anomaly_investigation", "standard": "human_approval"},
        )
        workflow.add_edge("anomaly_investigation", "human_approval")
        workflow.add_edge("human_approval", "finalize")
        workflow.add_edge("finalize", END)
        workflow.add_edge("rejected_by_guardrail", END)
        return workflow.compile(checkpointer=checkpointer)

    # ── Routing ──────────────────────────────────────────────────────────

    @staticmethod
    def _route_after_validation(state: CoordinatorState) -> str:
        validation = state["validation_result"]
        if not validation["passed"]:
            return "failed"
        if validation["flags"] or state["fair_price_result"]["confidence"] < LOW_CONFIDENCE:
            return "escalate"
        return "standard"

    # ── Nodes ────────────────────────────────────────────────────────────

    def _planner_node(self, state: CoordinatorState) -> dict[str, Any]:
        names = [
            "Market lookup and price history",
            "Fair price range estimation",
            "Deterministic bounds validation",
            "Officer approval",
        ]
        return {"plan_steps": [{"step": i, "name": n, "status": "planned"} for i, n in enumerate(names, 1)]}

    def _fair_price_node(self, state: CoordinatorState) -> dict[str, Any]:
        ctx = state["listing_context"]
        result = self.fair_price_agent.estimate_price(
            crop_id=str(ctx.get("cropId") or ctx["cropName"]),
            region_id=str(ctx.get("regionId") or ctx["regionName"]),
            quantity=float(ctx["quantity"]),
            claimed_grade=str(ctx.get("claimedGrade", "B")),
            recent_sale_data=ctx.get("recentSaleData") or [],
            crop_name=ctx.get("cropName"),
            region_name=ctx.get("regionName"),
        )
        tool_log = result.pop("toolCallLog", [])
        return {
            "fair_price_result": result,
            "tool_call_log": tool_log,
            "plan_steps": _with_step_status(state, [1, 2], "completed"),
        }

    def _validation_node(self, state: CoordinatorState) -> dict[str, Any]:
        price = state["fair_price_result"]
        ctx = state["listing_context"]
        validation = self.validator.validate(
            suggested_min=price["suggestedPriceMin"],
            suggested_max=price["suggestedPriceMax"],
            historical_ma_7d=price["historicalMa7d"],
            claimed_grade=str(ctx.get("claimedGrade", "B")),
            quantity=float(ctx["quantity"]),
            volatility=price.get("volatility"),
        )
        status = "completed" if validation["passed"] else "failed"
        return {"validation_result": validation, "plan_steps": _with_step_status(state, [3], status)}

    def _anomaly_investigation_node(self, state: CoordinatorState) -> dict[str, Any]:
        """Collects the reasons for extra scrutiny. It never changes the price."""
        reasons = list(state["validation_result"]["flags"])
        confidence = state["fair_price_result"]["confidence"]
        if confidence < LOW_CONFIDENCE:
            reasons.append(f"Low estimator confidence ({confidence:.0%}).")
        return {
            "anomaly_investigation": {
                "escalated": True,
                "reasons": reasons,
                "recommendation": "Approve only after manually cross-checking the reasons below.",
            }
        }

    def _human_approval_node(self, state: CoordinatorState) -> dict[str, Any]:
        # interrupt() stops the graph here. On resume this node runs again from the top and
        # interrupt() returns the officer's decision, so nothing with side effects may precede it.
        decision = interrupt({"proposal": state["fair_price_result"], "anomaly": state.get("anomaly_investigation")})
        return {"decision": decision}

    def _finalize_node(self, state: CoordinatorState) -> dict[str, Any]:
        approved = state["decision"]["action"] == "approve"
        return {
            "approval_status": APPROVED if approved else REJECTED,
            "plan_steps": _with_step_status(state, [4], "approved" if approved else "rejected"),
            "updated_at": datetime.now(UTC).isoformat(),
        }

    def _guardrail_rejection_node(self, state: CoordinatorState) -> dict[str, Any]:
        """A range that fails a hard check is never put in front of an officer."""
        return {
            "approval_status": REJECTED_BY_VALIDATION,
            "plan_steps": _with_step_status(state, [4], "skipped"),
            "updated_at": datetime.now(UTC).isoformat(),
        }

    # ── Public API ───────────────────────────────────────────────────────

    def start(
        self,
        thread_id: str,
        objective_text: str,
        listing_context: dict[str, Any],
        trigger_entity_id: str | None = None,
    ) -> dict[str, Any]:
        config = self._config(thread_id)
        with self._lock:
            if self.graph.get_state(config).values:
                raise WorkflowConflictError(f"Workflow {thread_id} already exists.")
            self.graph.invoke(
                {
                    "objective_text": objective_text,
                    "trigger_entity_id": trigger_entity_id,
                    "listing_context": listing_context,
                },
                config,
            )
        return self.get(thread_id)

    def get(self, thread_id: str) -> dict[str, Any]:
        snapshot = self.graph.get_state(self._config(thread_id))
        values = snapshot.values
        if not values:
            raise WorkflowNotFoundError(f"Workflow {thread_id} not found.")
        paused = "human_approval" in snapshot.next
        return {
            "threadId": thread_id,
            "status": PENDING if paused else values.get("approval_status", "Running"),
            "proposal": values.get("fair_price_result"),
            "validation": values.get("validation_result"),
            "anomalyInvestigation": values.get("anomaly_investigation"),
            "decision": values.get("decision"),
            "planSteps": values.get("plan_steps", []),
            "toolCallLog": values.get("tool_call_log", []),
        }

    def resume(self, thread_id: str, action: str, officer_id: str, reason: str | None = None) -> dict[str, Any]:
        if action not in ("approve", "reject"):
            raise ValueError(f"Unknown action {action!r}")
        with self._lock:
            current = self.get(thread_id)
            if current["status"] != PENDING:
                raise WorkflowConflictError(f"Workflow {thread_id} is {current['status']}, not awaiting approval.")
            decision = {"action": action, "officerId": officer_id, "reason": reason}
            self.graph.invoke(Command(resume=decision), self._config(thread_id))
        return self.get(thread_id)

    @staticmethod
    def _config(thread_id: str) -> dict[str, Any]:
        return {"configurable": {"thread_id": thread_id}}
