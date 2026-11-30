"""Execute the SQL emitted by the Native AOT joined-table consumer."""
import json
import os
import sqlite3
import subprocess
import tempfile
from pathlib import Path
from source_calls import generate

here = Path(__file__).resolve().parent
with_rows = """WITH ja(id) AS (SELECT 1 UNION ALL SELECT 2),
jb(id) AS (SELECT 1 UNION ALL SELECT 2), jc(id) AS (SELECT 2),
skills(worker,skill) AS (SELECT 1,1 UNION ALL SELECT 1,2 UNION ALL SELECT 1,2 UNION ALL SELECT 2,1
    UNION ALL SELECT 3,NULL UNION ALL SELECT NULL,1 UNION ALL SELECT NULL,2),
flags(id,flag) AS (SELECT 1,NULL UNION ALL SELECT 2,TRUE UNION ALL SELECT 3,FALSE),
needed(skill) AS (SELECT 1 UNION ALL SELECT 2 UNION ALL SELECT 2) """
expected = {
    "late-physical-alias": ["1", "2"], "group-local-where": ["1|NULL"], "open-group-filter": ["1|NULL"],
    "group-where-null-extension": ["1|1|NULL", "2|NULL|NULL"], "group-where-alias": ["1|NULL"],
    "model-cleared": ["1", "2"],
    "optional-complete": ["1", "1", "2", "2"], "typed-exists": ["2"], "typed-not-exists": ["1"],
    "named-semi": ["1", "2"], "fragment-anti": ["1"],
    "path-omitted-join": ["1", "2"], "path-omitted-group": ["2"], "path-omitted-empty": ["9"],
    "path-omitted-using": ["1", "2"], "path-omitted-key": ["1", "2"], "path-omitted-from-list": ["1", "2"],
    "alias-prefix": ["1|1","1|2","1|2","2|1","3|NULL","NULL|1","NULL|2"],
    "alias-join": ["1|NULL", "2|2"],
    "where-null-extension": ["1|NULL", "2|2"], "where-empty": ["1", "2"],
    "where-nullable": ["2"], "where-fragment": ["2"],
    "where-exists": ["2"], "where-not-exists": ["1"],
    "grouped": ["1|NULL|NULL", "2|2|2"], "flat": ["2|2|2"], "grouped-using": ["2"], "aliased": ["1", "2"],
    "before-extension": ["1", "2"], "after-extension": ["1"], "using": ["1", "2"],
    "apply-table": ["1", "2"], "apply-independent": ["1", "2"],
    "fragment": ["1", "2"], "right": ["1|NULL", "2|2"], "natural-right": ["1", "2"], "natural-left": ["1", "2"],
    "key-path": ["1", "2"], "key-fields": ["1", "2"], "model-using": ["1", "2"],
    "division": ["1"], "division-with-predicates": ["1"], "division-empty": ["1", "2", "3", "NULL"], "division-impossible": [],
    "root-semi": ["2"], "right-semi": ["1|NULL", "2|2"], "right-anti": ["1|1", "2|NULL"], "natural-semi": ["2"],
    "natural": ["1", "2"], "filtered": ["1", "2"]
}

expected["alias-selector"] = expected["alias-prefix"]
expected["alias-reset"] = expected["alias-prefix"]

with tempfile.TemporaryDirectory(prefix="korda-joins-") as directory:
    output = Path(directory)
    generated = output / "JoinSourceCalls.cs"
    print(generate(generated), "source-bound method identities", flush=True)
    subprocess.run(["dotnet", "publish", here / "Joins.csproj", "-c", "Release", "-r", "linux-x64",
                    "-p:PublishAot=true", "-p:JoinSourceCalls=" + str(generated), "-o", output], check=True)
    subprocess.run([output / "Korda.Orm.LanguageExpansion.Tests", output], check=True)
    with sqlite3.connect(":memory:") as db:
        for name, wanted in dict(expected, full=["1|NULL", "2|2"], **{"natural-full": ["1|NULL", "2|2"]}).items():
            query = (output / "Sqlite" / (name + ".sql")).read_text()
            actual = sorted("|".join("NULL" if v is None else str(v) for v in row)
                            for row in db.execute(with_rows + query))
            assert actual == sorted(wanted), (name, query, actual, wanted)
        print("SQLite", sqlite3.sqlite_version, len(expected) + 2, "joined-table cases")
    for family in ("PostgreSql", "MySql", "MariaDb"):
        client = os.environ.get("KORDA_JOIN_" + family.upper())
        if not client:
            continue
        family_expected = dict(expected)
        if family == "PostgreSql":
            family_expected.update({"full": ["1|NULL", "2|2"], "natural-full": ["1|NULL", "2|2"]})
        else:
            family_expected["straight"] = ["2"]
        if family in ("PostgreSql", "MySql"):
            family_expected["lateral-correlated"] = ["1|NULL", "2|2"]
        for name, wanted in family_expected.items():
            query = (output / family / (name + ".sql")).read_text()
            proc = subprocess.run(json.loads(client), input=with_rows + query + ";\n", text=True,
                                  capture_output=True)
            if proc.returncode:
                raise RuntimeError((family, name, query, proc.stderr))
            actual = sorted(row.replace("\t", "|") for row in proc.stdout.splitlines())
            assert actual == sorted(wanted), (family, name, query, actual, wanted)
        hints = sorted((output / family).glob("hint-*.sql"))
        assert len(hints) == (0 if family == "PostgreSql" else 12)
        if hints:
            setup = "CREATE TEMPORARY TABLE q02_hint(id INTEGER PRIMARY KEY); INSERT INTO q02_hint VALUES (2),(5);"
            for path in hints:
                query = path.read_text()
                proc = subprocess.run(json.loads(client), input=setup + query + ";\n", text=True, capture_output=True)
                assert proc.returncode == 0 and sorted(proc.stdout.splitlines()) == ["2", "5"], (path.name, query, proc.stderr)
        print(family, len(family_expected), "joined-table cases and", len(hints), "physical index hints")
