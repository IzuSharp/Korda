"""Install the ORM fixture's contrib modules into the job-local pinned PostgreSQL installation."""
import fcntl
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
from urllib.request import urlopen

ROOT = Path(__file__).resolve().parents[4]
EXTENSIONS = ("citext", "hstore", "ltree")
REQUIRED = {f"lib/{name}.so" for name in EXTENSIONS} | {f"share/extension/{name}.control" for name in EXTENSIONS}


def digest(path):
    with path.open("rb") as source:
        return hashlib.file_digest(source, "sha256").hexdigest()


def prepare(directory):
    home = directory / "install"
    base_record = home / "korda-postgresql-build.json"
    marker = home / "korda-orm-contrib.json"
    fingerprint = [digest(base_record), digest(Path(__file__))]
    if marker.is_file():
        try:
            receipt = json.loads(marker.read_bytes())
        except ValueError:
            receipt = {}
        files = receipt.get("files", {})
        if receipt.get("inputs") == fingerprint and REQUIRED <= files.keys() and all(
                (home / name).resolve().is_relative_to(home) and (home / name).is_file()
                and digest(home / name) == expected for name, expected in files.items()):
            return
    dependency, = (row for row in json.loads((ROOT / "native/dependencies.lock.json").read_bytes())["dependencies"]
                   if row["name"] == "libpq")
    version = dependency["version"]
    if json.loads(base_record.read_bytes())["version"] != version:
        raise ValueError("PostgreSQL tool and contrib source versions differ")
    archive = directory / f"postgresql-{version}.tar.bz2"
    with tempfile.TemporaryDirectory(dir=directory) as scratch:
        work = Path(scratch)
        if not archive.is_file() or digest(archive) != dependency["archiveSha256"]:
            copy = work / archive.name
            with urlopen(dependency["url"], timeout=90) as source, copy.open("wb") as target:
                shutil.copyfileobj(source, target)
            if digest(copy) != dependency["archiveSha256"]:
                raise ValueError("Unexpected PostgreSQL source archive checksum")
            copy.replace(archive)
        paths = [f"postgresql-{version}/contrib/{name}" for name in EXTENSIONS]
        subprocess.run(["tar", "-xf", archive, "-C", work, *paths], check=True)
        stage = work / "stage"
        for path in paths:
            subprocess.run(["make", "-C", work / path, "USE_PGXS=1", f"PG_CONFIG={home / 'bin/pg_config'}",
                            f"DESTDIR={stage}", "install"], check=True)
        installed = stage / home.relative_to("/")
        files = {str(file.relative_to(installed)): digest(file) for file in installed.rglob("*") if file.is_file()}
        if REQUIRED - files.keys():
            raise ValueError(f"Missing PostgreSQL contrib files: {sorted(REQUIRED - files.keys())}")
        for name in files:
            target = home / name
            target.parent.mkdir(parents=True, exist_ok=True)
            (installed / name).replace(target)
        output = work / marker.name
        output.write_text(json.dumps({"inputs": fingerprint, "files": files}, sort_keys=True) + "\n")
        output.replace(marker)


if __name__ == "__main__":
    root = Path(sys.argv[1]).resolve()
    with (root / "build.lock").open("a") as lock:
        fcntl.flock(lock, fcntl.LOCK_EX)
        prepare(root)
