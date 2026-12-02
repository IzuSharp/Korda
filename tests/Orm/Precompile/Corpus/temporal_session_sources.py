"""Bind the remaining upstream clock, format, extract and session sources to installed consumers."""
from hashlib import sha256
import json
from pathlib import Path
from scalar_operators import documentation_id
from scalar_temporal_cases import temporal_case

FAMILIES = {
    "E05": {"toKeyword", "toName", "toSQL", "extract", "extractLarge", "now", "currentDate", "currentTime",
            "currentTimestamp", "currentLocalDate", "currentLocalTime", "currentLocalDateTime", "currentInstant",
            "currentOffsetTime", "currentOffsetDateTime", "instant", "offsetDateTime", "offsetTime", "microsecond",
            "millisecond", "timezone", "timezoneHour", "timezoneMinute", "toChar", "toDate", "toLocalDate",
            "toLocalDateTime", "toTimestamp"},
    "E06": {"currentCatalog", "currentSchema", "currentUser", "uuid", "uuidToBin"},
}
# The same typed overloads and their observable controls are already executed by
# TemporalQueries.cs.txt / TemporalConsumer.cs.txt in the ordinary SDK suite.
TYPED = {
    "M:Korda.Orm.DatePartNames.ToKeyword(Korda.Orm.SqlDatePart)": "ExtractPart",
    "M:Korda.Orm.DatePartNames.ToName(Korda.Orm.SqlDatePart)": "ConfiguredPart",
    "M:Korda.Orm.Sql.CurrentLocalDateTime(System.Int32)": "RequestedClock",
    "M:Korda.Orm.Sql.Now(Korda.Orm.Field{System.Int32})": "FixedClock",
    "M:Korda.Orm.Sql.Instant(System.String)": "Instant",
    "M:Korda.Orm.Sql.OffsetDateTime(System.String)": "OffsetStamp",
    "M:Korda.Orm.Sql.OffsetTime(System.String)": "OffsetClock",
    "M:Korda.Orm.Sql.OffsetTimeNullable(System.String)": "NullableOffsetClock",
}
CARRIERS = {"DateOnly": ("Date", "Day"), "DateTime": ("Timestamp", "Stamp"),
            "TimeOnly": ("Time", "Clock"), "DateTimeOffset": ("TimestampTz", "Instant"),
            "SqlOffsetTime": ("OffsetTime", "Offset"), "Guid": ("Uuid", "Key")}


def call(method):
    name = method["MethodName"]
    stem = name.removesuffix("Nullable")
    if method["DeclaringType"] == "Korda.Orm.DatePartNames":
        return 'Sql.Literal(SqlDatePart.IsoDayOfWeek.ToSql())', 'DatePart', False
    args, shape, nullable = [], "", False
    for param in method["Parameters"]:
        role, kind = param["Name"], param["Type"]
        field = kind.startswith("Korda.Orm.Field`1<")
        inner = kind[len("Korda.Orm.Field`1<"):-1] if field else kind
        lifted = inner.startswith("System.Nullable`1<")
        typ = (inner[len("System.Nullable`1<"):-1] if lifted else inner).split(".")[-1]
        if role == "part":
            args.append("SqlDatePart.Day" if shape in ("DateOnly", "DateTime", "DateTimeOffset") else "SqlDatePart.Hour")
            continue
        if role == "resultType":
            args.append("SqlTypes." + ("NullableInt64" if name.endswith("Nullable") else "Int64"))
            continue
        if role == "precision":
            args.append("Sql.Literal(0)" if field else "0")
            continue
        if typ == "String":
            is_clock = stem in ("ToTimestamp", "ToLocalDateTime")
            mask = role == "formatMask"
            value = ("TimestampMask" if is_clock else "DateMask") if mask else ("TimestampText" if is_clock else "DateText")
            lifted = name.endswith("Nullable") and not mask
            expr = "v." + ("Nullable" if lifted else "") + value
            descriptor = ("Nullable" if lifted or field and mask and name.endswith("Nullable") else "") + "Text"
            if field and mask and name.endswith("Nullable"):
                expr = "(string?)" + expr
        else:
            desc, token = CARRIERS[typ]
            descriptor = ("Nullable" if lifted else "") + desc
            expr = "v." + ("Nullable" if lifted else "") + token
        if not shape:
            shape = typ
        nullable |= lifted
        args.append(f"Sql.Value({expr}, SqlTypes.{descriptor})" if field else expr)
    label = stem
    if stem in ("Extract", "ExtractLarge"):
        label = "Extract" + shape
    if stem == "ToChar":
        label = "ToCharMask" if len(args) == 2 else "ToCharPlain"
    if not method["Parameters"] and stem in ("Now", "CurrentTimestamp", "CurrentLocalDateTime"):
        label = "LocalClock"
    if method["Parameters"] and stem in ("Now", "CurrentTimestamp", "CurrentLocalDateTime"):
        label = "LocalClockSeconds"
    return f'Sql.{name}({", ".join(args)})', label, nullable


def profile_names(shape):
    if shape == "ExtractDateTimeOffset":
        return ("postgresql-utc",)
    if shape in {"ExtractSqlOffsetTime", "OffsetTime", "CurrentOffsetTime", "Timezone", "TimezoneHour",
                 "TimezoneMinute", "ToCharMask", "ToDate", "ToLocalDate", "ToLocalDateTime", "ToTimestamp", "Millisecond"}:
        return ("postgresql-18",)
    if shape == "Microsecond":
        return ("postgresql-18", "mysql-8.4", "mariadb-11.8")
    return ("postgresql-18", "sqlite-3.45", "mysql-8.4", "mariadb-11.8")


def write(directory, require_profiles=False):
    directory.mkdir(parents=True, exist_ok=True)
    catalog = Path(__file__).resolve().parents[4] / "src/Orm/Language/Catalog/operations"
    symbols = {}
    for family, methods in FAMILIES.items():
        for row in json.loads((catalog / (family + ".json")).read_bytes())["Signatures"]:
            if row["Id"].split(".")[-2] not in methods:
                continue
            for method in row["CSharpMethods"]:
                symbol = documentation_id(method)
                op = row["OperationId"]
                if symbol not in symbols:
                    archived = TYPED.get(symbol)
                    if temporal_case(method, op) is not None:
                        archived = "scalar_temporal_cases"
                    body, check, lifted = ("", "", False) if archived else call(method)
                    series = "TemporalSession" + sha256(symbol.encode()).hexdigest()[:16]
                    symbols[symbol] = dict(symbol=symbol, operation=op, sources=[], existing=archived,
                                           method=series, expression=body, check=check, nullable=lifted)
                symbols[symbol]["sources"].append(row["Id"])
    assert len(symbols) == 166 and len({s for row in symbols.values() for s in row["sources"]}) == 80
    live = [r for r in symbols.values() if not r["existing"]]
    def bodies(compiled):
        lines = []
        for row in live:
            if compiled and require_profiles:
                names = ", ".join(json.dumps(name) for name in profile_names(row["check"]))
                lines.append(f"    [SqlPrecompile(SqlPrecompilePolicy.Require, ProfileNames=[{names}])]")
            lines.append("    internal static object? " + row["method"] +
                         "(TemporalSessionInputs v, OrmSession session) => Sql.Select(" +
                         row["expression"] + ").Single(session);")
        return "\n".join(lines)
    header = 'using Korda.Orm; using Korda.Orm.Execution;\n'
    for implementation in ("CompiledTemporalSession", "OrdinaryTemporalSession"):
        policy = '' if implementation.startswith('Compiled') else '[SqlPrecompile(SqlPrecompilePolicy.Off,Reason="Compare SQL temporal and session operations on the same physical connection.")]\n'
        (directory / (implementation + '.cs')).write_text(header + policy + 'internal static class ' + implementation + '\n{\n' + bodies(implementation.startswith('Compiled')) + '\n}\n')
    checks = '\n'.join('        check(' + json.dumps(r["method"]) + ', ' + json.dumps(r["check"]) + ', ' +
        str(r["nullable"]).lower() + ', CompiledTemporalSession.' + r["method"] + ', OrdinaryTemporalSession.' + r["method"] + ');' for r in live)
    (directory / 'TemporalSessionCases.cs').write_text(header + 'internal static class TemporalSessionCases {\n' +
        '    internal static void Run(Action<string,string,bool,Func<TemporalSessionInputs,OrmSession,object?>,Func<TemporalSessionInputs,OrmSession,object?>> check)\n    {\n' + checks + '\n    }\n}\n')
    (directory / 'temporal-session-sources.json').write_text(json.dumps(list(symbols.values()), indent=2) + '\n')
    return symbols


if __name__ == "__main__":
    import argparse
    parser = argparse.ArgumentParser()
    parser.add_argument("directory", type=Path)
    parser.add_argument("--require-profiles", action="store_true")
    args = parser.parse_args()
    write(args.directory, args.require_profiles)
