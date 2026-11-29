"""Check atomic PostgreSQL table changes and constraint owner resolution on the selected service."""
import json
from pathlib import Path
import subprocess
import uuid

from ddl_public_profiles import verify_constraint_owners
from native_fixture import published
from table_profile_checks import postgres_column_changes, verify_postgres_column_change, verify_postgres_table_blocks


def verify_server(family, client, env):
    project = Path(__file__).with_name("Korda.Orm.Ddl.Tests.csproj")
    with published(project) as (work, binary):
        directory = work / "postgres-table-rules"
        subprocess.run([binary, "--postgres-table-rules", directory], check=True)
        trace = json.loads((directory / "table-capabilities.json").read_text())

        def execute(sql):
            return subprocess.run([*client, "-XqAt", "-v", "ON_ERROR_STOP=1"], input=sql, env=env, text=True,
                                  stdout=subprocess.PIPE, check=True).stdout.splitlines()

        verify_postgres_column_change(postgres_column_changes(trace), execute)
        verify_postgres_table_blocks({row["id"]: row for row in trace}, execute, directory)
        schema = "korda_constraints_" + uuid.uuid4().hex
        verify_constraint_owners(execute, f"BEGIN; CREATE SCHEMA {schema}; SET LOCAL search_path={schema};")
        print("PostgreSQL atomic column changes, conditional locks, index names and constraint owners verified.", flush=True)
