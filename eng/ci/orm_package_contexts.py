"""Obtain a real NuGet resolution for every reviewed consumer context."""

from pathlib import Path
import shutil
import xml.etree.ElementTree as ET


def capture_missing(cohort, temporary, receipts, env, command):
    # Consumers can return the assets files from their execution project(s).
    # Consumers which verify their own temporary projects need no extra output:
    # restore the reviewed roots using the same isolated config and package cache.
    stores = {}
    for context in cohort.contexts:
        name = context["id"]
        receipt = receipts / (name + ".json")
        if context["kind"] == "application" and receipt.is_file():
            continue
        work = temporary / ("restore-" + name)
        work.mkdir()
        if context["kind"] == "dotnet-tool":
            if len(context["owned_roots"]) != 1 or context["external_roots"]:
                raise ValueError("A dotnet-tool restore requires one declared tool root")
            (identity,) = context["owned_roots"]
            number = cohort.nodes[identity][1]
            store = work / "tools"
            command(
                [
                    "dotnet",
                    "tool",
                    "install",
                    identity,
                    "--version",
                    number,
                    "--tool-path",
                    str(store),
                    "--configfile",
                    env["NW_RESTORE_CONFIG"],
                ],
                env,
            )
            directory = store / ".store" / identity.lower() / number.lower()
            shutil.copyfile(directory / "project.assets.json", receipt)
            stores[name] = directory
            continue
        xml = ET.Element("Project", Sdk="Microsoft.NET.Sdk")
        props = ET.SubElement(xml, "PropertyGroup")
        ET.SubElement(props, "TargetFramework").text = "net11.0"
        ET.SubElement(props, "NuGetAudit").text = "false"
        refs = ET.SubElement(xml, "ItemGroup")
        for identity in context["owned_roots"]:
            ET.SubElement(
                refs, "PackageReference", Include=identity, Version=f"[{cohort.nodes[identity][1]}]"
            )
        for identity in context["external_roots"]:
            ET.SubElement(
                refs, "PackageReference", Include=identity, Version=f"[{cohort.external_roots[identity]}]"
            )
        project = work / "Context.csproj"
        ET.ElementTree(xml).write(project, encoding="utf-8")
        command(["dotnet", "restore", str(project), "--configfile", env["NW_RESTORE_CONFIG"], "-v:q"], env)
        shutil.copyfile(work / "obj/project.assets.json", receipt)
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
