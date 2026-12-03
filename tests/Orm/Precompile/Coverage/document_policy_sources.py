"""Check source ownership for staged and direct SQL/JSON policy receivers."""
from collections import Counter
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
