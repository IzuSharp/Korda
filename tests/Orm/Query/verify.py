"""Check public typing, then execute the immutable query assertions in a native consumer."""
import os
from pathlib import Path
import platform
import re
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]


def main():
    if platform.system() != "Linux" or platform.machine() != "x86_64":
        raise SystemExit("Query verification requires Linux x64.")
    artifacts = ROOT / "artifacts/orm/query"
    artifacts.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=artifacts) as work:
        env = dict(os.environ, DOTNET_CLI_UI_LANGUAGE="en")
        public = HERE / "PublicConsumer"
        build = ["dotnet", "build", str(public / "PublicConsumer.csproj"), "-c", "Release",
                 "--nologo", "--artifacts-path", str(Path(work) / "compile")]
        subprocess.run(build, cwd=ROOT, env=env, check=True)
        errors = subprocess.run([*build, "--no-restore", "--no-dependencies", "-p:CompileNegative=true"],
                                cwd=ROOT, env=env, text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        expected = {(public / "Negative.cs", line, marker.group(1))
                    for line, source in enumerate((public / "Negative.cs").read_text().splitlines(), 1)
                    if (marker := re.search(r"// (CS\d{4})$", source))}
        actual = set()
        for line in errors.stdout.splitlines():
            if ": error " in line:
                match = re.match(r"(.+\.cs)\((\d+),\d+\): error (CS\d{4}):", line)
                if match is None:
                    raise RuntimeError(errors.stdout)
                path, number, code = match.groups()
                actual.add((Path(path).resolve(), int(number), code))
        if not expected or errors.returncode == 0 or actual != expected:
            raise RuntimeError(f"Unexpected public query diagnostics\n{errors.stdout}")
        publish = Path(work) / "publish"
        subprocess.run(["dotnet", "publish", str(HERE / "Korda.Orm.Query.Tests.csproj"), "-c", "Release",
                        "-r", "linux-x64", "-p:PublishAot=true", "-o", str(publish)], cwd=ROOT, env=env, check=True)
        subprocess.run([str(publish / "Korda.Orm.Query.Tests")], cwd=ROOT, check=True)


if __name__ == "__main__":
    main()
