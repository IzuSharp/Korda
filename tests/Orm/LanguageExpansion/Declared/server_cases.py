"""Check the public renderer against the physical storage metadata of one server."""
from pathlib import Path
import subprocess

from native_fixture import published

HERE = Path(__file__).resolve().parent
PROJECT = HERE.parents[1] / "Rendering/Korda.Orm.Rendering.Tests.csproj"
FAMILIES = {"postgres": "PostgreSql", "mysql": "MySql", "mariadb": "MariaDb"}


def verify_server(family, client, env):
    with published(PROJECT, "Korda.Orm.Rendering.Tests") as (work, binary):
        directory = work / family
        directory.mkdir(exist_ok=True)
        subprocess.run([binary, "--declared-ddl", FAMILIES[family], directory], check=True)
        view, table, update = [(directory / (name + ".sql")).read_text() for name in ("view", "table", "update")]
        if family == "postgres":
            metadata = "SELECT 'fillfactor=70'=ANY(reloptions) FROM pg_class WHERE oid='x01_storage'::regclass"
            apply = f"PREPARE update_rows(integer,integer) AS {update}; EXECUTE update_rows(11,11);"
            flags, expected = ["-XqAt", "-v", "ON_ERROR_STOP=1"], ["7", "7", "t", "1|9", "2|22"]
        else:
            metadata = "SELECT ENGINE FROM information_schema.tables WHERE table_schema=DATABASE() AND table_name='x01_storage'"
            apply = f"SET @p0=11,@p1=11; {update};"
            flags, expected = ["--batch", "--raw", "--skip-column-names"], ["7", "7", "InnoDB", "1\t9", "2\t22"]
        script = f"""
            {view}; SELECT n FROM x01_rows ORDER BY n;
            {table}; {metadata};
            INSERT INTO x01_storage VALUES (1,9), (2,7);
            {apply} SELECT id,n FROM x01_storage ORDER BY id;
            DROP TABLE x01_storage; DROP VIEW x01_rows;
        """
        rows = subprocess.check_output([*client, *flags], env=env, text=True, input=script).splitlines()
        if rows != expected:
            raise AssertionError(f"{family} returned {rows!r}")
        print(f"{family} executed the declared two-row view, storage clause and restricted UPDATE.")
