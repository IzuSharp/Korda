"""Compare plain, nullable and shared parameter captures in the same nested source."""
from pathlib import Path
import shutil


FAMILIES = (
    ("Captures", "Korda.Orm.Sqlite", "SqliteProfile.Create(sqliteParameterLimit)"),
    ("Postgres", "Korda.Orm.PostgreSql", "PostgreSqlProfile.Create()"),
    ("Mysql", "Korda.Orm.MySql", "MySqlProfile.Create(0)"),
    ("Maria", "Korda.Orm.MySql", "MariaDbProfile.Create(0)"),
)


def prepare(app):
    root = Path(__file__).parent
    shutil.copy(root / "CombinedNestedConsumer.cs.txt", app / "CombinedNestedConsumer.cs")
    source = (root / "CombinedNestedCaptures.cs.txt").read_text()
    shutil.copy(root / "RuntimeCombinedShape.cs.txt", app / "RuntimeCombinedShape.cs")
    for suffix, namespace, profile in FAMILIES:
        for ordinary in (False, True):
            name = ("OrdinaryCombined" if ordinary else "CombinedNested") + suffix
            decl = "internal static class " + name
            if ordinary:
                decl = '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary combined capture reference.")] ' + decl
            query = source.replace("using Korda.Orm.Sqlite;", "using " + namespace + ";").replace(
                "internal static class CombinedNestedCaptures", decl).replace("SqliteProfile.Create(sqliteParameterLimit)", profile)
            if suffix != "Captures":
                query = "#if !KORDA_ORM_SQLITE_FIXTURE\n" + query + "#endif\n"
            (app / (name + ".cs")).write_text(query)


def check(manifest, families=1, runtime_ids=None):
    for suffix, _, _ in FAMILIES[:families]:
        file = "CombinedNested" + suffix + ".cs"
        sites = [s for s in manifest["sites"] if s["source"]["logicalPath"] == file and "execution.to-list" in s["bindingIds"]]
        site, = sites
        assert site["classification"] == "Compiled" and site["templates"], site
        if runtime_ids and suffix in runtime_ids:
            assert runtime_ids[suffix] in {template["templateId"] for template in site["templates"]}, site
        assert site["replay"]["recipeIds"].count("Korda.Orm.Compilation.CompiledSqlValues.FromCaptured") == 2, site
        controls = [s for s in manifest["sites"] if s["source"]["logicalPath"] == "OrdinaryCombined" + suffix + ".cs"]
        assert controls and all(s["classification"] == "RuntimeExplicit" and not s["templates"] for s in controls), controls
