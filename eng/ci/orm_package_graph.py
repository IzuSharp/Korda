"""Resolve reviewed package and consumer roots independently of module scheduling."""

import json
import re
from pathlib import Path

PACKAGE_ID = re.compile(r"[A-Za-z0-9][A-Za-z0-9_.-]*")
EXACT_VERSION = re.compile(
    r"(?:0|[1-9]\d*)\.(?:0|[1-9]\d*)\.(?:0|[1-9]\d*)(?:-[0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*)?"
)
PACKAGE_ROLES = {"target", "dependency", "consumer"}


def unique_object(pairs):
    result = {}
    seen = set()
    for key, value in pairs:
        if key.casefold() in seen:
            raise ValueError(f"Duplicate or case-colliding JSON key {key}")
        seen.add(key.casefold())
        result[key] = value
    return result


def read_json(path):
    return json.loads(Path(path).read_bytes(), object_pairs_hook=unique_object)


def version(value):
    if not isinstance(value, str) or not EXACT_VERSION.fullmatch(value):
        raise ValueError(f"Expected one exact NuGet version, got {value!r}")
    return value


def external_pins(mapping):
    pins = {}
    for name, number in mapping.items():
        if not PACKAGE_ID.fullmatch(name) or name.lower().startswith("korda."):
            raise ValueError(f"Invalid external package identity {name}")
        pins[name] = version(number)
    return pins


class Cohort:
    def __init__(self, root, catalog, module, number, *, published=False, fixtures=True):
        self.root = root
        self.catalog = catalog
        self.target_module = module
        self.number = version(number)
        self.published = published
        self.manifests = {}
        self.nodes = {}
        self.order = []
        self.active = []
        self.target = catalog.packages[module]
        self.visit(self.target, module, self.number, "published" if published else "candidate")
        self.dependencies = set(self.nodes) - {self.target}
        self.roots = []
        self.external_roots = {}
        self.contexts = []
        if fixtures:
            manifest = self.manifests[module]
            for name, pin in sorted(manifest["consumerDependencies"].items()):
                if name == self.target:
                    raise ValueError("The target cannot also be its own fixture root")
                dependency_module, resolved, origin = self.resolve_pin(
                    name, pin, self.number, self.nodes[self.target][2]
                )
                self.visit(name, dependency_module, resolved, origin)
                self.roots.append(dict(id=name, version=resolved, module=dependency_module))
            self.external_roots = external_pins(manifest["consumerExternalDependencies"])
            self.contexts = self.validate_contexts(manifest["consumerContexts"])

    def manifest(self, module):
        if module not in self.manifests:
            spec = self.catalog.modules[module]
            identity = self.catalog.packages[module]
            expected = f"packaging/orm/{identity}.json"
            if spec.get("package_manifest") != expected:
                raise ValueError(f"Missing registered package manifest for {module}")
            path = self.root / expected
            if path.is_symlink() or not path.resolve().is_relative_to(self.root.resolve()):
                raise ValueError(f"Manifest must be a repository-owned file: {expected}")
            document = read_json(path)
            if document.get("id") != identity or document.get("module") != module:
                raise ValueError(f"Manifest identity differs from {module}/{identity}")
            for field in (
                "ownedDependencies",
                "externalDependencies",
                "consumerDependencies",
                "consumerExternalDependencies",
                "consumerContexts",
            ):
                if not isinstance(document.get(field), list if field == "consumerContexts" else dict):
                    raise ValueError(f"{identity}: invalid or missing {field}")
            external_pins(document["externalDependencies"])
            self.manifests[module] = document
        return self.manifests[module]

    def resolve_pin(self, identity, pin, parent_version, parent_origin):
        if not isinstance(pin, dict) or set(pin) != {"module", "version"}:
            raise ValueError(f"Invalid owned pin for {identity}")
        module = pin["module"]
        if self.catalog.packages.get(module) != identity:
            raise ValueError(f"Unregistered owned identity or module for {identity}")
        if pin["version"] == "candidate":
            return module, parent_version, parent_origin
        return module, version(pin["version"]), "published"

    def visit(self, identity, module, number, origin):
        if identity in self.active:
            raise ValueError("Owned package cycle: " + " -> ".join([*self.active, identity]))
        selection = (module, number, origin)
        if identity in self.nodes:
            if self.nodes[identity] != selection:
                raise ValueError(f"Conflicting version, origin or module for {identity}")
            return
        self.active.append(identity)
        for name, pin in sorted(self.manifest(module)["ownedDependencies"].items()):
            self.visit(name, *self.resolve_pin(name, pin, number, origin))
        self.active.pop()
        self.nodes[identity] = selection
        self.order.append(identity)

    def edges(self, identity):
        spec = self.manifests[self.nodes[identity][0]]
        return {name: self.nodes[name][1] for name in sorted(spec["ownedDependencies"])}

    def closure(self, roots):
        result = set()

        def collect(name):
            if name not in result:
                result.add(name)
                for dependency in self.edges(name):
                    collect(dependency)

        for root in roots:
            collect(root)
        return result

    def role(self, identity):
        if identity == self.target:
            return "target"
        return "dependency" if identity in self.dependencies else "consumer"

    def validate_contexts(self, contexts):
        names, union, external = set(), set(), set()
        available = {self.target} | {root["id"] for root in self.roots}
        for item in contexts:
            if not isinstance(item, dict) or set(item) != {"id", "kind", "owned_roots", "external_roots"}:
                raise ValueError("Malformed consumer restore context")
            name = item["id"]
            if not re.fullmatch(r"[a-z][a-z0-9-]*", name) or name in names:
                raise ValueError(f"Invalid or duplicate restore context {name}")
            names.add(name)
            if item["kind"] not in {"application", "dotnet-tool"}:
                raise ValueError(f"Unknown restore context kind {item['kind']}")
            owned, extras = item["owned_roots"], item["external_roots"]
            if not owned or any(
                not isinstance(ids, list) or ids != sorted(set(ids)) for ids in (owned, extras)
            ):
                raise ValueError(f"Expected ordinal unique roots in {name}")
            if set(owned) - available or set(extras) - self.external_roots.keys():
                raise ValueError(f"Undeclared roots in restore context {name}")
            union.update(self.closure(owned))
            external.update(extras)
        if union != self.nodes.keys() or external != self.external_roots.keys():
            raise ValueError("Required contexts do not account for the verified cohort")
        return sorted(contexts, key=lambda context: context["id"])
