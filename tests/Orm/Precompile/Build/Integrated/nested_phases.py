"""Check lexical CTE references and relational phases inside a collection."""
from pathlib import Path
import shutil


def prepare(app):
    folder = Path(__file__).parent
    queries = (folder / "NestedPhaseQueries.cs.txt").read_text()
    (app / "NestedPhaseQueries.cs").write_text(queries)
    (app / "OrdinaryNestedPhase.cs").write_text(queries.replace(
        "internal static class NestedPhaseQueries",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary relational phase reference.")] internal static class OrdinaryNestedPhase')
        .replace("    [SqlPrecompile(SqlPrecompilePolicy.Auto)]\n", ""))
    shutil.copyfile(folder / "NestedPhaseConsumer.cs.txt", app / "NestedPhaseConsumer.cs")
    invalid = (folder / "InvalidNestedCteScope.cs.txt").read_text().replace("internal static class InvalidNestedCteScope",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary CTE identity control.")] internal static class InvalidNestedCteScope')
    (app / "OrdinaryInvalidCte.cs").write_text(invalid)


def check(manifest, mariadb=False):
    def sites(name):
        return sorted((s for s in manifest["sites"] if s["source"]["logicalPath"] == name),
                      key=lambda site: site["source"]["startLine"])

    cte, phase, independent, write = sites("NestedPhaseQueries.cs")
    for site in (cte, phase, independent):
        assert site["classification"] == "Compiled" and site["templates"], site
        actual = {t["profileIdentity"] for t in site["templates"]}
        assert actual == {c["profileIdentity"] for c in site["candidates"] if c["rejectionReason"] is None}, site
        rejected = {c["rejectionReason"] for c in site["candidates"] if c["rejectionReason"]}
        assert rejected == ({"collection.correlated-derived"} if mariadb and site is phase else set()), site
    assert write["missReasons"] == ["ORMPC027"] and not write["templates"] and write["candidates"], write
    assert all(c["rejectionReason"] == "DmlCteTopLevel" for c in write["candidates"]), write
    ordinary = sites("OrdinaryNestedPhase.cs") + sites("OrdinaryInvalidCte.cs")
    assert len(ordinary) == 5 and all(s["classification"] == "RuntimeExplicit" and not s["templates"] for s in ordinary), ordinary
