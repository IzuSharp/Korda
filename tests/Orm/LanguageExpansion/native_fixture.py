"""Share a Native AOT publish between the serial actions of a single ORM package run."""
from contextlib import contextmanager
import os
from pathlib import Path
import subprocess
import tempfile


@contextmanager
def published(project):
    project = Path(project).resolve()
    shared = os.environ.get("KORDA_ORM_TEST_RUN_DIRECTORY")
    with tempfile.TemporaryDirectory(prefix="orm-native-") as private:
        work = Path(shared or private) / project.parent.name
        work.mkdir(exist_ok=True)
        out = work / "publish"
        binary = out / "Korda.Orm.LanguageExpansion.Tests"
        ready = work / "published"
        if not ready.exists():
            subprocess.run(["dotnet", "publish", project, "-c", "Release", "-r", "linux-x64",
                            "-p:PublishAot=true", "--artifacts-path", work / "artifacts", "-o", out], check=True)
            ready.touch()
        yield work, binary
