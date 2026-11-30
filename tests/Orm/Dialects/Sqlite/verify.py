"""Compare SQL from the Linux Native AOT renderer with the SQLite packet and oracle fixtures."""
import json
from pathlib import Path
import subprocess
import sys
import tempfile

HERE = Path(__file__).resolve().parent
ORM_TESTS = HERE.parents[1]
sys.path.insert(0, str(ORM_TESTS / "LanguageExpansion"))
from native_fixture import published


def layout(parameters):
    # Logical slot IDs are allocated per process. Compare their equivalence
    # classes and preserve every physical occurrence, index, name and type.
    order = {}
    return [{**param, "slot": order.setdefault(param["slot"], len(order))} for param in parameters]


def main():
    project = HERE / "Korda.Orm.Dialects.Sqlite.Tests.csproj"
    with published(project, project.stem) as (work, binary), tempfile.TemporaryDirectory(dir=work) as result:
        subprocess.run([binary, result], check=True, cwd=HERE)
        outputs = Path(result)
        for fixture in sorted((HERE / "fixtures").glob("sqlite-*.json")):
            case = fixture.stem.removeprefix("sqlite-")
            expected = json.loads(fixture.read_text())
            observed = json.loads((outputs / (case + ".json")).read_text())
            if layout(observed["parameters"]) != layout(expected["parameters"]) or observed["result"] != expected["result"]:
                raise ValueError(f"Parameter or result layout differs for {fixture.name}")
            if (outputs / (case + ".sql")).read_text() != expected["sql"]:
                raise ValueError(f"SQL differs for {fixture.name}")
        oracle = ORM_TESTS / "Conformance/cases/types/ORACLE-PARAM-03.json"
        if (outputs / "oracle-param-03.sql").read_text() != json.loads(oracle.read_text())["expectedSql"]["sqlite-3.45"]:
            raise ValueError("ORACLE-PARAM-03 SQLite SQL mismatch")


if __name__ == "__main__":
    main()
