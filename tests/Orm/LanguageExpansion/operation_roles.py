"""Validate ordered SQL operands independently of the catalogue record under test."""

import csv
from functools import cache
from pathlib import Path

ROLE_FILE = Path(__file__).parent / "ApiManifest" / "semantic-roles.tsv"


@cache
def role_contracts():
    """Explicit SQL grammar roles for shapes that differ from public CLR parameters."""
    exact, prefixes = {}, {}
    with ROLE_FILE.open(newline="") as source:
        for row in csv.DictReader(source, delimiter="\t"):
            family = row["Family"]
            raw = row["OrderedSemanticRoles"]
            roles = tuple(raw.split("|")) if raw else ()
            for selector in row["OperationSelectors"].split():
                is_prefix = selector.endswith("*")
                name = selector[:-1] if is_prefix else selector
                target = prefixes if is_prefix else exact
                key = (family, name)
                if not name or "*" in name or key in target:
                    raise ValueError(f"Invalid semantic role selector: {family} {selector}")
                target[key] = roles
    return exact, prefixes


def ordered_roles_match(family_id, operation, methods):
    """Compare with a registered SQL recipe, or complete ordered CLR parameter shapes.

    A recipe takes precedence when SQL operands differ from method arguments (for
    instance MERGE target/source/on, or a query node's QUALIFY rewrite). Otherwise
    each alternative must be one complete compiled signature or the ordered union
    of parameter names for the overload set. A caller cannot invent a role or
    silently reorder parameters by using a real but unrelated parameter name.
    """
    supplied = operation.get("OrderedChildRoles", operation.get("ArgumentBindings"))
    if not isinstance(supplied, list) or any(not isinstance(r, str) or not r.strip() for r in supplied):
        return False
    actual = tuple(supplied)
    op = operation["OperationId"]
    exact, prefixes = role_contracts()
    expected = exact.get((family_id, op))
    if expected is None:
        # Multiple prefixes are allowed only if their most specific rule is used.
        found = [(len(prefix), roles) for (family, prefix), roles in prefixes.items()
                 if family == family_id and op.startswith(prefix)]
        if found:
            expected = max(found, key=lambda match: match[0])[1]
    if expected is not None:
        return actual == expected

    parameters = [tuple(p["Name"] for p in m["Parameters"]) for m in methods]
    if not parameters:
        return False
    union = tuple(dict.fromkeys(name for names in parameters for name in names))
    return actual == union or actual in parameters


def verify_role_rejections(families):
    """Exercise real statement, subquery, function and scalar method recipes."""
    operations = {o["OperationId"]: (f["FamilyId"], o) for f in families for o in f["Operations"]}
    vectors = {
        "merge.on": [["source", "target", "predicate"], ["target", "source"], ["model"]],
        "comparison.quantified": [["right", "left", "quantifier"], ["left", "right", "operator"]],
        "array.all-match": [["sql-lambda", "array"], ["array"]],
        "update.model-update-get-table": [["source"], ["receiver"], []],
        "select.into-command": [["source query"], ["destination", "source query"]],
        "model.a00.sqlmodellist.at": [["index", "list"], ["index"]],
        "declared.template-child": [["text"], ["typed expression or condition", "text"]],
        "cte.model.returning-body": [["CTE name"], ["body statement"]],
        "arithmetic.add": [["right", "left"], ["left", "not-an-operand"]],
    }
    for op, mutations in vectors.items():
        family_id, record = operations[op]
        for roles in mutations:
            field = "OrderedChildRoles" if "OrderedChildRoles" in record else "ArgumentBindings"
            if ordered_roles_match(family_id, {**record, field: roles}, record["CSharpMethods"]):
                raise AssertionError(f"Accepted incorrect ordered operands for {op}: {roles}")
