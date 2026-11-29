"""Project the detailed impact plan onto the package-level GitHub jobs."""


def orm_checks(plan):
    return ([group for group in plan["build_scopes"] if group.startswith("orm.")],
            [module for module in plan["modules"] if module.startswith("orm-")])


def workflow_plan(plan):
    groups, modules = orm_checks(plan)
    # GitHub expressions only need the scheduling fields. Workers read the full plan file.
    keys = ("languages", "versions", "module_packages", "publication_stages", "artifacts",
            "public_checks", "candidates")
    result = {key: plan[key] for key in keys}
    result["build_scopes"] = [group for group in plan["build_scopes"] if group not in groups]
    result["resources"] = {group: plan["resources"][group] for group in result["build_scopes"]}
    result["modules"] = [module for module in plan["modules"] if module not in modules]
    result["module_resources"] = {module: plan["module_resources"][module]
                                  for module in result["modules"] + result["module_packages"]}
    if groups or modules:
        result["build_scopes"].append("orm")
        resources = [plan["resources"][g] for g in groups] + [plan["module_resources"][m] for m in modules]
        result["resources"]["orm"] = sorted({r for required in resources for r in required})
    result["orm_outputs"] = any(module in plan["artifacts"] for module in modules)
    # The release workflow consumes the checked package fingerprints on publishing main pushes.
    if any(plan["publication_stages"]):
        for key in ("inputs", "payload_inputs", "module_metadata_only"):
            result[key] = plan[key]
    return result
