"""Project selected ORM tests onto the packages that own their code."""

from collections import defaultdict


def orm_checks(plan, package=None):
    if package is None:
        return ([g for g in plan["build_scopes"] if g.startswith("orm.")],
                [m for m in plan["modules"] if m.startswith("orm-")])
    checks = plan["orm_jobs"].get(package, {})
    return checks.get("groups", []), checks.get("modules", [])


def assign_orm_checks(plan, catalog, selected):
    owners = defaultdict(set)
    registered = {p for p in catalog.modules if p.startswith("orm-package-")}
    active = registered & catalog.packages.keys()
    for package in sorted(registered):
        todo = [package]
        while todo:
            module = todo.pop()
            if package not in owners[module]:
                owners[module].add(package)
                todo.extend(catalog.modules[module].get("includes", []))

    def home(modules):
        # External test modules declare the production modules they exercise.
        visited = set()
        level = set(modules)
        while level and active:
            packages = level & registered
            if not packages:
                packages = {p for m in level for p in owners.get(m, ())}
            if packages:
                # Shared checks execute once, preferring a package being built.
                return min(packages & active, key=lambda p: (p not in plan["module_packages"], p), default="orm")
            visited.update(level)
            level = {d for m in level for d in catalog.modules[m].get("depends", ())} - visited
        return "orm"

    jobs = defaultdict(lambda: {"groups": [], "modules": []})
    groups, modules = orm_checks(plan)
    for group in groups:
        sources = [m for m in selected if group in catalog.modules[m].get("checks", ())]
        jobs[home(sources)]["groups"].append(group)
    for module in modules:
        package = home([module])
        consumers = {p for p, inputs in plan["compose_from"].items() if module in inputs}
        # A shared internal artifact must be ready before any consuming package starts.
        if consumers - {package}:
            package = "orm"
        jobs[package]["modules"].append(module)
    return dict(jobs)


def workflow_plan(plan):
    groups, modules = orm_checks(plan)
    # GitHub expressions only need the scheduling fields. Workers read the full plan file.
    keys = ("languages", "versions", "publication_stages", "artifacts", "public_checks", "candidates")
    result = {key: plan[key] for key in keys}
    result["build_scopes"] = [group for group in plan["build_scopes"] if group not in groups]
    result["resources"] = {group: plan["resources"][group] for group in result["build_scopes"]}
    result["modules"] = [module for module in plan["modules"] if module not in modules]
    result["build_packages"] = []
    result["module_packages"] = plan["module_packages"]
    result["module_package_jobs"] = []
    result["module_resources"] = {m: plan["module_resources"][m] for m in result["modules"]}
    jobs = plan["orm_jobs"]
    for scope in sorted(set(jobs) | set(plan["module_packages"])):
        groups, modules = orm_checks(plan, scope)
        resources = {r for g in groups for r in plan["resources"][g]}
        resources.update(r for m in modules for r in plan["module_resources"][m])
        if scope in plan["module_packages"]:
            resources.update(plan["module_resources"][scope])
            if not scope.startswith("orm-package-") or set(plan["compose_from"][scope]) - set(modules):
                result["module_package_jobs"].append(scope)
                result["module_resources"][scope] = sorted(resources)
                continue
            result["build_packages"].append(scope)
        result["build_scopes"].append(scope)
        result["resources"][scope] = sorted(resources)
    result["orm_outputs"] = any(m in plan["artifacts"] for m in orm_checks(plan, "orm")[1])
    if any(plan["publication_stages"]):
        for key in ("inputs", "payload_inputs", "module_metadata_only"):
            result[key] = plan[key]
    return result
