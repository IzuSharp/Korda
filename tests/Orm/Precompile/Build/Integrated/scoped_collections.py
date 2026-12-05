"""Exercise complete nested source clauses through ordinary and compiled C# queries."""
from pathlib import Path
import shutil

PAIRS = "Sql.Select(id, seq).From(children).Where(owner.Eq(parent))"
ORDER = ".OrderBy(id.Asc(), seq.Asc())"
THIRD = "Sql.Select(id, seq).From(children).Where(owner.Eq(parent).And(id.Eq(Sql.Literal(3))))"
QUERIES = {
    "Limit": PAIRS + ORDER + ".LimitLiteral(2)",
    "Offset": PAIRS + ORDER + ".Offset(Sql.Literal(1)).LimitLiteral(1)",
    "Grouped": "Sql.Select(id, Sql.Count()).From(children).Where(owner.Eq(parent))"
               ".GroupBy(id).Having(Sql.Count().Gt(Sql.Literal(1L))).OrderBy(id.Asc())",
    "Window": "Sql.Select(id, Sql.RowNumber().Over(Sql.Window().OrderBy(id.Asc(), seq.Asc())))"
              ".From(children).Where(owner.Eq(parent))" + ORDER,
    "Distinct": "Sql.SelectDistinct(id, Sql.Literal(0L)).From(children).Where(owner.Eq(parent)).OrderBy(id.Asc())",
    "UnionAll": PAIRS + ".UnionAll(" + THIRD + ")",
    "Union": PAIRS + ".Union(" + THIRD + ")",
    "Independent": "Sql.Select(id, seq).From(children)" + ORDER + ".LimitLiteral(2)",
    "Named": 'Sql.Select(Sql.Project<ScopedPair>(seq.As("Metric"), id.As("Id"))).From(children)'
             '.Where(owner.Eq(parent))' + ORDER + '.LimitLiteral(2)',
    "Scalar": 'Sql.Select(Sql.Project<ScopedNullablePair>(id.As("Id"), '
              'Sql.Scalar(Sql.Select(Sql.Count()).From(other).Where(other.Column("v", SqlTypes.Int32).Eq(id))).As("Metric")))'
              '.From(children).Where(owner.Eq(parent))' + ORDER,
}


def prepare(app):
    shutil.copyfile(Path(__file__).with_name("ScopedCollectionConsumer.cs.txt"), app / "ScopedCollectionConsumer.cs")
    for name, attribute in (("ScopedCollections", ""), ("OrdinaryScopedCollections",
            '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary nested source reference.")]')):
        methods = []
        for method, query in QUERIES.items():
            facade = "Multiset" if method in {"Union", "UnionAll"} else "Collect"
            row = {"Named": "ScopedNamedPairs", "Scalar": "ScopedNullablePairs"}.get(method, "ScopedPairs")
            alias = '\n        var other = children.As("other");' if method == "Scalar" else ""
            methods.append(f'''
    internal static List<{row}> {method}(OrmSession session)
    {{
        var parents = Table.Define(Sql.Name("vector_parent"));
        var children = Table.Define(Sql.Name("vector_child"));{alias}
        var parent = parents.Column("id", SqlTypes.Int32);
        var owner = children.Column("parent", SqlTypes.Int32);
        var id = children.Column("v", SqlTypes.Int32);
        var seq = children.Column("seq", SqlTypes.Int64);
        return Sql.Select(Sql.Project<{row}>(Nested.{facade}(
            {query}).As("Items"))).From(parents).OrderBy(parent.Asc()).ToList(session);
    }}
''')
        (app / f"{name}.cs").write_text("using Korda.Orm;\nusing Korda.Orm.Execution;\n" + attribute +
            "\ninternal static class " + name + "\n{\n" + "".join(methods) + "}\n")


def check(manifest, mariadb=False):
    for name, classification in (("ScopedCollections", "Compiled"), ("OrdinaryScopedCollections", "RuntimeExplicit")):
        entries = sorted((s for s in manifest["sites"] if s["source"]["logicalPath"] == name + ".cs"),
                         key=lambda s: s["source"]["startLine"])
        assert len(entries) == len(QUERIES) and all(s["classification"] == classification for s in entries), entries
        for method, site in zip(QUERIES, entries, strict=True):
            templates = {t["profileIdentity"] for t in site["templates"]}
            if classification == "RuntimeExplicit":
                assert not templates, site
                continue
            accepted = {p["profileIdentity"] for p in site["candidates"] if p["rejectionReason"] is None}
            rejected = {p["rejectionReason"] for p in site["candidates"] if p["rejectionReason"] is not None}
            assert templates == accepted and templates, site
            assert rejected == ({"collection.correlated-derived"} if mariadb and method not in {"Independent", "Scalar"} else set()), site
