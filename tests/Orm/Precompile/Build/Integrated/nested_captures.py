"""Exercise capture placement around a complete collection source."""
from pathlib import Path
import shutil

import shared_captures


def prepare(app):
    shared_captures.prepare(app)
    fixtures = Path(__file__).parent
    source = (fixtures / "CapturedNestedCollection.cs.txt").read_text()
    (app / "CapturedNestedCollection.cs").write_text(source)
    (app / "OrdinaryCapturedCollection.cs").write_text(source.replace("internal static class CapturedNestedCollection",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary nested capture control.")] internal static class OrdinaryCapturedCollection'))
    shutil.copy2(fixtures / "CapturedNestedConsumer.cs.txt", app / "CapturedNestedConsumer.cs")


def check(manifest, expected_families=1):
    shared_captures.check(manifest, expected_families)
    for filename, classification in (("CapturedNestedCollection.cs", "Compiled"), ("OrdinaryCapturedCollection.cs", "RuntimeExplicit")):
        site, = [s for s in manifest["sites"] if s["source"]["logicalPath"] == filename]
        assert site["classification"] == classification, site
        if classification == "Compiled":
            assert {t["profileIdentity"] for t in site["templates"]} == {c["profileIdentity"] for c in site["candidates"]}, site
            assert site["replay"]["recipeIds"].count("Korda.Orm.Compilation.CompiledSqlValues.FromCaptured") == 2, site
        else:
            assert not site["templates"], site
