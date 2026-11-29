"""Execute the compound queries emitted by a Native AOT consumer."""
import json
import os
import re
from pathlib import Path
import sqlite3
import select_ranges
import subprocess
import tempfile
import uuid

here = Path(__file__).resolve().parent
expected = {"select-aliased-start": ["1", "2", "2", "3"], "select-table-start": ["1", "2", "2", "3"],
            "recursive-definition": ["1"], "materialization-cleared": ["2"], "not-materialized": ["2"],
            "select-native-hint": ["3"], "select-hint-option": ["1", "2"], "select-local-option": ["1"], "select-set-option": ["1"], "select-cleared-modifiers": ["1"],
            "null-one-match": ["1"], "null-two-matches": [], "notnull-one-match": ["1"],
            "notnull-mixed": [], "null-empty-scalar": ["1"], "select-restored-from": ["8"], "select-repeat": ["2", "2"], "select-distinct": ["2"], "select-count": ["4"],
            "select-count-empty": ["0"], "select-named-fragment": ["9"], "cte-fragment-source": ["23"], "cte-named-source": ["31"], "cte-star": ["8"], "ordered-named-ctes": ["8"], "named-by-callback": ["5"], "intersect-left": ["2"], "except-right": [], "local-limit": ["2"], "root-order": ["2"],
            "cte": ["1", "2"], "except-all": ["1"], "intersect-all": ["1", "1"], "materialized": ["1", "2"]}
with tempfile.TemporaryDirectory(prefix="korda-compound-") as output:
    out = Path(output)
    subprocess.run(["dotnet", "publish", here / "Compounds.csproj", "-c", "Release", "-r", "linux-x64",
                    "-p:PublishAot=true", "-o", out], check=True)
    subprocess.run([out / "Korda.Orm.LanguageExpansion.Tests", out], check=True)
    negative = subprocess.run(["dotnet", "build", here / "Compounds.csproj", "-c", "Release",
                               "--no-dependencies", "-p:RejectWithDegree=true"],
                              capture_output=True, text=True)
    diagnostics = set(re.findall(r"([^/\\s]+\.cs)\((\d+),\d+\): error (CS\d+)", negative.stdout))
    if negative.returncode == 0 or diagnostics != {("Rejected.cs", "8", "CS0411")}:
        raise RuntimeError("Unexpected diagnostic for a two-column CTE bound to a scalar query.\n" + negative.stdout)
    with sqlite3.connect(":memory:") as db:
        select_ranges.sqlite_cases(db, out / "Sqlite")
        for file in (out / "Sqlite").glob("*.sql"):
            actual = [str(result[0]) for result in db.execute(file.read_text())]
            assert actual == expected[file.stem], (file.stem, actual)
        db.execute((out / "Sqlite" / "select-into.ddl").read_text())
        assert db.execute("SELECT quantity FROM selected_quantity").fetchall() == [(41,)]
        assert db.execute((out / "cte-parameters.sql").read_text(), (17, 19)).fetchall() == [(19,)]
        assert sorted(db.execute((out / "bound.sql").read_text(), (2, 1, 2, 0)).fetchall()) == [(1,), (2,)]
    for family in ("PostgreSql", "MySql", "MariaDb"):
        client = os.getenv("KORDA_COMPOUND_" + family.upper())
        if not client:
            continue
        select_ranges.server_cases(json.loads(client), family, out / family)
        for file in (out / family).glob("*.sql"):
            result = subprocess.run(json.loads(client), input=file.read_text() + ";\n", text=True,
                                    capture_output=True, check=True)
            assert result.stdout.splitlines() == expected[file.stem], (family, file.stem, result.stdout)
        def execute(sql):
            return subprocess.run(json.loads(client), input=sql, text=True, check=True, capture_output=True).stdout.splitlines()
        namespace = "korda_select_" + uuid.uuid4().hex
        ctas = (out / family / "select-into.ddl").read_text()
        if family == "PostgreSql":
            rows = execute(f"BEGIN; CREATE SCHEMA {namespace}; SET search_path TO {namespace}; {ctas}; SELECT quantity FROM selected_quantity; ROLLBACK;")
        else:
            execute(f"CREATE DATABASE {namespace};")
            try:
                rows = execute(f"USE {namespace}; {ctas}; SELECT quantity FROM selected_quantity;")
            finally:
                execute(f"DROP DATABASE {namespace};")
        assert rows == ["41"], (family, rows)
        print(f"{family} executed the emitted set, CTE, local/root paging and ALL multiplicity cases.")
    print("SQLite executed local/root clause, precedence and typed parameter-order cases.")
