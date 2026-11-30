"""Run SQLite adapter checks on a private database and the package's native engine."""
import argparse
from pathlib import Path
import subprocess
import tempfile

here = Path(__file__).resolve().parent
project = here / "NativeConsumer.csproj"
parser = argparse.ArgumentParser()
parser.add_argument("--mode", choices=("managed", "native"), required=True)
mode = parser.parse_args().mode
if mode == "managed":
    subprocess.run(["dotnet", "run", "--project", project, "-c", "Release", "--", mode], check=True)
else:
    with tempfile.TemporaryDirectory() as output:
        subprocess.run(["dotnet", "publish", project, "-c", "Release", "-r", "linux-x64",
                        "-p:PublishAot=true", "-p:IlcTreatWarningsAsErrors=true", "-o", output], check=True)
        subprocess.run([Path(output) / project.stem, mode], check=True)
