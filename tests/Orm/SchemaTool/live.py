"""Acquire one catalog fixture twice and run its generated Native AOT application with no endpoint."""
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import uuid

family = sys.argv[1]
profile, key = {
    "postgresql": ("postgres-18", "KORDA_TEST_POSTGRES"),
    "mysql": ("mysql-8.4", "KORDA_TEST_MYSQL"),
    "mariadb": ("mariadb-11.8", "KORDA_TEST_MARIADB"),
    "sqlite": ("sqlite-3.45", "KORDA_TEST_SQLITE"),
}[family]
here = Path(__file__).resolve().parent
root = here.parents[2]
tool = ["dotnet", str(root / "src/Orm/SchemaTool/bin/Release/net11.0/Korda.Orm.SchemaTool.dll")]
fixture = ["dotnet", str(here / "LiveFixture/bin/Release/net11.0/LiveFixture.dll")]
table = "korda_" + uuid.uuid4().hex


def run(args, env):
    subprocess.run(args, cwd=root, check=True, env=env)


with tempfile.TemporaryDirectory() as tmp:
    base = Path(tmp)
    env = os.environ.copy()
    if family == "sqlite":
        env[key] = "Data Source=" + str(base / "schema.db")
    if not env.get(key):
        raise SystemExit("Missing dedicated test endpoint " + key)
    run([*fixture, "create", family, key, table], env)
    try:
        target = base / "snapshot.json"
        args = [*tool, "acquire", "--provider", family, "--profile", profile, "--connection-env", key,
                "--output", target, "--namespace", "LiveSchema", "--mappings", "false"]
        # A literal '*' selects only non-null segments. PostgreSQL and SQLite preserve their own null-catalog policy.
        filters = [[catalog, schema, table] for catalog in (None, "*") for schema in (None, "*")]
        for pattern in filters:
            args.extend(["--include", json.dumps(pattern)])
        mysql_family = family in ("mysql", "mariadb")
        if mysql_family:
            # Preserve physical labels while requiring the caller to select a static codec.
            strict = subprocess.run(args, cwd=root, env=env, capture_output=True, text=True)
            assert strict.returncode == 2 and "ORMSCHEMA007" in strict.stderr and not target.exists(), strict.stderr
            record = subprocess.run([*args, "--unresolved", "record"], cwd=root, env=env,
                                    capture_output=True, text=True, check=True)
            assert "ORMSCHEMA007" in record.stderr, record.stderr
            invalid = subprocess.run([*tool, "generate", "--input", target, "--output", base / "unbound"],
                                     cwd=root, env=env, capture_output=True, text=True)
            assert invalid.returncode == 2 and "ORMGEN007" in invalid.stderr and not (base / "unbound").exists()
            unbound = json.loads(target.read_bytes())
            by_name = {c["name"]: c for c in unbound["relations"][0]["columns"]}
            types = {t["id"]: t for t in unbound["types"]}
            assert by_name["choice"]["typeId"] != by_name["flags"]["typeId"]
            overrides = []
            for name in ("choice", "flags"):
                physical = types[by_name[name]["typeId"]]
                assert physical["kind"] == "enum" and physical["enumLabels"] == ["b", "a"]
                overrides.append({"target": by_name[name]["id"], "clrName": None, "typeBinding": {
                    "clrTypeName": "System.String", "sqlTypeMember": "Korda.Orm.SqlTypes.Text",
                    "codecId": "fixture." + name}})
            overrides_path = base / "overrides.json"
            overrides_path.write_text(json.dumps({"formatVersion": 1, "overrides": overrides}))
            args.extend(["--overrides", overrides_path])
        run(args, env)
        expected = target.read_bytes()
        run(args, env)
        assert target.read_bytes() == expected
        if family == "sqlite":
            lifecycle = here / "LifecycleFixture"
            run(["dotnet", "build", lifecycle, "-c", "Release", "-p:RestoreLockedMode=true"], env)
            probe = subprocess.run(["dotnet", lifecycle / "bin/Release/net11.0/Korda.Orm.SchemaTool.LifecycleTests.dll",
                                    "--sqlite-drift", key, target], cwd=root, env=env, capture_output=True, text=True)
            assert probe.returncode == 3 and "ORMSCHEMA008" in probe.stderr, (probe.returncode, probe.stderr)
            assert target.read_bytes() == expected
        data = json.loads(expected)
        relation, = data["relations"]
        assert data["profile"]["id"] == profile and relation["name"]["name"] == table
        expected_columns = ["id", "amount", "parent_id", "doubled"] + (["choice", "flags"] if mysql_family else [])
        assert [c["name"] for c in relation["columns"]] == expected_columns
        columns = {c["name"]: c for c in relation["columns"]}
        assert not any(columns[name]["nullable"] for name in ("id", "amount", "parent_id"))
        assert columns["amount"]["generation"]["kind"] == "default"
        assert columns["doubled"]["generation"]["kind"] == "computedStored"
        foreign, = relation["foreignKeys"]
        assert foreign["externalTarget"] and foreign["targetRelationName"]["name"] == table + "_parent"
        assert foreign["sourceColumns"] == [columns["parent_id"]["id"]]
        assert [c["name"] for c in foreign["targetColumns"]] == ["id"]
        assert any(k["kind"] == "primary" and k["columns"] == [relation["columns"][0]["id"]] for k in relation["keys"])
    finally:
        run([*fixture, "drop", family, key, table], env)
    env.pop(key)
    run([*tool, "validate", "--input", target], env)
    generated = base / "src"
    run([*tool, "generate", "--input", target, "--output", generated], env)
    fields = f"LiveSchema.Tables.{table}"
    checks = ["System.Runtime.CompilerServices.RuntimeFeature.IsDynamicCodeSupported",
              f"LiveSchema.TableRefs.{table}.Metadata.Columns.Length != {len(relation['columns'])}",
              f"{fields}.Table == null"]
    if mysql_family:
        checks.extend(f'{fields}.{name}.Type.Descriptor.Id.Value != "text"' for name in ("choice", "flags"))
    (generated / "Smoke.cs").write_text("if (" + " || ".join(checks) + ") throw new System.Exception();\n")
    output = base / "native"
    run(["dotnet", "publish", here / "GeneratedConsumer", "-c", "Release", "-r", "linux-x64",
         "-p:PublishAot=true", "-p:IlcTreatWarningsAsErrors=true", "-p:GeneratedSourceDir=" + str(generated),
         "-o", output], env)
    run([output / "GeneratedConsumer"], env)
