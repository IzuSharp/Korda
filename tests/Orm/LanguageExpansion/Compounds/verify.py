"""Execute the compound queries emitted by a Native AOT consumer."""
import json
import os
import re
from pathlib import Path
import sqlite3
import subprocess
import tempfile

here = Path(__file__).resolve().parent
expected = {"select-restored-from": ["8"], "select-repeat": ["2", "2"], "select-distinct": ["2"], "select-count": ["4"],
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
        for file in (out / "Sqlite").glob("*.sql"):
            actual = [str(result[0]) for result in db.execute(file.read_text())]
            assert actual == expected[file.stem], (file.stem, actual)
        assert db.execute((out / "cte-parameters.sql").read_text(), (17, 19)).fetchall() == [(19,)]
        assert sorted(db.execute((out / "bound.sql").read_text(), (2, 1, 2, 0)).fetchall()) == [(1,), (2,)]
    for family in ("PostgreSql", "MySql", "MariaDb"):
        client = os.getenv("KORDA_COMPOUND_" + family.upper())
        if not client:
            continue
        for file in (out / family).glob("*.sql"):
            result = subprocess.run(json.loads(client), input=file.read_text() + ";\n", text=True,
                                    capture_output=True, check=True)
            assert result.stdout.splitlines() == expected[file.stem], (family, file.stem, result.stdout)
        print(f"{family} executed the emitted set, CTE, local/root paging and ALL multiplicity cases.")
    print("SQLite executed local/root clause, precedence and typed parameter-order cases.")
