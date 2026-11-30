"""Verify compiler emission and execute a rewritten unrelated Native AOT SQLite consumer."""

import argparse
from pathlib import Path
import subprocess
import tempfile


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--all", action="store_true", help="Run the complete emission fixture")
    parser.parse_args()
    here = Path(__file__).resolve().parent
    with tempfile.TemporaryDirectory(prefix="korda-emission-") as directory:
        root = Path(directory)
        sources = root / "sources"
        sources.mkdir()
        project = here / "Consumer/Consumer.csproj"
        original = here / "Consumer/Program.cs"
        before = original.read_bytes()
        subprocess.run(["dotnet", "run", "--project", here / "Host/Host.csproj", "-c", "Release",
                        "--", original, sources], check=True)
        if original.read_bytes() != before:
            raise RuntimeError("Compiler changed the original document")
        subprocess.run(["dotnet", "publish", project, "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", f"-p:EmissionFiles={sources}", "-p:IlcTreatWarningsAsErrors=true",
                        "-o", root / "publish"], check=True)
        subprocess.run([root / "publish/Consumer"], check=True)


if __name__ == "__main__":
    main()
