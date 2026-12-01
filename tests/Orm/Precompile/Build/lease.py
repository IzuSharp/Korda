"""Exercise build-lifetime exclusion in independent, real dotnet MSBuild nodes."""
from pathlib import Path
import ctypes
import json
import os
import shutil
import struct
import subprocess
import sys
import tempfile
import time
import uuid
from xml.etree import ElementTree as XML

ROOT = Path(__file__).resolve().parents[4]
BUILD = ROOT / "src/Orm/Precompile.Build"
TASK = "Korda.Orm.Precompile.Build.dll"


def observe_lock(lock, submit):
    # inotify reports the kernel lifetime of each open file description. Reopening
    # between build stages produces another OPEN/CLOSE pair even on the same inode.
    libc = ctypes.CDLL(None, use_errno=True)
    opened, closed = 0x20, 0x08  # IN_OPEN, IN_CLOSE_WRITE
    handle = libc.inotify_init1(os.O_NONBLOCK | os.O_CLOEXEC)
    if handle < 0:
        raise OSError(ctypes.get_errno(), "inotify_init1")
    try:
        if libc.inotify_add_watch(handle, os.fsencode(lock), opened | closed) < 0:
            raise OSError(ctypes.get_errno(), str(lock))
        submit()
        events = os.read(handle, 4096)
        records = list(struct.iter_unpack("iIII", events))
        assert [(mask, size) for _, mask, _, size in records] == [(opened, 0), (closed, 0)], records
    finally:
        os.close(handle)


def verify():
    subprocess.run(["dotnet", "build", str(BUILD), "-c", "Release", "-m:1",
                    "-p:RestoreLockedMode=true"], check=True)
    with tempfile.TemporaryDirectory(prefix="korda lease 空 ") as tmp:
        root = Path(tmp)
        assets = root / "tasks/net11.0"
        assets.mkdir(parents=True)
        shutil.copyfile(BUILD / "bin/Release/net11.0" / TASK, assets / TASK)
        (root / "Inputs").mkdir()
        shutil.copyfile(BUILD / "Inputs/Korda.Orm.Request.targets", root / "Inputs/Korda.Orm.Request.targets")
        shutil.copytree(BUILD / "buildTransitive", root / "buildTransitive")
        (root / "hold.py").write_text(
            "from pathlib import Path\nimport time\nPath('entered').touch()\n"
            "for _ in range(600):\n if Path('released').exists(): break\n time.sleep(.1)\n"
            "else: raise TimeoutError()\n")
        (root / "App.csproj").write_text("""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup>
<Import Project="buildTransitive/Korda.Orm.Precompile.props"/>
<Import Project="buildTransitive/Korda.Orm.Precompile.targets"/>
<Target Name="VerifyOwnership" AfterTargets="CoreCompile">
  <BuildRootLease ProjectFile="$(MSBuildProjectFullPath)" IntermediateRoot="$(IntermediateOutputPath)"
                  InvocationId="$(_KordaOrmInvocationId)" />
  <Exec Command="&quot;$(Python)&quot; hold.py" Condition="'$(Hold)' == 'true'" />
</Target>
<Import Project="stages.targets" />
<Target Name="TryOtherProject" DependsOnTargets="KordaOrmAcquireBuildLease">
  <MSBuild Projects="Other.csproj" Targets="CompetingLease"
           Properties="SharedRoot=$(_KordaOrmIntermediateRoot);SharedInvocation=$(_KordaOrmInvocationId)" />
</Target>
</Project>""")

        # Reuse the same registration at each observed SDK stage. Writing the
        # invocation alongside the phase also checks the property survives Clean.
        stages = XML.Element("Project")
        for stage in ("KordaOrmAcquireBuildLease", "CoreClean", "CoreCompile", "Publish"):
            target = XML.SubElement(stages, "Target", Name="Observe" + stage, AfterTargets=stage,
                                   Condition="'$(ObserveStages)' == 'true'")
            XML.SubElement(target, "BuildRootLease", ProjectFile="$(MSBuildProjectFullPath)",
                           IntermediateRoot="$(IntermediateOutputPath)", InvocationId="$(_KordaOrmInvocationId)")
            XML.SubElement(target, "WriteLinesToFile", File="$(MSBuildProjectDirectory)/lease-stages",
                           Lines=stage + "|$(_KordaOrmInvocationId)", Overwrite="false")
        XML.ElementTree(stages).write(root / "stages.targets", encoding="utf-8")
        (root / "Other.csproj").write_text(f"""<Project>
<UsingTask TaskName="Korda.Orm.Precompile.Build.BuildRootLease" AssemblyFile="{assets / TASK}" />
<Target Name="CompetingLease">
  <BuildRootLease ProjectFile="$(MSBuildProjectFullPath)" IntermediateRoot="$(SharedRoot)" InvocationId="$(SharedInvocation)" />
</Target></Project>""")

        def command(target, *args):
            return ["dotnet", "msbuild", "App.csproj", "-m:1", "-nr:false",
                    "-t:" + target, "-p:Python=" + sys.executable, *args]

        def run(target, *args, conflict=False):
            result = subprocess.run(command(target, *args), cwd=root, text=True,
                                    stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=60)
            if conflict:
                assert result.returncode and "ORMPC018" in result.stdout, result.stdout
            else:
                assert result.returncode == 0, result.stdout

        run("Restore")
        with subprocess.Popen(command("Build", "-p:Hold=true", "-p:KordaOrmPrecompileMode=Off"), cwd=root) as owner:
            try:
                for _ in range(600):
                    if (root / "entered").exists():
                        break
                    assert owner.poll() is None, "Build stopped before CoreCompile"
                    time.sleep(.1)
                else:
                    raise TimeoutError("Owner failed to enter CoreCompile")
                run("Clean", conflict=True)
                run("Build", "-p:KordaOrmPrecompileMode=Off", conflict=True)
                run("KordaOrmAcquireBuildLease", "-p:IntermediateOutputPath=obj/second/")
                run("KordaOrmAcquireBuildLease", "-p:DesignTimeBuild=true")
            finally:
                (root / "released").touch()
                assert owner.wait(timeout=60) == 0
        lock = root / "obj/Debug/net11.0/KordaOrm.Build.lock"
        inode = lock.stat().st_ino
        phases = root / "lease-stages"
        for target, expected in (("Rebuild", ["CoreClean", "CoreCompile"]), ("Publish", ["CoreCompile", "Publish"])):
            invocation = uuid.uuid4().hex
            observe_lock(lock, lambda: run(target, "-p:KordaOrmPrecompileMode=Off", "-p:ObserveStages=true",
                                           "-p:_KordaOrmInvocationId=" + invocation))
            assert phases.read_text().splitlines() == [phase + "|" + invocation for phase in ["KordaOrmAcquireBuildLease", *expected]]
            phases.unlink()
        second = subprocess.run(command("TryOtherProject"), cwd=root, capture_output=True, text=True, timeout=60)
        assert second.returncode and any("Other.csproj" in line and "ORMPC018" in line for line in second.stdout.splitlines()), second.stdout
        run("KordaOrmAcquireBuildLease")
        stamp = lock.with_name("KordaOrmCompileState.cache")
        state = json.loads(stamp.read_bytes())
        assert state["schemaOwnership"] == "generator" and state["inputHash"] == "none"
        assert state["mode"] == "Off" and len(state["compileHash"]) == 64
        written = stamp.stat().st_mtime_ns
        run("Build", "-p:KordaOrmPrecompileMode=Off")
        assert stamp.stat().st_mtime_ns == written
        run("Clean")
        assert not stamp.exists()
        assert lock.stat().st_ino == inode
        assert (root / "obj/second/KordaOrm.Build.lock").is_file()


if __name__ == "__main__":
    verify()
