"""Check scalar cardinality and stable-cell restrictions in a nested collection."""
from pathlib import Path
import shutil


def prepare(app):
    root = Path(__file__).parent
    scalar = (root / "NestedScalarMultiplicity.cs.txt").read_text()
    (app / "NestedScalarMultiplicity.cs").write_text(scalar)
    ordinary = scalar[scalar.index("internal static class NestedScalarMultiplicity"):].replace(
        "internal static class NestedScalarMultiplicity",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary scalar multiplicity reference.")] internal static class OrdinaryScalarMultiplicity')
    (app / "OrdinaryScalarMultiplicity.cs").write_text("using Korda.Orm;\nusing Korda.Orm.Execution;\n" +
        ordinary.replace("    [SqlPrecompile(SqlPrecompilePolicy.Auto)]\n", ""))
    grouped = (root / "NestedGroupedConversion.cs.txt").read_text()
    (app / "NestedGroupedConversion.cs").write_text(grouped)
    ordinary_group = "using Korda.Orm;\nusing Korda.Orm.Execution;\n" + grouped[grouped.index("internal static class NestedGroupedConversion"):]
    ordinary_group = ordinary_group.replace("internal static class NestedGroupedConversion",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Verify the grouped SUM conversion.")] internal static class OrdinaryGroupedConversion')
    (app / "OrdinaryGroupedConversion.cs").write_text(ordinary_group)
    shape = ordinary_group.replace("class OrdinaryGroupedConversion", "class RuntimeGroupedConversion").replace(
        "ScalarTotals Read(OrmSession session)", "Query<ScalarTotals> Query()").replace(".Single(session);", ";")
    (app / "RuntimeGroupedConversion.cs").write_text(shape)
    volatile = (root / "InvalidNestedVolatile.cs.txt").read_text().replace("internal static class InvalidNestedVolatile",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary volatile cell control.")] internal static class OrdinaryNestedVolatile')
    (app / "OrdinaryNestedVolatile.cs").write_text(volatile)
    shutil.copy(root / "NestedScalarControlConsumer.cs.txt", app / "NestedScalarControlConsumer.cs")


def check(manifest, four_families=False, grouped_ids=()):
    static, bounded = sorted((s for s in manifest["sites"] if s["source"]["logicalPath"] == "NestedScalarMultiplicity.cs"),
                             key=lambda site: site["source"]["startLine"])
    assert bounded["classification"] == "Compiled" and len(bounded["templates"]) == (8 if four_families else 1), bounded
    assert all(c["rejectionReason"] is None for c in bounded["candidates"]), bounded
    rejected = {c["rejectionReason"] for c in static["candidates"] if c["rejectionReason"]}
    if four_families:
        assert static["classification"] == "Compiled" and rejected == {"Scalar", "MultisetAgg"}, static
        available = {c["profileIdentity"] for c in static["candidates"] if not c["rejectionReason"]}
        assert len(available) == 4 and {t["profileIdentity"] for t in static["templates"]} == available, static
    else:
        assert static["classification"] == "RuntimeProfileUnknown" and static["missReasons"] == ["ORMPC027"], static
        assert rejected == {"Scalar"} and not static["templates"], static
    grouped, = [s for s in manifest["sites"] if s["source"]["logicalPath"] == "NestedGroupedConversion.cs"]
    ids = {t["templateId"] for t in grouped["templates"]}
    assert grouped["classification"] == "Compiled" and len(grouped["templates"]) == (8 if four_families else 1), grouped
    assert all(identity in ids for identity in grouped_ids), (grouped_ids, grouped)
    ordinary = [s for s in manifest["sites"] if s["source"]["logicalPath"] in
                ("OrdinaryScalarMultiplicity.cs", "OrdinaryNestedVolatile.cs", "OrdinaryGroupedConversion.cs")]
    assert len(ordinary) == 4 and all(s["classification"] == "RuntimeExplicit" and not s["templates"] for s in ordinary), ordinary
