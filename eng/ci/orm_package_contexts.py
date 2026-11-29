"""Inspect the actual dotnet-tool store populated and used by the package consumer."""

import shutil


def capture_tool_assets(cohort, tool_root, receipts):
    stores = {}
    for context in cohort.contexts:
        if context["kind"] != "dotnet-tool":
            continue
        if len(context["owned_roots"]) != 1 or context["external_roots"]:
            raise ValueError("A dotnet-tool restore requires one declared tool root")
        name = context["id"]
        (identity,) = context["owned_roots"]
        number = cohort.nodes[identity][1]
        # The consumer installs and invokes the command from this per-context tool
        # path. The .NET 11 SDK records its real resolution inside that same store.
        directory = tool_root / name / ".store" / identity.lower() / number.lower()
        assets = directory / "project.assets.json"
        if (
            not assets.is_file()
            or assets.is_symlink()
            or not assets.resolve().is_relative_to(tool_root.resolve())
        ):
            raise ValueError(f"The actual consumer did not provide the installed tool store for {name}")
        receipt = receipts / (name + ".json")
        if receipt.exists() and (receipt.is_symlink() or receipt.read_bytes() != assets.read_bytes()):
            raise ValueError(f"Tool context {name} supplied assets from a different installation")
        shutil.copyfile(assets, receipt)
        stores[name] = directory
    return stores


def verify_tool_assets(context, assets, directory, cohort, records):
    from orm_package_archives import compatibility

    # .NET 11 tool installs record resolved assets in targets, with empty
    # libraries and no project/packageFolders section in the tool-store manifest.
    owned = cohort.closure(context["owned_roots"])
    resolved = {}
    for framework in assets["targets"].values():
        for key, entry in framework.items():
            name, number = key.rsplit("/", 1)
            if entry.get("type") == "package":
                if name.lower() in resolved and resolved[name.lower()] != number:
                    raise ValueError("Inconsistent tool versions across target frameworks")
                resolved[name.lower()] = number
    expected = {name.lower(): cohort.nodes[name][1] for name in owned}
    if resolved != expected:
        raise ValueError("The installed tool closure differs from its reviewed package set")
    for name in owned:
        version = cohort.nodes[name][1].lower()
        packed = directory / name.lower() / version / f"{name.lower()}.{version}.nupkg"
        if packed.is_symlink() or not packed.resolve().is_relative_to(directory.resolve()):
            raise ValueError("Tool store uses a foreign archive path")
        if compatibility().file_hash(packed) != records[name]["upload_archive_sha256"]:
            raise ValueError("The installed tool came from a different archive")
