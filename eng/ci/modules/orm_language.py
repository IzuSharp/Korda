"""Select executable SQL language fixtures from the changed family, renderer or fixture."""
from functools import lru_cache
import json
from pathlib import PurePosixPath

from catalog import git
from modules.orm_language_servers import AGGREGATE_SERVERS, ATOM_SERVERS, DECLARED_SERVERS, NESTED_SERVERS, TABLE_SERVERS, SERVER_SUITES, fixture_suites, source_servers

MODULE = "orm-language-expansion-tests"
TESTS = "tests/Orm/LanguageExpansion/"
CATALOG = "src/Orm/Language/Catalog/"
EXTENDED = "src/Orm/Language/Extended/"
RENDER = "src/Orm/Rendering/Expansion/"
COMMANDS = {
    "rows": ("verify_rows.py",), "atoms": ("verify_atoms.py",), "ddl": ("verify_ddl.py",),
    "merge": ("verify_merge.py",), "update": ("verify_update_rows.py",), "scalar": ("Scalar/verify.py",),
    "aggregates": ("verify_aggregates.py", "--sqlite-only"), "grouping": ("verify_grouping.py",),
    "documents": ("Documents/verify.py",), "templates": ("Templates/verify.py",), "nested": ("Nested/verify.py",),
    "compounds": ("Compounds/verify.py",), "insert": ("Insert/verify.py",), "returning": ("verify_returning.py",),
    "fetch": ("Fetch/verify.py",), "joins": ("Joins/verify.py",), "tables": ("Tables/verify.py",),
    "operands": ("verify.py", "--operands-only"), "lowering": ("verify.py", "--lowerings", "--truth-tables"),
    "api": ("verify.py", "--generated-api", "--all-families"),
}
FAMILIES = {
    "A00": "operands", "A01": "atoms nested joins lowering", "A02": "atoms ddl", "A03": "atoms operands",
    "A04": "atoms operands", "A05": "atoms rows compounds operands lowering", "A06": "atoms operands",
    "A07": "atoms operands", "Q01": "compounds fetch lowering operands", "Q02": "joins lowering", "Q03": "tables joins nested lowering",
    "Q04": "compounds rows lowering", "Q05": "compounds", "Q06": "grouping",
    "Q07": "aggregates grouping operands lowering", "Q08": "compounds", "Q09": "fetch operands lowering", "Q10": "fetch lowering",
    "E00": "aggregates operands", "E07": "aggregates atoms operands", "E08": "aggregates operands", "E09": "aggregates documents operands",
    "E10": "aggregates operands", "M01": "insert", "M02": "update insert", "M03": "update insert", "M04": "merge insert",
    "M05": "returning", "M06": "returning", "X01": "templates merge", "X02": "", "X03": "", "X04": "", "X05": "",
    **{f"D{i:02}": "ddl" for i in range(1, 10)}, "D07": "ddl documents", **{f"R{i:02}": "ddl" for i in range(1, 4)},
    **{f"E{i:02}": "scalar" for i in range(1, 7)}, **{f"E{i:02}": "documents" for i in range(11, 16)},
    "N01": "nested rows lowering", **{f"N{i:02}": "nested" for i in range(2, 6)},
}
ATOM_DECLARATIONS = {"atom.a01.collate", "atom.a01.collation", "atom.a01.field.position", "atom.a01.field.condition"}
AGGREGATE_FAMILIES = {"E00", "E07", "E08", "E09", "E10"}

TEST_DIRS = {key.lower(): key for key in COMMANDS}
TEST_DIRS.update(updaterows="update", atomcompilecases="atoms", apimanifest="api")
TEST_FILES = {PurePosixPath(argv[0]).name: name for name, argv in COMMANDS.items() if "/" not in argv[0] and argv[0] != "verify.py"}
TEST_FILES.update({
    "table_profile_checks.py": "ddl", "parameter_modes.py": "atoms", "control_profiles.py": "ddl", "LoweringTests.cs": "lowering",
    "SourceInventory.java": "api", "upstream_audit.py": "api", "generated_api.py": "api",
    "generated_api_checks.py": "api", "generate_capabilities.py": "api", "source_catalog.py": "api",
})
# A rule can span several independent callers of the same operation, e.g. table aliases in SELECT and JOIN.
SOURCE_PREFIXES = {
    "Scalar/": "scalar", "Documents/": "documents", "Nested/": "nested", "Relationships/": "nested",
    "Metadata/": "nested", "Joins/": "joins tables", "Ctes/": "compounds", "Select/": "compounds fetch",
    "Returning/": "returning", "Templates/": "templates", "Atoms/": "atoms operands",
    "Model/Scalar": "scalar operands", "Model/Aggregate": "aggregates operands", "Model/Window": "aggregates operands",
    "Model/": "operands atoms", "MutationModel/": "insert update merge", "Ddl": "ddl", "Sql.Ddl": "ddl",
    "Control": "ddl", "Sql.Control": "ddl", "RoutineMetadata": "ddl", "ViewQuery": "ddl fetch",
    "Compound": "compounds", "SelectComparison": "compounds", "SelectModifier": "compounds", "SelectNull": "compounds",
    "Correlated": "compounds lowering", "QuantifiedComparisons": "compounds rows", "Cte": "compounds",
    "Subquery": "compounds lowering", "Grouping": "grouping", "Fetch": "fetch", "QueryTail": "fetch update",
    "LockModel": "fetch", "Seek": "fetch", "SelectRanges": "compounds fetch", "RankedSelections": "fetch",
    "Insert": "insert", "Update": "update", "Delete": "update", "KeyedMerge": "merge", "Merge": "merge",
    "Sql.Merge": "merge", "Mutation": "update insert merge returning", "Join": "joins", "MembershipJoins": "joins lowering",
    "Table": "tables joins lowering", "SqlTable": "tables", "SqliteTable": "tables lowering",
    "RecursiveSeries": "tables nested lowering", "RelationModifiers": "tables", "Physical": "tables update",
    "Sql.Values.cs": "tables lowering", "ValuesSqlWriter.cs": "tables lowering",
    "Aggregate": "aggregates", "Sql.Aggregates": "aggregates", "OrderedMode": "aggregates", "Window": "aggregates operands",
    "BitAggregate": "aggregates", "Regression": "aggregates", "CollectionAggregate": "aggregates",
    "CheckedGroupConcat": "aggregates", "IntegralRegression": "aggregates", "HypotheticalRank": "aggregates",
    "MySqlOrderedAggregate": "aggregates", "StoredAggregateInputs": "aggregates documents",
    "ProductSqlWriter": "aggregates", "DecimalProduct": "aggregates", "MariaProduct": "aggregates",
    "SqliteProduct": "aggregates", "SqliteStatistics": "aggregates", "SqliteWindowStatistics": "aggregates",
    "SqliteOrderedAggregate": "aggregates",
    "Row": "rows nested", "ExtendedRow": "rows nested", "SqlFragment": "templates", "Asterisk": "atoms joins",
}


@lru_cache(maxsize=128)
def blob(entry):
    return json.loads(git("cat-file", "blob", entry.split(b"\t", 1)[0].split()[-1].decode()))


def records(document):
    return {(row["OperationId"], row["AvailabilityId"]): row for row in document["Entries"]}


POSTGRES_DDL_RULES = {
    "d01.alter-table-change.set", "d01.alter-table.change", "d01.alter-table.change-column",
    "d01.alter-table.change-column-if-exists", "d01.alter-table.change-if-exists",
    "d01.create-table-comment.comment", "d01.create-table-element-list.index", "d01.create-table-element-list.indexes",
    "d01.create-table-element-list.table-elements", "public.d08.comment.constraint",
}


def profile_suites(path, entries, old_entries):
    engine = {"mysql-8.4": "mysql", "mariadb-11.8": "mariadb", "postgresql-18": "postgres"}.get(PurePosixPath(path).stem)
    shared = set(COMMANDS) | {suite for suite, family in SERVER_SUITES.items() if family == engine}
    if not old_entries or path not in old_entries or path not in entries:
        return shared
    old, new = (blob(tree[path]) for tree in (old_entries, entries))
    if {k: v for k, v in old.items() if k != "Entries"} != {k: v for k, v in new.items() if k != "Entries"}:
        return shared
    left, right = records(old), records(new)
    changed = {key for key in left.keys() | right.keys() if left.get(key) != right.get(key)}
    suites = set()
    path_operations = {"document.json-query", "document.json-value", "document.returning",
                       "document.default-on-empty", "document.default-on-error", "document.null-on-empty",
                       "document.null-on-error", "document.error-on-empty", "document.error-on-error"}
    if engine in {"mysql", "mariadb"} and any(operation in path_operations for operation, _ in changed):
        suites.add("documents." + engine)
    if engine in {"mysql", "mariadb"} and any(operation == "nested.multiset-agg-distinct" for operation, _ in changed):
        suites.add("nested." + engine)
    if engine and any(op == "relation.values" and key in {"int16", "int32", "integral"}
                             for op, key in changed):
        suites.add("tables." + engine)
    remaining = {operation for operation, _ in changed}
    if engine == "postgres" and remaining.intersection(POSTGRES_DDL_RULES):
        suites.add("ddl.postgres")
    if engine and remaining.intersection(ATOM_DECLARATIONS):
        suites.add("atoms." + engine)
    for tree in (entries, old_entries):
        for family in FAMILIES:
            if not remaining:
                return suites
            entry = tree.get(f"{CATALOG}operations/{family}.json")
            if entry:
                owned = {op["OperationId"] for op in blob(entry)["Operations"]} & remaining
                if owned:
                    suites.update(FAMILIES[family].split())
                    if engine and family == "X01":
                        suites.add("declared." + engine)
                    if engine and family in AGGREGATE_FAMILIES:
                        suites.add("aggregates." + engine)
                    remaining -= owned
    return shared if remaining else suites


def selected_operations_changed(path, entries, old_entries, operations):
    def selected(tree):
        entry = tree and tree.get(path)
        if not entry:
            return []
        family = blob(entry)
        return [row for key in ("Operations", "Signatures") for row in family[key]
                if row.get("OperationId") in operations]
    return selected(entries) != selected(old_entries)


def family_suites(families):
    if families is None or any(f not in FAMILIES for f in families):
        return set(COMMANDS)
    suites = {suite for f in families for suite in FAMILIES[f].split()}
    if "X01" in families:
        suites.update(DECLARED_SERVERS)
    if "N01" in families:
        suites.update(NESTED_SERVERS)
    if AGGREGATE_FAMILIES.intersection(families):
        suites.update(AGGREGATE_SERVERS)
    return suites


def select(paths, entries, old_entries):
    """Return suite names with their actual impacting paths, or all suites for a shared contract."""
    reasons = {}
    paths = set(paths)
    for path in sorted(paths):
        suites = set(COMMANDS)
        fixtures = fixture_suites(path)
        if fixtures:
            suites = set(fixtures)
        elif path == "eng/ci/modules/orm_language_servers.py":
            suites = set(SERVER_SUITES)
        elif path.startswith(TESTS):
            relative = path[len(TESTS):]
            named = TEST_DIRS.get(relative.split("/")[0].lower()) or TEST_FILES.get(relative)
            if named:
                suites = {named}
        elif path.startswith(CATALOG + "operations/"):
            family = PurePosixPath(path).stem
            suites = {"api"} | family_suites({family})
            if family == "Q03" and selected_operations_changed(path, entries, old_entries, {"relation.values"}):
                suites.update(TABLE_SERVERS)
            if family == "A01" and selected_operations_changed(path, entries, old_entries, ATOM_DECLARATIONS):
                suites.update(ATOM_SERVERS)
            if family in {"D01", "D08"} and selected_operations_changed(path, entries, old_entries, POSTGRES_DDL_RULES):
                suites.add("ddl.postgres")
        elif path.startswith(CATALOG + "profiles/"):
            suites = profile_suites(path, entries, old_entries)
        elif path == CATALOG + "catalog.json" and old_entries and path in old_entries and path in entries:
            old, new = (blob(tree[path]) for tree in (old_entries, entries))
            # The catalogue-only module always checks every checksum, including an isolated tamper.
            def manifest(d):
                return ({k: v for k, v in d.items() if k != "Files"}, [f["Path"] for f in d["Files"]])
            if manifest(old) == manifest(new):
                suites = set()
        elif path == EXTENDED + "ExpansionCatalog.cs":
            # The catalogue-only module byte-compares this generated file against the canonical inputs.
            suites = set()
        elif path == "src/Orm/Language/Dml/ConflictExcludedKeys.cs":
            suites = {"insert"}
        elif path == "src/Orm/Language/Dml/PostgreSqlDmlNames.cs":
            suites = {"insert", "returning", "update"}
        elif path.startswith((EXTENDED, RENDER)):
            relative = path.split("Extended/", 1)[1] if path.startswith(EXTENDED) else path[len(RENDER):]
            matches = next((value for prefix, value in SOURCE_PREFIXES.items() if relative.startswith(prefix)), None)
            if matches is not None:
                suites = set(matches.split())
                if path.startswith(EXTENDED):
                    suites.add("api")
        suites.update(source_servers(path))
        for suite in suites:
            reasons.setdefault("orm.language." + suite, []).append(path)
    return reasons
