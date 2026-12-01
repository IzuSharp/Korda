"""Apply real MSBuild items and exercise generation retention and exclusive Clean."""
import hashlib
import json
from pathlib import Path
import subprocess
import tempfile
import uuid

import apply_cancellation

HERE = Path(__file__).resolve().parent
BUILD = HERE.parents[4] / "src/Orm/Precompile.Build"


def run(*args, cwd=None, error=None):
    result = subprocess.run(args, cwd=cwd, capture_output=True, text=True)
    if error is None:
        assert result.returncode == 0, result.stdout + result.stderr
    else:
        assert result.returncode and error in result.stdout + result.stderr, result.stdout + result.stderr


def verify():
    run("dotnet", "build", BUILD, "-c", "Release", "-m:1", "-p:RestoreLockedMode=true")
    run("dotnet", "build", HERE / "Outputs.csproj", "-c", "Release", "-m:1", "-p:RestoreLockedMode=true")
    dll = BUILD / "bin/Release/net11.0/Korda.Orm.Precompile.Build.dll"
    fixture = HERE / "bin/Release/net11.0/Outputs.dll"
    with tempfile.TemporaryDirectory(prefix="korda outputs ") as tmp:
        project = Path(tmp)
        obj = project / "obj"
        private = obj / "KordaOrm"
        inventory = private / "retained-generations.json"
        current = private / "current.json"
        (project / "A.cs").write_text("// first")
        (project / "B.cs").write_text("// second")
        (project / "Test.proj").write_text(f"""<Project>
<PropertyGroup><_KordaOrmBuildTask>{dll}</_KordaOrmBuildTask><IntermediateOutputPath>obj</IntermediateOutputPath>
<_KordaOrmInvocationId>$(Id)</_KordaOrmInvocationId></PropertyGroup>
<Import Project="{BUILD}/buildTransitive/Korda.Orm.Precompile.targets" />
<Import Project="{BUILD}/buildTransitive/Korda.Orm.Precompile.Outputs.targets" />
<ItemGroup><Compile Include="A.cs" Link="linked/A.cs" Role="$(Role)" /><Compile Include="B.cs" /></ItemGroup>
<Target Name="Apply" DependsOnTargets="KordaOrmAcquireBuildLease">
<ApplyCompileOutputs ProjectFile="$(MSBuildProjectFullPath)" IntermediateRoot="obj" InvocationId="$(Id)"
 RequestPath="{private}/requests/$(Id)/request.json" ExpectedInputHash="$(Fingerprint)" Sources="@(Compile)">
<Output TaskParameter="FinalCompile" ItemName="Final" /></ApplyCompileOutputs>
<WriteLinesToFile File="final.txt" Lines="@(Final->'%(Filename)|%(Role)|%(Link)')" Overwrite="true" />
</Target>
<Target Name="Track" DependsOnTargets="KordaOrmTrackRetainedOutputs">
<WriteLinesToFile File="track.txt" Lines="@(FileWrites)" Overwrite="true" />
</Target>
</Project>""")

        def msbuild(target, invocation=None, role="original", error=None, hash_override=None):
            fingerprint = None
            if invocation:
                data = (private / "requests" / invocation / "request.json").read_bytes()
                fingerprint = json.loads(data)["output"]["inputHash"]
            run("dotnet", "msbuild", "Test.proj", "-nr:false", "-m:1", f"-t:{target}",
                f"-p:Id={invocation or uuid.uuid4().hex}", f"-p:Role={role}",
                f"-p:Fingerprint={hash_override or fingerprint or 'unused'}", cwd=project, error=error)

        def prepare():
            invocation = uuid.uuid4().hex
            run("dotnet", fixture, project, invocation)
            return invocation

        msbuild("KordaOrmCleanGenerations")
        first = prepare()
        msbuild("Apply", first)
        assert (project / "final.txt").read_text().splitlines() == ["Replaced|original|linked/A.cs", "B||", "Plan||", "Schema||"]
        time = current.stat().st_mtime_ns
        msbuild("Apply", prepare())
        assert current.stat().st_mtime_ns == time
        msbuild("Apply", prepare(), role="drift", error="ORMPC018")
        msbuild("Apply", prepare(), hash_override="0" * 64, error="ORMPC018")
        # Two independent generated items must never take ownership of the same
        # name, including names that differ only on case-sensitive file systems.
        source = project / "B.cs"
        saved = source.read_bytes()
        kept = json.loads(inventory.read_bytes())["generations"][0]
        protected = [inventory, current, project / "final.txt", obj / kept["manifestPath"], *(obj / f for f in kept["files"])]
        before = {p: (p.read_bytes(), p.stat().st_mtime_ns) for p in protected}
        for name in ("Plan.cs", "plan.cs"):
            source.write_text("// normal source edit: " + name)
            invocation = prepare()
            receipt = private / "requests" / invocation / "result.json"
            result = json.loads(receipt.read_bytes())
            plan, = (f for f in result["generatedFiles"] if f["kind"] == "Plan")
            owned = Path(plan["ownedRelativePath"])
            second = owned.with_name(name)
            if second != owned:
                (obj / second).write_bytes((obj / owned).read_bytes())
            result["generatedFiles"].append(dict(plan, ownedRelativePath=str(second)))
            manifest = obj / owned.parent / "manifest.json"
            for record in (receipt, manifest):
                record.write_text(json.dumps(result))
            msbuild("Apply", invocation, error="ORMPC018")
            assert source.read_text() == "// normal source edit: " + name
            assert {p: (p.read_bytes(), p.stat().st_mtime_ns) for p in protected} == before
        # Exercise path validation against inert fixture files. Each generation is
        # independent of the currently applied Compile items and all sources.
        neighbor = project / "outside-generated-root.cs"
        neighbor.write_text("// test fixture")
        for shape in ("parent segment", "absolute file", "linked file"):
            source.write_text("// source edited before " + shape)
            invocation = prepare()
            receipt = private / "requests" / invocation / "result.json"
            result = json.loads(receipt.read_bytes())
            plan, = (f for f in result["generatedFiles"] if f["kind"] == "Plan")
            owned = Path(plan["ownedRelativePath"])
            candidate = obj / owned
            if shape == "parent segment":
                # This spelling denotes the same file and still violates the canonical path contract.
                plan["ownedRelativePath"] = str(owned.parent / ".." / owned.parent.name / owned.name)
            elif shape == "absolute file":
                plan["ownedRelativePath"] = str(neighbor)
            else:
                candidate.unlink()
                candidate.symlink_to(neighbor)
            if shape != "parent segment":
                plan["sha256"] = hashlib.sha256(neighbor.read_bytes()).hexdigest()
            for record in (receipt, candidate.parent / "manifest.json"):
                record.write_text(json.dumps(result))
            untouched = [neighbor, source, project / "A.cs", *protected]
            snapshot = {path: (path.read_bytes(), path.stat().st_mtime_ns) for path in untouched}
            msbuild("Apply", invocation, error="ORMPC018")
            assert {path: (path.read_bytes(), path.stat().st_mtime_ns) for path in untouched} == snapshot, shape
            if shape == "linked file":
                assert candidate.is_symlink() and candidate.resolve() == neighbor
        source.write_bytes(saved)
        swapped = prepare()
        receipt = private / "requests" / swapped / "result.json"
        changes = json.loads(receipt.read_bytes())
        changes["replacements"] = []
        receipt.write_text(json.dumps(changes))
        msbuild("Apply", swapped, error="ORMPC018")
        stale = prepare()
        (project / "A.cs").write_text("// changed")
        msbuild("Apply", stale, error="ORMPC018")
        assert current.stat().st_mtime_ns == time
        msbuild("Apply", prepare())
        retained = json.loads(inventory.read_bytes())["generations"]
        assert len(retained) == 2
        msbuild("Track")
        tracked = set((project / "track.txt").read_text().splitlines())
        for generation in retained:
            manifest = obj / generation["manifestPath"]
            assert hashlib.sha256(manifest.read_bytes()).hexdigest() == generation["manifestSha256"]
            assert {str(obj / p) for p in generation["files"]} | {str(manifest)} <= tracked
        assert str(obj / "KordaOrm.Build.lock") not in tracked
        journal = current.read_bytes()
        original = obj / retained[0]["files"][0]
        contents = original.read_bytes()
        original.write_text("// corrupt")
        msbuild("Track", error="ORMPC018")
        assert current.read_bytes() == journal
        original.unlink()
        original.symlink_to(project / "A.cs")
        msbuild("KordaOrmCleanGenerations", error="ORMPC018")
        assert (project / "A.cs").read_text() == "// changed"
        original.unlink()
        original.write_bytes(contents)
        unknown = original.parent / "neighbour.cs"
        unknown.write_text("// unrelated")
        msbuild("KordaOrmCleanGenerations", error="ORMPC018")
        assert unknown.is_file() and inventory.is_file()
        unknown.unlink()
        apply_cancellation.verify(project, prepare, msbuild)
        msbuild("KordaOrmCleanGenerations")
        msbuild("KordaOrmCleanGenerations")
        assert not inventory.exists() and not current.exists() and (obj / "KordaOrm.Build.lock").is_file()
        assert all(not (obj / g["manifestPath"]).parent.exists() for g in retained)
        assert (project / "B.cs").is_file()
    print("Compile metadata, stale inputs, cache reuse, checked retention and exclusive Clean passed.")


if __name__ == "__main__":
    verify()
