"""Pair every pinned integer-series and ordinality declaration with an ordinary control."""
from collections import defaultdict
from hashlib import sha256
import json
from pathlib import Path
import sys

from scalar_operators import documentation_id


def example(operation, method):
    if operation == "relation.generate-series":
        bounds = (11, 17) if len(method["Parameters"]) == 2 else (17, 8, -3)
        args = [str(v) if p["Type"] == "System.Int32" else f"Sql.Literal({v})"
                for p, v in zip(method["Parameters"], bounds, strict=True)]
        series = f"Sql.GenerateSeries({', '.join(args)})"
        return f"Sql.Select(Sql.Count()).From({series}).Single(session)", 7 if len(bounds) == 2 else 4
    if operation == "relation.series-operands":
        member = method["MethodName"]
        expected = {"GetFrom": 17, "GetTo": 8, "GetStep": -3}[member]
        return f"Sql.Select(Sql.GenerateSeries(17, 8, -3).{member}()!).Single(session)", expected
    original = 'Sql.GenerateSeries(Sql.Literal(2), Sql.Literal(8), Sql.Literal(2)).WithOrdinality("pos")'
    if operation == "relation.ordinal-model":
        source = original + ".WithOrdinalityTable(Sql.GenerateSeries(Sql.Literal(13), Sql.Literal(15)))"
        return f"Sql.Select(Sql.Count()).From({source}).Single(session)", 3
    if operation == "relation.ordinal-model.get-ordinality-table":
        return f"Sql.Select(Sql.Count()).From({original}.GetOrdinalityTable()).Single(session)", 4
    assert operation == "relation.with-ordinality"
    return (f'var rows = {original}; return Sql.Select(rows.Column("pos", SqlTypes.Int64)).From(rows)'
            '.OrderBy(rows.Column("pos", SqlTypes.Int64).Desc()).First(session)'), 4


def write(directory):
    root = Path(__file__).resolve().parents[4]
    catalog = json.loads((root / "src/Orm/Language/Catalog/operations/Q03.json").read_bytes())
    operations = {"relation.generate-series", "relation.series-operands", "relation.with-ordinality",
                  "relation.ordinal-model", "relation.ordinal-model.get-ordinality-table"}
    groups = defaultdict(list)
    manifest = []
    for source in catalog["Signatures"]:
        op = source["OperationId"]
        if op not in operations:
            continue
        method, = source["CSharpMethods"]
        name = "Series" + sha256(source["Id"].encode()).hexdigest()[:24]
        group = "Q03SeriesBounds" if op == "relation.generate-series" else "Q03SeriesModels"
        body, expected = example(op, method)
        statement = body if body.startswith("var rows") else "return " + body
        groups[group].append((name, statement + ";", expected))
        manifest.append(dict(group=group, method=name, source=source["Id"], symbol=documentation_id(method), operation=op))
    assert len(manifest) == len({m["source"] for m in manifest}) == 18
    directory.mkdir(exist_ok=True, parents=True)
    for group, entries in groups.items():
        methods = "\n".join(f"    internal static long {name}(OrmSession session) {{ {body} }}" for name, body, _ in entries)
        calls = "\n".join(f'        check("{name}", {expected}, {group}.{name}, Ordinary{group}.{name});'
                          for name, _, expected in entries)
        text = (
            "using System;\nusing Korda.Orm;\nusing Korda.Orm.Execution;\n"
            f"internal static class {group}\n{{\n{methods}\n}}\n"
            '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Read the original series bounds and ordinals.")]\n'
            f"internal static class Ordinary{group}\n{{\n{methods}\n}}\n"
            f"internal static class {group}Controls\n{{\n"
            "    internal static void Run(Action<string,long,Func<OrmSession,long>,Func<OrmSession,long>> check)"
            f"\n    {{\n{calls}\n    }}\n}}\n"
        )
        (directory / (group + ".cs")).write_text(text)
    (directory / "series-declarations.json").write_text(json.dumps(manifest, indent=2) + "\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
