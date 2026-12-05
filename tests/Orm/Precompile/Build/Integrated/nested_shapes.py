"""Compare ordinary renderer fingerprints to the five static nested facade sites."""
from pathlib import Path
import re
import shutil


NESTED_RESULTS = ("Required", "AllNull", "ByKey", "Ordered", "Bag")


def prepare(app):
    shutil.copy(Path(__file__).with_name("InstalledNestedShapes.cs.txt"), app / "InstalledNestedShapes.cs")
    source = Path(__file__).with_name("NestedApiQueries.cs.txt").read_text()
    source = source.replace("internal static class NestedApiQueries",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Render the exact ordinary shape of each installed source.")] internal static class RuntimeNestedShapes')
    source = re.sub(r"internal static (RequiredResult|OptionalResult|CollectionResult) (\w+)\(", r"internal static Query<\1> \2(", source)
    source = source.replace(", OrmSession session)", ")").replace("(OrmSession session)", "()").replace(".Single(session);", ";")
    (app / "RuntimeNestedShapes.cs").write_text(source)


def check(manifest, identities):
    sites = sorted((s for s in manifest["sites"] if s["source"]["logicalPath"] == "NestedApiQueries.cs"),
                   key=lambda s: s["source"]["startLine"])
    assert len(sites) == len(NESTED_RESULTS), sites
    for method, site in zip(NESTED_RESULTS, sites, strict=True):
        assert identities[method] in {template["templateId"] for template in site["templates"]}, (method, identities[method], site)
