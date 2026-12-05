"""Reconcile compiler bindings with the complete language catalogue, or stage a local host payload."""

import argparse
from collections import Counter, defaultdict
from hashlib import sha256
import json
import re
from pathlib import Path
import shutil
import sys
import tempfile

REPOSITORY = Path(__file__).resolve().parents[3]
LANGUAGE = REPOSITORY / "tests/Orm/LanguageExpansion"
sys.path.insert(0, str(REPOSITORY))
sys.path.insert(0, str(LANGUAGE))
from eng.orm.catalog import advanced_arrays, advanced_json, advanced_ranges
import source_catalog
from upstream_audit import check as audit_upstream

BINDINGS = REPOSITORY / "src/Orm/Compiler/Catalog/method-bindings.json"


def binding_key(row):
    return (row["Assembly"], row["DeclaringType"], row["MethodName"], row["GenericArity"],
            tuple(zip(row["ParameterTypes"], row["RefKinds"], strict=True)), row["ReturnType"])



def rendering_abi(row):
    # These C07 boundaries consume a query/template. They do not contribute SQL signatures.
    nonquery = {
        "M:Korda.Orm.SqlRenderer.Render(Korda.Orm.SqlStatement,Korda.Orm.SqlProfile,Korda.Orm.RenderShape)":
            ("Rendering", "Korda.Orm.SqlRenderer", "Render", ["Korda.Orm.SqlStatement", "Korda.Orm.SqlProfile", "Korda.Orm.RenderShape"],
             "Korda.Orm.RenderedMutationTemplate", "execution.render"),
        "M:Korda.Orm.SqlRenderer.Render(Korda.Orm.Mutation,Korda.Orm.SqlProfile,Korda.Orm.RenderShape)":
            ("Rendering", "Korda.Orm.SqlRenderer", "Render", ["Korda.Orm.Mutation", "Korda.Orm.SqlProfile", "Korda.Orm.RenderShape"],
             "Korda.Orm.RenderedMutationTemplate", "execution.render"),
        "M:Korda.Orm.SqlRenderer.RenderAndBind(Korda.Orm.Mutation,Korda.Orm.SqlProfile,Korda.Orm.ParameterValues)":
            ("Rendering", "Korda.Orm.SqlRenderer", "RenderAndBind", ["Korda.Orm.Mutation", "Korda.Orm.SqlProfile", "Korda.Orm.ParameterValues"],
             "Korda.Orm.BoundMutation", "execution.render-and-bind"),
        "M:Korda.Orm.RenderedMutationTemplate.Bind(Korda.Orm.ParameterValues)":
            ("Contracts", "Korda.Orm.RenderedMutationTemplate", "Bind", ["Korda.Orm.ParameterValues"], "Korda.Orm.BoundMutation", "execution.bind"),
    }
    if row["DocumentationId"] in nonquery:
        assembly, *expected = nonquery[row["DocumentationId"]]
        return (row["Assembly"] == f"Korda.Orm.{assembly}, Version=0.1.0.0, Culture=neutral, PublicKeyToken=null" and
                [row[key] for key in ("DeclaringType", "MethodName", "ParameterTypes", "ReturnType", "OperationId")] == expected and
                row["GenericArity"] == 0 and row["RefKinds"] == ["none"] * len(row["ParameterTypes"]))
    if row["Assembly"] != "Korda.Orm.Rendering, Version=0.1.0.0, Culture=neutral, PublicKeyToken=null":
        return False
    generic = "`1<!!0>"
    methods = {
        "M:Korda.Orm.SqlRenderer.Render``1(Korda.Orm.Query{``0},Korda.Orm.SqlProfile,Korda.Orm.RenderShape)":
            ("Korda.Orm.SqlRenderer", "Render", ["Korda.Orm.Query" + generic, "Korda.Orm.SqlProfile", "Korda.Orm.RenderShape"],
             "Korda.Orm.RenderedTemplate" + generic, "execution.render"),
        "M:Korda.Orm.SqlRenderer.RenderAndBind``1(Korda.Orm.Query{``0},Korda.Orm.SqlProfile,Korda.Orm.ParameterValues)":
            ("Korda.Orm.SqlRenderer", "RenderAndBind", ["Korda.Orm.Query" + generic, "Korda.Orm.SqlProfile", "Korda.Orm.ParameterValues"],
             "Korda.Orm.BoundCommand" + generic, "execution.render-and-bind"),
        "M:Korda.Orm.TemplateBindingExtensions.Bind``1(Korda.Orm.RenderedTemplate{``0},Korda.Orm.ParameterValues)":
            ("Korda.Orm.TemplateBindingExtensions", "Bind", ["Korda.Orm.RenderedTemplate" + generic, "Korda.Orm.ParameterValues"],
             "Korda.Orm.BoundCommand" + generic, "execution.bind"),
    }
    actual = row["DeclaringType"], row["MethodName"], row["ParameterTypes"], row["ReturnType"], row["OperationId"]
    return (actual == methods.get(row["DocumentationId"]) and row["GenericArity"] == 1 and
            row["RefKinds"] == ["none"] * len(row["ParameterTypes"]))

def verify_source_boundaries(family):
    # The pin exposes a QOM interface for Convert and a no-type implementation file.
    # The similarly named Java conversion utility does not implement this SQL operator.
    if family["FamilyId"] == "E05":
        entries = {row["Id"]: row for row in family["SourceEntries"]}
        for source_id, kind, file in (
                ("qom.Convert", "qom", "QOM.java"),
                ("no-type.impl.ConvertDateTime", "no-type-file", "ConvertDateTime.java")):
            row = entries.get(source_id)
            if (row is None or row["Disposition"] != "source-unavailable" or row["Kind"] != kind or
                    row["File"] != "jOOQ/src/main/java/org/jooq/impl/" + file):
                raise ValueError(f"Incorrect pinned source evidence for {source_id}")
    elif family["FamilyId"] == "X05":
        absent = {"boundary.match-recognize", "boundary.model", "boundary.unpivot"}
        documented = {row["Id"]: row for row in family["SourceEntries"] if row["Kind"] == "documented-boundary"}
        classified_absent = {key for key, row in documented.items() if row["Disposition"] == "absent-in-pin"}
        if classified_absent != absent:
            raise ValueError(f"Incorrect absent-in-pin sources: {sorted(classified_absent ^ absent)}")


DISTINCT_ON_FIELDS = "M:Korda.Orm.QueryOperations.DistinctOn``1(Korda.Orm.Query{``0},Korda.Orm.IField[])"


WINDOW_SPECIFICATION_MEMBERS = {
    "M:Korda.Orm.RelationalOperations.OrderBy(Korda.Orm.WindowSpec,Korda.Orm.SortField[])",
    "M:Korda.Orm.RelationalOperations.PartitionBy(Korda.Orm.WindowSpec,Korda.Orm.IField[])",
}


# The same six field comparators consume a quantified SELECT or a quantified array.
# The array recipe chooses the availability cell from the original array producer.
QUANTIFIED_FIELD_ALIASES = {
    f"M:Korda.Orm.ExtendedRowOperations.{method}``1(Korda.Orm.Field{{``0}},Korda.Orm.{carrier}{{``0}})":
        (f"atom.a05.{method.lower()}.quantified", cells)
    for method in ("Eq", "Ne", "Lt", "Le", "Gt", "Ge")
    for carrier, cells in (
        ("QuantifiedQuery", ("subquery",)),
        ("QuantifiedArray", ("comparison.quantified.fixed-elements", "comparison.quantified.query-array", "comparison.quantified.stored-array")),
    )
}


JSON_RETURNING_METHOD = "M:Korda.Orm.Sql.Returning``2(Korda.Orm.Field{``0},Korda.Orm.SqlType{``1})"
# The public CLR receiver also accepts JSON_VALUE and JSON_QUERY. Each pinned
# constructor step can only produce the corresponding constructor or aggregate.
CONSTRUCTED_RETURNING = {
    "org.jooq.JSONArrayReturningStep": ("jsonarray", "constructed-document"),
    "org.jooq.JSONArrayQueryReturningStep": ("jsonarrayquery", "constructed-document"),
    "org.jooq.JSONObjectReturningStep": ("jsonobject", "constructed-document"),
    "org.jooq.JSONArrayAggReturningStep": ("jsonarrayagg", "aggregate-document"),
    "org.jooq.JSONObjectAggReturningStep": ("jsonobjectagg", "aggregate-document"),
}


def admission_gaps(signature, registered, profile_states):
    operation = signature["OperationId"]
    if not signature["CSharpMethods"]:
        yield "no mapped public CLR method"
    for method in signature["CSharpMethods"]:
        binding = registered.get(source_catalog.public_method_key(method))
        if binding is None:
            yield f"no binding for {method['MethodName']} on {method['DeclaringType']}"
            continue
        cells = {arm["AvailabilityId"] for arm in binding.get("ReceiverOperations", []) if arm["OperationId"] == operation}
        returning = CONSTRUCTED_RETURNING.get(signature["DeclaringType"])
        if operation == "document.returning" and binding["DocumentationId"] == JSON_RETURNING_METHOD and returning:
            receiver, availability = returning
            model = f"model.e13.{receiver}.replace-returning"
            arms = binding.get("ReceiverOperations", [])
            if ({"ReceiverKind": receiver, "OperationId": model, "AvailabilityId": model} not in arms or
                    {"ReceiverKind": "field", "OperationId": operation, "AvailabilityId": "default"} not in arms):
                yield f"missing {receiver} SQL/JSON RETURNING route on {binding['DocumentationId']}"
            for profile, states in profile_states.items():
                if states.get((model, model)) in {None, "Unimplemented"}:
                    yield f"no completed {profile} cell for {model} on {binding['DocumentationId']}"
            cells = {availability}
        if binding["OperationId"] == operation:
            cells.add(binding["AvailabilityId"])
        if operation in {"join.cross-apply", "join.outer-apply"} and binding["OperationId"] == operation:
            # LATERAL rendering depends on the right relation. A TableLike can carry
            # every shape, whereas a name is independent and opaque SQL is not.
            right = binding["ParameterTypes"][1]
            if right in {"Korda.Orm.TableLike", "Korda.Orm.SqlName"}:
                expected = "independent"
            else:
                expected = "correlated-derived"
            if binding["AvailabilityId"] != expected:
                yield f"incorrect APPLY availability for {right} on {binding['DocumentationId']}"
            if right == "Korda.Orm.TableLike":
                cells.update(("independent", "correlated-derived", "correlated-transparent-group", "table-function"))
        if binding["OperationId"] == operation and operation in {"join.model-hint", "join.model-partition"}:
            default, supplied = (("default", "requested-algorithm") if operation == "join.model-hint"
                                 else ("structural", "nonempty-render"))
            if binding["AvailabilityId"] != default:
                yield f"incorrect join model availability on {binding['DocumentationId']}"
            cells.add(supplied)
        if operation == "window.frame" and binding["AvailabilityId"] in {"frame-operand", "direct-offset"}:
            # Bounds and staged endpoints are shared by all three frame units.
            cells.update(("rows", "range", "groups"))
        if operation in binding.get("SourceAliases", []):
            route = QUANTIFIED_FIELD_ALIASES.get(binding["DocumentationId"])
            if (binding["DocumentationId"] == DISTINCT_ON_FIELDS and operation == "join.distinct-on-keys" or
                    binding["DocumentationId"] in WINDOW_SPECIFICATION_MEMBERS and operation == "window.specification-model"):
                cells.add("default")
            else:
                cells.update(route[1] if route and operation == "comparison.quantified" else (operation,))
        if not cells:
            yield f"no route to {operation} on {binding['DocumentationId']}"
        for profile, states in profile_states.items():
            for cell in sorted(cells):
                state = states.get((operation, cell))
                if state in {None, "Unimplemented"}:
                    yield f"no completed {profile} cell for {operation}/{cell} ({state or 'absent'}) on {binding['DocumentationId']}"


def verify_admitted_signatures(signatures, registered, profile_states):
    for signature in signatures:
        problem = next(admission_gaps(signature, registered, profile_states), None)
        if problem is not None:
            raise ValueError(f"ORMPC026 admitted source {signature['Id']} has {problem}")


def write_report(path, report):
    path.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=path.parent) as directory:
        file = Path(directory) / "report.json"
        file.write_bytes(source_catalog.canonical(report))
        file.replace(path)


def inspect(root, binding_path=BINDINGS, *, missing_report=None, pending_sources=None):
    dispositions = source_catalog.verify(root)
    source, source_hash = source_catalog.read(root / "catalog.json")
    bindings, binding_hash = source_catalog.read(binding_path)
    source_catalog.keys(bindings, "FormatVersion", "Bindings")
    source_catalog.require(bindings["FormatVersion"] == 1, "Unknown binding format")
    registered = {}
    doc_ids = set()
    for row in bindings["Bindings"]:
        key = binding_key(row)
        doc = row["Assembly"], row["DocumentationId"]
        if key in registered or doc in doc_ids:
            raise ValueError(f"ORMPC026 duplicate binding {doc}")
        if [r["ParameterOrdinal"] for r in row["ParameterRoles"]] != list(range(len(row["ParameterTypes"]))):
            raise ValueError(f"ORMPC026 invalid parameter map {doc}")
        registered[key] = row
        doc_ids.add(doc)
    operations = defaultdict(set)
    profile_cells = {}
    profile_states = {}
    admitted = []
    planned = []
    operation_families = defaultdict(set)
    method_metadata = {}
    core_names = set()
    dialect_names = set()
    qom_names = set()
    renderer_names = set()
    no_type = Counter()
    families = []
    unfinished = Counter()
    for entry in source["Files"]:
        path = Path(entry["Path"])
        data = json.loads((root / path).read_bytes())
        if path.parts[0] == "profiles":
            profile_states[path.stem] = {(r["OperationId"], r["AvailabilityId"]): r["State"] for r in data["Entries"]}
            profile_cells[path.stem] = set(profile_states[path.stem])
            unfinished[path.stem] = sum(r["State"] == "Unimplemented" for r in data["Entries"])
            continue
        verify_source_boundaries(data)
        for operation in data["Operations"]:
            if missing_report is not None:
                operation_families[operation["OperationId"]].add(data["FamilyId"])
            for method in operation["CSharpMethods"]:
                key = source_catalog.public_method_key(method)
                operations[key].add(operation["OperationId"])
                if missing_report is not None:
                    method_metadata.setdefault(key, method)
        for signature in data["Signatures"]:
            if signature["Disposition"] in {"accepted", "alias"}:
                admitted.append(signature)
            elif pending_sources is not None and signature["Disposition"] == "required-planned":
                planned.append((path.stem, signature))
            owner = signature["DeclaringType"]
            method = signature["Id"][len(owner) + 1:].rsplit(".", 1)[0]
            if owner == "org.jooq.impl.DSL":
                core_names.add(method)
            elif owner.startswith("org.jooq.util."):
                dialect_names.add((owner, method))
        for symbol in data["SourceEntries"]:
            filename = Path(symbol["File"])
            if symbol["Kind"] == "qom":
                qom_names.add(symbol["Symbol"].rsplit(".", 1)[-1])
            elif symbol["Kind"] == "renderer-candidate":
                renderer_names.add(filename.stem)
            elif symbol["Kind"] == "no-type-file":
                no_type[filename.parent.name] += 1
        families.append({"FamilyId": path.stem, "Signatures": [
            {key: row[key] for key in ("Id", "OperationId", "Disposition")} for row in data["Signatures"]]})
    denominator = {
        "CoreMethodNames": len(core_names),
        "DialectOwnerNames": len(dialect_names),
        "DialectOnlyNames": len({method for _, method in dialect_names} - core_names),
        "QomInterfaces": len(qom_names),
        "ExtraRendererFiles": len(renderer_names - qom_names),
        "PublicNoTypeFiles": no_type["jooq"],
        "ImplementationNoTypeFiles": no_type["impl"],
    }
    if tuple(denominator.values()) != (552, 41, 20, 433, 173, 74, 124):
        raise ValueError(f"Unexpected jOOQ declaration, renderer or no-type denominator: {denominator}")
    kinds = ("delete", "insert", "update")
    pairs = [{"ReceiverKind": kind, "OperationId": f"returning.{kind}.fixed", "AvailabilityId": f"returning.{kind}.fixed"}
             for kind in kinds]
    fixed_returning_operations = {entry["OperationId"] for entry in pairs}
    declared_receivers = [
        {"ReceiverKind": member, "OperationId": "pg-type." + family, "AvailabilityId": schema + "." + member.lower()}
        for member, family, schema in (("Cidr", "cidr", "pg_catalog"), ("Citext", "citext", "public"),
                                       ("Hstore", "hstore", "public"), ("Inet", "inet", "pg_catalog"),
                                       ("Int4Range", "range", "pg_catalog"), ("Int8Range", "range", "pg_catalog"), ("Ltree", "ltree", "public"))
    ]
    declared_receivers.append({"ReceiverKind": "Domain", "OperationId": "pg-type.domain", "AvailabilityId": "registered.domain.base"})
    declared_receivers.append({"ReceiverKind": "Enum", "OperationId": "pg-type.enum", "AvailabilityId": "registered.enum.labels"})
    declared_receivers.extend({"ReceiverKind": "Qualified" + family, "OperationId": "pg-type." + family.lower(), "AvailabilityId": "default"}
                              for family in ("Citext", "Hstore", "Ltree"))
    declared_receivers.extend({"ReceiverKind": wire, "OperationId": "pg-type.range", "AvailabilityId": "pg_catalog." + wire}
                              for wire in ("daterange", "numrange", "tsrange", "tstzrange"))
    declared_receivers.append({"ReceiverKind": "ReferenceDomain", "OperationId": "pg-type.domain", "AvailabilityId": "default"})
    declared_receivers.append({"ReceiverKind": "TextEnum", "OperationId": "pg-type.enum", "AvailabilityId": "default"})
    declared_receivers.append({"ReceiverKind": "RegisteredRange", "OperationId": "pg-type.range", "AvailabilityId": "default"})
    declared_receivers.extend({"ReceiverKind": "Registered" + name, "OperationId": "pg-type." + name.lower(), "AvailabilityId": "default"}
                              for name in ("Cidr", "Inet"))
    partial = {}
    builder = "Korda.Orm.DdlBuilder{Korda.Orm.Ddl.Alter,Korda.Orm.Ddl.Table}"
    set_id = f"M:Korda.Orm.DdlOperations.Set``1({builder},Korda.Orm.SqlType{{``0}})"
    rename_ids = {f"M:Korda.Orm.DdlOperations.To({builder},{value})" for value in ("Korda.Orm.SqlName", "System.String")}
    declared_variants = defaultdict(set)
    for cells in profile_cells.values():
        for operation, variant in cells:
            declared_variants[operation].add(variant)
    common_cells = set.intersection(*profile_cells.values())
    single_cells = {operation: variant for operation, variant in common_cells if len(declared_variants[operation]) == 1}
    metadata_names = {
        "M:Korda.Orm.Sql.InsertInto(Korda.Orm.Table,Korda.Orm.IField[])":
            ("insert.target", "insert.target-columns", "mutation.no-result"),
        "M:Korda.Orm.InsertConflictOptions.OnDuplicateKeyIgnore(System.Boolean)":
            ("insert.model-insert-with-on-duplicate-key-ignore", "insert.option-flags", "insert.closed-model"),
        "M:Korda.Orm.InsertConflictOptions.OnDuplicateKeyUpdate(System.Boolean)":
            ("insert.model-insert-with-on-duplicate-key-update", "insert.option-flags", "insert.closed-model"),
        "M:Korda.Orm.SchemaMetadata.GetSchema(Korda.Orm.SqlNamedDeclaration)":
            ("metadata.qualified.getschema", "metadata.qualified.model-schema", "metadata.named-declaration"),
        "M:Korda.Orm.Asterisk.get_Qualifier":
            ("metadata.a01.asterisk.qualifier", "metadata.a01.asterisk.table", "metadata.star"),
        "M:Korda.Orm.FieldOperations.As``1(Korda.Orm.Field{``0},System.String)":
            ("metadata.a01.field.as", "atom.a01.as", "field.alias"),
        "M:Korda.Orm.Sql.Name(Korda.Orm.SqlName,Korda.Orm.SqlName[])":
            ("atom.a01.name", "metadata.a01.name.parts", "metadata.identifier"),
        "M:Korda.Orm.SqlNamedDeclaration.GetName":
            ("metadata.characterset.getname", "metadata.named.getname", "metadata.named-declaration"),
        "M:Korda.Orm.SqlNamedDeclaration.GetQualifiedName":
            ("metadata.named.getqualifiedname", "metadata.named.model-name", "metadata.named-declaration"),
        "M:Korda.Orm.FieldOperations.As``1(Korda.Orm.Field{``0},Korda.Orm.SqlName)":
            ("atom.a01.as", "metadata.a01.field.as", "metadata.closed-field"),
        "M:Korda.Orm.FieldOperations.As``2(Korda.Orm.Field{``0},Korda.Orm.Field{``1})":
            ("atom.a01.as", "metadata.a01.field.as", "metadata.closed-field"),
        "M:Korda.Orm.TableAliases.GetAlias(Korda.Orm.TableLike)":
            ("relation.table-alias-model", "metadata.a01.alias.getalias", "relation.closed-source"),
        "M:Korda.Orm.TableAliases.GetAliased(Korda.Orm.TableLike)":
            ("relation.table-alias-model", "metadata.a01.alias.getaliased", "relation.closed-source"),
    }
    for method in ("Count", "CountLarge", "CountDistinct", "CountLargeDistinct"):
        operation = "aggregate." + method[0].lower() + method[1:]
        metadata_names[f"M:Korda.Orm.Sql.{method}``1(Korda.Orm.Field{{``0}})"] = (operation, operation + ".asterisk", operation + ".result")
    record_origins = {
        "M:Korda.Orm.SqlCompositeConstructor`1.get_Declaration": ("model.n04.udtconstructor.read-udt", "model.n04.udtrecord.read-udt"),
        "M:Korda.Orm.SqlTableRecord`1.get_Table": ("model.n04.tablerecord.read-gettable", "model.n04.qualifiedrecord.read-getqualifier"),
    }
    foreign_key_methods = {
        "M:Korda.Orm.DdlOperations.References``1(Korda.Orm.SqlForeignKey{``0}," + kind + "," + kind + "[])": kind
        for kind in ("Korda.Orm.SqlName", "System.String")
    }
    foreign_key_methods["M:Korda.Orm.DdlOperations.References``1(Korda.Orm.SqlForeignKey{``0},Korda.Orm.Table)"] = "Korda.Orm.Table"
    reference_steps = [f"d07.constraint-foreign-key-references-step{degree}.references" for degree in range(1, 23)]
    row_model_routes = {
        "M:Korda.Orm.AggregateModel.GetAggregateFields``1(Korda.Orm.Field{``0})":
            ("model.e07.getAggregateFields", "window.closed", ["model.e10.getAggregateFields", "model.n01.multisetagg.read-fields"]),
        "M:Korda.Orm.AggregateModel.WithAggregateFields``1(Korda.Orm.Field{``0},System.Collections.Generic.IEnumerable{Korda.Orm.IField})":
            ("model.e07.withAggregateFields", "window.closed", ["model.e10.withAggregateFields", "model.n01.multisetagg.replace-fields"]),
        "M:Korda.Orm.ExtendedRowOperations.GetRow``1(Korda.Orm.Field{``0})":
            ("model.n01.multisetagg.read-row", "row.component-list", ["model.n01.rowasfield.read-row"]),
        "M:Korda.Orm.ExtendedRowOperations.GetNullTestRow(Korda.Orm.Condition)":
            ("model.n01.rowisnull.read-field", "row.component-list", ["model.n01.rowisnotnull.read-field"]),
        "M:Korda.Orm.ExtendedRowOperations.Converse(Korda.Orm.Condition)":
            ("model.operator-converse", "condition.three-valued",
             ["model.a05.extendedrowoperations.converse", *[f"model.n01.row{op}.read-converse" for op in ("ge", "gt", "le", "lt")]]),
    }
    convenience = {row["DocumentationId"]: row for row in (*advanced_arrays.bindings(), *advanced_json.bindings(), *advanced_ranges.bindings())}
    for key, row in registered.items():
        if row["Assembly"].startswith("Korda.Orm.AdvancedTypes,"):
            if row != convenience.pop(row["DocumentationId"], None):
                raise ValueError(f"ORMPC026 invalid advanced convenience binding {row['DocumentationId']}")
            continue
        if row["DocumentationId"] == "M:Korda.Orm.MutationModel.GetWith(Korda.Orm.Mutation)":
            kinds = ("delete", "insert", "merge", "update")
            routes = [{"ReceiverKind": kind, "OperationId": f"{kind}.model-{kind}-get-with", "AvailabilityId": f"{kind}.model-{kind}-get-with"} for kind in kinds]
            expected = {route["OperationId"] for route in routes}
            if (row.get("ReceiverOperations") != routes or row["OperationId"] is not None or row["AvailabilityId"] is not None or
                    row["ResultRuleId"] != "metadata.cte-mutation" or operations.get(key) != expected or
                    any((operation, operation) not in cells for cells in profile_cells.values() for operation in expected)):
                raise ValueError("ORMPC026 invalid mutation WITH inspection receiver routes")
            continue
        row_route = row_model_routes.get(row["DocumentationId"])
        if row_route is not None:
            primary, rule, aliases = row_route
            if (row["OperationId"] != primary or row["AvailabilityId"] != primary or row["ResultRuleId"] != rule or
                    row.get("SourceAliases") != aliases or operations.get(key) != {primary, *aliases} or
                    any((name, name) not in cells for cells in profile_cells.values() for name in (primary, *aliases))):
                raise ValueError("ORMPC026 invalid row model source aliases on " + row["DocumentationId"])
            continue
        reference_kind = foreign_key_methods.get(row["DocumentationId"])
        if reference_kind:
            parameters = ["Korda.Orm.SqlForeignKey`1<!!0>", reference_kind]
            if reference_kind != "Korda.Orm.Table":
                parameters.append(reference_kind + "[]")
            if (row["DeclaringType"] != "Korda.Orm.DdlOperations" or row["MethodName"] != "References" or
                    row["GenericArity"] != 1 or row["RefKinds"] != ["none"] * len(parameters) or
                    row["ParameterTypes"] != parameters or
                    row["ReturnType"] != "Korda.Orm.SqlConstraint" or row["ResultRuleId"] != "ddl.foreign-key" or
                    row["OperationId"] != reference_steps[0] or row["AvailabilityId"] != reference_steps[0] or
                    row.get("SourceAliases") != reference_steps[1:] or operations.get(key) != set(reference_steps) or
                    any((name, name) not in cells for cells in profile_cells.values() for name in reference_steps)):
                raise ValueError("ORMPC026 invalid fixed foreign-key reference source aliases")
            continue
        if row["DeclaringType"] == "Korda.Orm.MergeModelAction" and row["MethodName"] in {
                "GetWhere", "WithWhere", "GetDelete", "WithDelete", "GetUpdateSet", "WithUpdateSet"}:
            name = row["MethodName"]
            action = "with" if name.startswith("With") else "get"
            member = {"Where": "where", "Delete": "delete", "UpdateSet": "update-set"}[name.removeprefix("With").removeprefix("Get")]
            kinds = ["matched", "not-matched", "not-matched-by-source"] if member == "where" else ["matched", "not-matched-by-source"]
            routes = [(k, f"merge.model-merge-{k}-{action}-{member}") for k in kinds]
            expected = [{"ReceiverKind": kind, "OperationId": op, "AvailabilityId": op} for kind, op in routes]
            if (row.get("ReceiverOperations") != expected or row["ReceiverRole"] != "Descriptor" or
                    row["ResultRuleId"] != "merge.action-model" or row["OperationId"] is not None or row["AvailabilityId"] is not None or
                    {op for _, op in routes} != operations.get(key) or any((op, op) not in cells for cells in profile_cells.values() for _, op in routes)):
                raise ValueError("ORMPC026 invalid MERGE action match-category routes " + row["DocumentationId"])
            continue
        if (row["DeclaringType"] == "Korda.Orm.DdlModel" and row["ParameterTypes"][:1] == ["Korda.Orm.SqlConstraint"]
                and row["MethodName"] in {"GetName", "WithName", "GetEnforced", "WithEnforced", "GetFields", "WithFields"}):
            method = row["MethodName"]
            kinds = ["foreignkey", "primarykey", "uniquekey"] if method.endswith("Fields") else ["check", "foreignkey", "primarykey", "uniquekey"]
            routes = [(kind, f"model.d07.{kind}.{method}") for kind in kinds]
            arms = [{"ReceiverKind": kind, "OperationId": op, "AvailabilityId": op} for kind, op in routes]
            if (row.get("ReceiverOperations") != arms or row["OperationId"] is not None or row["AvailabilityId"] is not None or
                    row["ResultRuleId"] != "ddl.constraint-model" or row["ReceiverRole"] != ("Descriptor" if method in ("WithName", "WithEnforced") else "None") or
                    {op for _, op in routes} != operations.get(key) or any((op, op) not in cells for cells in profile_cells.values() for _, op in routes)):
                raise ValueError("ORMPC026 invalid constraint model receivers " + row["DocumentationId"])
            continue
        if row["DocumentationId"] in {"M:Korda.Orm.SqlConstraintMetadata." + name for name in ("get_Constraint", "Enforced", "GetTable")}:
            member = {"get_Constraint": "constraint", "Enforced": "enforced", "GetTable": "gettable"}[row["MethodName"]]
            ids = {kind: f"metadata.{kind}.{member}" for kind in ("check", "key")}
            routes = [{"ReceiverKind": kind, "OperationId": op, "AvailabilityId": op} for kind, op in ids.items()]
            recipe = "Korda.Orm.SqlConstraintMetadata." + row["MethodName"]
            if (row.get("ReceiverOperations") != routes or row["OperationId"] is not None or row["AvailabilityId"] is not None or
                    row["SemanticRecipeId"] != recipe or row["ReplayRecipeId"] != recipe or row["ResultRuleId"] != "metadata.table-shape" or
                    operations.get(key) != set(ids.values()) or any((op, op) not in cells for cells in profile_cells.values() for op in ids.values())):
                raise ValueError("ORMPC026 invalid CHECK or key metadata receiver routes")
            continue
        if row["DocumentationId"] == DISTINCT_ON_FIELDS or row["DocumentationId"] in WINDOW_SPECIFICATION_MEMBERS:
            primary, alias, rule = (("query.distinct-on", "join.distinct-on-keys", "query.closed-filter")
                                    if row["DocumentationId"] == DISTINCT_ON_FIELDS else
                                    ("window.definition", "window.specification-model", "window.closed"))
            if (row["OperationId"] != primary or row["AvailabilityId"] != "default" or row["ResultRuleId"] != rule or
                    row.get("SourceAliases") != [alias] or operations.get(key) != {primary, alias} or
                    any((name, "default") not in cells for cells in profile_cells.values() for name in (primary, alias))):
                raise ValueError("ORMPC026 invalid source alias on " + row["DocumentationId"])
            continue
        if row["DocumentationId"] in QUANTIFIED_FIELD_ALIASES:
            primary, alias_cells = QUANTIFIED_FIELD_ALIASES[row["DocumentationId"]]
            alias = "comparison.quantified"
            if (row["OperationId"] != primary or row["AvailabilityId"] != primary or row["ResultRuleId"] != "comparison.closed" or
                    row.get("SourceAliases") != [alias] or operations.get(key) != {primary, alias} or
                    any((primary, primary) not in cells or any((alias, cell) not in cells for cell in alias_cells)
                        for cells in profile_cells.values())):
                raise ValueError(f"ORMPC026 invalid quantified field comparison on {row['DocumentationId']}")
            continue
        if row["DocumentationId"] in metadata_names:
            operation, alias, rule = metadata_names[row["DocumentationId"]]
            if (row["OperationId"] != operation or row["AvailabilityId"] != operation or row["ResultRuleId"] != rule or
                    row.get("SourceAliases") != [alias] or operations.get(key) != {operation, alias} or
                    any((name, name) not in cells for cells in profile_cells.values() for name in (operation, alias))):
                raise ValueError(f"ORMPC026 invalid metadata source alias for {row['DocumentationId']}")
            continue
        source_names = record_origins.get(row["DocumentationId"])
        if source_names or "SourceAliases" in row or row["ResultRuleId"] == "composite.record-origin":
            if (source_names is None or row["ResultRuleId"] != "composite.record-origin" or
                    row["OperationId"] != source_names[0] or row["AvailabilityId"] != source_names[0] or
                    row.get("SourceAliases") != [source_names[1]] or operations.get(key) != set(source_names) or
                    any((name, name) not in cells for cells in profile_cells.values() for name in source_names)):
                raise ValueError("ORMPC026 invalid qualified record source aliases")
            continue
        if row["DocumentationId"] == "M:Korda.Orm.SqlFragment.AsField``1(Korda.Orm.SqlType{``0})":
            routes = [{"ReceiverKind": kind, "OperationId": op, "AvailabilityId": op}
                      for kind, op in (("Expression", "declared.field"), ("TypedHole", "declared.inferred-field"))]
            if (row.get("ReceiverOperations") != routes or row["ResultRuleId"] != "declared.closed-fragment" or
                    row["OperationId"] is not None or row["AvailabilityId"] is not None or
                    operations.get(key) != {r["OperationId"] for r in routes} or
                    any((r["OperationId"], r["AvailabilityId"]) not in cells for cells in profile_cells.values() for r in routes)):
                raise ValueError("ORMPC026 invalid declared field source routes")
            continue
        if row["ResultRuleId"] == "query.closed-lock":
            operation = row["OperationId"]
            lock_variants = {"ForKeyShare": "key-share", "ForNoKeyUpdate": "no-key-update", "ForUpdate": "update",
                             "ForShare": "share", "NoWait": "wait.nowait", "SkipLocked": "wait.skip-locked", "WaitFor": "wait.seconds",
                             "SetForLockModeNoWait": "wait.nowait", "SetForLockModeSkipLocked": "wait.skip-locked",
                             "SetForLockModeWait": "wait.seconds"}
            variant = lock_variants.get(row["MethodName"].removesuffix("OfFields")) if operation == "query.lock" else "default"
            if (operations.get(key) != {operation} or row["AvailabilityId"] != variant or
                    any((operation, variant) not in cells for cells in profile_cells.values())):
                raise ValueError(f"ORMPC026 invalid lock or view-access profile cell for {row['DocumentationId']}")
        operation = row["OperationId"]
        if operation in single_cells and row["AvailabilityId"] != single_cells[operation]:
            raise ValueError(f"ORMPC026 invalid availability cell for {row['DocumentationId']}: "
                             f"{operation} requires {single_cells[operation]}, received {row['AvailabilityId']}")
        if row["ResultRuleId"] in {"subquery.closed-comparison", "subquery.scalar-field", "subquery.captured-comparison", "subquery.record-comparison"}:
            ids = operations.get(key, set())
            if ids == {"subquery.compare.quantified", "subquery.distinct-quantified"}:
                arms = [{"ReceiverKind": "ordered-or-equality", "OperationId": "subquery.compare.quantified", "AvailabilityId": "subquery.compare.quantified"},
                        {"ReceiverKind": "null-safe", "OperationId": "subquery.distinct-quantified", "AvailabilityId": "default"}]
                if (row.get("ReceiverOperations") != arms or row["OperationId"] is not None or row["AvailabilityId"] is not None or
                        any((arm["OperationId"], arm["AvailabilityId"]) not in cells for cells in profile_cells.values() for arm in arms)):
                    raise ValueError(f"ORMPC026 invalid quantified comparison routes for {row['DocumentationId']}")
                continue
            if ids != {row["OperationId"]} or any((row["OperationId"], row["AvailabilityId"]) not in cells for cells in profile_cells.values()):
                raise ValueError(f"ORMPC026 invalid scalar subquery availability for {row['DocumentationId']}")
        if row["ResultRuleId"] == "document.table" and len(operations.get(key, set())) == 2:
            ids = sorted(operations[key])
            arms = [{"ReceiverKind": kind, "OperationId": op, "AvailabilityId": "default" if op == "nested." + kind else op}
                    for kind, op in zip(("json-table", "xml-table"), ids)]
            if (row["OperationId"] is not None or row["AvailabilityId"] is not None or
                    row.get("ReceiverOperations") != arms or not ids[0].startswith("nested.json-table") or
                    ids[1] != ids[0].replace("nested.json-table", "nested.xml-table") or
                    any((arm["OperationId"], arm["AvailabilityId"]) not in cells for cells in profile_cells.values() for arm in arms)):
                raise ValueError(f"ORMPC026 invalid document table column routes {row['DocumentationId']}")
            continue
        if row["DeclaringType"] == "Korda.Orm.Sql" and row["MethodName"] in {"WithoutWrapper", "WithConditionalWrapper", "WithUnconditionalWrapper"}:
            arms = [{"ReceiverKind": kind, "OperationId": f"document.{kind}-query", "AvailabilityId": f"document.{kind}-query"}
                    for kind in ("json", "jsonb")]
            if (row.get("ReceiverOperations") != arms or row["OperationId"] is not None or row["AvailabilityId"] is not None or
                    row["ReceiverRole"] != "Field" or row["ResultRuleId"] != "document.closed-query" or
                    operations.get(key) != {arm["OperationId"] for arm in arms}):
                raise ValueError("Incomplete JSON query wrapper receivers: " + row["DocumentationId"])
            continue
        if (row["ResultRuleId"] in {"xml.closed", "xml.captured-text", "xml.captured-value", "document.lexical", "document.runtime-value",
                                    "aggregate.closed-order"} and row["OperationId"] is not None and
                any((row["OperationId"], row["AvailabilityId"]) not in cells for cells in profile_cells.values())):
            raise ValueError(f"ORMPC026 unavailable SQL/XML or aggregate binding for {row['DocumentationId']}")
        shared = (row["DeclaringType"], row["MethodName"])
        if shared == ("Korda.Orm.SqlSequence`1", "WithOptions"):
            routes = [("ddl", "public.d06.sequence.options", "public.d06.sequence.options"),
                      ("metadata", "metadata.sequence.replace-options", "metadata.sequence.replace-options"),
                      ("sequence", "sequence.declaration", "default")]
            expected = [{"ReceiverKind": kind, "OperationId": op, "AvailabilityId": cell} for kind, op, cell in routes]
            if (row.get("ReceiverOperations") != expected or row["ReceiverRole"] != "Descriptor" or row["ResultRuleId"] != "sequence.closed-options" or
                    row["OperationId"] is not None or row["AvailabilityId"] is not None or operations.get(key) != {op for _, op, _ in routes} or
                    any((op, cell) not in cells for cells in profile_cells.values() for _, op, cell in routes)):
                raise ValueError("ORMPC026 invalid declared sequence option routes")
            continue
        if shared == ("Korda.Orm.SqlCompositePath", "get_Qualifier"):
            routes = [("path-field", "model.n04.udtpathfield.read-getqualifier"),
                      ("table-field", "model.n04.udtpathtablefield.read-getqualifier")]
            expected = [{"ReceiverKind": kind, "OperationId": op, "AvailabilityId": op} for kind, op in routes]
            if (row.get("ReceiverOperations") != expected or row["OperationId"] is not None or row["AvailabilityId"] is not None or
                    row["ReceiverRole"] != "Descriptor" or row["ResultRuleId"] != "composite.closed-path" or
                    operations.get(key) != {op for _, op in routes} or
                    any((op, op) not in cells for cells in profile_cells.values() for _, op in routes)):
                raise ValueError("ORMPC026 invalid composite qualifier routing")
            continue
        if shared in {("Korda.Orm.SqlData", "get_Data"), ("Korda.Orm.AggregateModifierOperations", "OrderBy")}:
            data = shared[1] == "get_Data"
            routes = ([("serialized", "value.serialized-data"), ("xml", "document.xml-lexical")] if data else [
                ("array-or-group-concat", "aggregate.orderBy"), ("json-array", "document.aggregate-order"),
                ("ordered", "aggregate.modifier.orderBy"), ("xml", "document.xml-aggregate-order")])
            base_cells = {"array-or-group-concat": "aggregate.orderBy", "ordered": "combined-aggregate"}
            arms = [{"ReceiverKind": kind, "OperationId": op, "AvailabilityId": base_cells.get(kind, "default")} for kind, op in routes]
            if (row.get("ReceiverOperations") != arms or row["OperationId"] is not None or row["AvailabilityId"] is not None or
                    row["ReceiverRole"] != ("Descriptor" if data else "Field") or operations.get(key) != {op for _, op in routes} or
                    any((arm["OperationId"], arm["AvailabilityId"]) not in cells for cells in profile_cells.values() for arm in arms)):
                raise ValueError(f"ORMPC026 invalid shared serialized-data or aggregate-order routes for {row['DocumentationId']}")
            continue
        xml_predicate = row["DeclaringType"] == "Korda.Orm.XmlModelOperations" and row["MethodName"] in {"GetXmlDocumentField", "WithXmlDocumentField"}
        json_predicate = row["DeclaringType"] == "Korda.Orm.JsonModelOperations" and row["MethodName"] in {"GetIsJsonField", "WithIsJsonField"}
        if xml_predicate or json_predicate:
            suffix = "replace-field" if row["MethodName"].startswith("With") else "read-field"
            family = "e14" if xml_predicate else "e13"
            kinds = ("isdocument", "isnotdocument") if xml_predicate else ("isjson", "isnotjson")
            arms = [{"ReceiverKind": kind, "OperationId": f"model.{family}.{kind}.{suffix}", "AvailabilityId": f"model.{family}.{kind}.{suffix}"}
                    for kind in kinds]
            if (row.get("ReceiverOperations") != arms or row["OperationId"] is not None or row["AvailabilityId"] is not None or
                    row["ReceiverRole"] != ("Field" if xml_predicate else "None") or operations.get(key) != {arm["OperationId"] for arm in arms} or
                    any((arm["OperationId"], arm["AvailabilityId"]) not in cells for cells in profile_cells.values() for arm in arms)):
                raise ValueError(f"ORMPC026 invalid document predicate model routes for {row['DocumentationId']}")
            continue
        if row["DocumentationId"] == JSON_RETURNING_METHOD:
            arms = [{"ReceiverKind": "field", "OperationId": "document.returning", "AvailabilityId": "default"}]
            for kind in ("jsonarray", "jsonarrayagg", "jsonarrayquery", "jsonobject", "jsonobjectagg", "jsonquery", "jsonvalue"):
                op = f"model.e13.{kind}.replace-returning"
                arms.append({"ReceiverKind": kind, "OperationId": op, "AvailabilityId": op})
            if (row.get("ReceiverOperations") != arms or row["OperationId"] is not None or row["AvailabilityId"] is not None or
                    row["ReceiverRole"] != "Field" or row["ResultRuleId"] != "field.target-descriptor" or
                    operations.get(key) != {arm["OperationId"] for arm in arms} or
                    any((arm["OperationId"], arm["AvailabilityId"]) not in cells for cells in profile_cells.values() for arm in arms)):
                raise ValueError("ORMPC026 invalid SQL/JSON RETURNING operation and model receivers")
            continue
        if row["DeclaringType"] == "Korda.Orm.JsonModelOperations" and row["MethodName"] in {
                "GetJsonOnEmpty", "WithJsonOnEmpty", "GetJsonOnError", "WithJsonOnError", "GetJsonReturning", "WithoutJsonReturning"}:
            name = row["MethodName"]
            returning = name.endswith("Returning")
            kinds = (["jsonarray", "jsonarrayagg", "jsonarrayquery", "jsonobject", "jsonobjectagg", "jsonquery", "jsonvalue"]
                     if returning else ["jsonquery", "jsonvalue"])
            role = "returning" if returning else "onempty" if name.endswith("Empty") else "onerror"
            verb = "read" if name.startswith("Get") else "replace"
            ids = [f"model.e13.{kind}.{verb}-{role}" for kind in kinds]
            arms = [{"ReceiverKind": kind, "OperationId": op, "AvailabilityId": op} for kind, op in zip(kinds, ids)]
            if (row.get("ReceiverOperations") != arms or row["OperationId"] is not None or row["AvailabilityId"] is not None or
                    row["ReceiverRole"] != "Field" or row["ResultRuleId"] != "document.closed-outcome" or operations.get(key) != set(ids)):
                raise ValueError("Incomplete SQL/JSON result receiver routes: " + row["DocumentationId"])
            continue
        if row["DeclaringType"] == "Korda.Orm.JsonModelOperations" and row["MethodName"] in {
                "GetJsonNullOption", "WithJsonNullOption", "GetJsonBaseType", "WithJsonBaseType"}:
            null_option = row["MethodName"].endswith("NullOption")
            kinds = (["jsonarray", "jsonarrayagg", "jsonarrayquery", "jsonobject", "jsonobjectagg"] if null_option
                     else ["jsonarray", "jsonarrayquery", "jsonobject", "jsonquery", "jsonvalue"])
            suffix = ("replace-" if row["MethodName"].startswith("With") else "read-") + ("onnull" if null_option else "type")
            ops = [f"model.e13.{kind}.{suffix}" for kind in kinds]
            arms = [{"ReceiverKind": kind, "OperationId": op, "AvailabilityId": op} for kind, op in zip(kinds, ops)]
            if (row.get("ReceiverOperations") != arms or row["OperationId"] is not None or row["AvailabilityId"] is not None or
                    row["ReceiverRole"] != "Field" or operations.get(key) != set(ops) or
                    any((op, op) not in cells for cells in profile_cells.values() for op in ops)):
                raise ValueError(f"ORMPC026 invalid shared JSON constructor routes for {row['DocumentationId']}")
            continue
        if row["DeclaringType"] == "Korda.Orm.JsonModelOperations" and (access := re.fullmatch(
                r"(Get|With)Json(GetAttribute|GetElement|Keys|Insert|Remove|Replace|Set|ArrayLength|KeyExists)(AsText)?(Field|Attribute|Index|Path|Value|Json|Key)", row["MethodName"])):
            verb, function, text, member = access.groups()
            stem = (function + (text or "")).lower()
            action = ("read-" if verb == "Get" else "replace-") + member.lower()
            routes = [(kind, f"model.e13.{kind}{stem}.{action}") for kind in ("json", "jsonb")]
            arms = [{"ReceiverKind": kind, "OperationId": op, "AvailabilityId": op} for kind, op in routes]
            if (row.get("ReceiverOperations") != arms or row["OperationId"] is not None or row["AvailabilityId"] is not None or
                    row["ReceiverRole"] != ("None" if function == "KeyExists" else "Field") or operations.get(key) != {op for _, op in routes} or
                    any((op, op) not in cells for cells in profile_cells.values() for _, op in routes)):
                raise ValueError(f"ORMPC026 invalid shared JSON operand routes for {row['DocumentationId']}")
            continue
        if row["DeclaringType"] == "Korda.Orm.AggregateModel" and row["MethodName"] in {
                "GetAggregateDistinct", "GetAggregateField", "WithAggregateField", "GetAggregateValue", "WithAggregateValue"}:
            name = row["MethodName"]
            kinds = [("general", "e07"), ("statistical", "e08"), ("collection", "e09")]
            if name == "GetAggregateDistinct":
                kinds = [kinds[0], kinds[2]]
            elif name.endswith("Value"):
                kinds = kinds[1:]
            routes = [(kind, f"model.{family}.{name[0].lower()}{name[1:]}") for kind, family in kinds]
            arms = [{"ReceiverKind": kind, "OperationId": op, "AvailabilityId": op} for kind, op in routes]
            if (row.get("ReceiverOperations") != arms or row["OperationId"] is not None or row["AvailabilityId"] is not None or
                    row["ReceiverRole"] != "Field" or row["ResultRuleId"] != "aggregate.closed-model" or
                    operations.get(key) != {op for _, op in routes} or
                    any((op, op) not in cells for _, op in routes for cells in profile_cells.values())):
                raise ValueError(f"ORMPC026 invalid aggregate model receiver families {row['DocumentationId']}")
            continue
        if row["DeclaringType"] == "Korda.Orm.PostgresTypeDeclaration`1" and row["MethodName"] == "Value":
            if (row["ParameterTypes"] not in (["!0"], ["Korda.Orm.Param`1<!0>"]) or row["ReceiverRole"] != "Descriptor" or
                    row["OperationId"] is not None or row["AvailabilityId"] is not None or
                    row.get("ReceiverOperations") != declared_receivers):
                raise ValueError(f"ORMPC026 invalid declared PostgreSQL receiver entries {row['DocumentationId']}")
            supported = {entry["OperationId"] for entry in declared_receivers}
            if (not supported <= operations.get(key, set()) or
                    any((entry["OperationId"], entry["AvailabilityId"]) not in profile_cells["postgresql-18"] for entry in declared_receivers) or
                    any((operation, "default") not in cells for cells in profile_cells.values() for operation in supported)):
                raise ValueError(f"ORMPC026 missing declared PostgreSQL profile row {row['DocumentationId']}")
            # The same CLR overload is shared by all eight declaration families. Its unknown receiver
            # families stay in both the strict count and the detailed work inventory.
            remaining = operations[key] - supported
            if remaining:
                partial[key] = remaining
            continue
        if row["DeclaringType"] == "Korda.Orm.ControlStatementModel" and row["MethodName"] in ("GetName", "WithName"):
            suffix = ".name.replace" if row["MethodName"] == "WithName" else ".name"
            routes = [(kind, f"r02.model.{kind}{suffix}") for kind in ("releasesavepoint", "savepoint", "setcommand")]
            arms = [{"ReceiverKind": kind, "OperationId": op, "AvailabilityId": op} for kind, op in routes]
            if (row["OperationId"] is not None or row["AvailabilityId"] is not None or row["ReceiverRole"] != "Statement" or
                    row.get("ReceiverOperations") != arms or operations.get(key) != {op for _, op in routes} or
                    any((op, op) not in cells for cells in profile_cells.values() for _, op in routes)):
                raise ValueError(f"ORMPC026 invalid control statement name receivers {row['DocumentationId']}")
            continue
        if (row["DeclaringType"] == "Korda.Orm.DdlModel" and (row["GenericArity"] == 2 and row["MethodName"] in {"GetSequence", "WithSequence"} or
                row["GenericArity"] == 1 and row["MethodName"] in {verb + member for verb in ("Get", "With") for member in
                                      ("IfExists", "IfNotExists", "Database", "Schema", "Domain", "Index", "View", "Materialized", "Privileges", "On")})):
            model_ops = sorted(operations.get(key, ()))
            arms = [{"ReceiverKind": op.split(".")[2], "OperationId": op, "AvailabilityId": op} for op in model_ops]
            if (not model_ops or any(not op.startswith("model.d") for op in model_ops) or
                    row.get("ReceiverOperations") != arms or row["OperationId"] is not None or row["AvailabilityId"] is not None or
                    row["ReceiverRole"] != "DdlBuilder" or any((op, op) not in cells for cells in profile_cells.values() for op in model_ops)):
                raise ValueError(f"ORMPC026 incorrect DDL model receiver table {row['DocumentationId']}")
            continue
        if (row["DeclaringType"] == "Korda.Orm.DdlModel" and row["MethodName"] in {"GetOn", "GetTable", "GetUnique", "GetWhere"}
                and row["ParameterTypes"] == ["Korda.Orm.DdlBuilder`2<Korda.Orm.Ddl.Create,Korda.Orm.Ddl.Index>"]):
            name = row["MethodName"]
            metadata = "metadata.index." + ("getfields" if name == "GetOn" else name.lower())
            routes = [("ddl", "model.d04.createindex." + name), ("metadata", metadata)]
            if name == "GetTable":
                routes.append(("model", "metadata.index.model-table"))
            arms = [{"ReceiverKind": use, "OperationId": op, "AvailabilityId": op} for use, op in routes]
            if (row.get("ReceiverOperations") != arms or row["OperationId"] is not None or row["AvailabilityId"] is not None or
                    row["ResultRuleId"] != "ddl.index-inspection" or {op for _, op in routes} != operations.get(key) or
                    any((op, op) not in cells for cells in profile_cells.values() for _, op in routes)):
                raise ValueError("ORMPC026 invalid create-index inspection routes " + row["DocumentationId"])
            continue
        if row["DocumentationId"] == "M:Korda.Orm.SqlDomain`1.WithChecks(Korda.Orm.SqlConstraint[])":
            routes = [("ddl", "public.d03.domain.checks"), ("metadata", "metadata.domain.replace-checks")]
            arms = [{"ReceiverKind": use, "OperationId": op, "AvailabilityId": op} for use, op in routes]
            if (row.get("ReceiverOperations") != arms or row["ResultRuleId"] != "domain.closed-checks" or
                    row["OperationId"] is not None or row["AvailabilityId"] is not None or
                    operations.get(key) != {op for _, op in routes} or any((op, op) not in cells for cells in profile_cells.values() for _, op in routes)):
                raise ValueError("ORMPC026 invalid typed domain check routes")
            continue
        set_column = row["DocumentationId"] == set_id
        rename = row["DocumentationId"] in rename_ids
        if set_column or rename:
            routes = ([(f"{kind}-column", f"d01.alter-table-{kind}.set") for kind in ("alter", "change")] if set_column else
                      [(f"rename-{kind}", f"d01.alter-table-rename-{kind}-to.to") for kind in ("column", "constraint", "index")])
            ddl = [{"ReceiverKind": kind, "OperationId": operation, "AvailabilityId": operation} for kind, operation in routes]
            if (row["OperationId"] is not None or row["AvailabilityId"] is not None or row["ReceiverRole"] != "DdlBuilder" or
                    row.get("ReceiverOperations") != ddl or operations.get(key) != {arm["OperationId"] for arm in ddl} or
                    any((arm["OperationId"], arm["AvailabilityId"]) not in cells for cells in profile_cells.values() for arm in ddl)):
                raise ValueError(f"ORMPC026 invalid DDL table action receivers {row['DocumentationId']}")
            continue
        if row["ResultRuleId"] == "mutation.returning-model" and "ReceiverOperations" in row:
            source_ops = operations.get(key, set())
            kinds_by_op = {op: (op.split(".")[1] if op.startswith("returning.") else op.split(".")[0]) for op in source_ops}
            arms = [{"ReceiverKind": kind, "OperationId": op, "AvailabilityId": "merge.pg18" if op == "merge.returning" else op}
                    for op, kind in sorted(kinds_by_op.items(), key=lambda pair: pair[1])]
            if (not arms or row["ReceiverRole"] != "Mutation" or row["OperationId"] is not None or row["AvailabilityId"] is not None or
                    row["ReceiverOperations"] != arms or any((arm["OperationId"], arm["AvailabilityId"]) not in cells
                                                           for arm in arms for cells in profile_cells.values())):
                raise ValueError(f"ORMPC026 incorrect RETURNING model receiver or availability {row['DocumentationId']}")
            continue
        if operations.get(key) == fixed_returning_operations or "ReceiverOperations" in row:
            if (operations.get(key) != fixed_returning_operations or row["ReceiverRole"] != "Mutation" or row["OperationId"] is not None or
                    row["AvailabilityId"] is not None or row.get("ReceiverOperations") != pairs or
                    any((entry["OperationId"], entry["AvailabilityId"]) not in cells for cells in profile_cells.values() for entry in pairs)):
                raise ValueError(f"ORMPC026 invalid RETURNING receiver entries {row['DocumentationId']}")
            continue
        if row["Assembly"].startswith("Korda.Orm.Execution,"):
            # Terminals belong to the C07 ABI. Resolve them against the real execution reference in the host test.
            continue
        if rendering_abi(row):
            continue
        if row["OperationId"] not in operations.get(key, ()):
            raise ValueError(f"ORMPC026 wrong method or operation {row['DocumentationId']}")
    if convenience:
        raise ValueError(f"ORMPC026 missing advanced convenience bindings: {sorted(convenience)}")
    verify_admitted_signatures(admitted, registered, profile_states)
    missing = (operations.keys() - registered.keys()) | partial.keys()
    if missing_report is not None:
        signatures = []
        for key in sorted(missing):
            owners = [{"OperationId": op, "Families": sorted(operation_families[op])} for op in sorted(partial.get(key, operations[key]))]
            signatures.append({**method_metadata[key], "Operations": owners})
        report = {"SourceCatalogHash": source_hash, "MethodBindingsHash": binding_hash,
                  "PublicSqlSignatures": len(operations), "MissingBindings": signatures}
        write_report(missing_report, report)
    if pending_sources is not None:
        entries = []
        for family, signature in planned:
            rows = [registered.get(source_catalog.public_method_key(method)) for method in signature["CSharpMethods"]]
            entries.append({"Family": family, "Id": signature["Id"], "File": signature["File"], "Signature": signature["Signature"],
                            "OperationId": signature["OperationId"], "Bindings": [row["DocumentationId"] if row else None for row in rows],
                            "RouteGaps": list(admission_gaps(signature, registered, profile_states))})
        write_report(pending_sources, {"SourceCatalogHash": source_hash, "MethodBindingsHash": binding_hash,
                                      "Declarations": entries})
    return source, source_hash, {"FormatVersion": 1, "Families": families}, {
        "PinnedSurface": denominator,
        "PublicSqlSignatures": len(operations),
        "BoundSqlSignatures": len(operations) - len(missing),
        "MissingBindings": len(missing),
        "FirstMissingBinding": min(missing)[1:4] if missing else None,
        "MultiOperationSignatures": sum(len(ops) > 1 for ops in operations.values()),
        "SignatureDispositions": dict(sorted(dispositions.items())),
        "UnimplementedProfileCells": dict(sorted(unfinished.items())),
    }


def stage(root, destination, source, source_hash, coverage, binding_path=BINDINGS):
    if destination.exists():
        raise ValueError("Use a new catalogue output directory.")
    destination.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=destination.parent) as tmp:
        output = Path(tmp) / "catalog"
        output.mkdir()
        files = list(source["Files"])
        for entry in files:
            name = entry["Path"]
            target = output / name
            target.parent.mkdir(exist_ok=True)
            shutil.copyfile(root / name, target)
            if sha256(target.read_bytes()).hexdigest() != entry["Sha256"]:
                raise ValueError(f"Catalogue input changed during staging: {name}")
        for name, content in (("method-bindings.json", binding_path.read_bytes()),
                              ("coverage-manifest.json", source_catalog.canonical(coverage))):
            (output / name).write_bytes(content)
            files.append({"Path": name, "Sha256": sha256(content).hexdigest()})
        package = {**source, "Kind": "package"}
        del package["Files"]
        package["SourceCatalogHash"] = source_hash
        package["Files"] = sorted(files, key=lambda row: row["Path"])
        (output / "catalog.json").write_bytes(source_catalog.canonical(package))
        output.rename(destination)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--catalog", type=Path, default=source_catalog.ROOT)
    parser.add_argument("--pending-sources", type=Path, metavar="FILE", help="list remaining source declarations, exact binding IDs and unresolved profile routes")
    parser.add_argument("--missing-bindings", type=Path, metavar="FILE", help="write the exact missing CLR signatures and their SQL operations, including on strict failure")
    parser.add_argument("--bindings", type=Path, default=BINDINGS, help="inspect or stage this exact compiler binding catalogue")
    parser.add_argument("--require-all-bindings", action="store_true", help="require every public SQL method to have all its operation bindings")
    parser.add_argument("--strict", action="store_true", help="require complete implementation and binding coverage")
    parser.add_argument("--upstream", type=Path, help="audit the pinned local jOOQ checkout")
    parser.add_argument("--package-output", type=Path, help="stage a new host catalogue from the checked source")
    args = parser.parse_args()
    if args.upstream:
        audit_upstream(args.upstream.resolve())
    source, digest, coverage, summary = inspect(args.catalog, args.bindings, missing_report=args.missing_bindings, pending_sources=args.pending_sources)
    print(json.dumps(summary, indent=2))
    if args.require_all_bindings and summary["MissingBindings"]:
        raise SystemExit("Public SQL method binding coverage is incomplete.")
    if args.strict and (summary["MissingBindings"] or summary["SignatureDispositions"].get("required-planned")
                        or any(summary["UnimplementedProfileCells"].values())):
        raise SystemExit("Compiler catalogue acceptance is incomplete.")
    if args.package_output:
        stage(args.catalog, args.package_output, source, digest, coverage, args.bindings)


if __name__ == "__main__":
    main()
