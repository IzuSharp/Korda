"""Independent expected dispatch for compiled SQL-language node families."""
import csv
from functools import cache
from pathlib import Path

ROUTES = Path(__file__).parent / "ApiManifest/renderer-routes.tsv"


@cache
def routes():
    table = {}
    with ROUTES.open(newline="") as file:
        for record in csv.DictReader(file, delimiter="\t"):
            for selector in record["Operations"].split():
                key = (record["Family"], record["NodeKind"], selector)
                if key in table:
                    raise ValueError(f"Duplicate registered renderer route {key}")
                table[key] = record["Renderer"]
    return table


def matches(family, operation):
    renderer = operation["Renderer"]
    if isinstance(renderer, dict):
        # Original structured recipes have individually checked lowering identifiers.
        return True
    actual = ("<delegated>" if renderer is None else
              "<semantic accessor>" if renderer == operation["SemanticConstructor"] else renderer)
    key = (family, operation["NodeKind"])
    registrations = routes()
    expected = registrations.get((*key, operation["OperationId"]), registrations.get((*key, "*")))
    return expected is not None and expected == actual
