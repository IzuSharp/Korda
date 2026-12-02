"""Generate original jOOQ source/member pairs for physical sampling and its model."""
from collections import defaultdict
from hashlib import sha256
import json
from pathlib import Path
import sys

from scalar_operators import documentation_id


ORIGINAL = 'Table.Define(Sql.Name("sample_original"))'
OTHER = 'Table.Define(Sql.Name("sample_replacement"))'


def example(method):
    name = method["MethodName"]
    base = f"{ORIGINAL}.TableSample(Sql.Literal(100))"
    rows = 3
    mode = "percent"
    tokens = ["TABLESAMPLE BERNOULLI ("]
    if name.startswith("TableSample"):
        arg = {"System.Decimal": "100m", "System.Double": "100d", "System.Int64": "100L",
               "Korda.Orm.IField": "Sql.Literal(100)"}[method["Parameters"][1]["Type"]]
        source = f"TableSampling.{name}({ORIGINAL}, {arg})"
        if name.endswith("System"):
            tokens = ["TABLESAMPLE SYSTEM ("]
    elif name == "Repeatable":
        arg = "37" if method["Parameters"][0]["Type"] == "System.Int32" else "Sql.Literal(37)"
        source = f"{base}.Repeatable({arg})"
        tokens.append("REPEATABLE (")
    elif name in ("Percent", "Rows"):
        source = f"{base}.{name}()"
        mode = "rows" if name == "Rows" else "percent"
    elif name == "WithMethod":
        source = base + ".WithMethod(SampleMethod.System)"
        tokens = ["TABLESAMPLE SYSTEM ("]
    elif name == "GetMethod":
        source = base + f".WithMethod({OTHER}.TableSampleSystem(Sql.Literal(0)).GetMethod())"
        tokens = ["TABLESAMPLE SYSTEM ("]
    elif name == "WithSeed":
        source = base + ".WithSeed(Sql.Literal(29))"
        tokens.extend(["REPEATABLE (", "29"])
    elif name == "WithSize":
        source = base + ".WithSize(Sql.Literal(0))"
        rows = 0
    elif name == "WithSizeType":
        source = base + ".Rows().WithSizeType(SampleSizeType.Percent)"
    elif name == "GetSizeType":
        source = base + f".WithSizeType({OTHER}.TableSample(Sql.Literal(100)).Rows().GetSizeType())"
        mode = "rows"
    elif name == "WithTable":
        source = base + f".WithTable({OTHER})"
        tokens.append("sample_replacement")
        rows = 5
    elif name == "GetTable":
        source = base + ".GetTable()"
        tokens = ["sample_original"]
        mode = "portable"
    elif name in ("GetSeed", "GetSize"):
        projected = (base + ".Repeatable(Sql.Literal(29)).GetSeed()!.AsField(SqlTypes.Int32)"
                     if name == "GetSeed" else f"{ORIGINAL}.TableSample(Sql.Literal(83)).GetSize().AsField(SqlTypes.Int32)")
        expected = 29 if name == "GetSeed" else 83
        return f"Sql.Select({projected}).Single(session)", expected, "portable", [str(expected)]
    else:
        raise ValueError(name)
    return f"Sql.Select(Sql.Count()).From({source}).Single(session)", rows, mode, tokens


def write(directory, sqlite_only=False):
    root = Path(__file__).resolve().parents[4]
    catalog = json.loads((root / "src/Orm/Language/Catalog/operations/Q03.json").read_bytes())
    groups = defaultdict(list)
    manifest = []
    for row in catalog["Signatures"]:
        if not row["OperationId"].startswith("relation.sample"):
            continue
        for index, method in enumerate(row["CSharpMethods"]):
            name = "Sample" + sha256(row["Id"].encode()).hexdigest()[:24] + "_" + str(index)
            body, expected, mode, tokens = example(method)
            group = "Q03Sample" + mode.capitalize()
            groups[group].append((name, body, expected, mode))
            manifest.append(dict(group=group, method=name, source=row["Id"], symbol=documentation_id(method),
                                 operation=row["OperationId"], mode=mode, tokens=tokens, noSupportedProfile=(mode == "rows")))
    assert len(manifest) == 26 and len({e["source"] for e in manifest}) == 20
    directory.mkdir(exist_ok=True, parents=True)
    for group, entries in groups.items():
        def methods(primary):
            lines = []
            for name, body, _, mode in entries:
                if primary and (mode == "rows" or sqlite_only and mode != "portable"):
                    lines.append("    [SqlPrecompile(SqlPrecompilePolicy.Auto)]")
                lines.append(f"    internal static long {name}(OrmSession session) => {body};")
            return "\n".join(lines)
        calls = "\n".join(f'        check("{name}", "{mode}", {expected}, {group}.{name}, Ordinary{group}.{name});'
                          for name, _, expected, mode in entries)
        code = (
            "using System;\nusing Korda.Orm;\nusing Korda.Orm.Execution;\n"
            f"internal static class {group}\n{{\n{methods(True)}\n}}\n"
            '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Run the original physical sample and its operands.")]\n'
            f"internal static class Ordinary{group}\n{{\n{methods(False)}\n}}\n"
            f"internal static class {group}Controls\n{{\n"
            "    internal static void Run(Action<string,string,long,Func<OrmSession,long>,Func<OrmSession,long>> check)"
            f"\n    {{\n{calls}\n    }}\n}}\n"
        )
        (directory / (group + ".cs")).write_text(code)
    (directory / "sample-declarations.json").write_text(json.dumps(manifest, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
