"""Compile Raw contracts and assert the compiler's diagnostic for each rejected shape."""
import subprocess
import sys

if sys.argv[1] == "contracts":
    project = "Contracts/Contracts.csproj"
    negatives = [("INVALID_BAG", "CS0411")]
else:
    project = "Generator/Library/Library.csproj"
    negatives = [("ERASED", "ORMGEN012"), ("NESTED", "ORMGEN012")]
build = ["dotnet", "build", project, "-c", "Release", "-p:RestoreLockedMode=true"]
subprocess.run(build, check=True)
for symbol, diagnostic in negatives:
    result = subprocess.run([*build, "--no-restore", "-p:BuildProjectReferences=false", "-p:DefineConstants=" + symbol], capture_output=True, text=True)
    if result.returncode == 0 or "error " + diagnostic + ":" not in result.stdout:
        raise SystemExit(result.stdout + result.stderr + "Expected " + diagnostic)

if sys.argv[1] == "generator":
    # Both libraries emit a binder for the same public argument type. The consumer roots it across both references.
    subprocess.run(["dotnet", "build", "Generator/External/Consumer", "-c", "Release", "-p:RestoreLockedMode=true"], check=True)
