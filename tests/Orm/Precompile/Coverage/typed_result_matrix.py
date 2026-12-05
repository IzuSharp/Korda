"""Generate and reconcile a four-provider consumer of the two generic SQL/JSON RETURNING methods."""
import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path
from tempfile import TemporaryDirectory

CORPUS = Path(__file__).resolve().parents[1] / "Corpus"
PROFILES = {"PostgreSql": "postgresql-18", "Sqlite": "sqlite-3.45", "MySql": "mysql-8.4", "MariaDb": "mariadb-11.8"}
TYPES = (
    ("Int8", "sbyte", -7), ("UInt8", "byte", 7), ("Int16", "short", -7), ("UInt16", "ushort", 7),
    ("Int32", "int", -7), ("UInt32", "uint", 7), ("Int64", "long", -7), ("UInt64", "ulong", 7),
    ("DecimalInteger", "BigInteger", 7), ("Boolean", "bool", True), ("Float32", "float", 1.25),
    ("Float64", "double", 1.25), ("Decimal", "decimal", 1.25), ("Text", "string", "abc"),
    ("Binary", "byte[]", "abc"), ("Uuid", "Guid", "12345678-9012-4abc-8123-456789012345"),
    ("Date", "DateOnly", "2020-02-03"), ("Time", "TimeOnly", "12:13:14.123456"),
    ("OffsetTime", "SqlOffsetTime", "12:13:14.123456+00"),
    ("Timestamp", "DateTime", "2020-02-03 12:13:14.123456"),
    ("TimestampTz", "DateTimeOffset", "2020-02-03 12:13:14.123456+00"), ("Json", "JsonText", 7),
)
FACETS = (("Varchar3", "Text", ".Length(3)"), ("Decimal7_2", "Decimal", ".Precision(7, 2)"),
          ("Time3", "Time", ".Precision(3)"), ("Timestamp3", "Timestamp", ".Precision(3)"))
HEADER = "using Korda.Orm; using Korda.Orm.Execution; using System.Numerics;\n"


def sites():
    forms = {name: (name, clr, value, "") for name, clr, value in TYPES}
    for name, base, facets in FACETS:
        _, clr, value, _ = forms[base]
        forms[name] = base, clr, value, facets
    for name, (base, clr, value, facets) in forms.items():
        for nullable in (False, True):
            result = clr + ("?" if nullable else "")
            target = ("Sql.GetDataType<" + result + ">()" if base == "Json" else
                      "SqlTypes." + ("Nullable" if nullable else "") + base + facets)
            for receiver in ("Value", "Query"):
                for spelling in ("Literal", "Captured"):
                    method = receiver + name + ("Optional" if nullable else "Required") + spelling
                    path = 'Sql.Literal("$.v")' if spelling == "Literal" else "Sql.Value(p,SqlTypes.Text)"
                    expression = f"Sql.Json{receiver}(Sql.Value(d),{path}).Returning({target}).NullOnEmpty().NullOnError()"
                    yield method, result, expression, value


def postgres_wire_sites():
    for target, clr, sample, expected in (
            ("DayToSecond", "TimeSpan", "1 day 02:03:04.123456", "TimeSpan.FromTicks(937841234560)"),
            ("TupleId", "SqlTupleId", "(65537,258)", "new SqlTupleId(65537, 258)")):
        for receiver in ("Value", "Query"):
            for nullable in (False, True):
                method = receiver + ("Optional" if nullable else "Required") + target
                result = clr + ("?" if nullable else "")
                descriptor = "SqlTypes." + ("Nullable" if nullable else "") + target
                path = 'Sql.Value(p, SqlTypes.Text)' if nullable else 'Sql.Literal("$.v")'
                expression = f"Sql.Json{receiver}(Sql.Value(d), {path}).Returning({descriptor}).NullOnError()"
                yield method, result, expression, sample, expected, nullable
    for receiver in ("Value", "Query"):
        expected = 'SqlXml.ValueOf("<n/>")' if receiver == "Value" else r'SqlXml.ValueOf("\"<n/>\"")'
        for nullable in (False, True):
            method = receiver + ("Optional" if nullable else "Required") + "Xml"
            target = "SqlTypes.NullableReference(SqlXml.Type)" if nullable else "SqlXml.Type"
            path = 'Sql.Value(p, SqlTypes.Text)' if nullable else 'Sql.Literal("$.v")'
            expression = f"Sql.Json{receiver}(Sql.Value(d), {path}).Returning({target}).NullOnError()"
            yield method, "SqlXml?" if nullable else "SqlXml", expression, "<n/>", expected, nullable
    for name, clr, sample, value in (
            ("Inet", "SqlInet", "192.0.2.17/24", 'new SqlInet(System.Net.IPAddress.Parse("192.0.2.17"), 24)'),
            ("Cidr", "System.Net.IPNetwork", "2001:db8::/64", 'System.Net.IPNetwork.Parse("2001:db8::/64")')):
        for receiver in ("Value", "Query"):
            for nullable in (False, True):
                method = receiver + ("Optional" if nullable else "Required") + name
                target = f"AdvancedTypeCatalog.{name}.Type" + (".AsNullable()" if nullable else "")
                path = 'Sql.Value(p, SqlTypes.Text)' if nullable else 'Sql.Literal("$.v")'
                expression = f"Sql.Json{receiver}(Sql.Value(d), {path}).Returning({target}).NullOnError()"
                # QUERY preserves the quotes of a JSON string. The network input function rejects them.
                yield method, clr + ("?" if nullable else ""), expression, sample, value if receiver == "Value" else "null", nullable

    for receiver in ("Value", "Query"):
        for nullable in (False, True):
            method = receiver + ("Optional" if nullable else "Required") + "EnumLabel"
            declaration = ('Sql.PostgresType<string>(PostgresTypeFamily.Enum, Sql.Name("korda_wire", "status"), '
                           '"postgresql.enum.text-labels.v1", static label => label)')
            target = declaration + ".Type" + (".AsNullableReference()" if nullable else "")
            path = "Sql.Value(p, SqlTypes.Text)" if nullable else 'Sql.Literal("$.v")'
            expression = f"Sql.Json{receiver}(Sql.Value(d), {path}).Returning({target}).NullOnError()"
            expected = '"Ready"' if receiver == "Value" else r'"\"Ready\""'
            yield method, "string" + ("?" if nullable else ""), expression, "Ready", expected, nullable

    for receiver in ("Value", "Query"):
        for nullable in (False, True):
            method = receiver + ("Optional" if nullable else "Required") + "NativeEnum"
            clr = "WireStatus?" if nullable else "WireStatus"
            optional = ", SqlNullability.Nullable" if nullable else ""
            target = (f'Sql.PostgresType<{clr}>(PostgresTypeFamily.Enum, Sql.Name("korda_wire", "native_status"), '
                      f'"enum.labels", static value => value{optional}).Type')
            path = "Sql.Value(p, SqlTypes.Text)" if nullable else 'Sql.Literal("$.v")'
            expression = f"Sql.Json{receiver}(Sql.Value(d), {path}).Returning({target})"
            expected = "WireStatus.Ready" if receiver == "Value" else "WireStatus.QuotedReady"
            yield method, clr, expression, "Ready", expected, nullable

    for name, clr, sample, value, query_value in (
            ("Citext", "string", "MiXeD", '"MiXeD"', r'"\"MiXeD\""'),
            ("Ltree", "string", "Root.Leaf", '"Root.Leaf"', "null"),
            ("Hstore", "System.Collections.Immutable.ImmutableDictionary<string,string?>", "Key=>NULL, key=>lower", "true", "null")):
        for receiver in ("Value", "Query"):
            for nullable in (False, True):
                method = receiver + ("Optional" if nullable else "Required") + name
                target = f"AdvancedTypeCatalog.{name}.Type" + (".AsNullableReference()" if nullable else "")
                path = 'Sql.Value(p, SqlTypes.Text)' if nullable else 'Sql.Literal("$.v")'
                expression = f"Sql.Json{receiver}(Sql.Value(d),{path}).Returning({target}).NullOnError()"
                yield method, clr + ("?" if nullable else ""), expression, sample, value if receiver == "Value" else query_value, nullable

    for name, clr, lower, upper in (("Int4Range", "int", 1, 4), ("Int8Range", "long", 9007199254740993, 9007199254740998)):
        for receiver in ("Value", "Query"):
            for nullable in (False, True):
                method = receiver + ("Optional" if nullable else "Required") + name
                target = f"AdvancedTypeCatalog.{name}.Type" + (".AsNullable()" if nullable else "")
                path = 'Sql.Value(p, SqlTypes.Text)' if nullable else 'Sql.Literal("$.v")'
                expression = f"Sql.Json{receiver}(Sql.Value(d),{path}).Returning({target}).NullOnError()"
                sample = f"[{lower},{upper}]" if receiver == "Value" else [lower, upper]
                expected = (f"SqlRange<{clr}>.Create(RangeBound<{clr}>.Finite({lower}, true), "
                            f"RangeBound<{clr}>.Finite({upper + 1}, false), System.Collections.Generic.Comparer<{clr}>.Default)")
                yield method, f"SqlRange<{clr}>" + ("?" if nullable else ""), expression, sample, expected, nullable

    for name, element, clr, values, pg_input, expected in (
            ("Ints", "Int32", "int", [7, -9], "{7,-9}", "new int[] { 7, -9 }"),
            ("NullableInts", "NullableInt32", "int?", [7, None, -9], "{7,NULL,-9}", "new int?[] { 7, null, -9 }"),
            ("Longs", "Int64", "long", [9007199254740993, -9], "{9007199254740993,-9}", "new long[] { 9007199254740993L, -9 }"),
            ("NullableLongs", "NullableInt64", "long?", [None, -9223372036854775808], "{NULL,-9223372036854775808}", "new long?[] { null, long.MinValue }"),
            ("Text", "NullableText", "string?", ["comma,value", None, "NULL"], '{"comma,value",NULL,"NULL"}',
             'new string?[] { "comma,value", null, "NULL" }')):
        for receiver in ("Value", "Query"):
            for nullable in (False, True):
                method = receiver + ("Optional" if nullable else "Required") + name + "Array"
                descriptor = f"Sql.ArrayType(SqlTypes.{element}).Type"
                if nullable:
                    descriptor = "SqlTypes.Nullable(" + descriptor + ")"
                path = "Sql.Value(p, SqlTypes.Text)" if nullable else 'Sql.Literal("$.v")'
                expression = f"Sql.Json{receiver}(Sql.Value(d), {path}).Returning({descriptor}).NullOnError()"
                yield method, f"SqlArray<{clr}>" + ("?" if nullable else ""), expression, pg_input if receiver == "Value" else values, expected, nullable


def write_postgres_wire(directory):
    methods = []
    checks = []
    for method, result, expression, sample, expected, nullable in postgres_wire_sites():
        methods.append(f"    internal static {result} {method}(OrmSession s, JsonText d, string p) => Sql.Select({expression}).Single(s);")
        document = json.dumps(json.dumps({"v": sample}, separators=(",", ":")))
        original = f'OriginalWire.{method}(session, d, "$.v")'
        compiled = f'CompiledWire.{method}(session, d, "$.v")'
        if result.startswith("SqlArray<"):
            original = f"ArrayEntries({original}, {expected})"
            compiled = f"ArrayEntries({compiled}, {expected})"
            expected = "true"
        if method.endswith("Hstore"):
            original, compiled = f"HstoreEntries({original})", f"HstoreEntries({compiled})"
        checks.append(f'            Wire("{method}", JsonText.Parse({document}), {expected}, {str(nullable).lower()}, '
                      f'd => {original}, d => {compiled});')
    for cls in ("CompiledWire", "OriginalWire"):
        attribute = '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Compare PostgreSQL wire types with their ordinary reader.")]' if cls == "OriginalWire" else ""
        (directory / (cls + ".cs")).write_text(HEADER + attribute + "\ninternal static class " + cls + "\n{\n" + "\n".join(methods) + "\n}\n")
    return "\n".join(checks)


def write(directory):
    directory.mkdir(exist_ok=True, parents=True)
    program = (CORPUS / "DocumentPathPolicyProgram.cs.txt").read_text()
    # The ordinary provider fixture registers these closed Npgsql readers.
    # Include their real wire results in the typed RETURNING comparison.
    builder = "new NpgsqlSlimDataSourceBuilder(dsn)"
    if program.count(builder) != 1:
        raise ValueError("Expected one PostgreSQL data source builder.")
    program = program.replace(builder, builder + ".EnableKordaOffsetTime().EnableExtraConversions().EnableNetworkTypes().EnableRanges().EnableArrays().EnableLTree()")
    # The private PostgreSQL fixture owns its database. Install the extensions before
    # building the data source so its binary codecs can resolve this database's OIDs.
    setup = """if (family == "PostgreSql")
{
    using var setupSource = new NpgsqlSlimDataSourceBuilder(dsn).Build();
    using var setupConnection = setupSource.OpenConnection();
    using var setupCommand = setupConnection.CreateCommand();
    setupCommand.CommandText = "CREATE EXTENSION IF NOT EXISTS citext WITH SCHEMA public; " +
        "CREATE EXTENSION IF NOT EXISTS ltree WITH SCHEMA public; CREATE EXTENSION IF NOT EXISTS hstore WITH SCHEMA public; " +
        "CREATE SCHEMA IF NOT EXISTS korda_wire; DO $$ BEGIN IF pg_catalog.to_regtype('korda_wire.status') IS NULL THEN " +
        "CREATE TYPE korda_wire.status AS ENUM ('Ready', '\\"Ready\\"'); END IF; " +
        "IF pg_catalog.to_regtype('korda_wire.native_status') IS NULL THEN " +
        "CREATE TYPE korda_wire.native_status AS ENUM ('Ready', '\\"Ready\\"'); END IF; END $$";
    setupCommand.ExecuteNonQuery();
}
"""
    program = program.replace("using var pg = family", setup + "using var pg = family")
    codecs = """new ProviderCodecCatalogBuilder(PostgreSqlServices.DefaultCodecs).AddPostgreSqlEnumLabels(
            Sql.PostgresType<string>(PostgresTypeFamily.Enum, Sql.Name("korda_wire", "status"),
                "postgresql.enum.text-labels.v1", static label => label), ["Ready", "\\"Ready\\""]).AddPostgreSqlEnum(
                EnumMap<WireStatus>.Create(Sql.Name("korda_wire", "native_status"),
                    [(WireStatus.Ready, "Ready"), (WireStatus.QuotedReady, "\\"Ready\\"")])).Build()"""
    program = program.replace("PostgreSqlServices.DefaultCodecs", codecs)
    call = 'PathPolicyChecks.Run(connection, session, selected.Family, selected == profile ? "policy" : "replay");'
    if program.count(call) != 1:
        raise ValueError("Expected one four-provider dispatch in the physical consumer.")
    (directory / "Program.cs").write_text(program.replace(call, 'Checks.Run(session, selected, selected == profile ? "native" : "replay");'))
    methods, cases = [], []
    for method, result, expression, value in sites():
        methods.append(f"    internal static {result} {method}(OrmSession s,JsonText? d,string p) => Sql.Select({expression}).Single(s);")
        literal = json.dumps(json.dumps({"v": value}, ensure_ascii=False), ensure_ascii=False)
        cases.extend((f'        Check("{method}", JsonText.Parse({literal}),',
                      f'            document => Original.{method}(session, document, "$.v"),',
                      f'            document => Compiled.{method}(session, document, "$.v"));'))
    for cls, attribute in (("Compiled", ""), ("Original", '[SqlPrecompile(SqlPrecompilePolicy.Off,Reason="Compare each SQL/JSON result type with its ordinary result reader.")]')):
        (directory / (cls + ".cs")).write_text(HEADER + attribute + "\ninternal static class " + cls + "\n{\n" + "\n".join(methods) + "\n}\n")
    template = Path(__file__).with_name("TypedResultChecks.cs.txt").read_text()
    (directory / "Checks.cs").write_text(HEADER + template.replace("        // SQL/JSON result cases", "\n".join(cases))
                                        .replace("            // PostgreSQL interval and locator cases", write_postgres_wire(directory)))


def verify_admitted_results(family, active, observations, modes):
    # The sample values are the same for the four provider fixtures. QUERY
    # passes serialized JSON to the result type, while VALUE unwraps scalars.
    values = {name: "value/" + str(value) for name, _, value in TYPES}
    values.update({
        "Binary": "bytes/616263", "Date": "date/2020-02-03", "Time": "time/12:13:14.1234560",
        "OffsetTime": "offset-time/43994123456000/0", "Timestamp": "date-time/2020-02-03T12:13:14.1234560",
        "TimestampTz": "instant/2020-02-03T12:13:14.1234560+00:00", "Varchar3": "value/abc",
        "Decimal7_2": "value/1.25", "Time3": "time/12:13:14.1230000", "Timestamp3": "date-time/2020-02-03T12:13:14.1230000",
    })
    quoted = {"Text": 'value/"abc"', "Binary": "bytes/2261626322", "Varchar3": None, "Uuid": None}
    json_null = {"Text": "value/null", "Json": "value/null", "Binary": "bytes/6E756C6C"}
    # Only documented type/codec exclusions lack a physical template.
    restricted = {"PostgreSql": {"UInt64"}, "Sqlite": {"UInt64", "OffsetTime"},
                  "MySql": {"OffsetTime"}, "MariaDb": {"OffsetTime"}}[family]
    for receiver in ("Value", "Query"):
        for target, value in values.items():
            for nullable in ("Optional", "Required"):
                sql_null = "null" if nullable == "Optional" else "KORM-MAP-003/Read"
                selected = quoted.get(target, value) if receiver == "Query" else value
                wanted = (selected or sql_null, sql_null, json_null.get(target, sql_null) if receiver == "Query" else sql_null)
                for spelling in ("Literal", "Captured"):
                    name = receiver + target + nullable + spelling
                    if name not in active:
                        if target not in restricted:
                            raise ValueError(f"{family} {name} is missing its established result template.")
                        continue
                    for mode in modes:
                        actual = tuple(observations[mode, name, case] for case in ("typed", "empty", "json-null"))
                        if actual != wanted:
                            raise ValueError(f"{family} {mode} {name} expected {wanted}, got {actual}.")



def captured_temporal_gaps(family, refusals):
    # Every generated document is an ordinary JsonText? parameter. Only the
    # selector spelling changes between a literal member and a second parameter.
    # The typed sample is absolute and the two other samples select no timestamp.
    # None can prove a dependence on date order, session zone or transaction start.
    context_reasons = {"temporal-date-order", "temporal-session-zone", "temporal-transaction-start"}
    counts = {field: Counter() for field in ("receiver", "resultType", "resultNullability", "path", "operation")}
    for result in ("Date", "Time", "Time3", "Timestamp", "Timestamp3", "TimestampTz"):
        for receiver in ("Value", "Query"):
            for nullability in ("Optional", "Required"):
                for path in ("Literal", "Captured"):
                    name = receiver + result + nullability + path
                    reason = refusals.get(name)
                    if reason is None:
                        continue
                    if reason.rsplit(".", 1)[-1] in context_reasons:
                        raise ValueError(f"{family} {name} assigned absent session context to an opaque JSON parameter.")
                    for label, value in (("receiver", receiver), ("resultType", result), ("resultNullability", nullability),
                                         ("path", path), ("operation", reason)):
                        counts[label][value] += 1
    return {label: dict(sorted(values.items())) for label, values in counts.items()}


def check(directory, profiles):
    manifest = json.loads((directory / "manifest.json").read_bytes())
    sources = directory / "consumer"
    provenance = {entry["logicalPath"]: entry["sourceChecksum"] for entry in manifest["sourceCoverage"]}
    with TemporaryDirectory() as temporary:
        expected_source = Path(temporary)
        write(expected_source)
        for source in expected_source.iterdir():
            actual = (sources / source.name).read_bytes()
            if source.read_bytes() != actual or hashlib.sha256(actual).hexdigest() != provenance.get(source.name):
                raise ValueError(f"Installed consumer or manifest differs from the fixture at {source.name}.")
    expected = {name for name, *_ in sites()}
    def selected(cls):
        file = cls + ".cs"
        lines = (sources / file).read_text().splitlines()
        entries = [entry for entry in manifest["sites"] if entry["source"]["logicalPath"] == file]
        grouped = {lines[entry["source"]["startLine"] - 1].split("(OrmSession")[0].split()[-1]: entry for entry in entries}
        if grouped.keys() != expected or len(entries) != len(expected):
            raise ValueError(f"Missing or duplicate RETURNING site in {file}.")
        return grouped
    compiled = selected("Compiled")
    if any(site["classification"] != "RuntimeExplicit" or site["templates"] for site in selected("Original").values()):
        raise ValueError("An ordinary control was rewritten.")
    digests = {family: "catalog:" + hashlib.sha256((profiles / (profile + ".json")).read_bytes()).hexdigest()
               for family, profile in PROFILES.items()}
    catalog_sources = set(digests.values())
    pg_methods = {method for method, *_ in postgres_wire_sites()}
    for cls in ("CompiledWire", "OriginalWire"):
        filename = cls + ".cs"
        lines = (sources / filename).read_text().splitlines()
        entries = [site for site in manifest["sites"] if site["source"]["logicalPath"] == filename]
        methods = {lines[site["source"]["startLine"] - 1].split("(OrmSession")[0].split()[-1] for site in entries}
        if len(entries) != len(pg_methods) or methods != pg_methods:
            raise ValueError(f"{filename} lost a PostgreSQL wire site.")
        for site in entries:
            if cls == "OriginalWire":
                if site["classification"] != "RuntimeExplicit" or site["templates"]:
                    raise ValueError("A PostgreSQL ordinary wire control was rewritten.")
            else:
                pg = [c for c in site["candidates"] if c["provenance"] == digests["PostgreSql"]]
                templates = {t["profileIdentity"] for t in site["templates"]}
                if len(pg) != 1 or pg[0]["rejectionReason"] or pg[0]["profileIdentity"] not in templates:
                    raise ValueError("A PostgreSQL RETURNING wire site lost its matching template.")
    for name, site in compiled.items():
        if {c["provenance"] for c in site["candidates"]} != (catalog_sources if site["candidates"] else set()):
            raise ValueError(f"{name} was analyzed against different installed profile catalogs.")
        if not site["candidates"] and site["classification"] != "RuntimeOptimizationMiss":
            raise ValueError(f"{name} is missing compiler candidate evidence.")
    result = {}
    for family, digest in digests.items():
        lines = (directory / (family + ".log")).read_text().splitlines()
        modes = ("native", "replay") if family == "Sqlite" else ("native",)
        if family == "PostgreSql":
            completed = [line.split("\t")[1] for line in lines if line.startswith("pg-wire\t")]
            if len(completed) != len(pg_methods) or set(completed) != pg_methods:
                raise ValueError("The installed PostgreSQL wire consumer did not check all declared sites.")
        physical = {}
        dispatches = {}
        for line in lines:
            if line.startswith("typed-profile\t"):
                _, mode, identity = line.split("\t")
                if mode in physical:
                    raise ValueError(f"{family} has duplicate profile evidence for {mode}.")
                physical[mode] = identity
            elif line.startswith("typed-dispatch\t"):
                _, mode, name, case, hits, misses = line.split("\t")
                key = mode, name, case
                if key in dispatches:
                    raise ValueError(f"{family} {key} has duplicate dispatch evidence.")
                dispatches[key] = int(hits), int(misses)
        if physical.keys() != set(modes) or len(set(physical.values())) != len(modes):
            raise ValueError(f"{family} is missing distinct physical session profiles.")
        active = set()
        refusals = {}
        for name, site in compiled.items():
            candidates = {c["profileIdentity"]: c["rejectionReason"] for c in site["candidates"] if c["provenance"] == digest}
            templates = {t["profileIdentity"] for t in site["templates"]}
            if not {identity for identity, reason in candidates.items() if reason is None} <= templates:
                raise ValueError(f"{name} has an admitted {family} profile without its template.")
            if physical["native"] not in candidates:
                raise ValueError(f"{family} {name} was not analyzed for the physical native profile.")
            if reason := candidates[physical["native"]]:
                refusals[name] = reason
            else:
                active.add(name)
            for mode, identity in physical.items():
                if mode == "replay" and identity in candidates:
                    raise ValueError(f"{family} {name} replay unexpectedly matches a compiled profile.")
                wanted = (1, 0) if identity in templates else (0, 1)
                for case in ("typed", "empty", "json-null"):
                    if dispatches.get((mode, name, case)) != wanted:
                        raise ValueError(f"{family} {mode} {name}/{case} expected physical dispatch {wanted}.")
        observations = {}
        for line in lines:
            if line.startswith("typed-result\t"):
                _, mode, name, case, ordinary, auto = line.split("\t")
                key = mode, name, case
                if key in observations:
                    raise ValueError(f"{family} {key} has more than one observed result.")
                if auto != ordinary:
                    raise ValueError(f"{family} {key} ordinary and compiled outcomes differ.")
                observations[key] = ordinary
        keys = {(mode, name, case) for mode in modes for name in expected for case in ("typed", "empty", "json-null")}
        if (observations.keys() != keys or dispatches.keys() != keys or not any(line.startswith(family + " ") and
                line.endswith(" dynamic=False JSON path policies verified") for line in lines)):
            raise ValueError(f"Incomplete {family} Native AOT consumer.")
        if family == "Sqlite" and any(observations["replay", name, case] != observations["native", name, case]
                                    for _, name, case in keys):
            raise ValueError("Changing the SQLite profile changed a typed result.")
        for name, reason in refusals.items():
            for case in ("typed", "empty", "json-null"):
                if observations["native", name, case] != "KORM-DIALECT-001/" + reason:
                    raise ValueError(f"{family} {name}/{case} expected its declared refusal {reason}.")
        verify_admitted_results(family, set(active), observations, modes)
        if family != "PostgreSql":
            for receiver in ("Value", "Query"):
                for nullable in ("Required", "Optional"):
                    for spelling in ("Literal", "Captured"):
                        name = receiver + "OffsetTime" + nullable + spelling
                        candidates = [c for c in compiled[name]["candidates"] if c["provenance"] == digest]
                        # MariaDbRules rejects a timetz field before the SQL/JSON renderer.
                        reason = "mariadb.type" if family == "MariaDb" else "document.returning.timetz"
                        if not candidates or any(c["rejectionReason"] != reason for c in candidates) or name in active:
                            raise ValueError(f"{family} {name} must reject an unavailable offset-time codec.")
                        if any(observations["native", name, case] != "KORM-DIALECT-001/" + reason
                               for case in ("typed", "empty", "json-null")):
                            raise ValueError(f"{family} {name} reached the database without its offset-time codec.")
        # ORM-TYPES restricts native UInt64 transport to declared profiles.
        unsigned_rejection = {"PostgreSql": "json.returning.type", "Sqlite": "document.sqlite.json-path.returning"}.get(family)
        if unsigned_rejection:
            for name in (method for method in expected if "UInt64" in method):
                candidates = [c for c in compiled[name]["candidates"] if c["provenance"] == digest]
                if not candidates or any(c["rejectionReason"] != unsigned_rejection for c in candidates) or name in active:
                    raise ValueError(f"{family} {name} must reject its unavailable UInt64 carrier.")
                wanted = "KORM-DIALECT-001/" + unsigned_rejection
                if any(observations[mode, name, case] != wanted for mode in modes for case in ("typed", "empty", "json-null")):
                    raise ValueError(f"{family} {name} expected {wanted} for every input.")
        kinds = Counter(observations["native", name, "typed"].split("/", 1)[0] for name in expected)
        result[family] = {"sites": len(expected), "withTemplate": len(active), "outsideTemplate": sorted(expected - set(active)),
                          "ordinaryCompiledComparisons": len(observations), "typedInputOutcomes": dict(sorted(kinds.items())),
                          "capturedDocumentTemporalGaps": captured_temporal_gaps(family, refusals)}
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    action = parser.add_mutually_exclusive_group(required=True)
    action.add_argument("--write", type=Path, help="Write sources into an installed Korda.Orm package consumer.")
    action.add_argument("--check", type=Path, help="Directory with consumer sources, manifest and four database logs.")
    parser.add_argument("--profiles", type=Path, help="Catalog profiles from the restored package.")
    args = parser.parse_args()
    if args.write:
        write(args.write)
    elif args.profiles is None:
        parser.error("--check requires --profiles")
    else:
        print(json.dumps(check(args.check, args.profiles), indent=2))
