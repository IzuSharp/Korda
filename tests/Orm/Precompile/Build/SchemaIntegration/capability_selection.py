"""Exercise profile-specific renderer refusals through the ordinary SDK host."""
import json
from xml.etree import ElementTree as XML


def verify(root, project, run):
    folder = root / "capability-selection"
    folder.mkdir()
    consumer = XML.fromstring(XML.tostring(project))
    for target in consumer.findall("Target"):
        consumer.remove(target)
    items = consumer.find("ItemGroup")
    items.remove(items.find("AdditionalFiles"))
    path = folder / "Consumer.csproj"
    XML.ElementTree(consumer).write(path, encoding="utf-8")
    source = folder / "Queries.cs"
    source.write_text("""using System.Data.Common;
using Korda.Orm;
using Korda.Orm.Execution;
public static class Queries {
    public static double NonFinite(OrmSession session) => Sql.Select(Sql.Literal(double.NaN)).First(session);
    public static decimal Exact(DbConnection c, ProviderServices services) =>
        Sql.Select(Sql.Literal(3.50m)).First(OrmSession.Borrow(c, SqliteProfile.Create(), services));
}
""")
    run("dotnet", "build", path, "-c", "Release", "-m:1")
    store = folder / "obj/Release/net11.0/KordaOrm"
    pointer = (store / "current.json").read_bytes()
    manifest = json.loads((store / "generations" / json.loads(pointer)["inputHash"] / "manifest.json").read_bytes())
    missed, compiled = manifest["sites"]
    assert missed["classification"] == "RuntimeProfileUnknown" and missed["diagnostics"][0]["code"] == "ORMPC027", missed
    assert len(missed["candidates"]) == 14 and not missed["templates"]
    assert all(row["provenance"].startswith("catalog:") and row["rejectionReason"] == "literal.requires-dialect-encoder"
               for row in missed["candidates"]), missed
    assert compiled["classification"] == "Compiled" and len(compiled["templates"]) == 14, compiled
    source.write_text(source.read_text().replace("SqliteProfile.Create()", "SqliteProfile.Create(1)")
                     .replace("Sql.Select(Sql.Literal(3.50m))", "Sql.Select(Sql.BitXor(Sql.Value(3), Sql.Value(5)))")
                     .replace("static decimal Exact", "static int Exact"))
    run("dotnet", "build", path, "--no-restore", "-c", "Release", "-m:1", failure="ORMPC009")
    assert (store / "current.json").read_bytes() == pointer
