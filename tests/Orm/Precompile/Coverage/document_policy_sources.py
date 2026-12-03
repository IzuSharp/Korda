"""Check source ownership for staged and direct SQL/JSON policy receivers."""
from collections import Counter
from tempfile import TemporaryDirectory
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "Corpus"))
import document_path_admission as admission
import document_path_policies as policies


def verify(catalog):
    # Inject two independent failures. A direct JSON_QUERY default is only a
    # convenience control; it cannot stand in for either staged JSON_VALUE source.
    counts = {(receiver, policy): Counter(value=1)
              for receiver in policies.RECEIVERS for policy in policies.POLICIES}
    differences = [["Value", "NullOnError", "Member", 0, "text/x", "text/y"],
                   ["Query", "DefaultOnEmpty", "Member", 0, "json/7", "json/8"]]
    affected = {(d[0], d[1]) for d in differences}
    mysql_family_control = {key: Counter(difference=1) if key in affected else count for key, count in counts.items()}
    engines = {family: (mysql_family_control, differences) if family == "MariaDb" else (counts, [])
               for family in admission.PROFILES}
    rows = admission.declarations(catalog, engines)
    actual = [(row["receiver"], row["policy"]) for row in rows if row["engines"]["MariaDb"]["differences"]]
    assert actual == [("Value", "NullOnError")], actual
    for row in rows:
        expected = 2 if row["receiver"] == "Query" else 1
        for family, engine in row["engines"].items():
            counts = {"difference": 1} if (row["receiver"], row["policy"]) == ("Value", "NullOnError") and family == "MariaDb" else {"value": expected}
            assert engine["outcomes"] == counts, (row["sourceId"], family, engine)
        if row["policy"].startswith("Default"):
            assert row["receiver"] == "Value" and row["method"] == (
                "M:Korda.Orm.JsonValueDefaultStep`1." + row["policy"].removeprefix("Default"))

    # The main policy calls may all compile even if just one physical/captured
    # pair loses a provider template.
    with TemporaryDirectory() as directory:
        consumer = Path(directory)
        profiles = {("mysql", "catalog:fixture"), ("sqlite", "catalog:sqlite")}
        sites = []
        for original in (False, True):
            policies.write_column_path(consumer, original)
            name = "OriginalColumnPath.cs" if original else "CompiledColumnPath.cs"
            for line, code in enumerate((consumer / name).read_text().splitlines(), 1):
                if "return Sql.Select(" not in code:
                    continue
                sites.append({"source": {"logicalPath": name, "startLine": line},
                              "classification": "RuntimeExplicit" if original else "Compiled",
                              "templates": [] if original else [{"profileIdentity": ident} for ident, _ in profiles],
                              "candidates": [{"profileIdentity": ident, "provenance": value, "rejectionReason": None}
                                             for ident, value in profiles],
                              "bindingIds": ["document.json-value", "document.null-on-error", "document.returning"]})
        assert admission.extra_sites(sites, consumer, profiles, "ColumnPath") == {"compiled": 3, "templates": 6, "off": 3}
        sites[1]["templates"].pop()
        try:
            admission.extra_sites(sites, consumer, profiles, "ColumnPath")
        except ValueError as error:
            assert "CompiledColumnPath.cs" in str(error)
        else:
            raise AssertionError("A missing mixed-site profile template passed the source audit")
