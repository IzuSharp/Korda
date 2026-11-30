"""Check the public renderer against the physical storage metadata of one server."""
from pathlib import Path
import subprocess
from uuid import uuid4

from native_fixture import published

HERE = Path(__file__).resolve().parent
PROJECT = HERE.parents[1] / "Rendering/Korda.Orm.Rendering.Tests.csproj"
FAMILIES = {"postgres": "PostgreSql", "mysql": "MySql", "mariadb": "MariaDb"}


def verify_server(family, client, env):
    with published(PROJECT, "Korda.Orm.Rendering.Tests") as (work, binary):
        directory = work / family
        directory.mkdir(exist_ok=True)
        suffix = uuid4().hex
        table_name = "x01_storage" + suffix
        view_name = "x01_rows" + suffix
        subprocess.run([binary, "--declared-ddl", FAMILIES[family], directory, suffix], check=True)
        view, table, update = [(directory / (name + ".sql")).read_text() for name in ("view", "table", "update")]
        if family == "postgres":
            metadata = f"SELECT 'fillfactor=70'=ANY(reloptions) FROM pg_class WHERE oid='{table_name}'::regclass"
            apply = f"PREPARE update_rows(integer,integer) AS {update}; EXECUTE update_rows(11,11);"
            flags, expected = ["-XqAt", "-v", "ON_ERROR_STOP=1"], ["7", "7", "t", "1|9", "2|22"]
        else:
            metadata = f"SELECT ENGINE FROM information_schema.tables WHERE table_schema=DATABASE() AND table_name='{table_name}'"
            apply = f"SET @p0=11,@p1=11; {update};"
            flags, expected = ["--batch", "--raw", "--skip-column-names"], ["7", "7", "InnoDB", "1\t9", "2\t22"]
        script = f"""
            {view}; SELECT n FROM {view_name} ORDER BY n;
            {table}; {metadata};
            INSERT INTO {table_name} VALUES (1,9), (2,7);
            {apply} SELECT id,n FROM {table_name} ORDER BY id;
        """
        try:
            rows = subprocess.check_output([*client, *flags], env=env, text=True, input=script).splitlines()
        finally:
            subprocess.run([*client, *flags], env=env, text=True, check=True,
                           input=f"DROP VIEW IF EXISTS {view_name}; DROP TABLE IF EXISTS {table_name};")
        if rows != expected:
            raise AssertionError(f"{family} returned {rows!r}")
        print(f"{family} executed the declared two-row view, storage clause and restricted UPDATE.")
