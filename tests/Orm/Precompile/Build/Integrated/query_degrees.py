"""Install representative SELECT and CTE degree sources in the ordinary SDK consumer."""
import json
from pathlib import Path
import shutil
import subprocess
import sys


def prepare(app, root):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    cases = root / "query-degree-sources"
    shutil.copyfile(corpus / "CteDegreeConsumer.cs.txt", app / "CteDegreeConsumer.cs")
    shutil.copyfile(corpus / "RelationalMetadataConsumer.cs.txt", app / "RelationalMetadataConsumer.cs")
    shutil.copyfile(corpus / "SeekDeclarationConsumer.cs.txt", app / "SeekDeclarationConsumer.cs")
    shutil.copyfile(corpus / "PageDeclarationConsumer.cs.txt", app / "PageDeclarationConsumer.cs")
    selected = {}
    for generator, manifest, groups in (
        ("field_metadata", "field-metadata", ("FieldMetadata00", "FieldMetadata10")),
        ("relational_metadata", "relational-metadata", ("RelationalMetadata07", "RelationalMetadata09")),
        ("cte_degrees", "cte-degrees", ("CteDegree02", "CteDegree22")),
        ("cte_queries", "cte-prefix-queries", ("CteQuery01", "CteQuery22")),
        ("seek_declaration_sources", "seek-declarations", ("SeekDegree2", "SeekDegree22", "SeekVariable")),
        ("order_declaration_sources", "order-declarations", ("PhysicalOrderFixed", "PhysicalOrderVariable")),
        ("order_metadata_sources", "order-metadata", ("OrderMetadata",)),
        ("sort_key_sources", "sort-keys", ("SortKeyTerms", "SortKeyPreferences")),
        ("page_declaration_sources", "page-declarations", ("PageLimits", "PageOffsets", "PagePercent", "PageTies")),
        ("select_degrees", "select-degrees", ("SelectDegree01", "SelectDegree03", "SelectDegree22")),
    ):
        subprocess.run([sys.executable, corpus / f"{generator}.py", cases], check=True)
        rows = json.loads((cases / f"{manifest}.json").read_bytes())
        for group in groups:
            source = group + ".cs"
            selected[source] = sum(row["group"] == group for row in rows)
            assert selected[source] > 0
            shutil.copyfile(cases / source, app / source)
    return selected


def verify(selected, manifest):
    for source, count in selected.items():
        sites = [s["classification"] for s in manifest["sites"] if s["source"]["logicalPath"] == source]
        assert sites.count("Compiled") == sites.count("RuntimeExplicit") == count, source
