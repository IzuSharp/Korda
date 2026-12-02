"""Resolve each analytic and aggregate source overload and observe rows on physical input."""

from collections import defaultdict
import json
from pathlib import Path
import sys

from cte_degrees import write_groups
from scalar_operators import documentation_id
from window_frame_sources import BASE, DATA, KEY, ROOT

FAMILIES = ("PostgreSql", "Sqlite", "MySql", "MariaDb")
TABLE = 'Table.Define(Sql.Name("orm_window_source"))'
INPUT = list(DATA)
ORDERED = BASE
WHOLE = "Sql.Window()"
TEXT = 't.Column("s",SqlTypes.Text)'
NULLABLE = 't.Column("n",SqlTypes.NullableInt32)'


def select(field):
    return f"Sql.Select({field}).From(t)"


def result(query, values, scenario="Portable"):
    return query, values, scenario


def aggregate(row, m):
    name = m["MethodName"]
    types = [p["Type"] for p in m["Parameters"]]
    decl = m["DeclaringType"]
    sig = row["Signature"]
    count = f"Sql.Count({KEY})"
    if name == "FilterWhere":
        p = types[1]
        if p in ("Korda.Orm.SqlFragment", "Korda.Orm.SqlProfile"):
            for family in FAMILIES:
                profile = (
                    f"{family}Profile.Create("
                    + ("0" if family in ("MySql", "MariaDb") else "")
                    + ")"
                )
                if "QueryPart" in sig:
                    parts = (
                        '"{1} > {0}",new SqlTemplatePart[]{ SqlTemplatePart.From(Sql.Two()), SqlTemplatePart.From('
                        + KEY
                        + ") }"
                    )
                elif "Object..." in sig or p == "Korda.Orm.SqlFragment":
                    parts = (
                        '"{1} > {0}",new SqlTemplatePart[]{ SqlTemplatePart.From(Sql.Value(2)), SqlTemplatePart.From('
                        + KEY
                        + ") }"
                    )
                else:
                    parts = '"n > 2"'
                args = profile + "," + parts
                if p == "Korda.Orm.SqlFragment":
                    args = "Sql.Fragment(" + args + ")"
                yield result(
                    select(f"{count}.FilterWhere({args})"), [3], "Fragment" + family
                )
            return
        elif p == "Korda.Orm.Condition":
            arg = KEY + ".Gt(Sql.Literal(5))"
            want = 3
        elif p.endswith("System.Boolean>"):
            arg = "Sql.Literal(true)"
            want = 4
        elif "System.Nullable" in p:
            arg = "Sql.Literal((bool?)null)"
            want = 0
        else:
            cs = (
                "new Condition[]{"
                + KEY
                + ".Gt(Sql.Two()),"
                + KEY
                + ".Lt(Sql.Literal(7))}"
            )
            arg = (
                "(System.Collections.Generic.IEnumerable<Condition>)"
                if "IEnumerable" in p
                else ""
            ) + cs
            want = 1
        yield result(select(f"{count}.FilterWhere({arg})"), [want])
        return
    if name in ("GetFilterWhere", "WithFilterWhere"):
        donor = f"{count}.FilterWhere({KEY}.Eq(Sql.Literal(7)))"
        if name == "GetFilterWhere":
            qry = f"Sql.Select({KEY}).From(t).Where({donor}.GetFilterWhere()!)"
            yield result(qry, [7, 7])
        else:
            yield result(
                select(f"{donor}.WithFilterWhere({KEY}.Lt(Sql.Literal(7)))"), [2]
            )
        return
    if decl.endswith("OrderedAggregateFunctionOfDeferredType"):
        val = (
            TEXT
            if name.endswith("Reference")
            else NULLABLE
            if "Nullable" in types[0]
            else KEY
        )
        yield result(
            select(f"Sql.Mode().{name}({val},SortDirection.Descending,NullOrder.Last)"),
            [7],
            "TextMode" if name.endswith("Reference") else "Portable",
        )
        return
    rank = "Sql.Rank(new IField[]{Sql.Literal(5)})"
    if name == "GetWithinGroupOrderBy":
        rank = "Sql.Rank(new IField[]{Sql.One(),Sql.Two()})"
        yield result(
            f"Sql.Select(Sql.Literal({rank}.WithinGroupOrderBy(Sql.One().Asc(),Sql.Two().Desc()).GetWithinGroupOrderBy().Length))",
            [2],
        )
        return
    if name == "WithWithinGroupOrderBy":
        start = f"{rank}.WithinGroupOrderBy({KEY}.Asc())"
        yield result(
            select(f"{start}.WithWithinGroupOrderBy(new SortField[]{{{KEY}.Desc()}})"),
            [4],
        )
        return
    keys = "new SortField[]{" + KEY + ".Desc()}"
    if "IEnumerable" in types[1]:
        keys = "(System.Collections.Generic.IEnumerable<SortField>)" + keys
    yield result(select(f"{rank}.{name}({keys})"), [4])


def numeric_field(kind):
    nullable = "Nullable" in kind
    literal = next(
        (
            v
            for k, v in [
                ("Decimal", "3m"),
                ("Double", "3d"),
                ("Int16", "(short)3"),
                ("Int64", "3L"),
                ("Single", "3f"),
            ]
            if k in kind
        ),
        "3",
    )
    alias = next(
        (
            v
            for k, v in [
                ("Decimal", "decimal"),
                ("Double", "double"),
                ("Int16", "short"),
                ("Int64", "long"),
                ("Single", "float"),
            ]
            if k in kind
        ),
        "int",
    )
    return (
        f"Sql.Literal(({alias}?){literal})" if nullable else f"Sql.Literal({literal})"
    )


def window(row, m):
    owner = row["DeclaringType"].split(".")[-1]
    name = m["MethodName"]
    p = [a["Type"] for a in m["Parameters"]]
    order = ORDERED
    full = WHOLE
    nullable = "Nullable" in p[0] if p else False
    if m["DeclaringType"].endswith("WindowedAggregateOperations"):
        if name.endswith("Reference"):
            expr = TEXT
            want = 2 if name.startswith("Min") else 7
        else:
            expr = numeric_field(p[0])
            want = (
                4
                if name == "CountOver"
                else 12
                if name == "SumOver"
                else 0
                if name.startswith(("Stddev", "Var"))
                else 3
            )
        exact_decimal = name == "AvgOver" and any(kind in p[0] for kind in ("Decimal", "Int16", "Int32", "Int64"))
        exact_decimal |= name == "SumOver" and "Decimal" in p[0]
        yield result(select(f"{expr}.{name}({full})"), [want] * 4, "ExactDecimal" if exact_decimal else "Portable")
        if name in ("MinOver","MaxOver"):
            # MIN/MAX of a column and of an integer literal have different wire types on the two servers.
            actual = NULLABLE if nullable else KEY
            yield result(select(f"{actual}.{name}({full})"), [2 if name == "MinOver" else 7] * 4)

        return
    if name in ("FromFirst", "FromLast", "IgnoreNulls", "RespectNulls"):
        start = (
            f"Sql.NthValue({KEY},2)"
            if name.startswith("From")
            else f"Sql.FirstValue({KEY})"
        )
        expr = f"{start}.{name}().Over({order}.RowsBetween(WindowBound.UnboundedPreceding,WindowBound.UnboundedFollowing))"
        no_profile = name in ("FromLast", "IgnoreNulls")
        yield result(
            select(expr),
            ([6] * 4 if name.startswith("From") else [2] * 4),
            "UnsupportedModifier" if no_profile else "Portable",
        )
        return
    if owner in ("DSL", "Field"):
        if name in ("Rank", "DenseRank", "PercentRank", "CumeDist", "RowNumber"):
            if p:
                arr = "new IField[]{Sql.Literal(5)}"
                if "IEnumerable" in p[0]:
                    arr = "(System.Collections.Generic.IEnumerable<IField>)" + arr
                expr = f"Sql.{name}({arr}).WithinGroupOrderBy({KEY}.Asc())"
                vals = {
                    "Rank": [2],
                    "DenseRank": [2],
                    "PercentRank": [0.25],
                    "CumeDist": [0.4],
                }[name]
            else:
                expr = f"Sql.{name}().Over({order})"
                vals = {
                    "Rank": [1, 2, 3, 3],
                    "DenseRank": [1, 2, 3, 3],
                    "PercentRank": [0, 0.33333, 0.66667, 0.66667],
                    "CumeDist": [0.25, 0.5, 1, 1],
                    "RowNumber": [1, 2, 3, 4],
                }[name]
            yield result(select(expr), vals)
            return
        if name == "RatioToReport":
            arg = (
                ("Sql.Literal((int?)3)" if nullable else "Sql.Literal(3)")
                if "Field" in p[0]
                else "3"
            )
            yield result(select(f"Sql.RatioToReport({arg}).Over({full})"), [0.25] * 4)
            return
        if name == "Ntile":
            yield result(
                select(
                    f"Sql.Ntile({'Sql.Two()' if 'Field' in p[0] else '2'}).Over({order})"
                ),
                [1, 1, 2, 2],
            )
            return
        ref = name.endswith("Reference")
        q = TEXT if ref else NULLABLE if nullable else KEY
        stem = name.removesuffix("Reference")
        args = [q]
        if len(p) > 1:
            args.append("Sql.Two()" if "Field" in p[1] else "2")
        if len(p) > 2:
            v = '"19"' if ref else "(int?)19" if nullable else "19"
            args.append(f"Sql.Literal({v})" if "Field" in p[2] else v)
        offset = 2 if len(p) > 1 else 1
        fallback = 19 if len(p) > 2 else -999
        if stem == "Lag":
            vals = [fallback] * offset + INPUT[:-offset]
        elif stem == "Lead":
            vals = INPUT[offset:] + [fallback] * offset
        elif stem == "FirstValue":
            vals = [2] * 4
        elif stem == "LastValue":
            vals = INPUT
        elif stem == "NthValue":
            vals = [-999, 6, 6, 6]
        else:
            raise ValueError((name, p))
        yield result(
            select(f"Sql.{name}({','.join(args)}).Over({order})"),
            vals,
            "NavigationDefault" if len(p) > 2 else "Portable",
        )
        return
    if name in ("GetAggregateFields", "WithAggregateFields"):
        factory = owner.removesuffix("Agg")
        expr = f"Sql.{factory}(new IField[]{{Sql.One()}})"
        if name == "GetAggregateFields":
            yield result(
                f"Sql.Select(Sql.Literal(Sql.{factory}(new IField[]{{Sql.One(),Sql.Two()}}).GetAggregateFields().Length))",
                [2],
            )
        else:
            expr += f".WithAggregateFields(new IField[]{{Sql.Literal(5)}}).WithinGroupOrderBy({KEY}.Asc())"
            yield result(
                select(expr),
                {
                    "Rank": [2],
                    "DenseRank": [2],
                    "PercentRank": [0.25],
                    "CumeDist": [0.4],
                }[factory],
            )
        return
    if name in ("GetWindowField", "WithWindowField"):
        args = f"{KEY},2" if owner == "NthValue" else KEY
        expr = f"Sql.{owner}({args})"
        if name == "WithWindowField":
            expr += ".WithWindowField(Sql.Literal(37))"
        expr += ".GetWindowField().AsField(SqlTypes.Int32)"
        yield result(select(expr), [37] * 4 if name == "WithWindowField" else INPUT)
        return
    if name in (
        "GetWindowDefault",
        "WithWindowDefault",
        "GetWindowOffset",
        "WithWindowOffset",
    ):
        default = "Default" in name
        args = f"{KEY},Sql.Two()" + (",Sql.Literal(19)" if default else "")
        expr = f"Sql.{owner}({args})"
        if name.startswith("With"):
            expr += f".{name}(Sql.Literal(37))"
        expr += (
            ".GetWindowDefault()!.AsField(SqlTypes.Int32)"
            if default
            else ".GetWindowOffset()!"
        )
        yield result(
            f"Sql.Select({expr})",
            [(37 if name.startswith("With") else 19 if default else 2)],
        )
        return
    if name in ("GetTiles", "WithTiles"):
        expr = (
            "Sql.Ntile(Sql.Two())"
            + (".WithTiles(Sql.Literal(5))" if name == "WithTiles" else "")
            + ".GetTiles()"
        )
        yield result(f"Sql.Select({expr})", [5 if name == "WithTiles" else 2])
        return
    if name in (
        "GetNullTreatment",
        "WithNullTreatment",
        "GetFromFirstOrLast",
        "WithFromFirstOrLast",
    ):
        nulls = "NullTreatment" in name
        expr = (
            "Sql.FirstValue(" + KEY + ")"
            if nulls
            else "Sql.NthValue(" + KEY + ",Sql.Two())"
        )
        donor = expr + (
            ".RespectNulls().GetNullTreatment()"
            if nulls
            else ".FromFirst().GetFromFirstOrLast()"
        )
        expr += f".{'WithNullTreatment' if nulls else 'WithFromFirstOrLast'}({donor})"
        yield result(
            select(f"{expr}.Over({order})"), [2] * 4 if nulls else [-999, 6, 6, 6]
        )
        return
    if name in (
        "GetWindowDefinition",
        "WithWindowDefinition",
        "GetWindowName",
        "WithWindowName",
        "GetWindowSpecification",
        "WithWindowSpecification",
    ):
        suffix = name.removeprefix("Get").removeprefix("With")
        named = suffix != "WindowSpecification"
        spec = f'{order}.As("seq")'
        operand = {
            "WindowName": '"seq"',
            "WindowDefinition": spec,
            "WindowSpecification": order,
        }[suffix]
        receiver = f"Sql.RowNumber().Over({operand})"
        qry = select(f"Sql.RowNumber().With{suffix}({receiver}.Get{suffix}())")
        if named:
            qry += f".Window({spec})"
        yield result(qry, [1, 2, 3, 4])
        return
    raise ValueError((owner, name))


def capture_order_case():
    # C# evaluates the named fallback before the offset. A throwing offset prevents session access.
    return (
        "{ var t=" + TABLE + '; string trace=""; int Read(string tag) { trace+=tag; '
        'if(tag=="O") throw new System.ApplicationException("offset"); return 17; } '
        'OrmSession Open() { trace+="S"; return session; } try { _=Sql.Select('
        'Sql.Lag(fallback: Read("F"), value: '
        + KEY
        + ', offset: Read("O")).Over('
        + ORDERED
        + ")).From(t).ToList(Open()); return 0; } catch (System.ApplicationException e) "
        'when (e.Message=="offset") { return trace=="FO" ? 1 : 0; } }'
    )


def write(directory, family, only=None):
    directory.mkdir(parents=True, exist_ok=True)
    doc = json.loads(
        (ROOT / f"src/Orm/Language/Catalog/operations/{family}.json").read_bytes()
    )
    groups = defaultdict(list)
    rows = []
    for r in doc["Signatures"]:
        if (
            r["Disposition"]
            in ("non-language", "source-unavailable", "unsupported-mode")
            or only is not None
            and r["Id"] not in only
        ):
            continue
        for i, m in enumerate(r["CSharpMethods"]):
            for j, (query, expect, scenario) in enumerate(
                (aggregate if family == "E00" else window)(r, m)
            ):
                invalid = scenario == "UnsupportedModifier"
                prefix = ("UnavailableAnalytic" if invalid else "Analytic") + family
                group = f"{prefix}{sum(r['group'].startswith(prefix) for r in rows) // 18:02}"
                member = (
                    "Observe"
                    + r["DeclaringType"].removeprefix("org.jooq.").replace(".", "")
                    + r["Id"].rsplit(".", 1)[-1]
                    + f"m{i}c{j}"
                )
                exp = ", ".join(str(n) + "m" for n in sorted(expect))
                expr = (
                    "{ var t="
                    + TABLE
                    + "; var values="
                    + query
                    + ".ToList(session); "
                    + "var observed=System.Linq.Enumerable.Order(System.Linq.Enumerable.Select(values, v => (object?)v == null ? -999m : "
                    "System.Math.Round(System.Convert.ToDecimal(v,System.Globalization.CultureInfo.InvariantCulture),5))); return "
                    "System.Linq.Enumerable.SequenceEqual(observed,new decimal[]{"
                    + exp
                    + '}) ? 1 : throw new System.IO.InvalidDataException("Observed analytic values: " + string.Join(",",observed)); }'
                )
                groups[group].append((member, expr, 1, False))
                if (
                    r["DeclaringType"] == "org.jooq.impl.DSL"
                    and "lag(Field<T> field, int offset, T defaultValue)"
                    in r["Signature"]
                    and i == 0
                ):
                    groups[group].append(
                        (member + "EvaluationOrder", capture_order_case(), 1, False)
                    )
                    rows.append(
                        dict(
                            group=group,
                            method=member + "EvaluationOrder",
                            source=r["Id"],
                            symbol=documentation_id(m),
                            operation=r["OperationId"],
                            scenario="Portable",
                            noSupportedProfile=False,
                        )
                    )
                rows.append(
                    dict(
                        group=group,
                        method=member,
                        source=r["Id"],
                        symbol=documentation_id(m),
                        operation=r["OperationId"],
                        scenario=scenario,
                        noSupportedProfile=invalid,
                    )
                )
    if only is None:
        assert len(set(r["source"] for r in rows)) == {"E00": 18, "E10": 99}[family]
    write_groups(
        directory,
        groups,
        "Compare original analytic values and ordered aggregate operands on the physical provider.",
    )
    (directory / (family.lower() + "-analytic-sources.json")).write_text(
        json.dumps(rows, indent=2) + "\n"
    )


if __name__ == "__main__":
    write(Path(sys.argv[1]), sys.argv[2])
