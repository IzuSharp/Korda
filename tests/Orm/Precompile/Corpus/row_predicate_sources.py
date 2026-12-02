"""Exercise the pinned row predicate spellings and their exact model receivers."""

import argparse
import json
from pathlib import Path

from fixed_row_comparisons import FAMILY
from scalar_operators import documentation_id


def declarations():
    models = {"model.n01.rowge.read-converse", "model.n01.rowgt.read-converse",
              "model.n01.rowle.read-converse", "model.n01.rowlt.read-converse",
              "model.n01.rowisnotnull.read-field", "model.n01.rowisnull.read-field",
              "model.n01.rowasfield.read-row", "model.n01.multiset.read-table",
              "model.n01.multisetagg.read-row", "model.n01.tableasfield.read-table"}
    for row in json.loads(FAMILY.read_bytes())["Signatures"]:
        if row["OperationId"] in models or row["OperationId"] == "row.overlaps" or (
            row["OperationId"] == "row.compare" and row["DeclaringType"] == "org.jooq.Table"
        ):
            yield row
    for row in json.loads(FAMILY.with_name("A05.json").read_bytes())["Signatures"]:
        if row["OperationId"] == "model.a05.extendedrowoperations.converse":
            yield row


def write(out):
    out.mkdir(parents=True, exist_ok=True)
    rows = list(declarations())
    if len(rows) != 21:
        raise ValueError("Unexpected row predicate and model source inventory")
    ids = {documentation_id(m) for row in rows for m in row["CSharpMethods"]}
    (out / "RowPredicateModels.ids").write_text("\n".join(sorted(ids)) + "\n")
    inputs = "int a, int b, int c, int d, OrmSession s"
    a = "Sql.Row(Sql.Value(a),Sql.Value(b))"
    b = "Sql.Row(Sql.Value(c),Sql.Value(d))"
    methods = []
    checks = []

    def scalar(name, input_type, expression):
        methods.append(f"    internal static {input_type} {name}({inputs}) => Sql.Select({expression}).Single(s);")

    def check(name, values, expected):
        args = ",".join(map(str, values))
        checks.append(f'        if (SIDE.{name}({args},s) != {expected}) throw new Exception("SIDE {name}({args})");')

    for name, right in (("OverlapRow", b), ("OverlapFields", "Sql.Value(c), Sql.Value(d)"), ("OverlapValues", "c,d")):
        scalar(name, "bool?", f"Sql.Field({a}.Overlaps({right}))")
        for values, expected in (((1,4,3,7),"true"), ((1,4,4,7),"true"), ((1,4,5,7),"false")):
            check(name, values, expected)
    for op, cmp in (("Gt",lambda x,y:x>y), ("Ge",lambda x,y:x>=y), ("Lt",lambda x,y:x<y), ("Le",lambda x,y:x<=y)):
        name = "Converse" + op
        scalar(name, "bool?", f"Sql.Field({a}.{op}({b}).Converse())")
        for values in ((1,4,1,4),(1,3,1,7),(2,1,1,7)):
            check(name, values, str(cmp(values[:2], values[2:])).lower())
        name = "ConverseScalar" + op
        scalar(name, "bool?", f"Sql.Field(Sql.Value(a).{op}(Sql.Value(c)).Converse())")
        for left, right in ((1, 1), (1, 2), (2, 1)):
            check(name, (left, 0, right, 0), str(cmp(left, right)).lower())
    for i,(name, receiver) in enumerate([
        ("NullModel", f"{a}.IsNull().GetNullTestRow()"), ("NotNullModel", f"{a}.IsNotNull().GetNullTestRow()"),
        ("NestedFieldModel", f"Sql.RowField({a}).GetRow()"),
        ("AggregateModel", "Sql.MultisetAgg(Sql.Value(a),Sql.Value(b)).GetRow()"),
        ("DistinctAggregateModel", "Sql.MultisetAggDistinct(Sql.Value(a),Sql.Value(b)).GetRow()"),
        ("MultisetTable", "Sql.Multiset(Sql.Select(Sql.Value(a),Sql.Value(b)).Where(Sql.False())).GetMultisetSource().Fields"),
    ]):
        index = i % 2
        scalar(name, "int", f"{receiver}.Field({index}, SqlTypes.Int32)")
        check(name, (13,17,23,27), (13,17)[index])
    for name, statement, expected in [
        ("Equal", "first.Query().Where(first.Eq(second))", 10),
        ("Unequal", "Sql.Select(first.AsField().Field.GetRow().Field(0,SqlTypes.Int32)).From(second.AsField().Table).Where(first.Ne(second))", 19),
    ]:
        methods.append(f"""    internal static int {name}(OrmSession s)
    {{
        var table = Table.Define(Sql.Name("orm_row_predicate_source"));
        var first = Sql.TableRow(table,Sql.Select(table.Column("n",SqlTypes.Int32)).Projection);
        var second = Sql.TableRow(table,Sql.Select(table.Column("v",SqlTypes.Int32)).Projection);
        return {statement}.Single(s);
    }}""")
        checks.append(f'        if (SIDE.{name}(s) != {expected}) throw new Exception("SIDE table {name}");')
    code = ["using System;", "using Korda.Orm;", "using Korda.Orm.Execution;"]
    for side in ("Compiled", "Original"):
        if side == "Original":
            code.append('[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Compare the ordinary row predicate and model receiver.")]')
        code.extend([f"internal static class {side}RowPredicateModels {{", *methods, "}"])
    code += ["internal static class RowPredicateModelChecks {", "    internal static void Run(OrmSession s) {"]
    for side in ("Compiled", "Original"):
        code += [c.replace("SIDE", side+"RowPredicateModels") for c in checks]
    (out / "RowPredicateModels.cs").write_text("\n".join([*code,"    }","}"])+"\n")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    write(parser.parse_args().directory)
