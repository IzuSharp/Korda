"""Compile the public contract, reject invalid operands, and execute Linux Native AOT semantics."""

import os
from pathlib import Path
import platform
import re
import subprocess
import tempfile


HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
CONSUMER = HERE / "Consumer" / "ExpressionConsumer.csproj"
PROJECT = HERE / "Korda.Orm.Expressions.Tests.csproj"


def main():
    if platform.system() != "Linux" or platform.machine() != "x86_64":
        raise SystemExit("Expression verification requires Linux x64")
    env = dict(os.environ, DOTNET_CLI_UI_LANGUAGE="en")
    build = ["dotnet", "build", str(CONSUMER), "-c", "Release", "--nologo"]
    subprocess.run(build, cwd=ROOT, env=env, check=True)
    for path in sorted((HERE / "CompileCases").glob("*.cs")):
        result = subprocess.run([*build, "--no-restore", "--no-dependencies", "-p:NegativeCase=" + path.stem],
                                cwd=ROOT, env=env, text=True, stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        expected = {"MixedArithmetic": "CS1929", "RowDegree": "CS1929", "WrongCarrier": "CS1503", "WrongReplay": "CS0411"}
        errors = set(re.findall(r"^(.+?\.cs)\((\d+),\d+\): error (CS\d+)", result.stdout, re.MULTILINE))
        line = next(i for i, text in enumerate(path.read_text().splitlines(), 1) if "_ =" in text)
        if not result.returncode or errors != {(str(path), str(line), expected[path.stem])}:
            raise RuntimeError(f"Incorrect compile diagnostic for {path.name}\n{result.stdout}")
    with tempfile.TemporaryDirectory(prefix="orm-expressions-") as publish:
        subprocess.run(["dotnet", "publish", PROJECT, "-c", "Release", "-r", "linux-x64", "-p:PublishAot=true",
                        "-o", publish], cwd=ROOT, env=env, check=True)
        subprocess.run([Path(publish) / PROJECT.stem], check=True)


if __name__ == "__main__":
    main()
