"""Cancel the real host during schema input and immediately before generation publication."""
import array
import errno
import fcntl
import json
import os
from pathlib import Path
import shutil
import subprocess
import termios
import time
import uuid


def open_writer(path, process):
    deadline = time.monotonic() + 45
    while process.poll() is None:
        try:
            descriptor = os.open(path, os.O_WRONLY | os.O_NONBLOCK)
            os.set_blocking(descriptor, True)
            return os.fdopen(descriptor, "wb")
        except OSError as error:
            if error.errno != errno.ENXIO or time.monotonic() >= deadline:
                raise
            time.sleep(.01)
    raise AssertionError(process.stderr.read().decode())


def verify(obj, previous, host, schema, config):
    request = json.loads((obj / "observed-profiles-request.json").read_bytes())
    store = previous / "KordaOrm"
    generations = store / "generations"
    target = request["output"]["inputHash"]
    assert not (generations / target).exists()
    assert Path(request["generators"]["schemas"][0]["original"]["file"]["fullPath"]) == schema
    assert config in [Path(record["fullPath"]) for record in request["generators"]["analyzerConfigs"]]
    sources = [Path(s["file"]["fullPath"]) for s in request["sources"]]

    def snapshot():
        protected = [*sources, schema, config, *(p for p in previous.rglob("*") if p.is_file()
                                                 and not p.is_relative_to(store / "requests"))]
        return {p: (p.read_bytes(), p.stat().st_mtime_ns) for p in protected}

    before = snapshot()
    for path in (schema, config):
        invocation = uuid.uuid4().hex
        owned = store / "requests" / invocation
        owned.mkdir(parents=True)
        request_path = owned / "request.json"
        result_path = owned / "result.json"
        request["output"].update(intermediateRoot=str(previous), invocationId=invocation, resultManifestPath=str(result_path))
        request_path.write_text(json.dumps(request))
        stage = generations / (".tmp-" + invocation)
        saved = owned / path.name
        path.rename(saved)
        try:
            os.mkfifo(path)
            with subprocess.Popen(["sleep", "180"]) as neighbour, subprocess.Popen(
                    ["dotnet", host, "--request", request_path, "--result", result_path],
                    stdin=subprocess.PIPE, stderr=subprocess.PIPE) as process:
                try:
                    data = saved.read_bytes()
                    with open_writer(path, process) as first:
                        # The original descriptor remains readable. Only the next open sees the second FIFO.
                        path.unlink()
                        os.mkfifo(path)
                        first.write(data)
                    with open_writer(path, process) as second:
                        if path == schema:
                            assert not stage.exists()
                        else:
                            # The host has finished writing all sources and reopened the analyzer config
                            # for input verification, immediately before publishing the generation.
                            assert any(stage.glob("*.rewrite.cs")) and any(stage.glob("Site_*.g.cs"))
                            assert not (stage / "manifest.json").exists()
                        process.stdin.write(b"cancel\n")
                        process.stdin.flush()
                        pending = array.array("i", [1])
                        deadline = time.monotonic() + 10
                        while pending[0]:
                            fcntl.ioctl(process.stdin.fileno(), termios.FIONREAD, pending)
                            assert time.monotonic() < deadline, "The host did not consume its cancel line."
                            time.sleep(.01)
                        second.write(data)
                    assert process.wait(timeout=45) == 130, process.stderr.read().decode()
                    result = json.loads(result_path.read_bytes())
                    assert result["outcome"] == "Cancelled" and [d["code"] for d in result["diagnostics"]] == ["ORMPC019"]
                    assert not result["generatedFiles"] and not result["replacements"]
                    assert not stage.exists() and not (generations / target).exists()
                    assert neighbour.poll() is None
                finally:
                    if process.poll() is None:
                        process.kill()
                    neighbour.terminate()
        finally:
            saved.replace(path)
        assert snapshot() == before


def preserve(obj, previous):
    store = obj / "KordaOrm"
    shutil.copytree(store / "generations", previous / "KordaOrm/generations")
    for name in ("current.json", "retained-generations.json"):
        shutil.copy2(store / name, previous / "KordaOrm" / name)
    for name in ("App.dll", "KordaOrmCompileState.cache"):
        shutil.copy2(obj / name, previous / name)
