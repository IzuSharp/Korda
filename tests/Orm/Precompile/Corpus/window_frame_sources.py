"""Exercise the original Q07 window declarations over a table with a peer group."""

from collections import defaultdict
import json
from pathlib import Path
import re
import sys

from cte_degrees import write_groups
from scalar_operators import documentation_id

ROOT = Path(__file__).resolve().parents[4]
KEY = 't.Column("n",SqlTypes.Int32)'
BASE = f"Sql.Window().OrderBy({KEY}.Asc())"
DATA = (2, 6, 7, 7)
CURRENT = "CurrentRow"
START = "UnboundedPreceding"
END = "UnboundedFollowing"


def bound(kind):
    return (
        "WindowBound." + kind + ("(2L)" if kind in ("Preceding", "Following") else "")
    )


def frame_rows(unit, start, end, exclude="NoOthers"):
    """Independent SQL frame membership for offsets of two and keys (2, 6, 7, 7)."""
    if (
        start == END
        or end == START
        or ["UnboundedPreceding", "Preceding", CURRENT, "Following", END].index(start)
        > [START, "Preceding", CURRENT, "Following", END].index(end)
    ):
        return None
    coords = (
        list(range(len(DATA)))
        if unit == "Rows"
        else (
            DATA if unit == "Range" else [sorted(set(DATA)).index(key) for key in DATA]
        )
    )
    offsets = {START: -1000, "Preceding": -2, CURRENT: 0, "Following": 2, END: 1000}
    return [
        sum(
            x + offsets[start] <= y <= x + offsets[end]
            and not (exclude == "Group" and DATA[i] == DATA[j])
            and not (exclude == "Ties" and DATA[i] == DATA[j] and i != j)
            and not (exclude == "CurrentRow" and i == j)
            for j, y in enumerate(coords)
        )
        for i, x in enumerate(coords)
    ]


def framed(spec):
    return f"Sql.Select(Sql.Count({KEY}).Over({spec})).From(t)"


def around(spec, unit, start, end):
    return f"{spec}.{unit}Between({bound(start)}).And({bound(end)})"


def case(row, method):
    sig = row["Signature"]
    java = re.search(r"(\$?\w+)\(", sig)[1]
    owner = row["DeclaringType"].split(".")[-1]
    name = method["MethodName"]
    frame = re.fullmatch(
        r"(rows|range|groups)(Between)?(CurrentRow|Preceding|Following|UnboundedFollowing|UnboundedPreceding)",
        java,
    )
    finish = re.fullmatch(
        r"and(CurrentRow|Preceding|Following|UnboundedPreceding|UnboundedFollowing)",
        java,
    )
    full = around(BASE, "Rows", START, END)
    ordered = frame_rows("Range", START, CURRENT)
    default = [len(DATA)] * len(DATA)
    if frame or finish:
        if frame:
            which, between, first = frame.groups()
            unit = which.title()
            last = END if between else CURRENT
            spec = (
                around(BASE, unit, first, last)
                if between
                else f"{BASE}.{unit}({bound(first)})"
            )
        else:
            first, last, unit = START, finish[1], "Rows"
            spec = around(BASE, unit, first, last)
        expect = frame_rows(unit, first, last)
        return framed(spec), expect, "Invalid" if expect is None else unit
    if java.startswith("exclude"):
        exclusion = java.removeprefix("exclude")
        return (
            framed(f"{full}.Exclude(WindowExclusion.{exclusion})"),
            frame_rows("Rows", START, END, exclusion),
            "Exclude",
        )
    if java == "over":
        typ = method["Parameters"][-1]["Type"]
        decl = f'{BASE}.As("ordered")'
        if typ == "Korda.Orm.NamedWindow":
            return (
                f"Sql.Select(Sql.Count({KEY}).Over({decl})).From(t).Window({decl})",
                ordered,
                "Named",
            )
        if typ == "Korda.Orm.WindowSpec":
            return framed(BASE), ordered, "Rows"
        if typ in ("System.String", "Korda.Orm.SqlName"):
            ref = '"ordered"' if typ == "System.String" else 'Sql.Name("ordered")'
            return (
                f"Sql.Select(Sql.Count({KEY}).Over({ref})).From(t).Window({decl})",
                ordered,
                "Named",
            )
        return f"Sql.Select(Sql.Count({KEY}).Over()).From(t)", default, "Rows"
    if java in ("addWindow", "window", "$window"):
        d1 = f'{BASE}.As("first_window")'
        d2 = f'Sql.Window().PartitionBy({KEY}).As("grouped")'
        query = f'Sql.Select(Sql.Count({KEY}).Over("grouped").Add(Sql.Count({KEY}).Over("first_window"))).From(t)'
        target = f"{query}.Window({d1}).Window({d2})"
        if name in ("GetWindows", "WithWindows"):
            target = f"{query}.WithWindows(Sql.Select(Sql.One()).Window({d1}).Window({d2}).GetWindows())"
        return target, [2, 3, 6, 6], "Named"
    if name in ("GetName", "GetSpecification", "GetWindowDefinition"):
        d = f'{BASE}.As("ordered")'
        if name == "GetSpecification":
            return framed(d + ".GetSpecification()"), ordered, "Rows"
        key = (
            d + ".GetName()"
            if name == "GetName"
            else f"Sql.Window({d}).GetWindowDefinition()!"
        )
        return (
            f"Sql.Select(Sql.Count({KEY}).Over({key})).From(t).Window({d})",
            ordered,
            "Named",
        )
    if name in ("OrderBy", "PartitionBy"):
        start = BASE if java == "$orderBy" else "Sql.Window()"
        if name == "OrderBy":
            expr = f"{start}.OrderBy(new SortField[] {{ {KEY}.Desc(), {KEY}.Asc() }})"
            return framed(expr), [2, 2, 3, 4], "Rows"
        if java == "$partitionBy":
            return framed(f"{start}.PartitionBy({KEY}).PartitionBy(new IField[] {{ Sql.One() }})"), default, "Rows"
        expr = f"{start}.PartitionBy(new IField[] {{ {KEY}, Sql.One() }})"
        return framed(expr), [1, 1, 2, 2], "Rows"
    if name in ("GetOrderBy", "GetPartitionBy"):
        is_sort = name == "GetOrderBy"
        spec = (
            f"Sql.Window().OrderBy({KEY}.Desc(),{KEY}.Asc())"
            if is_sort
            else f"Sql.Window().PartitionBy({KEY},Sql.One())"
        )
        return f"Sql.Select(Sql.Literal({spec}.{name}().Length))", [2], "Inspect"
    if name in ("GetFrameUnits", "WithFrameUnits"):
        donor = around(BASE, "Groups", START, END)
        return (
            framed(f"{full}.WithFrameUnits({donor}.GetFrameUnits())"),
            default,
            "Groups",
        )
    if name in ("GetFrameStart", "WithFrameStart"):
        donor = around(BASE, "Rows", CURRENT, END)
        return (
            framed(f"{full}.WithFrameStart({donor}.GetFrameStart()!)"),
            frame_rows("Rows", CURRENT, END),
            "Rows",
        )
    if name in ("GetFrameEnd", "WithFrameEnd"):
        donor = around(BASE, "Rows", START, CURRENT)
        return (
            framed(f"{full}.WithFrameEnd({donor}.GetFrameEnd()!)"),
            frame_rows("Rows", START, CURRENT),
            "Rows",
        )
    if name in ("GetExclude", "WithExclude"):
        return (
            framed(
                f"{full}.WithExclude({full}.Exclude(WindowExclusion.Ties).GetExclude())"
            ),
            frame_rows("Rows", START, END, "Ties"),
            "Exclude",
        )
    raise ValueError((owner, java, name))


def write(directory, only=None):
    directory.mkdir(parents=True, exist_ok=True)
    specs = json.loads(
        (ROOT / "src/Orm/Language/Catalog/operations/Q07.json").read_bytes()
    )
    groups = defaultdict(list)
    records = []
    for row in specs["Signatures"]:
        if row["Disposition"] in (
            "non-language",
            "unsupported-mode",
            "source-unavailable",
        ):
            continue
        if only is not None and row["Id"] not in only:
            continue
        for idx, m in enumerate(row["CSharpMethods"]):
            query, values, scenario = case(row, m)
            neg = values is None
            prefix = "InvalidWindowDeclaration" if neg else "WindowDeclaration"
            group = f"{prefix}{sum(r['group'].startswith(prefix) for r in records) // 22:02}"
            member = (
                "Frame"
                + row["DeclaringType"].split(".")[-1]
                + row["Id"].rsplit(".", 1)[-1]
                + str(idx)
            )
            expected = ", ".join(map(str, sorted(values or [])))
            expr = (
                '{ var t=Table.Define(Sql.Name("orm_window_source")); var values='
                + query
                + ".ToList(session); "
                + "var observed=System.Linq.Enumerable.Order(System.Linq.Enumerable.Select(values, v => (int)v)); "
                + "return System.Linq.Enumerable.SequenceEqual(observed,new int[]{"
                + expected
                + '}) ? 1 : throw new System.IO.InvalidDataException("Observed window counts: " + string.Join(",",observed)); }'
            )
            groups[group].append((member, expr, 1, False))
            records.append(
                dict(
                    group=group,
                    method=member,
                    source=row["Id"],
                    symbol=documentation_id(m),
                    scenario=scenario,
                    expectedDiagnostic="ORMPC008" if neg else None,
                    operation=row["OperationId"],
                )
            )
    if only is None:
        assert len({r["source"] for r in records}) == 147 and len(records) == 249
    else:
        assert {r["source"] for r in records} == only
    write_groups(
        directory,
        groups,
        "Compare the original window partitions and frame counts on physical rows.",
    )
    (directory / "window-frame-sources.json").write_text(
        json.dumps(records, indent=2) + "\n"
    )


if __name__ == "__main__":
    write(Path(sys.argv[1]))
