"""Execute aggregate acceptance cases on exactly one selected physical server."""
from pathlib import Path

from . import checked_concat, ordered_group_cases, product_cases, profile_cases
from .fixture import fragments
from verify_aggregates import verify_postgres


def verify_server(family, client, env):
    engine = {"postgres": "PostgreSql", "mysql": "MySql", "mariadb": "MariaDb"}[family]
    with fragments() as sql:
        profile_cases.check(engine, Path(f"{sql}.{engine}.tsv"), client=client, env=env)
        product_cases.verify_family(str(sql) + ".product", engine, client, env)
        if family == "postgres":
            verify_postgres(sql, client, env)
        else:
            ordered_group_cases.verify(sql, engine, client=client, env=env)
            checked_concat.verify_family(sql, engine, client, env)
