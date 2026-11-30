"""Select each private provider catalogue independently using a normal SDK build."""
import json
from xml.etree import ElementTree as XML


def verify(root, project, run):
    folder = root / "provider-asset-consumer"
    folder.mkdir()
    source = folder / "Public.cs"
    source.write_text("""
using Korda.Orm;
using Korda.Orm.Execution;

public static class Reader {
    public static int Read(System.Data.Common.DbConnection connection, SqlProfile profile, ProviderServices services)
        => Sql.Select(Sql.One()).First(OrmSession.Borrow(connection, profile, services));
}
""")
    path = folder / "Asset.csproj"
    consumer = XML.fromstring(XML.tostring(project))
    for target in consumer.findall("Target"):
        consumer.remove(target)
    items = consumer.find("ItemGroup")
    items.remove(items.find("AdditionalFiles"))
    catalogs = items.findall("KordaOrmProviderCatalog")
    for catalog in catalogs:
        items.remove(catalog)
    assert {item.get("KordaOrmProviderFamily") for item in catalogs} == {"PostgreSql", "Sqlite", "MySql", "MariaDb"}
    obj = folder / "obj/Release/net11.0/KordaOrm"
    identities = set()
    for index, catalog in enumerate(catalogs):
        items.append(catalog)
        XML.ElementTree(consumer).write(path, encoding="utf-8")
        run("dotnet", "build", path, "-c", "Release", "-m:1", *(["--no-restore"] if index else []))
        pointer = json.loads((obj / "current.json").read_bytes())
        result = json.loads((obj / "generations" / pointer["inputHash"] / "manifest.json").read_bytes())
        site, = result["sites"]
        assert result["analyzedSchemas"] == [] and site["classification"] == "Compiled", site
        family = catalog.get("KordaOrmProviderFamily")
        count = 3 if family in ("MySql", "MariaDb") else 1
        digest = catalog.get("KordaOrmCatalogSha256")
        assert [c["provenance"] for c in site["candidates"]] == ["catalog:" + digest] * count
        selected = {c["profileIdentity"] for c in site["candidates"]}
        assert len(selected) == count and not selected.intersection(identities)
        assert len(site["templates"]) == count and {t["profileIdentity"] for t in site["templates"]} == selected
        identities.update(selected)
        items.remove(catalog)
