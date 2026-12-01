"""Cancel a real MSBuild submission while its task validates the previous generation pointer."""
import errno
import json
import os
import signal
import subprocess
import time


def verify(project, prepare, msbuild):
    source = project / "B.cs"
    original = source.read_bytes()
    source.write_text("// new generation for cancellation")
    invocation = prepare()
    store = project / "obj/KordaOrm"
    request = json.loads((store / "requests" / invocation / "request.json").read_bytes())
    pointer = store / "current.json"
    saved = project / "previous-pointer.json"
    old = pointer.read_bytes()
    inventory = store / "retained-generations.json"
    protected = [source, project / "A.cs", pointer, inventory, project / "final.txt"]
    for entry in json.loads(inventory.read_bytes())["generations"]:
        protected.extend(project / "obj" / name for name in [entry["manifestPath"], *entry["files"]])
    snapshot = {p: (p.read_bytes(), p.stat().st_mtime_ns) for p in protected}
    pointer.rename(saved)
    os.mkfifo(pointer)
    try:
        with (project / "cancel.log").open("wb") as output, subprocess.Popen(["sleep", "120"]) as neighbour:
            process = subprocess.Popen(["dotnet", "msbuild", "Test.proj", "-nr:false", "-m:1", "-v:diag", "-t:Apply",
                    f"-p:Id={invocation}", "-p:Role=original", "-p:Fingerprint=" + request["output"]["inputHash"]],
                cwd=project, stdout=output, stderr=subprocess.STDOUT, start_new_session=True)
            try:
                deadline = time.monotonic() + 15
                while process.poll() is None and time.monotonic() < deadline:
                    try:
                        descriptor = os.open(pointer, os.O_WRONLY | os.O_NONBLOCK)
                        break
                    except OSError as error:
                        if error.errno != errno.ENXIO:
                            raise
                        time.sleep(.02)
                else:
                    raise AssertionError("MSBuild did not reach its current-generation commit.")
                with os.fdopen(descriptor, "wb", buffering=0) as gate:
                    pointer.unlink()
                    saved.rename(pointer)
                    process.send_signal(signal.SIGINT)
                    # Acknowledge the task's actual cancellation before releasing its input.
                    deadline = time.monotonic() + 12
                    while process.poll() is None and time.monotonic() < deadline:
                        if b"Cancelling compiler output application." in (project / "cancel.log").read_bytes():
                            break
                        time.sleep(.02)
                    else:
                        raise AssertionError("MSBuild did not cancel the active application task.")
                    gate.write(old)
                assert process.wait(timeout=30) != 0
                assert neighbour.poll() is None
                assert b"ORMPC019" in (project / "cancel.log").read_bytes()
                assert snapshot == {p: (p.read_bytes(), p.stat().st_mtime_ns) for p in snapshot}
            finally:
                if process.poll() is None:
                    process.kill()
                process.wait(timeout=10)
                neighbour.terminate()
        msbuild("Apply", prepare())
        assert json.loads(pointer.read_bytes())["inputHash"] == request["output"]["inputHash"]
        print("MSBuild cancellation retained its previous pointer and the same input succeeded on retry.")
    finally:
        if saved.exists():
            saved.replace(pointer)
        source.write_bytes(original)
