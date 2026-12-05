"""Generate an installed consumer of required numeric SQL/JSON results and check its native evidence."""
import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path

from typed_result_matrix import CORPUS, PROFILES

# Each row carries exact JSON digits, the CLR value, one out-of-range JSON input, and two distinct defaults.
CASES = (
    ("Int8", "sbyte", "-128", "sbyte.MinValue", "128", "(sbyte)-7", "(sbyte)9"),
    ("UInt8", "byte", "255", "byte.MaxValue", "256", "(byte)7", "(byte)9"),
    ("Int16", "short", "-32768", "short.MinValue", "32768", "(short)-7", "(short)9"),
    ("UInt16", "ushort", "65535", "ushort.MaxValue", "65536", "(ushort)7", "(ushort)9"),
    ("Int32", "int", "-2147483648", "int.MinValue", "2147483648", "-7", "9"),
    ("UInt32", "uint", "4294967295", "uint.MaxValue", "4294967296", "7u", "9u"),
    ("Int64", "long", "-9223372036854775808", "long.MinValue", "9223372036854775808", "-7L", "9L"),
    ("UInt64", "ulong", "18446744073709551615", "ulong.MaxValue", "18446744073709551616", "7uL", "9uL"),
    ("Float32", "float", "1.00000011920928955078125", "float.BitIncrement(1f)", "3.4028236e38", "-7.25f", "9.25f"),
    ("Float64", "double", "1.0000000000000002", "double.BitIncrement(1d)", "1e309", "-7.25", "9.25"),
    ("Decimal3", "decimal", "-9.5", "-10m", "999.5", "-7m", "9m"),
    ("Decimal", "decimal", "9.995", "10.00m", "99999.995", "-7.25m", "9.25m"),
)


def target(name):
    return {"Decimal": "SqlTypes.Decimal.Precision(7,2)", "Decimal3": "SqlTypes.Decimal.Precision(3)"}.get(name, "SqlTypes." + name)


def calls():
    for receiver in ("Value", "Query"):
        for name, clr, raw, expected, overflow, empty, error in CASES:
            method = ("Query" if receiver == "Query" else "") + name
            yield receiver, name, method, clr, raw, expected, overflow, empty, error


def sources():
    methods, checks = [], []
    for receiver, name, method, clr, raw, expected, overflow, empty, error in calls():
        descriptor = target(name)
        methods.append(f"    internal static {clr} {method}(OrmSession s, Func<JsonText?> doc, Func<{clr}> empty, Func<{clr}> error) => "
                       f'Sql.Select(Sql.Json{receiver}(Sql.Value(doc()),Sql.Literal("$.n")).Returning({descriptor})'
                       f".DefaultOnEmpty(Sql.Value(empty(),{descriptor})).DefaultOnError(Sql.Value(error(),{descriptor}))).Single(s);")
        query = "true" if receiver == "Query" else "false"
        checks.append(f'        Check<{clr}>("{method}", {query}, "{raw}",{expected},"{overflow}",{empty},{error},'
                      f"NumberQueries.{method},NumberOff.{method});")
    for receiver in ("Value", "Query"):
        for name, clr, raw, expected, _, empty, error in CASES:
            descriptor = target(name)
            method = "Changing" + receiver + name
            query = "true" if receiver == "Query" else "false"
            methods.append(f"    internal static {clr} {method}(OrmSession s, Func<JsonText?> doc, Func<string> selector, Func<{clr}> empty, Func<{clr}> error) => "
                           f"Sql.Select(Sql.Json{receiver}(Sql.Value(doc()),Sql.Value(selector(),SqlTypes.Text)).Returning({descriptor})"
                           f".DefaultOnEmpty(Sql.Value(empty(),{descriptor})).DefaultOnError(Sql.Value(error(),{descriptor}))).Single(s);")
            checks.append(f'        Changing<{clr}>(session, family, "{receiver}{name}", {query}, "{raw}", {expected}, ({clr})1, {empty}, {error}, '
                          f"NumberQueries.{method}, NumberOff.{method});")
    for name, policy in (("NumberQueries", "Require"), ("NumberOff", "Off")):
        yield name + ".cs", ('using Korda.Orm; using Korda.Orm.Execution;\n'
                             f'[SqlPrecompile(SqlPrecompilePolicy.{policy},Reason="Verify exact checked numeric results.")]\n'
                             f'internal static class {name}\n{{\n' + "\n".join(methods) + "\n}\n")
    template = Path(__file__).with_name("RequiredNumericChecks.cs.txt").read_text()
    yield "RequiredChecks.cs", template.replace("        // Numeric result cases\n", "\n".join(checks) + "\n")
    for prefix, fixture in (("Choice", "JsonChoiceResultTests"), ("ExactNumber", "JsonPathExactNumberTests")):
        source = (CORPUS.parents[1] / "Providers/MySql" / (fixture + ".cs")).read_text()
        declaration = "internal static class " + fixture
        if source.count(declaration) != 1:
            raise ValueError(f"Missing the provider fixture {fixture}.")
        for suffix, policy in (("Queries", "Auto"), ("Off", "Off")):
            name = prefix + suffix
            yield name + ".cs", source.replace(declaration,
                f'[SqlPrecompile(SqlPrecompilePolicy.{policy}, Reason="Compare typed JSON results.")]\ninternal static class {name}')


def write(directory):
    directory.mkdir(exist_ok=True, parents=True)
    for name, code in sources():
        (directory / name).write_text(code)
    program = (CORPUS / "DocumentPathPolicyProgram.cs.txt").read_text()
    dispatch = 'PathPolicyChecks.Run(connection, session, selected.Family, selected == profile ? "policy" : "replay");'
    if program.count(dispatch) != 1:
        raise ValueError("Missing single four-engine dispatch.")
    (directory / "Program.cs").write_text(program.replace(dispatch,
        "if (selected.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb) RequiredChecks.Run(session, selected.Family);"))


def check(directory, profiles):
    manifest = json.loads((directory / "manifest.json").read_bytes())
    coverage = {item["logicalPath"]: item["sourceChecksum"] for item in manifest["sourceCoverage"]}
    for name, code in sources():
        actual = (directory / "consumer" / name).read_bytes()
        if code.encode() != actual or hashlib.sha256(actual).hexdigest() != coverage.get(name):
            raise ValueError(f"Unexpected source or manifest checksum for {name}.")
    candidates = []
    for prefix, count in (("Number", len(tuple(calls())) + 2 * len(CASES)), ("Choice", 3), ("ExactNumber", 12)):
        compiled = [s for s in manifest["sites"] if s["source"]["logicalPath"] == prefix + "Queries.cs"]
        controls = [s for s in manifest["sites"] if s["source"]["logicalPath"] == prefix + "Off.cs"]
        if len(compiled) != count or len(controls) != count or any(
                s["classification"] != "RuntimeExplicit" or s["templates"] for s in controls):
            raise ValueError(f"Missing {prefix} query sites or rewritten ordinary controls.")
        candidates.extend(compiled)
    for family in ("MySql", "MariaDb"):
        profile = profiles / (PROFILES[family] + ".json")
        provenance = "catalog:" + hashlib.sha256(profile.read_bytes()).hexdigest()
        for site in candidates:
            matches = [entry for entry in site["candidates"] if entry["provenance"] == provenance and entry["rejectionReason"] is None]
            actual = {entry["profileIdentity"] for entry in site["templates"]}
            if site["classification"] != "Compiled" or not matches or not all(entry["profileIdentity"] in actual for entry in matches):
                raise ValueError(f"Missing exact {family} numeric template at {site['source']}.")
        expected = Counter()
        for receiver, _, name, *_ in calls():
            samples = ["value", "empty", "range-error", "non-number", "json-null", "sql-null"]
            if receiver == "Query":
                samples.extend(("quoted-integer", "serialized-scale"))
            for sample in samples:
                missing = sample == "sql-null" or sample == "json-null" and receiver == "Value"
                outcome = "KORM-MAP-003/Read" if missing else "value"
                expected[("checked-number", family, name, sample, outcome, "DER")] = 2
            for effect, trace in (("D", "D"), ("E", "DE"), ("R", "DER")):
                expected[("checked-number-throw", family, name, effect, trace)] = 2
        for receiver in ("Value", "Query"):
            for name, *_ in CASES:
                for label in ("member", "quoted-index", "missing", "multiple", "size", "type", "quoted-one", "json-null", "sql-null", "invalid-path"):
                    expected[("checked-changing-number", family, receiver + name, label, "DPER")] = 2
                for effect, trace in (("D", "D"), ("P", "DP"), ("E", "DPE"), ("R", "DPER")):
                    expected[("checked-changing-throw", family, receiver + name, effect, trace)] = 2
        for label, trace in (("unused-empty-scale", "DE"), ("unused-error-width", "DER"),
                             ("selected-empty-width", "DE"), ("selected-error-scale", "DER")):
            expected[("checked-decimal-facet", family, label, trace)] = 2
        lines = (directory / (family + ".log")).read_text().splitlines()
        for mode in ("Auto", "Off"):
            expected[("checked-choice", family, mode)] = 1
            expected[("checked-exact-number", family, mode)] = 1
        actual = Counter(tuple(line.split("\t")) for line in lines if line.startswith(("checked-number\t", "checked-number-throw\t", "checked-decimal-facet\t", "checked-changing-number\t", "checked-changing-throw\t", "checked-choice\t", "checked-exact-number\t")))
        if actual != expected or not any(line.startswith(family + " ") and line.endswith(" dynamic=False JSON path policies verified") for line in lines):
            raise ValueError(f"{family} did not complete every result and capture-order case through both readers.")
        print(f"{family} passed {actual.total()} typed result, SQL NULL and capture-order observations.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    action = parser.add_mutually_exclusive_group(required=True)
    action.add_argument("--write", type=Path)
    action.add_argument("--check", type=Path)
    parser.add_argument("--profiles", type=Path)
    args = parser.parse_args()
    if args.write:
        write(args.write)
    elif args.profiles is None:
        parser.error("--check requires --profiles <installed catalog profiles directory>")
    else:
        check(args.check, args.profiles)
