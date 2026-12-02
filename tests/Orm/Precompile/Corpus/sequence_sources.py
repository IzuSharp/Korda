"""Exercise each pinned sequence overload and recover options from its original builder."""

from collections import defaultdict
import json
from pathlib import Path
import sys

from cte_degrees import write_groups
from object_ddl_names import inspect, name
from scalar_operators import documentation_id

SEQUENCE = "ddl_seq_source"
RENAMED = "ddl_seq_new"
OPTIONS = {
    "IncrementBy": 3,
    "MaxValue": 29,
    "MinValue": 2,
    "Cache": 2,
    "StartWith": 7,
    "RestartWith": 11,
}


def operand(kind, number):
    if kind == "System.Int64":
        return f"{number}L"
    if kind == "Korda.Orm.Field`1<System.Int64>":
        return f"Sql.Literal({number}L)"
    if kind == "Korda.Orm.Field`1<!!0>":
        return f"Sql.Literal({number})"
    raise ValueError(kind)


def fixtures(row, binding):
    owner = row["DeclaringType"].split(".")[-1]
    method = binding["MethodName"]
    parameters = [p["Type"] for p in binding["Parameters"]]
    if owner in ("DSL", "DSLContext"):
        kind = parameters[0]
        value = (
            json.dumps(SEQUENCE)
            if kind == "System.String"
            else name(SEQUENCE)
            if kind == "Korda.Orm.SqlName"
            else f"Sql.Sequence({name(SEQUENCE)}, SqlTypes.Int64)"
        )
        statement = f"Sql.{method}({value})"
        if method.startswith("Alter"):
            return [(statement + ".IncrementBy(3L)", "AlterIncrementBy")]
        if method.startswith("Create"):
            result = [(statement + ".StartWith(7L)", "CreateStartWith")]
            if "IfNotExists" in method:
                result.append((statement + ".StartWith(7L)", "Preserve"))
            return result
        return [(statement, "Drop")]
    verb = owner.split("Sequence")[0]
    base = f'Sql.{verb}Sequence("{SEQUENCE}")'
    if owner.endswith("FlagsStep"):
        arg = operand(parameters[-1], OPTIONS[method]) if method in OPTIONS else ""
        return [(base + "." + method + "(" + arg + ")", verb + method)]
    if owner == "CreateSequenceAsStep":
        return [
            (
                base
                + (".As<short>()" if len(parameters) == 1 else ".As(SqlTypes.Int16)"),
                "CreateType",
            )
        ]
    if owner == "AlterSequenceStep":
        target = (
            name(RENAMED)
            if parameters[-1] == "Korda.Orm.SqlName"
            else json.dumps(RENAMED)
        )
        return [(base + ".RenameTo(" + target + ")", "Rename")]
    if method in ("WithSequence", "GetSequence"):
        original = f'Sql.{verb}Sequence("ddl_seq_unused")'
        stmt = original + ".WithSequence(" + base + ".GetSequence(SqlTypes.Int64))"
        if verb == "Drop":
            return [(stmt, "Drop")]
        return [(stmt + ".IncrementBy(3L)", verb + "IncrementBy")]
    key = method.removeprefix("With").removeprefix("Get")
    if key in OPTIONS:
        n = OPTIONS[key]
        arg = (
            base + f".{key}({n}L).Get{key}()!.AsField(SqlTypes.Int64)"
            if method.startswith("Get")
            else f"Sql.Literal({n}L)"
        )
        return [(base + f".With{key}({arg})", verb + key)]
    if key == "DataType":
        return [
            (
                base + ".WithDataType(" + base + ".As(SqlTypes.Int16).GetDataType())",
                "CreateType",
            )
        ]
    if key == "RenameTo":
        if method.startswith("Get"):
            return [inspect(base + f'.RenameTo("{RENAMED}").GetRenameTo() is not null')]
        return [(base + ".WithRenameTo(" + name(RENAMED) + ")", "Rename")]
    if key in ("IfExists", "IfNotExists"):
        if method.startswith("Get"):
            return [inspect(base + f".With{key}(true).Get{key}()")]
        complete = base + f".With{key}(true)"
        if verb == "Create":
            return [(complete + ".StartWith(7L)", "Preserve")]
        if verb == "Alter":
            return [(complete + ".IncrementBy(3L)", "AlterIncrementBy")]
        return [(complete, "Drop")]
    if key in ("NoCache", "NoMinValue", "NoMaxValue", "Cycle", "Restart"):
        if method.startswith("Get"):
            predicate = base + f".{key}().Get{key}()"
            if key == "Cycle":
                return [(base + ".WithCycle(" + predicate + ")", verb + key)]
            return [inspect(predicate)]
        return [(base + f".With{key}(true)", verb + key)]
    raise ValueError((owner, method))


def write(directory, only=None):
    directory.mkdir(parents=True, exist_ok=True)
    source = (
        Path(__file__).resolve().parents[4]
        / "src/Orm/Language/Catalog/operations/D06.json"
    )
    declared = json.loads(source.read_bytes())["Signatures"]
    rows = []
    groups = defaultdict(list)
    for row in declared:
        if (
            row["Disposition"]
            in ("unsupported-mode", "source-unavailable", "non-language")
            or only is not None
            and row["Id"] not in only
        ):
            continue
        for n, b in enumerate(row["CSharpMethods"]):
            for i, (expr, scenario) in enumerate(fixtures(row, b)):
                group = f"Sequences{len(rows) // 16:02}"
                method = (
                    "Verify"
                    + row["DeclaringType"].split(".")[-1]
                    + row["Id"].rsplit(".", 1)[-1]
                    + f"m{n}c{i}"
                )
                groups[group].append(
                    (
                        method,
                        "{ " + expr + ".ToCommand().Execute(session); return 1; }",
                        1,
                        False,
                    )
                )
                rows.append(
                    dict(
                        source=row["Id"],
                        symbol=documentation_id(b),
                        operation=row["OperationId"],
                        method=method,
                        group=group,
                        scenario=scenario,
                        noSupportedProfile=False,
                    )
                )
    write_groups(
        directory,
        groups,
        "Exercise original sequence declarations and observe actual counter values.",
    )
    (directory / "sequence-sources.json").write_text(json.dumps(rows, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
