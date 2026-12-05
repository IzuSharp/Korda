"""Select each private provider catalogue independently using a normal SDK build."""
import json
from xml.etree import ElementTree as XML

import server_versions


def verify(root, project, orm, run):
    folder = root / "provider-asset-consumer"
    folder.mkdir()
    source = folder / "Public.cs"
    program = """
using Korda.Orm;
using Korda.Orm.Execution;

public static class Reader {
    public static int Read(System.Data.Common.DbConnection connection, ProviderServices services)
        => Sql.Select(Sql.One()).First(OrmSession.Borrow(connection, PROFILE, services));
}
"""
    path = folder / "Asset.csproj"
    consumer = XML.fromstring(XML.tostring(project))
    for target in consumer.findall("Target"):
        consumer.remove(target)
    items = consumer.find("ItemGroup")
    items.remove(items.find("AdditionalFiles"))
    for reference in items.findall("ProjectReference"):
        if reference.get("Include").endswith(("Dialects.Sqlite.csproj", "SchemaModel.csproj")):
            items.remove(reference)
    catalogs = items.findall("KordaOrmProviderCatalog")
    for catalog in catalogs:
        items.remove(catalog)
    assert {item.get("KordaOrmProviderFamily") for item in catalogs} == {"PostgreSql", "Sqlite", "MySql", "MariaDb"}
    obj = folder / "obj/Release/net11.0/KordaOrm"
    identities = set()

    def manifest():
        pointer = json.loads((obj / "current.json").read_bytes())
        return json.loads((obj / "generations" / pointer["inputHash"] / "manifest.json").read_bytes())

    for catalog in catalogs:
        family = catalog.get("KordaOrmProviderFamily")
        argument = "1" if family in ("MySql", "MariaDb") else ""
        factory = f"{family}Profile.Create({argument})"
        source.write_text(program.replace("PROFILE", factory))
        dialect = orm / "Dialects" / family / f"Korda.Orm.Dialects.{family}.csproj"
        reference = XML.SubElement(items, "ProjectReference", Include=str(dialect))
        items.append(catalog)
        XML.ElementTree(consumer).write(path, encoding="utf-8")
        count = 6 if family in ("MySql", "MariaDb") else 1
        # All candidates render SELECT 1 AS "Value1" (backticks for the MySQL family).
        # SQL bytes account for each template. There is only one executable variant.
        sql_bytes = len('SELECT 1 AS "Value1"'.encode("utf-8")) * count
        build = ["dotnet", "build", path, "-c", "Release", "-m:1", "-p:KordaOrmMaxVariants=1"]
        run(*build, f"-p:KordaOrmMaxSqlBytes={sql_bytes}", "-p:KordaOrmPrecompileMode=Require")
        result = manifest()
        site, = result["sites"]
        assert result["analyzedSchemas"] == [] and site["classification"] == "Compiled", site
        digest = catalog.get("KordaOrmCatalogSha256")
        assert [c["provenance"] for c in site["candidates"]] == ["catalog:" + digest] * count
        selected = {c["profileIdentity"] for c in site["candidates"]}
        assert len(selected) == count and not selected.intersection(identities)
        assert len(site["templates"]) == count and {t["profileIdentity"] for t in site["templates"]} == selected
        assert {t["variantIndex"] for t in site["templates"]} == {0}
        if family == "MySql":
            smaller = f"-p:KordaOrmMaxSqlBytes={sql_bytes - 1}"
            run(*build, "--no-restore", smaller)
            miss, = manifest()["sites"]
            assert miss["classification"] == "RuntimeOptimizationMiss" and miss["missReasons"] == ["ORMPC010"]
            diagnostic, = miss["diagnostics"]
            assert f"{sql_bytes} UTF-8 bytes" in diagnostic["message"] and f"KordaOrmMaxSqlBytes={sql_bytes - 1}" in diagnostic["message"]
            assert not miss["templates"]
            run(*build, "--no-restore", smaller, "-p:KordaOrmPrecompileMode=Require", failure="ORMPC010")
        identities.update(selected)
        server_versions.verify(path, consumer, catalog, site["templates"], factory,
                               orm / "Contracts/Korda.Orm.Contracts.csproj", run)
        items.remove(catalog)
        items.remove(reference)
