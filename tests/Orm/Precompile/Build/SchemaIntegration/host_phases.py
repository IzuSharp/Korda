"""Interrupt actual rendering and a partially written output in a private build of the compiler."""
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import time
import xml.etree.ElementTree as XML

import cancellation


def observed_host(root, orm, run):
    # Compile the same sources with two observation points. Do not change the normal host or its package.
    observer = root / "observers"
    observer.mkdir()
    targets = XML.Element("Project")
    group = XML.SubElement(targets, "ItemGroup", Condition="'$(MSBuildProjectName)' == 'Korda.Orm.Compiler'")
    for source, original_call, observed_call in [
        ("Lowering/ProfileLowering.cs", "render(candidate.Profile)", "render(HostPhaseGate.Observe(candidate.Profile, token))"),
        ("IO/GenerationDirectory.cs", "File.WriteAllBytes(Path.Combine(temp, doc.Name), doc.Bytes)",
         "HostPhaseGate.Write(Path.Combine(temp, doc.Name), doc.Bytes, token)"),
    ]:
        contents = (orm / "Compiler" / source).read_text()
        assert contents.count(original_call) == 1, source
        replacement = observer / Path(source).name
        replacement.write_text(contents.replace(original_call, observed_call))
        XML.SubElement(group, "Compile", Remove=source)
        XML.SubElement(group, "Compile", Include=str(replacement))
    XML.SubElement(group, "Compile", Include=str(Path(__file__).with_name("HostPhaseGate.cs.txt")))
    target = observer / "observe.targets"
    XML.ElementTree(targets).write(target, encoding="utf-8")
    artifacts = observer / "artifacts"
    run("dotnet", "build", orm / "Compiler", "-c", "Release", "-m:1", "--artifacts-path", artifacts,
        "-p:RestoreLockedMode=true", "-p:CustomAfterMicrosoftCommonTargets=" + str(target))
    compiled, = (artifacts / "bin").glob("*/release/Korda.Orm.Compiler.dll")
    return compiled


def verify(root, orm, original, build, run, obj, previous, schema, config):
    compiled = observed_host(root, orm, run)
    host = original / compiled.name
    saved = root / "original-compiler.dll"
    host.rename(saved)
    try:
        shutil.copy2(compiled, host)
        build("--no-restore")
        verify_cancellation(root, host, obj, previous, schema, config)
    finally:
        saved.replace(host)


def verify_cancellation(root, host, obj, previous, schema, config):
    request = json.loads((obj / "observed-profiles-request.json").read_bytes())
    assert request["tool"]["host"]["sha256"] == hashlib.sha256(host.read_bytes()).hexdigest()
    target = previous / "KordaOrm/generations" / request["output"]["inputHash"]
    assert not target.exists()
    sources = [Path(source["file"]["fullPath"]) for source in request["sources"]]

    before = cancellation.protected_snapshot(previous, sources, schema, config)
    for phase in ("render", "write"):
        gate = root / phase
        gate.mkdir()
        request_path, result_path, stage = cancellation.prepare_invocation(request, previous)
        with subprocess.Popen(["sleep", "180"]) as neighbour, subprocess.Popen(
                ["dotnet", host, "--request", request_path, "--result", result_path],
                env={**os.environ, "KORDA_TEST_HOST_GATE": str(gate)}, stdin=subprocess.PIPE, stderr=subprocess.PIPE) as process:
            try:
                deadline = time.monotonic() + 50
                while not (gate / "ready").exists():
                    if process.poll() is not None:
                        raise AssertionError(process.stderr.read().decode())
                    assert time.monotonic() < deadline, f"Host did not reach {phase}."
                    time.sleep(.01)
                observation = (gate / "ready").read_text().splitlines()
                if phase == "render":
                    assert observation == ["render"] and not stage.exists()
                else:
                    filename, total = observation
                    partial = stage / filename
                    assert partial.suffix == ".cs" and 0 < partial.stat().st_size == int(total) // 2 < int(total)
                process.stdin.write(b"cancel\n")
                process.stdin.flush()
                cancellation.assert_cancelled(process, result_path, stage, target, neighbour)
                assert (gate / "ack").read_text() == "cancelled"
            finally:
                if process.poll() is None:
                    process.kill()
                neighbour.terminate()
        assert cancellation.protected_snapshot(previous, sources, schema, config) == before
