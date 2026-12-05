"""Check static limits, dynamic structure and physical nested payloads."""
from pathlib import Path
import shutil


BUDGETS = {"Default": None, "Bytes46": "46, 10, 8", "Bytes45": "45, 10, 8",
           "Bytes88": "88, 10, 8", "Bytes87": "87, 10, 8", "Empty": "2, 10, 8",
           "TwoItems": "1024, 2, 8", "OneLevel": "1024, 10, 1", "Dynamic": "maxBytes, 10, 8"}


def prepare(app):
    shutil.copy2(Path(__file__).with_name("BudgetedCollectionConsumer.cs.txt"), app / "BudgetedCollectionConsumer.cs")
    for name, attribute in (("BudgetedCollections", ""), ("OrdinaryBudgetedCollections",
            '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary nested budget reference.")]')):
        methods = []
        for method, values in BUDGETS.items():
            option = "" if values is None else ", new NestedOptions(" + values + ")"
            parameter = ", int maxBytes" if method == "Dynamic" else ""
            lower = 'int.MaxValue' if method == 'Empty' else '0'
            policy = "[SqlPrecompile(SqlPrecompilePolicy.Auto)]" if method == "Dynamic" and not attribute else ""
            methods.append(f'''
    {policy}
    internal static BudgetedRows {method}(OrmSession session{parameter})
    {{
        var witness = Table.Define(Sql.Name("budget_witness"));
        var id = witness.Column("id", SqlTypes.Int32);
        var label = witness.Column("label", SqlTypes.Text);
        return Sql.Select(Sql.Project<BudgetedRows>(Nested.Collect(
            Sql.Select(Sql.Project<BudgetedItem>(id.As("Id"), label.As("Label")))
                .From(witness).Where(id.Gt(Sql.Literal({lower}))).OrderBy(id.Asc()){option}).As("Items"))).Single(session);
    }}
''')
        methods.append('''
    internal static BudgetedDocuments Documents(OrmSession session)
    {
        var docs = Table.Define(Sql.Name("budget_documents"));
        var sequence = docs.Column("seq", SqlTypes.Int32);
        var payload = docs.Column("doc", Sql.GetDataType<JsonText?>());
        return Sql.Select(Sql.Project<BudgetedDocuments>(Nested.Collect(
            Sql.Select(Sql.Project<BudgetedDocument>(payload.As("Payload")))
               .From(docs).OrderBy(sequence.Asc())).As("Items"))).Single(session);
    }
''')
        (app / (name + ".cs")).write_text("using Korda.Orm;\nusing Korda.Orm.Execution;\n" + attribute +
            "\ninternal static class " + name + "\n{\n" + "".join(methods) + "}\n")


def check(manifest):
    for filename in ("BudgetedCollections.cs", "OrdinaryBudgetedCollections.cs"):
        sites = sorted((s for s in manifest["sites"] if s["source"]["logicalPath"] == filename),
                       key=lambda x: x["source"]["startLine"])
        assert len(sites) == len(BUDGETS) + 1, sites
        if filename.startswith("Ordinary"):
            assert all(s["classification"] == "RuntimeExplicit" and not s["templates"] for s in sites), sites
            continue
        distinct = []
        for method, site in zip([*BUDGETS, "Documents"], sites, strict=True):
            if method == "Dynamic":
                assert site["missReasons"] == ["ORMPC004"] and not site["templates"], site
            else:
                assert site["classification"] == "Compiled" and site["templates"], site
                distinct.append(frozenset(t["templateId"] for t in site["templates"]))
        assert len(set(distinct)) == len(distinct), distinct
