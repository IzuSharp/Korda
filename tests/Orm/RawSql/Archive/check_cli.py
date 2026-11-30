"""Exercise one Raw command-line entry without package restore, a database or a campaign."""
import argparse
import os
from pathlib import Path
import shlex
import subprocess
import tempfile
import xml.etree.ElementTree as ET

RAW = Path(__file__).resolve().parents[1]
FAMILIES = {"sqlite": None, "postgresql": "KORDA_TEST_POSTGRES", "mysql": "KORDA_TEST_MYSQL", "mariadb": "KORDA_TEST_MARIADB"}


def run(args, env, *, succeeds):
    result = subprocess.run(["bash", str(RAW / "check.sh"), *args], capture_output=True, text=True, env=env, timeout=15)
    if (result.returncode == 0) != succeeds:
        raise ValueError(f"Unexpected exit {result.returncode} for {args}: {result.stderr}")
    return result.stdout if succeeds else result.stderr


def verify_archive(provider, lines, scratch):
    from check import PACKAGE, prepare

    commands = [shlex.split(line) for line in lines if not line.startswith("Source:")]
    publishes = [cmd for cmd in commands if cmd[:2] == ["dotnet", "publish"]]
    executables = [cmd for cmd in commands if cmd[0].endswith("/RawArchive")]
    if len(publishes) != 2 or executables != [["../publish-default/RawArchive"], ["../publish-off/RawArchive"]]:
        raise ValueError("Expected a real publication and executable in each precompile mode")
    for index, cmd in enumerate(publishes):
        if "linux-x64" not in cmd or "-p:PublishAot=true" not in cmd or ("-p:KordaOrmPrecompileMode=Off" in cmd) != bool(index):
            raise ValueError("Archive consumer mode or native runtime selection changed")
    directory = scratch / provider
    directory.mkdir()
    app = prepare(directory, provider, "1.0.0-example")
    for source in (RAW / "Native/MySqlFamily").glob("*.cs"):
        staged = app / source.name
        if provider in ("mysql", "mariadb"):
            if not staged.is_file() or staged.read_bytes() != source.read_bytes():
                raise ValueError(f"Missing or incorrect shared {provider} source {source.name}")
        elif staged.exists():
            raise ValueError(f"Unexpected MySQL family source in the {provider} consumer: {source.name}")
    projects = list(directory.rglob("*.csproj"))
    if len(projects) != (2 if provider == "sqlite" else 1):
        raise ValueError("Missing package consumer or its SQLite cross-assembly fixture")
    for project in projects:
        refs = ET.parse(project).findall(".//PackageReference")
        if len(refs) != 1 or refs[0].attrib != {"Include": PACKAGE, "Version": "[1.0.0-example]"}:
            raise ValueError("The consumer must have one exact Korda.Orm reference")


def verify_performance(provider, lines):
    command, = (shlex.split(line) for line in lines)
    if command[:2] != ["python3", "benchmarks/Orm/run.py"]:
        raise ValueError("Expected the ORM-PERFORMANCE campaign runner")
    options = dict(zip(command[2::2], command[3::2], strict=True))
    expected = "postgres" if provider == "postgresql" else provider
    if (options["--profile"], options["--paths"], options["--mode"], options["--native"]) != (expected, "P7,P10", "campaign", "true"):
        raise ValueError("Expected matched native P7/P10 campaign paths")
    cases = set(options["--workloads"].split(","))
    if cases != {"W00", "W01", "W02", "W10", "W100", "W-RAW0", "W-RAW2", "W-RAW8", "W-RAW-SHAPE"}:
        raise ValueError("Raw campaign row/argument sizes or shape controls changed")
    if options.get("--connection-env") != FAMILIES[provider]:
        raise ValueError("Wrong database family for the campaign")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("mode", choices=["packaged", "performance"])
    mode = parser.parse_args().mode
    env = {key: value for key, value in os.environ.items() if not key.startswith(("KORDA_TEST_", "NW_"))}
    with tempfile.TemporaryDirectory(prefix="korda-raw-cli-") as tmp:
        scratch = Path(tmp)
        env["KORDA_ORM_PERF_OUTPUT"] = str(scratch / "unused")
        for provider in FAMILIES:
            args = ["--mode", mode, "--provider", provider]
            first = run(["--list", *args], env, succeeds=True)
            if run([*args, "--list"], env, succeeds=True) != first:
                raise ValueError("Prefix and suffix --list select different commands")
            if mode == "packaged":
                verify_archive(provider, first.splitlines(), scratch)
            else:
                verify_performance(provider, first.splitlines())
        run(["--list", "--mode", mode, "--provider", "unknown"], env, succeeds=False)
        error = run(["--mode", mode, "--provider", "mysql"], env, succeeds=False)
        expected = ("NW_FEED",) if mode == "packaged" else ("ORM-PERFORMANCE", "KORDA_TEST_MYSQL")
        if not any(reason in error for reason in expected) or (scratch / "unused").exists():
            raise ValueError("Missing staging inputs or the network endpoint must fail before execution")


if __name__ == "__main__":
    main()
