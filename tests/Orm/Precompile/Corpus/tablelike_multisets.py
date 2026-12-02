"""Exercise every query and retained table receiver of the pinned TableLike multiset sources."""
import argparse
import json
from pathlib import Path

from fixed_row_comparisons import FAMILY
from scalar_operators import documentation_id


def declarations():
    rows = json.loads(FAMILY.read_bytes())["Signatures"]
    return [r for r in rows if r["OperationId"] == "nested.multiset" and
            (r["DeclaringType"] == "org.jooq.TableLike" or "multiset(TableLike<R> table)" in r["Signature"])]


def write(out):
    out.mkdir(parents=True, exist_ok=True)
    rows = declarations()
    ids = {documentation_id(m) for r in rows for m in r["CSharpMethods"]}
    if len(rows) != 5 or len(ids) != 10:
        raise ValueError("Incomplete table-like multiset declarations")
    (out / "TableLikeMultisets.ids").write_text("\n".join(sorted(ids))+"\n")
    methods = []
    calls = []
    for name, alias in (("Multiset", None), ("AsMultiset", ""), ("String", '"Items"'), ("Name", 'Sql.Name("Items")'),
                        ("Field", 'Sql.One().As("Items")')):
        for receiver in ("Table", "Query"):
            method = name + receiver
            if receiver == "Table":
                source = 'var table = Table.Define(Sql.Name("orm_tablelike_sources")); var row = Sql.TableRow(table,Sql.Select(table.Column("n",SqlTypes.Int32)).Projection);'
                target = "row"
            else:
                source = ""
                target = "Sql.Select(Sql.Value(13))"
            field = f"Sql.Multiset({target})" if alias is None else f"{target}.AsMultiset({alias})"
            if not alias:
                field += '.As("Items")'
            methods.append(f"    internal static SourceBag {method}(OrmSession s) {{ {source} return Sql.Select(Sql.Project<SourceBag>({field})).Single(s); }}")
            arg = "expected" if receiver == "Table" else "new[] { 13 }"
            calls.append(f'        if (!SIDE.{method}(s).Items.Order().SequenceEqual({arg})) throw new Exception("SIDE {method}");')
    head = ["using System;", "using System.Collections.Immutable;", "using System.Linq;", "using Korda.Orm;", "using Korda.Orm.Execution;",
            "[DbRow] internal sealed record SourceBag([property: DbNested(ResultMemberKind.Collection)] ImmutableArray<int> Items);"]
    for side in ("Compiled","Original"):
        if side == "Original":
            head.append('[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Compare the ordinary query and table multiset.")]')
        head.extend([f"internal static class {side}TableLike {{",*methods,"}"])
    head.extend(["internal static class TableLikeChecks {", "    internal static void Run(OrmSession s,int[] expected) {"])
    for side in ("Compiled","Original"):
        head.extend(c.replace("SIDE",side+"TableLike") for c in calls)
    (out/"TableLikeMultisets.cs").write_text("\n".join([*head,"    }","}"])+"\n")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    write(parser.parse_args().directory)
