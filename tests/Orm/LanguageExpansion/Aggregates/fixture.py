"""Emit the aggregate fixture's SQL once per Native AOT package run."""
from contextlib import contextmanager
from pathlib import Path
import subprocess

from native_fixture import published


@contextmanager
def fragments():
    with published(Path(__file__).with_name("Aggregates.csproj")) as (work, binary):
        sql = work / "fragments"
        ready = work / "emitted"
        if not ready.exists():
            subprocess.run([binary, sql], check=True)
            ready.touch()
        yield sql
