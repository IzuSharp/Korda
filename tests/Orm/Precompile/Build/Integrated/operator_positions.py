"""Prepare the ordinary and precompiled SQL operator model consumers and check their exact routes."""
from pathlib import Path
import shutil


def prepare(app):
    source = Path(__file__).with_name("OperatorQueries.cs.txt").read_text()
    (app / "CompiledOperatorQueries.cs").write_text(source)
    ordinary = source.replace("    [SqlPrecompile(SqlPrecompilePolicy.Auto)]\n", "").replace(
        "internal static class CompiledOperatorQueries",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary SQL operator model control.")]\ninternal static class OrdinaryOperatorQueries')
    (app / "OrdinaryOperatorQueries.cs").write_text(ordinary)
    shutil.copyfile(Path(__file__).with_name("OperatorPositionConsumer.cs.txt"), app / "OperatorPositionConsumer.cs")


def verify_manifest(app, manifest, profile_count):
    source = (app / "CompiledOperatorQueries.cs").read_text().splitlines()
    expected = {
        "EmptyModel": {"scalar.pi", "scalar.operator-view", "model.operator-arguments"},
        "UnaryArgument": {"scalar.lower", "model.operator-get"}, "Power": {"scalar.power", "model.operator-constructor"},
        "SplitArgument": {"scalar.splitPart", "model.operator-get"}, "BucketArgument": {"scalar.widthBucket", "model.operator-get"},
        "SampleArgument": {"model.a00.inspect-sample", "model.operator-get"},
        "QueryPath": {"model.a00.inspect-json-query", "model.operator-replace"},
        "ValuePolicy": {"model.a00.inspect-json-value", "model.operator-replace"},
        "Commutative": {"model.operator-converse"}, "Swapped": {"model.operator-swap"},
        "Pi": {"scalar.pi"}, "Tau": {"scalar.tau"}, "RandomValue": {"scalar.rand"},
    }
    found = []
    rejected = []
    for site in manifest["sites"]:
        if site["source"]["logicalPath"] != "CompiledOperatorQueries.cs":
            continue
        declaration = next(line for line in reversed(source[:site["source"]["startLine"]]) if "    internal static " in line)
        method = declaration.split("(")[0].split()[-1]
        if method == "InvalidSwap":
            assert site["classification"] != "Compiled" and not site["templates"]
            assert [d["code"] for d in site["diagnostics"]] == ["ORMPC008"]
            rejected.append(method)
            continue
        assert site["classification"] == "Compiled" and len(site["templates"]) == profile_count, (method, site)
        assert expected[method] <= set(site["bindingIds"]), (method, site["bindingIds"])
        found.append(method)
    assert sorted(found) == sorted(expected) and rejected == ["InvalidSwap"], (found, rejected)
