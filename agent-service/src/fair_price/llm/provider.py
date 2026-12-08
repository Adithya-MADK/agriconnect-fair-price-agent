"""
LLM provider selection. The default is "mock": no model is created, no network
call is made, and callers use their deterministic template instead.
"""

import os
from typing import Any


def provider_name() -> str:
    return os.getenv("LLM_PROVIDER", "mock").strip().lower() or "mock"


def get_chat_model() -> Any | None:
    """Returns a chat model for LLM_PROVIDER, or None for mock / missing API key."""
    provider = provider_name()

    if provider == "gemini" and os.getenv("GEMINI_API_KEY"):
        from langchain_google_genai import ChatGoogleGenerativeAI

        return ChatGoogleGenerativeAI(
            model=os.getenv("DEFAULT_MODEL") or "gemini-1.5-flash",
            google_api_key=os.getenv("GEMINI_API_KEY"),
            temperature=0.3,
        )

    if provider == "openai" and os.getenv("OPENAI_API_KEY"):
        from langchain_openai import ChatOpenAI

        return ChatOpenAI(
            model=os.getenv("DEFAULT_MODEL") or "gpt-4o-mini",
            api_key=os.getenv("OPENAI_API_KEY"),
            temperature=0.3,
        )

    return None
