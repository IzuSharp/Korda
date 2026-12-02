"""Prepare ordinary and precompiled SQL model consumers and check their exact routes."""
from pathlib import Path
import re
import shutil


PROFILE_LIMITED = {
    "Power": "sqlite.compile-option.enable-math-functions",
    "DecrementColumn": "vendor.profile-unavailable",
    "IncrementColumn": "vendor.profile-unavailable",
}


def prepare(app):
    source = Path(__file__).with_name("OperatorQueries.cs.txt").read_text()
    # These three sites deliberately exercise an unsupported profile in the Require-only SQLite app.
    methods = "|".join(PROFILE_LIMITED)
    compiled, count = re.subn(rf"^(    internal static [^ ]+ (?:{methods})\()", r"    [SqlPrecompile(SqlPrecompilePolicy.Auto)]\n\1",
                              source, flags=re.MULTILINE)
    assert count == len(PROFILE_LIMITED)
    (app / "CompiledOperatorQueries.cs").write_text(compiled)
    ordinary = source.replace(
        "internal static class CompiledOperatorQueries",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary SQL operator model control.")]\ninternal static class OrdinaryOperatorQueries')
    (app / "OrdinaryOperatorQueries.cs").write_text(ordinary)
    shutil.copyfile(Path(__file__).with_name("OperatorPositionConsumer.cs.txt"), app / "OperatorPositionConsumer.cs")


def verify_manifest(app, manifest, profile_count):
    source = (app / "CompiledOperatorQueries.cs").read_text().splitlines()
    expected = {
        "EmptyModel": {"scalar.pi", "scalar.operator-view", "model.operator-arguments"},
        "UnaryArgument": {"scalar.lower", "model.operator-get"}, "Power": {"scalar.power", "model.operator-constructor"},
        "Repeated": {"scalar.repeat", "model.operator-constructor"},
        "SplitArgument": {"scalar.splitPart", "model.operator-get"}, "BucketArgument": {"scalar.widthBucket", "model.operator-get"},
        "SampleArgument": {"model.a00.inspect-sample", "model.operator-get"},
        "QueryPath": {"model.a00.inspect-json-query", "model.operator-replace"},
        "ValuePolicy": {"model.a00.inspect-json-value", "model.operator-replace"},
        "Commutative": {"model.operator-converse"}, "Swapped": {"model.operator-swap"},
        "Pi": {"scalar.pi"}, "Tau": {"scalar.tau"}, "RandomValue": {"scalar.rand"},
        "CollectionCount": {"model.a00.sqlmodellist.collect", "model.a00.sqlmodellist.concat"},
        "CollectionValue": {"model.a00.sqlmodellist.collect", "model.a00.sqlmodellist.set", "model.a00.sqlmodellist.setall",
                            "model.a00.sqlmodellist.remove", "model.a00.sqlmodellist.removelast"},
        "EnumerateEmpty": {"model.a00.sqlmodellist.enumerate", "model.a00.sqlmodellist.removefirst"},
        "MapValue": {"model.a00.sqlmodelmap.tuples", "model.a00.sqlmodelpair.withfirst", "model.a00.sqlmodelpair.second"},
        "PairKey": {"model.a00.sqlmodelpair.withsecond", "model.a00.sqlmodelpair.first"},
        "OperandType": {"model.a00.field-operand.type"}, "OperandConversion": {"model.a00.field-operand.conversion"},
        "NaturalConstant": {"scalar.e"}, "StringUnaryPlus": {"arithmetic.unaryPlus"},
        "Remainder": {"model.scalar.withModDividend", "model.scalar.withModDivisor"},
        "Dividend": {"model.scalar.getModDividend"}, "Divisor": {"model.scalar.getModDivisor"},
        "DecrementColumn": {"scalar.cubridDecr"}, "IncrementColumn": {"scalar.cubridIncr"},
    }
    found = []
    for site in manifest["sites"]:
        if site["source"]["logicalPath"] != "CompiledOperatorQueries.cs":
            continue
        declaration = next(line for line in reversed(source[:site["source"]["startLine"]]) if "    internal static " in line)
        method = declaration.split("(")[0].split()[-1]
        found.append(method)
        reason = PROFILE_LIMITED.get(method)
        missing = 1 if method == "Power" else profile_count if reason else 0
        expected_templates = profile_count - missing
        assert len(site["templates"]) == expected_templates, (method, expected_templates, len(site["templates"]))
        if expected_templates:
            assert site["classification"] == "Compiled", (method, site["classification"])
            assert expected[method] <= set(site["bindingIds"]), (method, site["bindingIds"])
        else:
            assert site["classification"] == "RuntimeProfileUnknown", (method, site["classification"])
            assert any(d["code"] == "ORMPC027" for d in site["diagnostics"]), method
        candidates = site["candidates"]
        assert len(candidates) == profile_count
        assert {s["profileIdentity"] for s in site["templates"]} == {
            c["profileIdentity"] for c in candidates if not c["rejectionReason"]}, method
        if reason:
            assert sum(c["rejectionReason"] == reason for c in candidates) == missing, (method, reason)
    assert sorted(found) == sorted(expected), found
