"""Bind actual Native AOT publish inputs and output DLLs to each package restore."""

import os
from pathlib import Path
import re
import hashlib

from orm_package_graph import read_json


def observe_publish(temporary):
    traces = temporary / "native-publish"
    traces.mkdir()
    return {
        "NW_PUBLISH_TRACES": str(traces),
        "NW_OriginalAfterCommonTargets": os.environ.get("CustomAfterMicrosoftCommonTargets", ""),
        "CustomAfterMicrosoftCommonTargets": str(Path(__file__).with_suffix(".targets").resolve()),
    }


def host_only(path):
    filename = Path(path).name.casefold()
    return filename.endswith(".dll") and (
        filename
        in {
            "korda.orm.compiler.dll",
            "korda.orm.precompile.build.dll",
            "korda.orm.generators.dll",
            "korda.orm.schematool.dll",
        }
        or filename.startswith(("microsoft.codeanalysis", "microsoft.build."))
    )


def verify_publishes(traces, receipts, contexts, records, cache):
    forbidden_hashes = {
        digest
        for item in records.values()
        for path, digest in item["unsigned_entries"].items()
        if host_only(path)
        or (
            item["id"] == "Korda.Orm.Generators"
            and path.startswith("analyzers/")
            and path.casefold().endswith(".dll")
        )
    }
    observed = set()
    leaked = {}
    for marker in traces.glob("*.assets"):
        source = marker.with_suffix(".project").read_text(encoding="utf-8-sig").strip()
        digest = marker.read_text(encoding="utf-8-sig").strip().lower()
        observed.add((source, digest))
        for stage in ("copy", "native", "publish"):
            inventory = marker.with_suffix("." + stage)
            if inventory.is_symlink() or not inventory.is_file():
                raise ValueError(f"Missing actual {stage} inventory for {source}")
            lines = inventory.read_text(encoding="utf-8-sig").splitlines()
            if stage == "native" and not lines:
                raise ValueError(f"The native linker received no managed inputs for {source}")
            for line in lines:
                file_hash, separator, name = line.partition(":")
                if not separator or not re.fullmatch(r"[0-9A-Fa-f]{64}", file_hash):
                    raise ValueError(f"Malformed {stage} inventory from {source}")
                private_source = any(
                    Path(name).is_relative_to(cache / tool)
                    for tool in ("korda.orm.precompile", "korda.orm.generators", "korda.orm.schema")
                )
                if private_source or host_only(name) or file_hash.lower() in forbidden_hashes:
                    leaked.setdefault(stage, name)
    if leaked:
        details = ", ".join(f"{stage}: {name}" for stage, name in sorted(leaked.items()))
        raise ValueError(f"Host-only DLL leaked into actual archive consumption ({details})")
    for context in contexts:
        if context["kind"] != "application":
            continue
        receipt = receipts / (context["id"] + ".json")
        source = read_json(receipt)["project"]["restore"]["projectPath"]
        digest = hashlib.sha256(receipt.read_bytes()).hexdigest()
        if (source, digest) not in observed:
            raise ValueError(f"Missing actual native publish for restore context {context['id']}")
