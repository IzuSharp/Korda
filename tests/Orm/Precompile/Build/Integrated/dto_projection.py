"""Verify mixed-carrier DTOs and row queries through the installed precompiler, generated mapper and SQLite."""
from collections import Counter
import json
import re
from pathlib import Path
import shutil
import subprocess

import finite_queries
import operator_positions
import conditionals
import schema_members
import scoped_collections
import wide_nested_projections
import nested_budgets
import nested_captures
import nested_phases
import nested_scalar_controls
import combined_captures
import nested_shapes
import record_navigation
import text_patterns


SQLITE_DOCUMENT_TABLES = {
    "CapturedJsonTable", "CapturedBinaryTable", "CapturedXmlTable",
    "DocumentTableValue", "BinaryTableOrdinal", "XmlTableValue",
}


def prepare_frontend_captures(app):
    text = Path(__file__).with_name("FrontendCaptureQueries.cs.txt").read_text()
    (app / "CompiledFrontendCaptures.cs").write_text(text)
    (app / "OrdinaryFrontendCaptures.cs").write_text(text.replace("internal static class CompiledFrontendCaptures",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Ordinary capture control.")] internal static class OrdinaryFrontendCaptures'))
    shutil.copy2(Path(__file__).with_name("FrontendCaptureConsumer.cs.txt"), app / "FrontendCaptureConsumer.cs")


def prepare_ordered_dto(app):
    queries = Path(__file__).with_name("OrderedDtoQueries.cs.txt").read_text()
    (app / "OrderedDtoQueries.cs").write_text(queries)
    (app / "OrdinaryOrderedDtoQueries.cs").write_text(queries.replace("internal static class OrderedDtoQueries",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Ordinary ordered DTO control.")] internal static class OrdinaryOrderedDtoQueries'))
    shutil.copy2(Path(__file__).with_name("OrderedDtoConsumer.cs.txt"), app / "OrderedDtoConsumer.cs")


def verify_ordered_dto(manifest):
    for filename, classification in (("OrderedDtoQueries.cs", "Compiled"), ("OrdinaryOrderedDtoQueries.cs", "RuntimeExplicit")):
        site, = [s for s in manifest["sites"] if s["source"]["logicalPath"] == filename]
        assert site["classification"] == classification and site["bindingIds"][0] == "execution.first", site


def prepare_rebound_queries(app):
    text = Path(__file__).with_name("ReboundQueries.cs.txt").read_text()
    (app / "ReboundQueries.cs").write_text(text)
    (app / "OrdinaryReboundQueries.cs").write_text(text.replace("internal static class ReboundQueries",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Ordinary query replacement control.")] internal static class OrdinaryReboundQueries'))
    shutil.copy2(Path(__file__).with_name("ReboundConsumer.cs.txt"), app / "ReboundConsumer.cs")


def verify_rebound_queries(manifest):
    for filename, classification in (("ReboundQueries.cs", "Compiled"), ("OrdinaryReboundQueries.cs", "RuntimeExplicit")):
        entries = [site for site in manifest["sites"] if site["source"]["logicalPath"] == filename]
        assert len(entries) == 2 and all(site["classification"] == classification and
            site["bindingIds"] == (["select.projection", "atom.a02.value", "execution.single"] if classification == "Compiled" else ["execution.single"]) for site in entries), entries


def verify_frontend_captures(manifest):
    for source, classification in (("CompiledFrontendCaptures.cs", "Compiled"), ("OrdinaryFrontendCaptures.cs", "RuntimeExplicit")):
        sites = [s for s in manifest["sites"] if s["source"]["logicalPath"] == source]
        endpoints = [s["bindingIds"][0] for s in sites]
        expected = ["execution.single"] * 7 + ["execution.first"]
        if classification == "RuntimeExplicit":
            expected += ["execution.bind", "execution.render"]
        assert endpoints == expected and all(s["classification"] == classification for s in sites), sites


def prepare_nested_api(app):
    fixtures = Path(__file__).parent
    shutil.copyfile(fixtures / "NestedApiConsumer.cs.txt", app / "NestedApiConsumer.cs")
    queries = (fixtures / "NestedApiQueries.cs.txt").read_text()
    (app / "NestedApiQueries.cs").write_text(queries)
    (app / "OrdinaryNestedApi.cs").write_text(queries.replace("internal static class NestedApiQueries",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Compare nested rows and collection policies.")]\ninternal static class OrdinaryNestedApi'))


def verify(root, config, version, env, run):
    app = root / "dto-projection"
    app.mkdir()
    shutil.copy2(config, app / "NuGet.Config")
    shutil.copy2(Path(__file__).with_name("DtoProjectionConsumer.cs.txt"), app / "Program.cs")
    shutil.copy2(Path(__file__).with_name("MixedIntegerProjection.cs.txt"), app / "MixedIntegerProjection.cs")
    shutil.copy2(Path(__file__).with_name("RowComparisonConsumer.cs.txt"), app / "RowComparisonConsumer.cs")
    prepare_nested_api(app)
    scoped_collections.prepare(app)
    wide_nested_projections.prepare(app)
    nested_budgets.prepare(app)
    nested_captures.prepare(app)
    nested_phases.prepare(app)
    nested_scalar_controls.prepare(app)
    combined_captures.prepare(app)
    nested_shapes.prepare(app)
    prepare_frontend_captures(app)
    prepare_ordered_dto(app)
    prepare_rebound_queries(app)
    finite_queries.prepare(app)
    queries = Path(__file__).with_name("RowComparisonQueries.cs.txt").read_text()
    # SQLite has no document-table routes. Auto preserves the ordinary diagnostics
    # and evaluation order for those six sites in this otherwise Require-only fixture.
    methods = "|".join(sorted(SQLITE_DOCUMENT_TABLES))
    compiled_queries, count = re.subn(
        rf"^(    internal static [^ ]+ (?:{methods})\()", r"    [SqlPrecompile(SqlPrecompilePolicy.Auto)]\n\1",
        queries, flags=re.MULTILINE)
    assert count == len(SQLITE_DOCUMENT_TABLES)
    (app / "CompiledRows.cs").write_text(compiled_queries)
    (app / "OriginalRows.cs").write_text(queries.replace("internal static class CompiledRows",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary row comparison control.")]\ninternal static class OriginalRows'))
    shutil.copy2(Path(__file__).with_name("TemporalConsumer.cs.txt"), app / "TemporalConsumer.cs")
    temporal = Path(__file__).with_name("TemporalQueries.cs.txt").read_text()
    (app / "CompiledTemporalQueries.cs").write_text(temporal)
    (app / "OrdinaryTemporalQueries.cs").write_text(temporal.replace("internal static class CompiledTemporalQueries",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary temporal control.")]\ninternal static class OrdinaryTemporalQueries'))
    (app / "RequireByDefault.cs").write_text("[assembly: Korda.Orm.SqlPrecompile(Korda.Orm.SqlPrecompilePolicy.Require)]")
    shutil.copyfile(Path(__file__).with_name("MembershipConsumer.cs.txt"), app / "MembershipConsumer.cs")
    membership = Path(__file__).with_name("MembershipQueries.cs.txt").read_text()
    (app / "CompiledMembershipQueries.cs").write_text(materialized_sources(membership))
    (app / "OrdinaryMembershipQueries.cs").write_text(membership.replace("internal static class CompiledMembershipQueries",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary membership control.")]\ninternal static class OrdinaryMembershipQueries'))
    operator_positions.prepare(app)
    conditionals.prepare(app)
    schema_members.prepare(app)
    record_navigation.prepare(app)
    text_patterns.prepare(app)
    project = app / "App.csproj"
    project.write_text(f"""<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net11.0</TargetFramework><OutputType>Exe</OutputType>
<RuntimeIdentifier>linux-x64</RuntimeIdentifier><PublishAot>true</PublishAot><Nullable>enable</Nullable>
<ImplicitUsings>enable</ImplicitUsings><KordaOrmPrecompileMode>Auto</KordaOrmPrecompileMode><DefineConstants>$(DefineConstants);KORDA_ORM_SQLITE_FIXTURE</DefineConstants></PropertyGroup>
<ItemGroup><PackageReference Include="Korda.Orm" Version="[{version}]" /></ItemGroup></Project>""")
    run("dotnet", "publish", project, "-c", "Release", "-m:1", env=env)
    verify_published(app, env)


def materialized_sources(source):
    # The materialized rows come from ordinary dynamic projections. Their consumers
    # still must produce compiled templates and are counted individually below.
    for name in ("PhysicalRecord", "LiteralRecord"):
        declaration = "    internal static bool? " + name + "("
        assert source.count(declaration) == 1
        source = source.replace(declaration, "    [SqlPrecompile(SqlPrecompilePolicy.Auto)]\n" + declaration)
    return source


def verify_membership(app, sites, profiles):
    source = (app / "CompiledMembershipQueries.cs").read_text().splitlines()
    operations = {
        "Raw": "atom.a05.in", "Nullable": "atom.a05.notIn", "Empty": "atom.a05.notIn",
        "Frozen": "atom.a05.in", "FrozenEmpty": "atom.a05.notIn", "Staged": "atom.a05.and.upper",
        "Declared": "atom.a05.in", "DeclaredEmpty": "atom.a05.notIn", "Combined": "atom.a05.notIn",
        "PhysicalRecord": "model.a05.fieldoperations.in", "LiteralRecord": "model.a05.fieldoperations.notin",
        "NoRecords": "model.a05.fieldoperations.notin",
        "NestedEmpty": "atom.a05.in", "NestedValues": "atom.a05.in",
    }
    found = []
    for site in sites:
        line = site["source"]["startLine"]
        method = next(text.split("bool? ")[1].split("(")[0] for text in reversed(source[:line])
                      if "internal static bool? " in text)
        assert len(site["templates"]) == profiles, (method, site["templates"])
        if "Sql.SelectDynamic" in source[line - 1]:
            assert method in {"PhysicalRecord", "LiteralRecord"}
            continue
        assert operations[method] in site["bindingIds"], (method, site["bindingIds"])
        found.append(method)
    assert sorted(found) == sorted(operations), found


def verify_published(app, env):
    native = app / "bin/Release/net11.0/linux-x64/publish/App"
    runtime_id, combined_id, row_identity, nested_ids, grouped_id = subprocess.check_output([native], env=env, text=True).splitlines()
    obj = app / "obj/Release/net11.0/linux-x64"
    store = obj / "KordaOrm"
    current = json.loads((store / "current.json").read_bytes())
    manifest = json.loads((store / "generations" / current["inputHash"] / "manifest.json").read_bytes())
    verify_frontend_captures(manifest)
    verify_ordered_dto(manifest)
    verify_rebound_queries(manifest)
    finite_queries.verify_manifest(manifest)
    operator_positions.verify_manifest(app, manifest, 1)
    conditionals.verify_manifest(app, manifest)
    schema_members.verify_manifest(app, manifest)
    record_navigation.verify_manifest(app, manifest)
    text_patterns.verify_manifest(app, manifest)
    source = (app / "CompiledRows.cs").read_text().splitlines()
    fallbacks = [s for s in manifest["sites"] if s["source"]["logicalPath"] == "CompiledRows.cs"
                 and s["classification"] == "RuntimeProfileUnknown"]
    methods = {next(name for name in SQLITE_DOCUMENT_TABLES if name + "(" in
                    next(line for line in reversed(source[:s["source"]["startLine"]]) if "internal static " in line))
               for s in fallbacks}
    assert methods == SQLITE_DOCUMENT_TABLES and len(fallbacks) == len(methods)
    assert all(not s["templates"] and any(d["code"] == "ORMPC027" for d in s["diagnostics"]) for s in fallbacks)
    scoped_collections.check(manifest)
    wide_nested_projections.check(manifest)
    nested_budgets.check(manifest)
    nested_captures.check(manifest)
    nested_phases.check(manifest)
    nested_scalar_controls.check(manifest, grouped_ids=[grouped_id])
    combined_captures.check(manifest, runtime_ids={"Captures": combined_id})
    nested_shapes.check(manifest, dict(pair.split("=", 1) for pair in nested_ids.split()))
    for filename, classification in (("NestedApiQueries.cs", "Compiled"), ("OrdinaryNestedApi.cs", "RuntimeExplicit")):
        nested = [s for s in manifest["sites"] if s["source"]["logicalPath"] == filename]
        assert len(nested) == 5 and all(s["classification"] == classification and
            len(s["templates"]) == (1 if classification == "Compiled" else 0) for s in nested)
    verified_sources = {
        "NestedApiQueries.cs",
        "ScopedCollections.cs",
        "WideNestedQueries.cs",
        "BudgetedCollections.cs",
        "CapturedNestedCollection.cs",
        "SharedNestedHandle.cs",
        "NestedPhaseQueries.cs",
        "NestedScalarMultiplicity.cs",
        "NestedGroupedConversion.cs",
        "CombinedNestedCaptures.cs",
        "CompiledOperatorQueries.cs",
        "CompiledTextPatterns.cs",
        "CompiledConditionals.cs",
        "CompiledSchemaMembers.cs",
        "CompiledRecordNavigation.cs",
        "CompiledFrontendCaptures.cs",
        "OrderedDtoQueries.cs",
        "ReboundQueries.cs",
        "FiniteQueries.cs",
    }
    sites = [s for s in manifest["sites"] if s["classification"] == "Compiled" and s["source"]["logicalPath"] not in verified_sources]
    membership = [s for s in sites if s["source"]["logicalPath"] == "CompiledMembershipQueries.cs"]
    verify_membership(app, membership, 1)
    sites = [s for s in sites if s not in membership]
    temporal = [s for s in sites if s["source"]["logicalPath"].endswith("CompiledTemporalQueries.cs")]
    assert len(temporal) == 21 and all(len(s["templates"]) == 1 for s in temporal)
    assert sum("temporal.extract" in s["bindingIds"] for s in temporal) == 9
    assert any({"scalar.epochLarge", "model.scalar.getExtractDatePart"} <= set(s["bindingIds"]) for s in temporal)
    assert any({"temporal.timestampAdd", "model.scalar.withDateAddDatePart"} <= set(s["bindingIds"]) for s in temporal)
    captured_unit = [s for s in temporal if {"scalar.localTime", "model.scalar.getExtractDatePart"} <= set(s["bindingIds"])]
    assert len(captured_unit) == 1
    assert sum("clock.currentLocalDateTime" in s["bindingIds"] for s in temporal) == 1
    assert any("model.scalar.withDateAddDatePart" in s["bindingIds"] for s in temporal)
    sites = [s for s in sites if s not in temporal]
    keyed = [site for site in sites if "row.record-key" in site["bindingIds"]]
    assert len(keyed) == 1 and len(keyed[0]["templates"]) == 1
    sites = [site for site in sites if site not in keyed]
    options = [site for site in sites if "metadata.sequence.replace-options" in site["bindingIds"]]
    assert len(options) == 1 and len(options[0]["templates"]) == 1
    sites = [site for site in sites if site not in options]
    rows_source = (app / "CompiledRows.cs").read_text().splitlines()
    declared_operations = {
        "NumericFields.Add(right: right, left: Sql.Value(left))": "arithmetic.add",
        "NumericFields.Divide(Sql.Value(left), right)": "arithmetic.divide",
        ".Between(upper: high, lower: low)": "atom.a05.between",
        ".Between(upper: high, lower: read())": "atom.a05.between",
    }
    for expression, operation in declared_operations.items():
        matches = [site for site in sites if site["source"]["logicalPath"] == "CompiledRows.cs" and
            expression in "\n".join(rows_source[site["source"]["startLine"] - 1:site["source"]["endLine"]])]
        assert len(matches) == 1 and operation in matches[0]["bindingIds"] and len(matches[0]["templates"]) == 1, expression
        assert {"execution.render", "execution.render-and-bind"}.intersection(matches[0]["bindingIds"])
        sites.remove(matches[0])
    enum_indices = [site for site in sites if "enum.index" in site["bindingIds"]]
    assert len(enum_indices) == 2 and all(len(site["templates"]) == 1 for site in enum_indices)
    sites = [site for site in sites if site not in enum_indices]
    sequences = [site for site in sites if "sequence.declaration" in site["bindingIds"]]
    assert len(sequences) == 1 and len(sequences[0]["templates"]) == 1
    sites = [site for site in sites if site not in sequences]
    decimal_float = [site for site in sites if "value.decfloat" in site["bindingIds"]]
    assert len(decimal_float) == 4 and all(len(site["templates"]) == 1 for site in decimal_float)
    qualifier_ids = {"model.n04.udtpathfield.read-getqualifier", "model.n04.udtpathtablefield.read-getqualifier"}
    qualifiers = [site for site in sites if qualifier_ids.intersection(site["bindingIds"])]
    assert len(qualifiers) == 2 and all(len(site["templates"]) == 1 for site in qualifiers)
    assert {op for site in qualifiers for op in site["bindingIds"] if op in qualifier_ids} == qualifier_ids
    sites = [site for site in sites if site not in qualifiers]
    composites = [site for site in sites if "model.n04.composite.declare" in site["bindingIds"]]
    assert len(composites) == 2 and all(len(site["templates"]) == 1 for site in composites)
    assert sum("composite.hierarchy" in site["bindingIds"] for site in composites) == 1
    sites = [site for site in sites if site not in decimal_float and site not in composites]
    ordered_json = [site for site in sites if "document.aggregate-order" in site["bindingIds"]]
    assert len(ordered_json) == 3 and all(len(site["templates"]) == 1 for site in ordered_json)
    sites = [site for site in sites if site not in ordered_json]
    serialized = [site for site in sites if "document.xml-lexical" in site["bindingIds"] or "value.serialized-data" in site["bindingIds"]]
    assert len(serialized) == 3 and all(len(site["templates"]) == 1 for site in serialized)
    assert sum("value.serialized-data" in site["bindingIds"] for site in serialized) == 1
    sites = [site for site in sites if site not in serialized]
    xml = [s for s in sites if any(op.startswith("model.e14.") for op in s["bindingIds"])]
    assert len(xml) == 3 and all(len(site["templates"]) == 1 for site in xml)
    assert sum("model.e14.xmlexists.read-passingmechanism" in site["bindingIds"] for site in xml) == 2
    assert any("model.e14.xmlelement.read-attributes" in site["bindingIds"] for site in xml)
    sites = [site for site in sites if site not in xml]
    value_types = [s for s in sites if "model.e13.jsonvalue.read-type" in s["bindingIds"]]
    assert len(value_types) == 2 and all("model.e13.jsonvalue.replace-type" in s["bindingIds"] for s in value_types)
    sites = [s for s in sites if s not in value_types]
    for call, operation in (("FieldOperations.Between(upper:", "atom.a05.between"), ('Sql.Literal("oak").CompareWith', "atom.a05.compare")):
        matching = [site for site in sites if site["source"]["logicalPath"] == "CompiledRows.cs" and
                    call in "\n".join(rows_source[site["source"]["startLine"] - 1:site["source"]["endLine"]])]
        assert len(matching) == 1 and operation in matching[0]["bindingIds"] and len(matching[0]["templates"]) == 1, call
        sites.remove(matching[0])
    scalar_comparisons = [
        {"atom.a05.and.upper"},
        {"atom.a01.field.condition", "atom.a05.between"},
        {"model.a05.predicatemodel.withquantifier.query"},
        {"model.a05.predicatemodel.withnulltestfield"},
        {"model.a05.operatormetadata.inverse", "model.a05.operatormetadata.tokeyword"},
        {"atom.a05.any", "atom.a05.eq.quantified"},
        {"model.a05.predicatemodel.witharray.array"},
        {"model.a05.predicatemodel.getinlist", "model.a00.sqlmodellist.at"},
        {"model.a05.predicatemodel.withexistsquery", "model.a00.query-operand.columns"},
    ]
    for required in scalar_comparisons:
        matching = [site for site in sites if required <= set(site["bindingIds"])]
        assert len(matching) == 1 and len(matching[0]["templates"]) == 1, required
        sites.remove(matching[0])
    document_access = [s for s in sites if any(op.startswith(("document.json-get-", "document.jsonb-get-")) for op in s["bindingIds"])]
    assert len(document_access) == 9 and all(len(s["templates"]) == 1 for s in document_access)
    selected = {op for s in document_access for op in s["bindingIds"] if op.startswith("model.e13.")}
    assert selected == {"model.e13.jsongetattributeastext.replace-attribute", "model.e13.jsonbgetelementastext.replace-index",
                        "model.e13.jsonbgetelementastext.read-index", "model.e13.jsongetattributeastext.read-attribute"}
    sites = [s for s in sites if s not in document_access]
    document_changes = [s for s in sites if set(s["bindingIds"]) & {
        "document.json-keys", "document.json-set", "document.json-replace", "document.json-insert", "document.json-remove",
        "model.e13.jsonbreplace.replace-value", "model.e13.jsonbinsert.read-value"}]
    assert len(document_changes) == 9 and all(len(s["templates"]) == 1 for s in document_changes)
    assert any({"model.e13.jsonbreplace.replace-value", "model.e13.jsonbreplace.read-value"} <= set(s["bindingIds"]) for s in document_changes)
    assert any("model.e13.jsonbinsert.read-value" in s["bindingIds"] for s in document_changes)
    sites = [s for s in sites if s not in document_changes]
    document_queries = [s for s in sites if "document.json-query" in s["bindingIds"]]
    assert len(document_queries) == 4 and all(len(s["templates"]) == 1 for s in document_queries)
    assert any({"model.e13.jsonquery.read-type", "model.e13.jsonquery.replace-type"} <= set(s["bindingIds"]) for s in document_queries)
    assert any({"model.e13.jsonquery.read-path", "model.e13.jsonquery.replace-path"} <= set(s["bindingIds"]) for s in document_queries)
    sites = [s for s in sites if s not in document_queries]
    documents = [s for s in sites if any(op.startswith(("document.json-", "model.e13.json")) for op in s["bindingIds"])]
    assert len(documents) == 10 and all(len(s["templates"]) == 1 for s in documents)
    assert any("model.e13.jsonarrayquery.replace-select" in s["bindingIds"] for s in documents)
    assert any("model.e13.jsonobjectagg.replace-entry" in s["bindingIds"] for s in documents)
    sites = [s for s in sites if s not in documents]
    arrays = [s for s in sites if "array.construct" in s["bindingIds"]]
    assert len(arrays) == 2 and any("array.append" in s["bindingIds"] for s in arrays)
    assert all(len(s["templates"]) == 1 for s in arrays)
    sites = [s for s in sites if s not in arrays]
    combined_windows = [site for site in sites if "execution.render-and-bind" in site["bindingIds"]]
    assert len(combined_windows) == 1 and "window.lag.windowArgs" in combined_windows[0]["bindingIds"]
    sites = [site for site in sites if site not in combined_windows]
    explicit_windows = [site for site in sites if "window.definition" in site["bindingIds"] and "execution.bind" in site["bindingIds"]]
    assert len(explicit_windows) == 1 and "window.lag.windowArgs" in explicit_windows[0]["bindingIds"]
    sites = [site for site in sites if site not in explicit_windows]
    captured_windows = [site for site in sites if "window.definition" in site["bindingIds"] and "select.from" not in site["bindingIds"]]
    assert len(captured_windows) == 3 and all("Korda.Orm.Compilation.CompiledSqlValues.FromCaptured" in site["replay"]["recipeIds"] for site in captured_windows)
    assert {op for site in captured_windows for op in site["bindingIds"]
            if op in ("window.lag.windowArgs", "window.lead.windowArgs")} == {"window.lag.windowArgs", "window.lead.windowArgs"}
    sites = [site for site in sites if site not in captured_windows]
    windows = [site for site in sites if "window.definition" in site["bindingIds"]]
    assert len(windows) == 4 and all("select.from" in site["bindingIds"] for site in windows)
    assert {operation for site in windows for operation in site["bindingIds"]
            if operation in ("window.rowNumber", "window.firstValue", "window.lag.windowArgs")} == {"window.rowNumber", "window.firstValue", "window.lag.windowArgs"}
    framed, = [site for site in windows if "window.firstValue" in site["bindingIds"]]
    assert "Korda.Orm.WindowFrameStart.And" in framed["replay"]["recipeIds"]
    sites = [site for site in sites if site not in windows]
    table_rows = [s for s in sites if {"select.from", "row.compare"} <= set(s["bindingIds"])]
    assert len(table_rows) == 2 and sum("model.n01.tableasfield.read-table" in s["bindingIds"] for s in table_rows) == 1
    sites = [s for s in sites if s not in table_rows]
    rows = [s for s in sites if "row.compare" in s["bindingIds"]]
    assert len(rows) == 21 and all("row.constructor" in s["bindingIds"] for s in rows)
    explicit_pages = [site for site in sites if {"execution.bind", "execution.render"} <= set(site["bindingIds"])
                      and {"query.limit", "query.offset"} & set(site["bindingIds"])]
    assert len(explicit_pages) == 4
    frozen_pages = [site for site in sites if any(recipe in ("Korda.Orm.Compilation.CompiledSqlReplay.Limit",
                      "Korda.Orm.Compilation.CompiledSqlReplay.Offset") for recipe in site["replay"]["recipeIds"])
                    and not {"query.limit", "query.offset"} <= set(site["bindingIds"])]
    assert len(frozen_pages) == 2
    sites = [site for site in sites if site not in explicit_pages + frozen_pages]
    ranked = [site for site in sites if "order.preference" in site["bindingIds"]]
    assert len(ranked) == 2 and all({"query.seek", "query.order"} <= set(site["bindingIds"]) for site in ranked)
    sites = [site for site in sites if site not in ranked]
    erased = [site for site in sites if "Korda.Orm.SeekOperations.SeekValues" in site["replay"]["recipeIds"]]
    assert len(erased) == 2 and all({"query.seek", "query.order", "atom.a02.literal"} <= set(site["bindingIds"]) for site in erased)
    sites = [site for site in sites if site not in erased]
    ranges = [s for s in sites if "row.range" in s["bindingIds"]]
    nulls = [s for s in sites if "row.null-test" in s["bindingIds"]]
    assert len(ranges) == 10 and len(nulls) == 3
    memberships = [s for s in sites if "row.membership" in s["bindingIds"]]
    assert len(memberships) == 16 and sum("query.seek" in s["bindingIds"] for s in memberships) == 1
    subqueries = [s for s in sites if "row.subquery-compare" in s["bindingIds"] or "row.quantified" in s["bindingIds"]]
    assert len(subqueries) == 4
    components = [s for s in sites if "row.components" in s["bindingIds"]]
    record_fields = [s for s in sites if "model.n01.record.read-field" in s["bindingIds"]]
    assert len(record_fields) == 1 and "row.record" in record_fields[0]["bindingIds"]
    accessors = {"Korda.Orm.SqlRowOperand.Field", "Korda.Orm.ExtendedRowOperations.Size",
                 "Korda.Orm.ExtendedRowOperations.Fields", "Korda.Orm.ExtendedRowOperations.Field2"}
    component_reads = Counter(recipe for site in components for recipe in site["replay"]["recipeIds"] if recipe in accessors)
    assert len(components) == sum(component_reads.values()) and component_reads == {
        "Korda.Orm.SqlRowOperand.Field": 3, "Korda.Orm.ExtendedRowOperations.Size": 2,
        "Korda.Orm.ExtendedRowOperations.Fields": 1, "Korda.Orm.ExtendedRowOperations.Field2": 3,
    }
    variable_fields, = [site for site in components if "Korda.Orm.ExtendedRowOperations.Fields" in site["replay"]["recipeIds"]]
    assert variable_fields["replay"]["recipeIds"][-2:] == ["Korda.Orm.ExtendedRowOperations.Eq", "Korda.Orm.QueryOperations.Where"]
    for operation in ("model.n01.record.read-fieldsrow", "model.n01.record.read-valuesrow"):
        assert sum(operation in s["bindingIds"] for s in components) == 1
    operands = [s for s in components if any(op in s["bindingIds"] for op in ("model.n01.rowisnull.read-field", "model.n01.multisetagg.read-row", "model.n01.multisetsource.read-fields"))]
    assert len(operands) == 3
    overlaps = [s for s in sites if "row.overlaps" in s["bindingIds"]]
    assert len(overlaps) == 1 and sum("model.operator-converse" in s["bindingIds"] for s in sites) == 1
    nested = [s for s in sites if s not in operands and any(op in s["bindingIds"] for op in ("nested.collect", "nested.multiset", "nested.row", "row.static-mapping", "nested.multiset-agg", "nested.multiset-agg-distinct"))]
    assert len(nested) == 21 and len({s["replay"]["resultMappingId"] for s in nested}) == 6
    converted_pages = [s for s in sites if "query.page-count" in s["bindingIds"]]
    assert len(converted_pages) == 2 and all("query.limit" in s["bindingIds"] and
        s["replay"]["recipeIds"].count("Korda.Orm.PageCount.op_Implicit") == 2 for s in converted_pages)
    sites = [s for s in sites if s not in converted_pages]
    raw_pages = [s for s in sites if {"query.limit", "query.offset"} <= set(s["bindingIds"]) and "set.unionall" not in s["bindingIds"]]
    assert len(raw_pages) == 2
    page_metadata = [s for s in sites if "query.fetch-ties.get-limit-with-ties" in s["bindingIds"]]
    assert len(page_metadata) == 1 and {"query.order", "query.limit", "query.fetch-ties"} <= set(page_metadata[0]["bindingIds"])
    sort_metadata = [s for s in sites if "order.directed.term" in s["bindingIds"]]
    assert len(sort_metadata) == 1 and {"order.key.get-sort-order", "order.key.to-keyword", "model.a04.keyword.text"} <= set(sort_metadata[0]["bindingIds"])
    direct_sets = [s for s in sites if "set.unionall" in s["bindingIds"] and s not in nested]
    assert len(direct_sets) == 1 and "query.order" in direct_sets[0]["bindingIds"]
    integers, = [site for site in sites if site["source"]["logicalPath"] == "MixedIntegerProjection.cs"]
    integer_replay = integers["replay"]["recipeIds"]
    assert integer_replay.count("Korda.Orm.FieldOperations.As") == 15
    assert integer_replay.count("Korda.Orm.Compilation.CompiledSqlValues.FromCaptured") == 5
    assert integer_replay.count("Korda.Orm.Sql.Literal") == 10 and integer_replay[-2:] == ["Korda.Orm.Sql.Project", "Korda.Orm.Sql.Select"]
    sites = [s for s in sites if s is not integers and s not in raw_pages + page_metadata + sort_metadata + direct_sets + nested + overlaps + rows + ranges + nulls + memberships + components + record_fields + subqueries]
    assert len(sites) == 8 and len({s["replay"]["resultMappingId"] for s in sites}) == 8
    reading, = (s for s in sites if s["replay"]["resultMappingId"] == row_identity)
    assert {"select.projection", "select.projection-shape", "metadata.a01.field.as", "atom.a01.as", "atom.a02.value", "execution.first"} == set(reading["bindingIds"])
    template, = reading["templates"]
    assert template["templateId"] == runtime_id
    helpers = [(obj / f["ownedRelativePath"]).read_text(encoding="utf-8-sig")
               for f in manifest["generatedFiles"] if f["kind"] == "Plan"]
    assert any("CompiledQuery<Args,global::Reading>" in code and "PreparedParameterWriter<int>" in code for code in helpers)
    assert any("CompiledQuery<Args,global::Total>" in code and "PreparedParameterWriter<int>" in code for code in helpers)
