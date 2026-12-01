"""Publish the same native app after changing only explicit profile configuration."""
import hashlib
import json
import re


def template_sql(helper_source, template_id):
    marker = re.escape('TemplateId("' + template_id + '"), ')
    sql, = re.findall(marker + r'("(?:\\.|[^"\\])*")', helper_source)
    return json.loads(sql)


def verify(project, sqlite_asset, env, run):
    app = project.parent
    obj = app / "obj/Release/net11.0/linux-x64"
    store = obj / "KordaOrm"
    current = store / "current.json"
    stamp = obj / "KordaOrmCompileState.cache"
    managed = obj / "Consumer.dll"
    native = app / "bin/Release/net11.0/linux-x64/publish/Consumer"
    policy = app / "korda-orm.profiles.json"
    rules = json.loads(sqlite_asset.read_bytes())["ProfileDomain"]["RequiredSettings"]
    primary = {"name": "primary", "family": "Sqlite", "minimumVersion": "3.45", "maximumExclusive": "4.0",
               "placeholders": "Named", "settings": dict(rules)}
    alternate = {**primary, "name": "alternate", "settings": dict(rules)}
    config = {"formatVersion": 1, "defaultProfiles": ["primary"], "profiles": [primary, alternate]}

    def publish(expected, matching_limit):
        run("dotnet", "publish", project, "-c", "Release", "-m:1", "--no-restore", env=env)
        run(native, expected, str(matching_limit), env=env)
        generation = store / "generations" / json.loads(current.read_bytes())["inputHash"]
        manifest_file = generation / "manifest.json"
        manifest = json.loads(manifest_file.read_bytes())
        sites = [site for site in manifest["sites"] if site["classification"] == "Compiled"]
        assert sorted(binding for site in sites for binding in site["bindingIds"] if binding.startswith("execution.")) == [
            "execution.first", "execution.single-async"]
        generated = [obj / f["ownedRelativePath"] for f in manifest["generatedFiles"]]
        helpers = {path.name: path for path in generated if path.name.startswith("Site_")}
        assert set(helpers) == {"Site_" + site["siteId"] + ".g.cs" for site in sites}
        sql_by_site = {}
        for site in sites:
            template, = site["templates"]
            candidate, = site["candidates"]
            assert template["profileIdentity"] == candidate["profileIdentity"] and candidate["provenance"] == policy.name
            helper = helpers["Site_" + site["siteId"] + ".g.cs"]
            sql_by_site[site["siteId"]] = template_sql(helper.read_text(encoding="utf-8-sig"), template["templateId"])
        files = {}
        for path in (stamp, current, managed, native, manifest_file, *generated):
            with path.open("rb") as content:
                files[path] = (hashlib.file_digest(content, "sha256").digest(), path.stat().st_mtime_ns)
        return sql_by_site, files

    def change(expected, matching_limit, previous=None):
        policy.write_text(json.dumps(config))
        sql, state = publish(expected, matching_limit)
        if previous is not None:
            old_sql, old_state = previous
            assert old_sql == sql
            for file in (current, stamp, managed, native):
                assert state[file][0] != old_state[file][0], file
        return sql, state

    state = change("Auto", 32766)
    primary["settings"]["max_parameters"] = "41"
    state = change("ProfileFallback", 41, state)
    config["defaultProfiles"] = ["alternate"]
    state = change("Auto", 32766, state)
    alternate["minimumVersion"] = "3.46"
    state = change("ProfileFallback", 0, state)
    assert publish("ProfileFallback", 0) == state, "Unchanged profile republished a generated, managed or native output."
