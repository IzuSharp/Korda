"""Exercise semantic and ABI changes that leave the family and function names unchanged."""

from pathlib import Path
from source_boundaries import verify_file_families
import shutil
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[4]
sys.path.insert(0, str(ROOT / "eng/orm/catalog"))
from changes import report
from verify import BINDINGS, binding_key, inspect, source_catalog, verify_admitted_signatures


def verify_source_boundaries(root, head):
    cases = [
        ("X05", "boundary.match-recognize", "Disposition", "source-unavailable"),
        ("X05", "boundary.pivot", "Disposition", "absent-in-pin"),
        ("E05", "qom.Convert", "Disposition", "accepted"),
        ("E05", "no-type.impl.ConvertDateTime", "File", "jOOQ/src/main/java/org/jooq/impl/Convert.java"),
    ]
    for family, source_id, field, replacement in cases:
        path = Path("operations") / (family + ".json")
        data, _ = source_catalog.read(root / path)
        row = next(item for item in data["SourceEntries"] if item["Id"] == source_id)
        row[field] = replacement
        (head / path).write_bytes(source_catalog.canonical(data))
        manifest, _ = source_catalog.read(root / "catalog.json")
        file_entry = next(entry for entry in manifest["Files"] if entry["Path"] == path.as_posix())
        file_entry["Sha256"] = source_catalog.read(head / path)[1]
        (head / "catalog.json").write_bytes(source_catalog.canonical(manifest))
        try:
            inspect(head)
        except ValueError as error:
            if source_id not in str(error):
                raise
        else:
            raise AssertionError(f"Accepted incorrect source evidence for {source_id}")
        shutil.copyfile(root / path, head / path)
        shutil.copyfile(root / "catalog.json", head / "catalog.json")


def verify_unrelated_corpus(root, head, current_operation):
    # Reset the first comparison and modify a single real SQLite capability.
    path = Path("profiles/sqlite-3.45.json")
    shutil.copyfile(root / "operations/A02.json", head / "operations/A02.json")
    data, _ = source_catalog.read(root / path)
    capability = next(row for row in data["Entries"] if row["OperationId"] == current_operation["OperationId"])
    capability["State"] = "Unsupported"
    capability["ReasonId"] = "fixture-rejection"
    manifest, _ = source_catalog.read(root / "catalog.json")

    def update(name, payload):
        (head / name).write_bytes(source_catalog.canonical(payload))
        name = str(name)
        next(row for row in manifest["Files"] if row["Path"] == name)["Sha256"] = source_catalog.read(head / name)[1]
        (head / "catalog.json").write_bytes(source_catalog.canonical(manifest))

    update(path, data)
    selected = report(root, head)["AffectedCorpus"]
    assert selected == {"SourceFamilies": ["A02"], "Operations": [{
        "OperationId": current_operation["OperationId"], "Fixtures": sorted(current_operation["Fixtures"]),
        "Profiles": ["sqlite-3.45"],
    }]}
    shutil.copyfile(root / path, head / path)
    manifest, _ = source_catalog.read(root / "catalog.json")
    path = Path("operations/A02.json")
    data, _ = source_catalog.read(root / path)
    provenance = next(op for op in data["Operations"] if op["OperationId"] == current_operation["OperationId"])
    provenance["Upstream"] += " (source attribution only)"
    update(path, data)
    assert report(root, head)["AffectedCorpus"] == {"SourceFamilies": ["A02"], "Operations": []}


def pending_catalog(root, directory, removed):
    """Recreate a pre-admission snapshot for the missing-binding report controls."""
    shutil.copytree(root, directory)
    manifest, _ = source_catalog.read(directory / "catalog.json")
    removed_keys = {binding_key(row) for row in removed}
    for item in manifest["Files"]:
        path = directory / item["Path"]
        if path.parent.name != "operations":
            continue
        family, _ = source_catalog.read(path)
        touched = False
        for source in family["Signatures"]:
            if source["Disposition"] not in {"accepted", "alias"}:
                continue
            keys = {source_catalog.public_method_key(method) for method in source["CSharpMethods"]}
            if not removed_keys.isdisjoint(keys) or source["OperationId"] == "atom.a02.one":
                source["Disposition"] = "required-planned"
                source.pop("DispositionReason", None)
                touched = True
        if touched:
            path.write_bytes(source_catalog.canonical(family))
            item["Sha256"] = source_catalog.read(path)[1]
    (directory / "catalog.json").write_bytes(source_catalog.canonical(manifest))
    return directory


def verify():
    verify_file_families(source_catalog.ROOT)
    with tempfile.TemporaryDirectory() as folder:
        head = Path(folder) / "head"
        root = source_catalog.ROOT
        shutil.copytree(root, head)
        verify_source_boundaries(root, head)
        name = "operations/A02.json"
        path = head / name
        family, _ = source_catalog.read(path)
        operation = next(op for op in family["Operations"] if op["OperationId"] == "atom.a02.one")
        operation["NullRule"] = "Changed null propagation"
        operation["CSharpMethods"][0]["ReturnType"] = "System.Int64"
        sig = next(row for row in family["Signatures"] if row["OperationId"] == operation["OperationId"])
        sig["OperationId"] = "replacement"
        path.write_bytes(source_catalog.canonical(family))
        manifest, _ = source_catalog.read(head / "catalog.json")
        next(item for item in manifest["Files"] if item["Path"] == name)["Sha256"] = source_catalog.read(path)[1]
        (head / "catalog.json").write_bytes(source_catalog.canonical(manifest))
        delta = report(root, head)
        operations = delta["Changes"]["Operations"]
        if len(operations) != 1 or set(operations[0]["Fields"]) != {"NullRule", "CSharpMethods"}:
            raise ValueError("Upgrade report lost a type or NULL semantic change")
        changed = delta["Changes"]["Signatures"]
        if len(changed) != 1 or changed[0]["Id"] != sig["Id"] or changed[0]["Fields"]["OperationId"]["After"] != "replacement":
            raise ValueError("Upgrade report lost a changed full signature mapping")
        if delta["Changes"]["Capabilities"] or delta["UpstreamFiles"] is not None:
            raise ValueError("Unexpected profile or unaudited upstream change")
        selected = delta["AffectedCorpus"]
        assert selected == {"SourceFamilies": ["A02"], "Operations": [{
            "OperationId": operation["OperationId"], "Fixtures": sorted(operation["Fixtures"]),
            "Profiles": sorted(source_catalog.RULE_SETS),
        }]}
        verify_unrelated_corpus(root, head, operation)
        bindings, _ = source_catalog.read(BINDINGS)
        original = inspect(root)[3]
        value = next(row for row in bindings["Bindings"] if row["OperationId"] == "atom.a02.value")
        returning = next(row for row in bindings["Bindings"] if row["GenericArity"] == 2 and
                         any(arm["OperationId"] == "returning.insert.fixed" for arm in row.get("ReceiverOperations", [])))
        bindings["Bindings"].remove(value)
        bindings["Bindings"].remove(returning)
        selected = Path(folder) / "bindings.json"
        selected.write_bytes(source_catalog.canonical(bindings))
        report_file = Path(folder) / "missing" / "bindings.json"
        planned_file = Path(folder) / "source" / "pending.json"
        before_admission = pending_catalog(root, Path(folder) / "before-admission", (value, returning))
        summary = inspect(before_admission, selected, missing_report=report_file, pending_sources=planned_file)[3]
        pending, _ = source_catalog.read(planned_file)
        declarations = pending["Declarations"]
        assert len(declarations) == len({entry["Id"] for entry in declarations}) == summary["SignatureDispositions"]["required-planned"]
        fixed = source_catalog.read(root / "operations/N01.json")[0]["Signatures"]
        admitted_id = next(row["Id"] for row in fixed if row["Disposition"] == "accepted")
        assert all(row["Id"] != admitted_id for row in declarations)
        assert any(row["OperationId"] == "atom.a02.value" and None in row["Bindings"] and
                   any("no binding for Value" in gap for gap in row["RouteGaps"]) for row in declarations)
        assert any(row["Bindings"] and not row["RouteGaps"] for row in declarations)
        gaps, _ = source_catalog.read(report_file)
        rows = gaps["MissingBindings"]
        def identity(row):
            return source_catalog.public_method_key({key: val for key, val in row.items() if key != "Operations"})
        keys = [identity(row) for row in rows]
        assert keys == sorted(set(keys)) and len(keys) == summary["MissingBindings"]
        assert gaps["SourceCatalogHash"] == source_catalog.read(before_admission / "catalog.json")[1]
        assert gaps["MethodBindingsHash"] == source_catalog.read(selected)[1]
        # Keep the public field method in the source and actual assembly. Removing just its
        # compiler binding must invalidate the admitted upstream overload.
        field = next(row for row in bindings["Bindings"] if row["OperationId"] == "row.components" and
                     row["MethodName"] == "Field1" and row["GenericArity"] == 1)
        field_source = next(row for row in source_catalog.read(root / "operations/N01.json")[0]["Signatures"]
                            if row["DeclaringType"] == "org.jooq.Row1" and row["Signature"] == "Field<T1> field1()")
        field_path = Path(folder) / "missing-field.json"
        field_path.write_bytes(source_catalog.canonical({**bindings, "Bindings": [b for b in bindings["Bindings"] if b is not field] + [value, returning]}))
        assert field_source["Disposition"] == "accepted"
        try:
            inspect(root, field_path)
        except ValueError as error:
            assert field_source["Id"] in str(error) and "no binding for Field1" in str(error)
        else:
            raise AssertionError("Admitted a row field whose exact overload had no compiler binding")
        # Keep the independent case usable and remove only a different right-hand
        # shape. The public TableLike overload can reach that shape too.
        apply = next(row for row in bindings["Bindings"] if row["OperationId"] == "join.cross-apply" and
                     row["GenericArity"] == 1 and row["ParameterTypes"][1] == "Korda.Orm.TableLike")
        apply_source = next(row for row in source_catalog.read(root / "operations/Q02.json")[0]["Signatures"]
                            if row["DeclaringType"] == "org.jooq.SelectJoinStep" and "crossApply(TableLike" in row["Signature"])
        apply_cells = {("join.cross-apply", kind): "Native" for kind in
                       ("independent", "correlated-derived", "correlated-transparent-group", "table-function")}
        apply_profiles = {profile: apply_cells.copy() for profile in source_catalog.RULE_SETS}
        apply_profiles["sqlite-3.45"][("join.cross-apply", "table-function")] = "Unimplemented"
        try:
            verify_admitted_signatures([apply_source], {binding_key(apply): apply}, apply_profiles)
        except ValueError as error:
            assert apply_source["Id"] in str(error) and "join.cross-apply/table-function" in str(error)
        else:
            raise AssertionError("Accepted a general APPLY table despite its incomplete table-function profile.")
        # The source receiver fixes the renderer shape even though the CLR field
        # method also serves JSON path extraction with independent profile gaps.
        e13 = source_catalog.read(root / "operations/E13.json")[0]["Signatures"]
        json_binding = next(row for row in bindings["Bindings"] if row["DeclaringType"] == "Korda.Orm.Sql"
                            and row["MethodName"] == "Returning" and row["GenericArity"] == 2)
        for name, kind, shape in (("JSONArray", "jsonarray", "constructed-document"),
                                  ("JSONObjectAgg", "jsonobjectagg", "aggregate-document")):
            source = next(s for s in e13 if s["DeclaringType"] == f"org.jooq.{name}ReturningStep" and
                          s["OperationId"] == "document.returning")
            model = f"model.e13.{kind}.replace-returning"
            cells = {("document.returning", "default"): "Unimplemented",
                     ("document.returning", shape): "Emulated", (model, model): "Native"}
            routes = {binding_key(json_binding): json_binding}
            profiles = {profile: cells.copy() for profile in source_catalog.RULE_SETS}
            verify_admitted_signatures([source], routes, profiles)
            for key in ((model, model), ("document.returning", shape)):
                profiles["sqlite-3.45"][key] = "Unimplemented"
                try:
                    verify_admitted_signatures([source], routes, profiles)
                except ValueError as error:
                    assert source["Id"] in str(error) and "sqlite-3.45" in str(error) and key[1] in str(error)
                else:
                    raise AssertionError(f"Admitted {name} without its {key[1]} profile")
                profiles["sqlite-3.45"][key] = cells[key]
        hint = next(row for row in bindings["Bindings"] if row["OperationId"] == "join.model-hint")
        hint_source = next(row for row in source_catalog.read(root / "operations/Q02.json")[0]["Signatures"]
                           if row["OperationId"] == "join.model-hint")
        hint_profiles = {profile: {("join.model-hint", "default"): "Native"} for profile in source_catalog.RULE_SETS}
        try:
            verify_admitted_signatures([hint_source], {binding_key(hint): hint}, hint_profiles)
        except ValueError as error:
            assert hint_source["Id"] in str(error) and "join.model-hint/requested-algorithm" in str(error)
        else:
            raise AssertionError("Admitted the hint setter without a route for an explicit algorithm.")
        cell_key = (field["OperationId"], field["AvailabilityId"])
        profile_states = {profile: {cell_key: "Native"} for profile in source_catalog.RULE_SETS}
        profile_states["sqlite-3.45"][cell_key] = "Unimplemented"
        try:
            verify_admitted_signatures([field_source], {binding_key(field): field}, profile_states)
        except ValueError as error:
            assert field_source["Id"] in str(error) and "sqlite-3.45" in str(error)
        else:
            raise AssertionError("Admitted a row field with an unimplemented SQLite cell")
        cell = next(row for row in bindings["Bindings"] if row["OperationId"] == "query.asterisk")
        declared = cell["AvailabilityId"]
        cell["AvailabilityId"] = "missing-profile-cell"
        invalid = Path(folder) / "invalid-cell.json"
        invalid.write_bytes(source_catalog.canonical(bindings))
        try:
            inspect(root, invalid)
        except ValueError as error:
            assert "ORMPC026 invalid availability cell" in str(error) and cell["DocumentationId"] in str(error)
        else:
            raise AssertionError("A bound overload with no declared profile cell was accepted")
        cell["AvailabilityId"] = declared
        removed = rows[keys.index(binding_key(value))]
        assert {"OperationId": "atom.a02.value", "Families": ["A02"]} in removed["Operations"]
        removed_returning = rows[keys.index(binding_key(returning))]
        assert removed_returning["Operations"] == [
            {"OperationId": "returning." + kind + ".fixed", "Families": ["M05"]} for kind in ("delete", "insert", "update")
        ], "Lost shared RETURNING operation ownership"
        missing_fixed = {row["GenericArity"] for row in rows
                         if row["DeclaringType"] == "Korda.Orm.DmlOperations" and
                         any(op["OperationId"] == "returning.insert.fixed" for op in row["Operations"])}
        bound_fixed = {row["GenericArity"] for row in bindings["Bindings"] if "ReceiverOperations" in row and
                       any(arm["OperationId"] == "returning.insert.fixed" for arm in row["ReceiverOperations"])}
        if not missing_fixed.isdisjoint(bound_fixed) or missing_fixed | bound_fixed != set(range(1, 23)):
            raise ValueError("The fixed RETURNING gap report lost a degree or marked one as both bound and missing")
        if summary["MissingBindings"] != original["MissingBindings"] + 2:
            raise ValueError("Removing two available methods did not reduce binding coverage by two")
        bindings["Bindings"].append({**value, "ReturnType": "System.Void"})
        selected.write_bytes(source_catalog.canonical(bindings))
        try:
            inspect(root, selected)
        except ValueError as error:
            if "ORMPC026 wrong method" not in str(error):
                raise
        else:
            raise ValueError("Wrong signature was counted as a compiler binding")
        print("Semantic upgrade report preserves exact overload, result and disposition differences.")
