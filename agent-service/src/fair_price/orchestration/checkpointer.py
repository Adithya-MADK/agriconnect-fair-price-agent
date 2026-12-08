"""
Where paused workflows live.

With CHECKPOINT_DB_URL set they are stored in Postgres, so a proposal waiting for
an officer survives a restart. Without it they are kept in memory (tests, local dev).
"""

import logging
import os

from langgraph.checkpoint.base import BaseCheckpointSaver
from langgraph.checkpoint.memory import MemorySaver

logger = logging.getLogger(__name__)


def create_checkpointer() -> BaseCheckpointSaver:
    url = os.getenv("CHECKPOINT_DB_URL")
    if not url:
        logger.warning("CHECKPOINT_DB_URL is not set: paused workflows will not survive a restart.")
        return MemorySaver()

    from langgraph.checkpoint.postgres import PostgresSaver
    from psycopg.rows import dict_row
    from psycopg_pool import ConnectionPool

    pool = ConnectionPool(
        url,
        kwargs={"autocommit": True, "prepare_threshold": 0, "row_factory": dict_row},
        open=True,
        check=ConnectionPool.check_connection,  # replace connections a database restart has killed
    )
    saver = PostgresSaver(pool)
    saver.setup()
    return saver
