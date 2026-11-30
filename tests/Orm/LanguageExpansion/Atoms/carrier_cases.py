"""Run the actual carrier literal fragments produced by the Native AOT entry point."""

import json
from pathlib import Path
import sqlite3
import subprocess


def verify(directory, postgres=None, mysql=None, maria=None):
    for family, container in (("Sqlite", None), ("PostgreSql", postgres), ("MySql", mysql), ("MariaDb", maria)):
        if family != "Sqlite" and not container:
            continue
        parts = (Path(directory) / (family + ".carriers.sql")).read_text().splitlines()
        if family == "PostgreSql":
            # Project the exact temporal quantities without relying on a driver's display format.
            parts[8] = f"(extract(epoch from {parts[8]})*1000000)::bigint"
            parts.append("pg_typeof(" + parts[0] + ")")
            parts.append("pg_typeof(" + parts[2] + ")")
            parts.append("pg_typeof(" + parts[3] + ")")
        sql = "SELECT " + ", ".join(parts) + ";"
        if family == "Sqlite":
            with sqlite3.connect(":memory:") as db:
                row = db.execute(sql).fetchone()
        else:
            client = ["psql", "-U", "postgres", "-XqAt", "-F", "\t", "--pset=null=NULL", "-v", "ON_ERROR_STOP=1"] if family == "PostgreSql" else [
                "mysql" if family == "MySql" else "mariadb", "-uroot", "-BN"]
            result = subprocess.run(["docker", "exec", "-i", container, *client], input=sql, text=True, capture_output=True)
            if result.returncode:
                raise RuntimeError(f"{family}: {result.stderr}")
            row = result.stdout.strip().split("\t")
        row = ["NULL" if cell is None else str(cell) for cell in row]
        if row[:6] != ["-128", "255", "65535", "4294967295", "NULL", "-9223372036854775808"]:
            raise ValueError((family, "integer bounds", row[:6]))
        if json.loads(row[6]) != {"c": "O'Brien", "n": 1} or row[7:9] != ["NULL", "-12345"]:
            raise ValueError((family, "JSON, SQL NULL and signed duration", row))
        if family != "Sqlite" and row[9] != "79228162514264337593543950337":
            raise ValueError((family, "BigInteger beyond Decimal", row[9]))
        if family == "PostgreSql":
            if row[10] != "24:00:00-00:00:01" or json.loads(row[11]) != {"c": "O'Brien", "n": 1} or row[12:] != [
                    "<x>O'Brien</x>", "smallint", "integer", "bigint"]:
                raise ValueError((family, "exact time offset, JSONB, XML and typed SQL projections", row))
        print(f"{family} carrier SQL passed {len(row)} value/type projections.")
