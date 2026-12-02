"""Exercise value, pattern, CASE, and Boolean declaration fixtures through the installed SDK and the SQLite runtime."""
import json
from pathlib import Path
import shutil
import subprocess
import sys


def verify(root, config, version, env, run):
    corpus = Path(__file__).resolve().parents[2] / "Corpus"
    sys.path.insert(0, str(corpus))
    try:
        from text_function_sources import write as write_text_functions
        from text_function_consumer import prepare as prepare_text_functions
        from operator_model_sources import write as write_operators
        from declared_fragment_sources import write as write_fragments
        from operator_fragment_consumer import prepare as prepare_operators_and_fragments
        from aggregate_factories import write as write_aggregates
        from aggregate_factory_consumer import prepare as prepare_aggregates
        from value_cast_consumer import prepare
        from value_cast_sources import write
        from pattern_sources import write as write_patterns
        from document_operand_sources import write as write_document_operands
        from document_function_sources import write as write_document_functions
        from document_model_sources import write as write_document_models
        from document_operand_consumer import prepare as prepare_document_operands
        from array_declarations import write as write_arrays
        from xml_declarations import write as write_xml
        from array_xml_consumer import prepare as prepare_documents
        from analytic_sources import write as write_analytics
        from window_frame_sources import write as write_windows
        from window_source_consumer import prepare as prepare_windows
        from condition_sources import write as write_conditions
        from condition_consumer import prepare as prepare_conditions
        from case_sources import write as write_cases
        from pattern_case_consumer import prepare as prepare_conditionals, rejection_key
    finally:
        sys.path.remove(str(corpus))

    app = root / "value-cast-wire"
    sources = root / "value-cast-wire-sources"
    app.mkdir()
    selected = {
        "M:Korda.Orm.Sql.Cast``1(Korda.Orm.IField)",
        "M:Korda.Orm.ParameterOperations.GetParamName``1(Korda.Orm.Field{``0})",
        "M:Korda.Orm.ParameterOperations.WithValue``1(Korda.Orm.Field{``0},``0)",
        "M:Korda.Orm.ResultCoercions.Coerce``1(Korda.Orm.Query{``0},Korda.Orm.Table)",
    }
    write(sources, only=selected)
    rows = json.loads((sources / "value-cast-sources.json").read_text())
    prepare(sources, app, sorted({r["group"] for r in rows}))
    write_patterns(sources, only={
        "org.jooq.impl.QOM.NotBinaryLike.$pattern.da1a9429ce8c13203ee2cdef",
        "org.jooq.impl.QOM.NotSimilarToQuantified.$escape.eb3a435c16b24a21fa7e2728",
        "org.jooq.impl.QOM.NotSimilarToQuantified.$escape.03607b3acde67e331db6af7a",
    })
    write_cases(sources, only={
        "org.jooq.impl.QOM.Decode.$when.32cefc66411a02b8fa1656ff",
        "org.jooq.CaseConditionStep.when.11e8df44f63efbf2d24b782b",
    })
    controls = [item for name in ("pattern-sources.json", "case-sources.json")
                for item in json.loads((sources / name).read_text())]
    assert len(controls) == 10
    prepare_conditionals(sources, app, sorted({row["group"] for row in controls}))
    auto_attribute = "    [SqlPrecompile(SqlPrecompilePolicy.Auto)]\n"
    unavailable = [r for r in controls if rejection_key(r) == "Similar"]
    assert len(unavailable) == 2
    # The installed archive supplies only the SQLite dialect and its profile factory.
    write_conditions(sources, profiles={"Sqlite"}, only={
        "org.jooq.impl.DSL.condition.583ca371a3adfd43c866f9d9",
        "org.jooq.Condition.and.13da176a25aff79b15ffa678",
    })
    booleans = json.loads((sources / "condition-sources.json").read_bytes())
    assert len(booleans) == 3 and {r["scenario"] for r in booleans} == {"Scalar", "FragmentSqlite"}
    prepare_conditions(sources, app, sorted({r["group"] for r in booleans}))
    write_arrays(sources, only={"org.jooq.impl.QOM.ArrayGet.$index.9fc32c4204c487259eed7a8b"})
    write_xml(sources, only={"org.jooq.impl.QOM.XMLComment.$comment.7981755075d63f1e07c8af14"})
    documents = [r for name in ("array-declarations.json","xml-declarations.json")
                 for r in json.loads((sources/name).read_bytes())]
    assert len(documents) == 2
    prepare_documents(sources, app, sorted({r["group"] for r in documents}))
    write_aggregates(sources, only={
        "org.jooq.Field.countDistinct.f4bf3631ee7898b6dde52adb",
        "org.jooq.impl.DSL.corr.37eea4c55b40b1b0ffd61229",
        "org.jooq.impl.DSL.listAgg.90da23e48a3ada37c4a56299",
        "org.jooq.impl.DSL.percentileCont.fb2195b82cfcc7056f33627e",
    })
    aggregates = json.loads((sources / "aggregate-factories.json").read_bytes())
    assert len(aggregates) == 7
    prepare_aggregates(sources, app, sorted({r["group"] for r in aggregates}))
    write_document_operands(sources, only={
        "org.jooq.impl.QOM.JSONGetAttribute.$attribute.a8d497b66d84f7412ed6fbc8",
        "org.jooq.impl.QOM.JSONBGetElement.$index.22b02aa6f318bb8e3fbc2463",
        "org.jooq.impl.QOM.JSONValue.$path.632e73d71da68bbf0667dc19",
        "org.jooq.impl.QOM.JSONArrayLength.$field.44acf923118703e7ba5c0027",
        "org.jooq.impl.QOM.JSONKeyExists.$key.28ead7658f6abec386d2d56c",
    })
    operands = json.loads((sources / "document-operands.json").read_bytes())
    assert len(operands) == 5
    prepare_document_operands(sources, app, sorted({r["group"] for r in operands}))
    write_document_functions(sources, only={
        "org.jooq.impl.DSL.jsonGetElement.2d3c37fb8ab24f534e362435",
        "org.jooq.impl.DSL.jsonArrayLength.37987ca7bf83e05a58e265f4",
        "org.jooq.impl.DSL.jsonSet.07e7bd8cb5e0ef9edb41983e",
    })
    functions = json.loads((sources / "document-functions.json").read_bytes())
    prepare_document_operands(sources, app, sorted({r["group"] for r in functions}), "document-functions.json", "DocumentFunctionChecks")
    write_document_models(sources, only={
        "org.jooq.impl.QOM.JSONValue.$onEmptyDefault.a1d469cde0a4420064e809e3",
        "org.jooq.impl.QOM.JSONArray.$fields.9a9ff0689ea7b15e251c54bf",
        "org.jooq.impl.QOM.JSONObjectAgg.$entry.6de92570328da44ab559c1e4",
        "org.jooq.impl.DSL.jsonEntry.4eca8664ef97f6d201399bc3",
        "org.jooq.impl.QOM.IsNotJson.$field.82a443b4a0aa10349a8be634",
    })
    models = json.loads((sources / "document-models.json").read_bytes())
    assert len({item["source"] for item in models}) == 5
    prepare_document_operands(sources, app, sorted({item["group"] for item in models}), "document-models.json", "DocumentModelChecks")
    write_windows(sources, only={"org.jooq.WindowRowsStep.rowsBetweenPreceding.4553caa1cff0b0ecb4b72b80"})
    write_analytics(sources, "E00", {"org.jooq.AggregateFilterStep.filterWhere.695325f8c7577ce431d6b9c1"})
    write_analytics(sources, "E10", {"org.jooq.impl.DSL.rowNumber.39b4d4628737fc0a13b79658"})
    windows = [row for path in ("window-frame-sources.json", "e00-analytic-sources.json", "e10-analytic-sources.json")
               for row in json.loads((sources / path).read_bytes())]
    prepare_windows(sources, app, sorted({r["group"] for r in windows}))
    write_operators(sources, only={
        "org.jooq.impl.QOM.UOperator1.$constructor.ae522cfac20fbb40bc0e81f5",
        "org.jooq.impl.QOM.UOperator8.$constructor.da6a7292684f01061e988a9e",
    })
    write_fragments(sources, only_families=("Sqlite",), only={
        "org.jooq.CreateTableStorageStep.storage.597c4ea9e043f010b82f532f",
        "org.jooq.impl.DSL.list.188e0e9b38f4afa12cdba3a8",
        "org.jooq.impl.DSL.raw.d40ad2566896675fcd9d1a14",
    })
    declared_models = prepare_operators_and_fragments(sources, app)
    assert len(declared_models) == 5
    write_text_functions(sources, only={
        "org.jooq.Field.concat.415c79655e658eca2fa8414a",
        "org.jooq.impl.DSL.concatWs.491244dfe918f14106e733c8",
        "org.jooq.impl.DSL.md5.c24259eb21a9032d460e1291",
        "org.jooq.impl.DSL.regexpReplaceFirst.9e5ea99b7c14ad4141e8fd08",
    })
    text_functions = prepare_text_functions(sources, app)
    text_reasons = {"scalar.md5": "sqlite.digest.md5-unavailable",
                    "scalar.regexpReplaceFirst": "sqlite.regex.replacement-unavailable"}
    expected_rejections = {row["method"]: text_reasons[row["operation"]] for row in text_functions
                           if row["operation"] in text_reasons}
    expected_rejections.update({row["method"]: "pattern.similar" for row in unavailable})
    for row in controls + text_functions:
        if row["method"] not in expected_rejections:
            continue
        path = app / (row["group"] + ".cs")
        text = path.read_text()
        signature = f'    internal static int {row["method"]}('
        assert text.count(signature) == 2
        path.write_text(text.replace(signature, auto_attribute + signature, 1))
    shutil.copyfile(config, app / "NuGet.Config")
    (app / "Consumer.csproj").write_text(f"""<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>
<OutputType>Exe</OutputType><TargetFramework>net11.0</TargetFramework><Nullable>enable</Nullable>
<ImplicitUsings>enable</ImplicitUsings><WarningsAsErrors>CS8620</WarningsAsErrors></PropertyGroup><ItemGroup>
<PackageReference Include="Korda.Orm" Version="[{version}]"/></ItemGroup></Project>""")
    (app / "Program.cs").write_text("""using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;
[assembly: SqlPrecompile(SqlPrecompilePolicy.Require)]
using var connection = new SqliteConnection("Data Source=:memory:");
connection.Open();
AggregateInputRows.Prepare(connection, DatabaseFamily.Sqlite);
foreach (int limit in new[] {32766, 41})
{
    var profile = SqliteProfile.Create(limit);
    await using var session = OrmSession.Borrow(connection, profile, new SqliteServices(profile, SqliteServices.DefaultCodecs));
    ValueCastCases.Run(connection, session, profile.Family, limit == 41);
    PatternCaseConsumer.Run(session, profile.Family, limit == 41);
    ConditionConsumer.Run(connection, session, profile.Family, limit == 41);
    ArrayXmlConsumer.Run(session, profile.Family);
    AggregateFactoryConsumer.Verify(session, profile.Family);
    DocumentOperandChecks.Verify(session, profile.Family);
    DocumentFunctionChecks.Verify(session, profile.Family);
    DocumentModelChecks.Verify(session, profile.Family);
    WindowSourceConsumer.Run(connection, session, profile.Family, limit == 41);
    TextFunctionChecks.Run(session, profile.Family, limit == 41);
    OperatorFragmentSourceChecks.Run(connection, session, profile.Family, limit == 41);
}
""")
    run("dotnet", "run", "-c", "Release", "--project", app / "Consumer.csproj", "-p:KordaOrmPrecompileMode=Auto", env=env)
    pointer, = (app / "obj").rglob("KordaOrm/current.json")
    manifest = pointer.parent / "generations" / json.loads(pointer.read_bytes())["inputHash"] / "manifest.json"
    sites = json.loads(manifest.read_bytes())["sites"]
    seed, = [site for site in sites if Path(site["source"]["logicalPath"]).name == "ConditionConsumer.cs"]
    assert seed["classification"] == "RuntimeExplicit"
    declarations = [site for site in sites if site is not seed]
    expected = len(rows) + len(controls) + len(booleans) + len(documents) + len(aggregates) + len(operands) + len(functions) + len(models) + len(windows) + len(declared_models) + len(text_functions) + 1
    rejected = [site for site in declarations if site["classification"] == "RuntimeProfileUnknown"]
    rejected_names = set()
    for site in rejected:
        loc = site["source"]
        line = (app / loc["logicalPath"]).read_text().splitlines()[loc["startLine"] - 1]
        method, = [method for method in expected_rejections if method + "(" in line]
        rejected_names.add(method)
        assert site["missReasons"] == ["ORMPC027"] and not site["templates"]
        candidate, = site["candidates"]
        assert candidate["rejectionReason"] == expected_rejections[method], candidate
    assert rejected_names == expected_rejections.keys() and len(rejected) == len(expected_rejections)
    assert sum(site["classification"] == "Compiled" for site in declarations) == expected - len(rejected)
    assert sum(site["classification"] == "RuntimeExplicit" for site in declarations) == expected
    # Require must report those exact original sites and preserve the last valid generation.
    accepted = pointer.read_bytes()
    result = subprocess.run(["dotnet", "build", app / "Consumer.csproj", "-c", "Release", "--no-restore", "-m:1",
                             "-p:KordaOrmPrecompileMode=Require"], env=env, stdout=subprocess.PIPE,
                            stderr=subprocess.STDOUT, text=True)
    errors = [line for line in result.stdout.splitlines() if ": error " in line]
    assert result.returncode and errors and all("error ORMPC027:" in line for line in errors), result.stdout
    locations = [f'{site["source"]["logicalPath"]}({site["source"]["startLine"]},' for site in rejected]
    assert all(any(location in error for error in errors) for location in locations), result.stdout
    assert all(any(location in error for location in locations) for error in errors), result.stdout
    assert pointer.read_bytes() == accepted
