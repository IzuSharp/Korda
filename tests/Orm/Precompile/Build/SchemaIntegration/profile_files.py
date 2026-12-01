"""Verify request identity and precedence for source and referenced SDK schemas."""
import hashlib
import json


def verify(projects, settings, run):
    for path, referenced in projects:
        folder = path.parent
        obj = folder / "obj/Release/net11.0"
        current = obj / "KordaOrm/current.json"
        default = folder / "korda-orm.profiles.json"
        override = folder / "named profiles/règles.json"
        override.parent.mkdir()

        def request(expected, explicit):
            selected = json.loads((obj / "observed-profiles-request.json").read_bytes())["profilesFile"]
            assert selected == {"fullPath": str(expected), "logicalPath": str(expected.relative_to(folder)),
                                "explicitlyConfigured": explicit, "exists": expected.is_file(),
                                "sha256": hashlib.sha256(expected.read_bytes()).hexdigest() if expected.is_file() else None}

        def candidate():
            pointer = json.loads(current.read_bytes())
            result = json.loads((obj / "KordaOrm/generations" / pointer["inputHash"] / "manifest.json").read_bytes())
            evidence, = result["analyzedSchemas"]
            assert (evidence["referenceHash"] != "source") == referenced
            site, = result["sites"]
            selected, = site["candidates"]
            assert site["classification"] == "Compiled" and site["templates"][0]["profileIdentity"] == selected["profileIdentity"]
            return selected

        def build(*args, **kwargs):
            run("dotnet", "build", path, "-c", "Release", "-m:1", "--no-restore", "--no-dependencies", *args, **kwargs)

        def write(target, limit):
            profile = {"name": "chosen", "family": "Sqlite", "minimumVersion": "3.45", "maximumExclusive": "4.0",
                       "placeholders": "Named", "settings": {**settings, "max_parameters": str(limit)}}
            target.write_text(json.dumps({"formatVersion": 1, "defaultProfiles": ["chosen"], "profiles": [profile]}))

        build()
        request(default, False)
        inferred = candidate()
        assert inferred["provenance"].startswith("schema:")
        write(default, 91)
        build()
        request(default, False)
        standard = candidate()
        assert standard["provenance"] == default.name
        write(override, 47)
        option = "-p:KordaOrmProfilesFile=" + str(override.relative_to(folder))
        build(option)
        request(override, True)
        configured = candidate()
        assert configured["provenance"] == str(override.relative_to(folder))
        assert len({c["profileIdentity"] for c in (inferred, standard, configured)}) == 3
        accepted = current.read_bytes()
        override.unlink()
        build(option, failure="ORMPC006")
        request(override, True)
        assert current.read_bytes() == accepted
        default.unlink()
        build()
        request(default, False)
        assert candidate() == inferred
