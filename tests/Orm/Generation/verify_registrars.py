"""Run compiler diagnostics and verify final-consumer registrar calls survive Native AOT."""

from pathlib import Path
import re
import subprocess
import tempfile

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
PROJECT = HERE / "Registrars/Consumer/Consumer.csproj"


def run(*args, **kwargs):
    return subprocess.run(args, cwd=ROOT, **kwargs)


def main():
    # A future Raw partial must not become a compile-time dependency of normal mapping.
    with tempfile.TemporaryDirectory(prefix="orm-normal-generator-") as artifacts:
        run("dotnet", "run", "--project", HERE / "Discovery/Discovery.csproj", "-c", "Release",
            "--artifacts-path", artifacts, f"-p:CustomAfterMicrosoftCommonTargets={HERE / 'Discovery/NormalSources.targets'}",
            check=True)
    build = ["dotnet", "build", PROJECT, "-c", "Release"]
    run(*build, check=True)
    generated, = PROJECT.parent.glob("obj/Release/net11.0/generated/**/KordaOrm.Registration.g.cs")
    calls = re.findall(r"global::([A-Za-z0-9_.]+)\.EnsureRegistered\(\);", generated.read_text())
    if sorted(calls) != ["TestProducer.RawRegistrar", "TestProducer.RowRegistrar"]:
        raise AssertionError(f"Unexpected final-consumer registrations: {calls}")
    for case in ("CONFLICT", "INVALID_SIGNATURE", "OPEN_ROW", "VOID_ROW", "REF_LIKE_ROW", "INVALID_HASH"):
        result = run(*build, "--no-restore", f"-p:RegistrarCase={case}", text=True,
                     stdout=subprocess.PIPE, stderr=subprocess.STDOUT)
        diagnostics = re.findall(r": error (\w+):", result.stdout)
        if result.returncode == 0 or set(diagnostics) != {"ORMGEN011"}:
            raise AssertionError(f"Unexpected compiler outcome for {case}:\n{result.stdout}")
    with tempfile.TemporaryDirectory(prefix="orm-registration-") as output:
        run("dotnet", "publish", PROJECT, "-c", "Release", "-r", "linux-x64", "-p:PublishAot=true",
            "-o", output, check=True)
        run(Path(output) / "Consumer", check=True)


if __name__ == "__main__":
    main()
