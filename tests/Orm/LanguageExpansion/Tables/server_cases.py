"""Verify the checked integer wire metadata for the service selected by the package job."""
from pathlib import Path
import subprocess

from native_fixture import published
from .narrow_values import verify


def verify_server(family, client, env):
    here = Path(__file__).resolve().parent
    engine, profile = {"postgres": ("PostgreSql", "postgresql-18"), "mysql": ("MySql", "mysql-8.4"),
                       "mariadb": ("MariaDb", "mariadb-11.8")}[family]
    profiles = here.parents[3] / "src/Orm/Language/Catalog/profiles"
    flags = ["-X", "-qAt", "-F", "|", "-v", "ON_ERROR_STOP=1"] if family == "postgres" else ["-N", "-B", "--raw"]
    with published(here / "Tables.csproj") as (work, binary):
        sql = work / family
        subprocess.run([binary, "--checked-values", profiles / (profile + ".json"), sql], check=True)
        verify(sql, engine, [*client, *flags], env)
