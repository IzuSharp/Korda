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
    for catalog in catalogs:
        family = catalog.get("KordaOrmProviderFamily")
        argument = "1" if family in ("MySql", "MariaDb") else ""
        factory = f"{family}Profile.Create({argument})"
        source.write_text(program.replace("PROFILE", factory))
        dialect = orm / "Dialects" / family / f"Korda.Orm.Dialects.{family}.csproj"
        reference = XML.SubElement(items, "ProjectReference", Include=str(dialect))
        items.append(catalog)
        XML.ElementTree(consumer).write(path, encoding="utf-8")
        run("dotnet", "build", path, "-c", "Release", "-m:1")
        pointer = json.loads((obj / "current.json").read_bytes())
        result = json.loads((obj / "generations" / pointer["inputHash"] / "manifest.json").read_bytes())
        site, = result["sites"]
        assert result["analyzedSchemas"] == [] and site["classification"] == "Compiled", site
        count = 3 if family in ("MySql", "MariaDb") else 1
        digest = catalog.get("KordaOrmCatalogSha256")
        assert [c["provenance"] for c in site["candidates"]] == ["catalog:" + digest] * count
        selected = {c["profileIdentity"] for c in site["candidates"]}
        assert len(selected) == count and not selected.intersection(identities)
        assert len(site["templates"]) == count and {t["profileIdentity"] for t in site["templates"]} == selected
        identities.update(selected)
        server_versions.verify(path, consumer, catalog, site["templates"], factory,
                               orm / "Contracts/Korda.Orm.Contracts.csproj", run)
        items.remove(catalog)
        items.remove(reference)
