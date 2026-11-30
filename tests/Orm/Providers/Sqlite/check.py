"""Run SQLite adapter checks on a private database and the package's native engine."""
import argparse
from pathlib import Path
from shutil import copy2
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
        subprocess.run([Path(output) / "Korda.Orm.Sqlite.Tests", mode], check=True)
        # The second process has only the consumer executable, without its provider's native asset.
        with tempfile.TemporaryDirectory() as isolated:
            binary = Path(isolated) / "Korda.Orm.Sqlite.Tests"
            copy2(Path(output) / "Korda.Orm.Sqlite.Tests", binary)
            result = subprocess.run([binary, "engine"], cwd=isolated, capture_output=True, text=True)
            if result.returncode == 0 or "e_sqlite3" not in result.stderr or "DllNotFoundException" not in result.stderr:
                raise SystemExit("Missing SQLite native asset did not produce the expected loader failure.")
