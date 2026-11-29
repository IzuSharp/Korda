"""Compile the independent public consumer and require each intended C# diagnostic."""

import os
from pathlib import Path
import re
import subprocess
import tempfile


HERE = Path(__file__).resolve().parent
REPO = HERE.parents[3]
PROJECT = HERE / "Consumer/PublicConsumer.csproj"


def expected_errors() -> set[tuple[Path, int, str]]:
    expected = set()
    for fixture in sorted((PROJECT.parent / "Negative").glob("*.cs")):
        markers = [(line, code) for line, text in enumerate(fixture.read_text().splitlines(), 1)
                   for code in re.findall(r"// (CS[0-9]{4})$", text)]
        if len(markers) != 1:
            raise ValueError(f"Expected one diagnostic annotation in {fixture}")
        line, code = markers[0]
        expected.add((fixture, line, code))
    return expected


def main() -> None:
    root = REPO / "artifacts/orm/contracts/surface"
    root.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=root) as work:
        scratch = Path(work)
        build = ["dotnet", "build", str(PROJECT), "-c", "Release", "--nologo", "-v:q",
                 "--artifacts-path", str(scratch / "artifacts")]
        env = dict(os.environ, DOTNET_CLI_UI_LANGUAGE="en")
        subprocess.run(build, check=True, cwd=REPO, env=env)
        expected = expected_errors()
        if not expected:
            raise RuntimeError("No negative compiler fixtures found")
        for fixture, line, code in sorted(expected):
            failure = subprocess.run([*build, "--no-restore", "--no-dependencies", "-p:NegativeCase=" + fixture.stem],
                                     cwd=REPO, env=env, capture_output=True, text=True)
            errors = failure.stdout + failure.stderr
            actual = set()
            for text in errors.splitlines():
                if ": error " not in text:
                    continue
                match = re.match(r"(.+\.cs)\((\d+),\d+\): error (CS\d{4}):", text)
                if not match:
                    raise RuntimeError(errors)
                path, lineno, actual_code = match.groups()
                actual.add((Path(path).resolve(), int(lineno), actual_code))
            if failure.returncode == 0 or actual != {(fixture, line, code)}:
                raise RuntimeError(f"Wrong diagnostic for {fixture.stem}.\n{errors}")
        print(f"Public surface compiled. Verified {len(expected)} independent negative diagnostics.")


if __name__ == "__main__":
    main()
