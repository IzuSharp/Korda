"""Exercise Csc file replacement across source and policy edits in an installed consumer."""
import json
from pathlib import Path
import subprocess


def verify(app, sdk, env):
    code = app / "Requête initiale.cs"
    main = app / "Program.cs"
    intermediate = app / "obj/Release/net11.0/linux-x64"
    store = intermediate / "KordaOrm"
    binary = app / "bin/Release/net11.0/linux-x64/Consumer.dll"
    main.write_text('System.Console.WriteLine(Queries.Read());\n', encoding="utf-8")
    source = '''using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;
public static class Queries
{
    public static string Read()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        var services = new SqliteServices(SqliteProfile.Create(), SqliteServices.DefaultCodecs);
        var row = Sql.Select(Sql.Value(30 + 1, SqlTypes.Int32))
            .First(OrmSession.Borrow(connection, SqliteProfile.Create(), services));
        return "café € " + row;
    }
}
'''
    def build(*args, **kwargs):
        sdk("build", "--no-restore", "-p:CodePage=1252", *args, **kwargs)

    def current():
        pointer = json.loads((store / "current.json").read_bytes())["inputHash"]
        return json.loads((store / "generations" / pointer / "manifest.json").read_bytes())

    def inputs():
        return set((intermediate / "observed-compile.txt").read_text(encoding="utf-8-sig").splitlines())

    def output():
        return subprocess.check_output(["dotnet", binary], cwd=app, env=env, text=True).strip()

    code.write_bytes(source.encode("cp1252"))
    build()
    initial = current()
    site, = initial["sites"]
    assert site["classification"] == "Compiled" and output() == "café € 31"
    replacement, = initial["replacements"]
    rewritten = intermediate / replacement["replacementRelativePath"]
    assert replacement["originalLogicalPath"] == code.name and str(rewritten) in inputs()
    assert "café €".encode("cp1252") in rewritten.read_bytes()
    assert code.read_bytes() == source.encode("cp1252")

    # The original program may declare this generated type name. Only the host's
    # replacement introduces a duplicate, so this failure must come from rebinding.
    collision = app / "DuplicateType.cs"
    collision.write_text("namespace Korda.Orm.Generated; internal static class Site_" + site["siteId"] + " {}")
    directory = store / "generations" / initial["inputHash"]
    protected = [store / "current.json", directory / "manifest.json", intermediate / "KordaOrmCompileState.cache", binary,
                 *(intermediate / f["ownedRelativePath"] for f in initial["generatedFiles"])]
    before = [(p.read_bytes(), p.stat().st_mtime_ns) for p in protected]
    retained_before = set((store / "generations").iterdir())
    build(failure="ORMPC017: CS0101")
    assert [(p.read_bytes(), p.stat().st_mtime_ns) for p in protected] == before
    assert set((store / "generations").iterdir()) == retained_before
    build("-p:KordaOrmPrecompileMode=Off")
    assert output() == "café € 31"
    collision.unlink()
    build()
    assert current()["inputHash"] == initial["inputHash"] and output() == "café € 31"

    edited = source.replace("30 + 1", "30 + 9")
    code.write_bytes(edited.encode("cp1252"))
    build()
    changed = current()
    assert changed["inputHash"] != initial["inputHash"] and changed["sites"][0]["templates"] == site["templates"]
    assert str(rewritten) not in inputs() and output() == "café € 39"

    renamed = code.with_name("Requête renommée.cs")
    code.rename(renamed)
    build()
    moved = current()
    assert moved["replacements"][0]["originalLogicalPath"] == renamed.name and output() == "café € 39"
    assert {row["logicalPath"] for row in moved["sourceCoverage"]}.isdisjoint([code.name])
    retained = {str(intermediate / f["ownedRelativePath"]) for record in [initial, changed, moved]
                for f in record["generatedFiles"]}

    for option in ("-p:KordaOrmMaxVariants=invalid", "-p:KordaOrmMaxSqlBytes=99999999999999999999"):
        build(option, failure="ORMPC006")
        assert current()["inputHash"] == moved["inputHash"]
    renamed.write_bytes(edited.encode("cp1252") + b"\n#error rejected_source_edit\n")
    build(failure="rejected_source_edit")
    assert current()["inputHash"] == moved["inputHash"]

    renamed.unlink()
    main.write_text('System.Console.WriteLine("removed");\n', encoding="utf-8")
    build()
    last = current()
    assert not last["sites"] and not last["replacements"] and not last["generatedFiles"]
    assert inputs().isdisjoint(retained) and output() == "removed"
    assert all(Path(path).is_file() for path in retained)
    # Two SQL source files share their basename. Renaming or removing one must
    # preserve the other's site identity and bind Csc to the current outputs.
    left = app / "Left/Reading.cs"
    right = app / "Right/Reading.cs"
    relocated = app / "Moved/Reading.cs"
    for path in (left, right, relocated):
        path.parent.mkdir()
    left.write_bytes(source.replace("public static class Queries", "namespace LeftSide; public static class Queries").encode("cp1252"))
    right.write_bytes(source.replace("public static class Queries", "namespace RightSide; public static class Queries")
                      .replace("30 + 1", "40 + 9").encode("cp1252"))
    main.write_text('System.Console.WriteLine(LeftSide.Queries.Read() + "|" + RightSide.Queries.Read());')
    build()

    def active_sources():
        state = current()
        sites = {s["source"]["logicalPath"]: s["siteId"] for s in state["sites"]}
        replacement_paths = {r["originalLogicalPath"]: str(intermediate / r["replacementRelativePath"])
                             for r in state["replacements"]}
        paths = {str(intermediate / item["ownedRelativePath"]) for item in state["generatedFiles"]}
        assert len(set(sites.values())) == len(set(replacement_paths.values())) == len(sites) == len(state["sites"])
        assert paths <= inputs() and set(replacement_paths) == set(sites)
        return sites, paths

    first, old_paths = active_sources()
    assert set(first) == {"Left/Reading.cs", "Right/Reading.cs"} and output() == "café € 31|café € 49"
    right.rename(relocated)
    build()
    second, moved_paths = active_sources()
    assert set(second) == {"Left/Reading.cs", "Moved/Reading.cs"}
    assert first["Left/Reading.cs"] == second["Left/Reading.cs"] and first["Right/Reading.cs"] != second["Moved/Reading.cs"]
    assert inputs().isdisjoint(old_paths - moved_paths) and output() == "café € 31|café € 49"
    relocated.unlink()
    main.write_text('System.Console.WriteLine(LeftSide.Queries.Read());')
    build()
    final, remaining_paths = active_sources()
    assert final == {"Left/Reading.cs": first["Left/Reading.cs"]} and output() == "café € 31"
    assert inputs().isdisjoint((old_paths | moved_paths) - remaining_paths)
    retained.update(old_paths | moved_paths | remaining_paths)
    sdk("clean")
    assert all(not Path(path).exists() for path in retained)
    print("Code page, scalar edit, rename, deletion, rejected inputs and clean verified.")
