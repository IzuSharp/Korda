"""Share a Native AOT publish between the serial actions of a single ORM package run."""
from contextlib import contextmanager, nullcontext
import os
from pathlib import Path
import subprocess
import tempfile


@contextmanager
def published(project, binary_name="Korda.Orm.LanguageExpansion.Tests", *, properties=()):
    project = Path(project).resolve()
    shared = os.environ.get("KORDA_ORM_TEST_RUN_DIRECTORY")
    with (nullcontext(shared) if shared else tempfile.TemporaryDirectory(prefix="orm-native-")) as root:
        work = Path(root) / project.parent.name
        work.mkdir(exist_ok=True)
        out = work / "publish"
        binary = out / binary_name
        ready = work / "published"
        if not ready.exists():
            subprocess.run(["dotnet", "publish", project, "-c", "Release", "-r", "linux-x64",
                            "-p:PublishAot=true", "-p:RestoreLockedMode=true", *properties, "--artifacts-path", work / "artifacts", "-o", out], check=True)
            ready.touch()
        yield work, binary
