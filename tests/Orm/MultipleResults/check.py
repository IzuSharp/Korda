"""Execute the ordered result protocol consumer on Linux x64."""
import argparse
from pathlib import Path
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
PROJECT = HERE / "Korda.Orm.MultipleResults.Tests.csproj"


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--mode", required=True, choices=["managed", "native"])
    mode = parser.parse_args().mode
    if mode == "managed":
        subprocess.run(["dotnet", "run", "--project", PROJECT, "-c", "Release", "--", mode], check=True)
        return
    with tempfile.TemporaryDirectory() as output:
        subprocess.run(["dotnet", "publish", PROJECT, "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", "-p:IlcTreatWarningsAsErrors=true", "-o", output], check=True)
        subprocess.run([Path(output) / PROJECT.stem, mode], check=True)


if __name__ == "__main__":
    main()
