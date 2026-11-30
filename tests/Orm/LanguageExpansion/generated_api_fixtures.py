"""Bind catalogue fixture identifiers to the executable source for each semantic case."""
import ast
from functools import lru_cache
import json
from pathlib import Path
import re
import sys
import xml.etree.ElementTree as ET

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[2]
sys.path.insert(0, str(REPO / "eng/ci"))
from modules.orm_language import TEST_DIRS, TEST_FILES, family_suites
# Fixed fixture groups whose original ids predate file references. A new label has
# to name a real case or be registered here with its tested source.
GROUPS = {
    "Aggregates/Program.cs": "AGG-E00 AGG-E07 AGG-E08 AGG-E09 AGG-E10 LANGX-03",
    "Atoms/Program.cs": "ATOM-A01 ATOM-A02 ATOM-A03 ATOM-A04 ATOM-A05 ATOM-A06 ATOM-A07 ATOM-E07",
    "Atoms/MetadataCases.cs": "AtomMetadata",
    "Atoms/ComparisonCases.cs#Verify": "ComparisonCases.Verify",
    "Atoms/ProfileCases.cs": "Atoms.ProfileCases",
    "Atoms/profile_cases.py#verify": "Atoms.profile_cases.verify",
    "Operands/AtomModels.cs": "AtomModels",
    "Operands/Program.cs": "Operands",
    "Operands/OperatorModels.cs": "Operands.OperatorModels",
    "Nested/BigIntegerSequenceCases.cs": "BigIntegerSequenceCases",
    "Nested/ReferenceCases.cs": "ForeignKeyNavigation",
    "Nested/RecordTypeCases.cs": "RecordTypeCases",
    "Nested/SchemaCases.cs": "SchemaCases",
    "Ddl/TableOperandCases.cs": "D01-TABLE-MODEL D01-TABLE-OPTIONS-MODEL D04-INDEX-MODEL",
    "Ddl/RenderCases.cs": "LANGX-11 D03-DOMAIN-TYPE-MODEL D05-DECLARED-VIEW D05-VIEW-MODEL D06-SEQUENCE-MODEL D07-CONSTRAINT-MODEL D08-COMMENT-MODEL D09-PRIVILEGE-MODEL DDL-IMMUTABLE-OPERANDS DomainCommands",
    "Ddl/PublicProfileCases.cs": "DDL-PUBLIC-ADAPTERS DDL-PUBLIC-SQL",
    "Ddl/ControlProfileCases.cs": "R02-CONTROL-MODEL",
    "Scalar/Program.cs": "SCALAR-CATALOG SCALAR-E01 SCALAR-E02 SCALAR-E03 SCALAR-E04 SCALAR-E05 SCALAR-E06 SCALAR-NUMERIC SCALAR-DATEPART-VOCABULARY SCALAR-TEMPORAL-DIFFERENCE SCALAR-TEMPORAL-DURATION SCALAR-TEMPORAL-EXTRACT SCALAR-TEMPORAL-SHIFT SCALAR-TEMPORAL-TRUNC SCALAR-UNARY-IDENTITY",
    "Scalar/ServerCases.cs": "SCALAR-CLOCK-PRECISION",
    "Scalar/VendorCases.cs": "SCALAR-VENDOR-BINARY-ABI-33",
    "Scalar/numeric_checks.py": "EXPRESSIONS-ARITHMETIC",
    "Scalar/qom_checks.py#consumer": "Scalar.model-operator-bit-swap Scalar.model-operator-power Scalar.model-operator-upper",
    "Fetch/Program.cs": "FETCH-OFFSET FETCH-PERCENT FETCH-REBIND FETCH-TIES Q09-CURSOR-PREFIX Q09-ORDINAL Q09-RANK-PREFERENCE Q09-SORT-MODEL VIEW-CHECK-OPTION VIEW-DISTINCT VIEW-READONLY",
    "Insert/Program.cs": "Insert LANGX-10",
    "Insert/ModelCases.cs": "Insert.ModelCases",
    "Merge/KeyedCases.cs": "KeyedCases",
    "Merge/Program.cs": "LANGX-14",
    "UpdateRows/MutationFilters.cs": "MutationFilters",
    "UpdateRows/MutationTailCases.cs": "MutationTailCases",
    "UpdateRows/Program.cs": "UpdateRows",
    "Returning/Program.cs": "Returning",
    "Joins/Program.cs": "JOIN-AMBIGUOUS JOIN-KEY JOIN-KEY-DEGREE JOIN-NATURAL JOIN-USING",
    "Grouping/Program.cs": "LANGX-04 Q06-GROUP-MASK Q06-GROUP-SETS Q06-INSPECT-REPLAY",
    "Compounds/SelectCases.cs": "Q01-DISTINCT-FLAGS Q01-FROM-REPLAY Q01-OUTPUT-REPLACE Q01-PREDICATE-SCOPE SelectCases.GetWith",
    "Compounds/Program.cs": "LANGX-07 Q05-CHAIN-ORDER Q05-NAME-DEGREE Q05-RECURSIVE-KEYWORD Q05-RENAME-SNAPSHOT Q08-BINARY-PRECEDENCE Q08-LOCAL-TAIL Q08-MULTIPLICITY",
    "Compounds/SelectRangeCases.cs": "Q04-RANGE-CARDINALITY Q04-RANGE-NULLS Q04-RANGE-VOLATILITY Q04-RECORD-CELL SCALAR-CARDINALITY",
    "LoweringTests.cs#Quantifiers": "LANGX-06 Q04-EMPTY-LIST Q04-MEMBERSHIP Q04-QUANTIFIED-EMPTY Q04-QUANTIFIED-NULLS Q04-QUANTIFIED-VOLATILITY",
    "LoweringTests.cs#WindowAndDistinct": "LANGX-05",
    "LoweringTests.cs#WindowFrameSql": "LANGX-08 WINDOW-FRAME-CONSTRAINT",
    "LoweringTests.cs#WindowModels": "WINDOW-CAPTURE WINDOW-MODEL WINDOW-PARENT WINDOW-INHERITANCE",
    "LoweringTests.cs#ProfileAndStages": "LANGX-12 LANGX-15",
    "LoweringTests.cs#LockModel": "LANGX-13 LOCK-DISABLE LOCK-REPLACE",
    "LoweringTests.cs#TableFunctions": "TABLE-FUNCTION-BOUND TABLE-FUNCTION-SCOPE SQLITE-CORRELATED-CHILDREN SQLITE-DOCUMENT-PATH",
    "LoweringTests.cs#StarAndPaging": "STAR-EXCLUDE STAR-SHAPE",
    "LoweringTests.cs#CorrelatedAndSeekValues": "SEEK-NULLS SEEK-ORDER",
    "Tables/Program.cs": "POSTGRES-OID POSTGRES-TID PHYSICAL-ROWID TABLE-OPERANDS TABLE-SCOPE TABLESAMPLE-PG TABLESAMPLE-SCOPE ROWS-FROM-PADDING SERIES-OPERANDS VALUES-TYPED",
    "Documents/Program.cs": "LANGX-09",
    "Templates/RoleCases.cs": "Templates.RoleCases X01-ROLES",
    "Templates/Program.cs": "X01-DECLARED-QUERY X01-PROFILE-SCOPE X01-QUERY-ROLE X01-QUOTED-HOLES X01-TABLE-BARE X01-TABLE-LATERAL X01-TABLE-SHAPE X01-TABLE-SIBLING X01-UNKNOWN-SLOT",
}
LABELS = {label: path for path, labels in GROUPS.items() for label in labels.split()}


@lru_cache(maxsize=None)
def reference(path, case):
    if not path.is_relative_to(REPO / "tests/Orm") or path.suffix not in (".py", ".cs") or not path.is_file():
        return False
    body = path.read_text()
    if path.suffix == ".py":
        tree = ast.parse(body)
        return not case or any(isinstance(n, (ast.FunctionDef, ast.AsyncFunctionDef, ast.ClassDef)) and n.name == case
                               for n in ast.walk(tree))
    project = next((p for p in path.parents if list(p.glob("*.csproj"))), None)
    if project is None:
        return False
    registered = False
    for p in project.glob("*.csproj"):
        spec = ET.parse(p)
        if not any(v.text == "false" for v in spec.iter("EnableDefaultCompileItems")):
            registered = True
        for item in spec.iter("Compile"):
            for pattern in item.get("Include", "").split(";"):
                if pattern and path.relative_to(project).match(pattern):
                    registered = True
    if not registered:
        return False
    if not case:
        return True
    return re.search(r"\b(?:void|[\w.<>?\[\],]+)\s+" + re.escape(case) + r"(?:<[^>]+>)?\s*\(", body) is not None


@lru_cache(maxsize=1)
def scalar_cases():
    roles = json.loads((HERE / "Scalar/qom_roles.json").read_text())
    return {f"SCALAR-QOM-{owner}-{role}-{action}" for family in roles.values()
            for owner, fields in family.items() for role in fields for action in ("read", "replace")}


@lru_cache(maxsize=None)
def fixture(label):
    if not isinstance(label, str) or not label:
        return False
    if label in LABELS:
        label = LABELS[label]
    elif label.startswith("SCALAR-QOM-"):
        if label not in scalar_cases():
            return False
        label = "Scalar/qom_checks.py#consumer"
    elif not (label.partition("#")[0].endswith((".cs", ".py"))):
        if label.startswith("Joins.") and re.fullmatch(r"Joins\.[\w-]+", label):
            name = label.removeprefix("Joins.")
            file = HERE / "Joins/verify.py"
        else:
            name = label
            file = HERE / "Compounds/verify.py"
        if not re.fullmatch(r"[\w.-]+", name):
            return False
        # Named real data/SQL cases in these drivers are string literals or filenames.
        for source in (file, file.parent / "Program.cs", file.parent / "SelectCases.cs"):
            if source.is_file() and re.search(r'["\']' + re.escape(name) + r'(?:\.sql)?["\']', source.read_text()):
                return source if reference(source, None) else None
        return False
    file, _, case = label.partition("#")
    path = REPO / file if file.startswith("tests/") else HERE / file
    return path.resolve() if reference(path.resolve(), case or None) else None


@lru_cache(maxsize=None)
def covers_family(family, label):
    """A family must name at least one case actually selected by its product test route."""
    path = fixture(label)
    if not path or not path.is_relative_to(HERE):
        return False
    relative = path.relative_to(HERE)
    suite = TEST_DIRS.get(relative.parts[0].lower()) or TEST_FILES.get(relative.as_posix())
    return suite in family_suites({family})
