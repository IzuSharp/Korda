"""Publish the fragment consumer and execute its parameterized SQL against SQLite."""
from pathlib import Path
import sqlite3
import subprocess
import tempfile

here = Path(__file__).resolve().parent
with tempfile.TemporaryDirectory(prefix="korda-fragment-") as output:
    out = Path(output)
    subprocess.run(["dotnet", "publish", here / "Templates.csproj", "-c", "Release", "-r", "linux-x64",
                    "-p:PublishAot=true", "-o", out], check=True)
    sql = out / "expression.sql"
    subprocess.run([out / "Korda.Orm.LanguageExpansion.Tests", sql,
                    here.parents[3] / "src/Orm/Language/Catalog/profiles"], check=True)
    with sqlite3.connect(":memory:") as database:
        result = database.execute(sql.read_text(), (11, 2, 2)).fetchall()
        database.execute("CREATE TABLE counted (n INTEGER)")
        if database.execute(Path(str(sql) + ".bare").read_text()).fetchall() != [(1,)]:
            raise RuntimeError("Bare declared table failed to expose the physical SQLite catalogue.")
        table_result = database.execute(Path(str(sql) + ".table").read_text(), (2, 2)).fetchall()
    if table_result != [(4,)]:
        raise RuntimeError(f"Declared table returned {table_result!r}")
    if result != [(11,)]:
        raise RuntimeError(f"Declared SQL returned {result!r}")
    print("SQLite executed the emitted fragment with its three physical occurrences.")
