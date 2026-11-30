"""Check the compiled language and its semantic catalogue without a DB, Java or compiler frontend."""
from collections import defaultdict
import json
from pathlib import Path
import re
import subprocess
import tempfile

from source_catalog import FAMILIES, ROOT, public_method_key
from generated_api_fixtures import covers_family, fixture
from generated_calls import ConstructorCalls
from renderer_routes import matches as renderer_matches
from operation_roles import ordered_roles_match, verify_role_rejections

HERE = Path(__file__).resolve().parent


def metadata():
    with tempfile.TemporaryDirectory(prefix="korda-api-manifest-") as directory:
        result = Path(directory) / "api.json"
        subprocess.run(["dotnet", "run", "--project", HERE / "ApiManifest/ApiManifest.csproj",
                        "-c", "Release", "--", result], check=True)
        return json.loads(result.read_text())


# Named recipes are the shared multi-stage forms in the original Design catalogue.
# The constructor, node and lowering are each checked against the compiled assemblies.
RECIPES = {
    "comparison.quantified": ("QuantifiedComparison", "comparison.quantified", "QuantifiedComparisonNode",
                              "quantifier.indicators", "QuantifiedComparisons.Lower"),
    "aggregate.filter": ("AggregateCall", "aggregate.filter", "AggregateCallNode",
                         "aggregate.filter.case", "AggregateFilterLowering.LowerFilter"),
    "query.distinct-on": ("SELECT", "select.distinct-on", "SelectNode",
                          "distinct-on.row-number", "RankedSelections.DistinctOn"),
    "query.qualify": ("SELECT", "select.qualify", "SelectNode",
                      "qualify.window-filter", "RankedSelections.Qualify"),
    "join.membership": ("Join", "join.membership", "JoinNode",
                        "join.correlated-exists", "MembershipJoins.Lower"),
}

CORE_RENDERERS = {
    "Core.Insert": "Korda.Orm.InsertStatementRenderer.Write",
    "Core.Update": "Korda.Orm.MutationStatementRenderer.Write",
    "Core.Delete": "Korda.Orm.MutationStatementRenderer.Write",
    "Core.Merge": "Korda.Orm.MergeRenderer.Write",
}

# These entries delegate their output to an existing operand or produce static metadata.
DELEGATED_RENDERERS = {
    "none (static metadata)", "closed-metadata", "Operand renderer",
    "The reconstructed SQL node uses its registered expression or relation renderer.",
    "Core scalar subquery and field alias renderers",
}


def resolve_symbol(op, field, reference, symbols):
    if isinstance(reference, dict):
        recipe = RECIPES.get(op)
        if recipe is None:
            return False
        node, constructor, node_type, rule, lower = recipe
        if field == "Renderer":
            return reference == {"LoweringRuleId": rule} and "Korda.Orm." + lower in symbols
        return (set(reference) == {"NodeKind", "RecipeId", "ResultRule"} and
                reference["NodeKind"] == node and reference["RecipeId"] == constructor and
                bool(reference["ResultRule"].strip()) and "Korda.Orm." + node_type in symbols)
    if reference is None:
        return field == "Renderer"
    if not isinstance(reference, str):
        return False
    if field == "Renderer":
        if reference in DELEGATED_RENDERERS:
            return True
        if reference in CORE_RENDERERS:
            return CORE_RENDERERS[reference] in symbols
    references = re.findall(r"Korda\.Orm\.[A-Za-z0-9_.`]+", reference)
    return bool(references) and all(symbol.rstrip(".") in symbols for symbol in references)


def validate(manifest, families, *, complete, host=()):
    methods = {public_method_key(m): m for m in manifest["Methods"]}
    if len(methods) != len(manifest["Methods"]):
        raise ValueError("Duplicate method identity in compiled reference surface")
    sources = defaultdict(list)
    calls = ConstructorCalls(manifest) if complete else None
    metadata_only = {public_method_key(manifest["Methods"][index]) for index in manifest["ClrMetadata"]}
    referenced = set()
    unresolved = []
    symbols = set(manifest["Symbols"]) | set(manifest["CallNames"])
    symbols.update(re.sub(r"`[0-9]+", "", s) for s in manifest["Symbols"])
    owners = {o["OperationId"]: {public_method_key(m): m for m in o["CSharpMethods"]} for f in families for o in f["Operations"]}
    for family in families:
        for row in family["Signatures"]:
            if row["OperationId"] is not None:
                op = row["OperationId"]
                sources[op].append(row["Id"])
                claimed = row["CSharpMethods"]
                if complete and row["Disposition"] in {"accepted", "alias", "required-planned"} and not claimed:
                    unresolved.append("missing source overloads: " + row["Id"])
                for method in claimed:
                    key = public_method_key(method)
                    if owners.get(op, {}).get(key) != method or methods.get(key) != method:
                        raise ValueError(f"{row['Id']} names an absent, mismatched or unrelated method on {op}")
            elif complete and row["Disposition"] in {"accepted", "alias", "required-planned"}:
                unresolved.append("unbound source: " + row["Id"])
    for family in families:
        for operation in family["Operations"]:
            op = operation["OperationId"]
            for method in operation["CSharpMethods"]:
                key = public_method_key(method)
                if methods.get(key) != method:
                    raise ValueError(f"{op} claims absent or mismatched CLR method {key}")
                referenced.add(key)
            if not complete:
                continue
            if sources[op] and not operation["CSharpMethods"]:
                unresolved.append("source operation has no public entry point: " + op)
            for error in calls.mismatches(operation, source_ids=sources[op]):
                unresolved.append(f"{op}: unreachable semantic constructor: {error}")
            if not ordered_roles_match(family["FamilyId"], operation, [methods[public_method_key(m)] for m in operation["CSharpMethods"]]):
                unresolved.append("missing ordered semantic operand roles: " + op)
            if "Fixtures" in operation:
                groups = [operation["Fixtures"]]
            else:
                acceptance = operation.get("Acceptance")
                groups = (list(acceptance.values()) if isinstance(acceptance, dict)
                          and set(acceptance) == {"Positive", "Negative"} else [])
            if not groups or any(not isinstance(group, list) or not group for group in groups):
                unresolved.append("missing acceptance fixture: " + op)
            else:
                for group in groups:
                    if not any(isinstance(label, str) and covers_family(family["FamilyId"], label) for label in group):
                        unresolved.append(f"{op}: no executable fixture selected for {family['FamilyId']}")
                    for label in group:
                        if not isinstance(label, str) or not fixture(label):
                            unresolved.append(f"{op}: unknown executable fixture {label}")
            if not renderer_matches(family["FamilyId"], operation):
                unresolved.append(f"{op}: unregistered renderer for this operation and node type")
            for field in ("SemanticConstructor", "Renderer"):
                ref = operation.get(field)
                if not resolve_symbol(op, field, ref, symbols):
                    unresolved.append(f"{op}: missing {field} {ref}")
    host_seen = set()
    for row in host:
        key = public_method_key(row["Method"])
        if methods.get(key) != row["Method"] or not row.get("Reason", "").strip():
            raise ValueError("Unknown or unjustified host boundary: " + str(key))
        if key in referenced:
            raise ValueError("A host boundary also maps to a SQL operation: " + str(key))
        if key in host_seen:
            raise ValueError("Redundant host boundary: " + str(key))
        host_seen.add(key)
        metadata_only.add(key)
    if complete:
        for key in methods.keys() - referenced - metadata_only:
            if key[0].split(",", 1)[0] == "Korda.Orm.Language":
                unresolved.append(f"undeclared public language method: {key[1]}.{key[2]}({', '.join(x[0] for x in key[4])})")
    print(f"{len(referenced)} distinct catalogue CLR identities resolved against built assemblies.", flush=True)
    if unresolved:
        for item in sorted(unresolved):
            print(item)
        raise ValueError(f"Language-owned API checks found {len(unresolved)} unresolved source, method or recipe entries.")


def verify(*, complete):
    families = [json.loads((ROOT / "operations" / f"{family}.json").read_text()) for family in FAMILIES]
    host = json.loads((HERE / "ApiManifest/host-boundaries.json").read_text())
    manifest = metadata()
    validate(manifest, families, complete=complete, host=host)
    from generated_api_checks import verify_rejections
    verify_rejections(manifest, families)
    verify_role_rejections(families)
