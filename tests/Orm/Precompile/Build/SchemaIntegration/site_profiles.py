"""Exercise empty project defaults and independent method-level profile selections."""
import json
import re


def verify(app, profile, baseline, build):
    store = app / "obj/Release/net11.0/KordaOrm"
    source = '''using Korda.Orm;
using Korda.Orm.Execution;

public static class Readers {
    [SqlPrecompile(SqlPrecompilePolicy.Auto, ProfileNames = ["PROFILE"])]
    public static int Read(System.Data.Common.DbConnection connection, ProviderServices services)
        => Sql.Select(Sql.One()).First(OrmSession.Borrow(connection, SqliteProfile.Create(), services));
}
'''
    primary = app / "Public.cs"
    secondary = app / "Second.cs"
    primary.write_text(source.replace("PROFILE", "primary"))
    other = source.replace("Readers", "SecondReader").replace("PROFILE", "secondary")
    secondary.write_text(other)
    different = {**profile, "name": "secondary", "settings": {**profile["settings"], "max_parameters": "41"}}
    config = {"formatVersion": 1, "profiles": [different, {**profile, "name": "primary"}], "defaultProfiles": []}
    (app / "korda-orm.profiles.json").write_text(json.dumps(config))

    def current_sites():
        pointer = json.loads((store / "current.json").read_bytes())
        generation = store / "generations" / pointer["inputHash"]
        manifest = json.loads((generation / "manifest.json").read_bytes())
        assert len(manifest["sites"]) == 2
        return {site["source"]["logicalPath"]: site for site in manifest["sites"]}

    build("--no-restore", "-p:KordaOrmPrecompileMode=Require")
    selected = current_sites()
    left, right = selected[primary.name], selected[secondary.name]
    assert left["classification"] == right["classification"] == "Compiled"
    assert left["candidates"] == baseline["candidates"] and left["templates"] == baseline["templates"]
    candidate, = right["candidates"]
    template, = right["templates"]
    assert candidate["profileIdentity"] != left["candidates"][0]["profileIdentity"]
    assert candidate["provenance"] == left["candidates"][0]["provenance"] == "korda-orm.profiles.json"
    assert template["profileIdentity"] == candidate["profileIdentity"]

    secondary.write_text(other.replace(', ProfileNames = ["secondary"]', ''))
    build("--no-restore")
    partial = current_sites()
    assert partial[primary.name] == left
    miss = partial[secondary.name]
    assert miss["classification"] == "RuntimeProfileUnknown" and miss["missReasons"] == ["ORMPC027"]
    assert not miss["candidates"] and not miss["templates"]
    diagnostic, = miss["diagnostics"]
    assert diagnostic["severity"] == "Info" and diagnostic["source"] == miss["source"]
    pointer = (store / "current.json").read_bytes()
    assembly = store.parent / "App.dll"
    accepted = (assembly.read_bytes(), assembly.stat().st_mtime_ns)
    log = build("--no-restore", "-p:KordaOrmPrecompileMode=Require", failure="ORMPC027")
    line, column = miss["source"]["startLine"], miss["source"]["startColumn"]
    assert re.search(rf"Second\.cs\({line},{column}(?:,\d+,\d+)?\): error ORMPC027\b", log), log
    assert not re.search(r"Public\.cs\([^)]*\): error ORMPC027\b", log)
    assert (store / "current.json").read_bytes() == pointer
    assert (assembly.read_bytes(), assembly.stat().st_mtime_ns) == accepted
