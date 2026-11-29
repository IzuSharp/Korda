"""Corrupt a real compiled identity and verify that each change is independently rejected."""
import contextlib
import copy
import io

from generated_api import validate
from generated_calls import ConstructorCalls
from generated_api_fixtures import covers_family
from source_catalog import public_method_key


def verify_rejections(manifest, families):
    calls = ConstructorCalls(manifest)
    field = next(m for m in manifest["Methods"] if m["DeclaringType"] == "Korda.Orm.ExtendedRowOperations"
                 and m["MethodName"] == "Field1" and len(m["Parameters"]) == 1
                 and m["Parameters"][0]["Type"] == "Korda.Orm.RowExpression`1<!!0>")
    for constructor, should_reach in (("RowExpression.get_Fields", True), ("RowExpression`1.get_Fields", True),
                                      ("RowExpression`2.get_Fields", False)):
        probe = {"OperationId": "row.components", "CSharpMethods": [field], "SemanticConstructor": "Korda.Orm." + constructor}
        if (not calls.mismatches(probe, source_ids=[])) != should_reach:
            raise AssertionError(f"Unexpected construction path from the degree-one row to {constructor}")

    # Choose a structural getter so a different, existing boolean factory is detectable.
    family, operation = next((f, o) for f in families for o in f["Operations"]
                             if o["OperationId"] == "update.model-update-get-table")
    method = copy.deepcopy(operation["CSharpMethods"][0])
    index = next(i for i, m in enumerate(manifest["Methods"]) if m == method)
    surface = {**manifest, "Methods": [method], "PublicCalls": [manifest["PublicCalls"][index]], "ClrMetadata": []}
    reference = {**operation, "CSharpMethods": [method]}
    source = {"Id": "compiled fixture", "Disposition": "required-planned", "OperationId": operation["OperationId"], "CSharpMethods": [method]}

    def exercise(op, expected=None, sources=None):
        captured = io.StringIO()
        try:
            with contextlib.redirect_stdout(captured):
                validate(surface, [{"FamilyId": family["FamilyId"], "Signatures": [source] if sources is None else sources,
                                    "Operations": [op]}], complete=True)
        except ValueError as error:
            if expected and expected in (str(error) + captured.getvalue()):
                return
            raise
        if expected:
            raise AssertionError(f"The generated API check accepted the mutation for {expected}")

    exercise(reference)
    for key, value in (("Assembly", "Foreign, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null"),
                       ("ReturnType", "System.Void"), ("GenericArity", method["GenericArity"] + 1)):
        changed = {**method, key: value}
        if public_method_key(changed) != public_method_key(method):
            exercise({**reference, "CSharpMethods": [changed]}, "claims absent or mismatched CLR method", sources=[])
    for key, value in (("RefKind", "ref" if method["Parameters"][0]["RefKind"] != "ref" else "out"),
                       ("Params", not method["Parameters"][0]["Params"]), ("Optional", not method["Parameters"][0]["Optional"])):
        changed = copy.deepcopy(method)
        changed["Parameters"][0][key] = value
        exercise({**reference, "CSharpMethods": [changed]}, "claims absent or mismatched CLR method", sources=[])
    exercise({**reference, "CSharpMethods": []}, "undeclared public language method", sources=[])
    exercise(reference, "missing source overloads", sources=[{**source, "CSharpMethods": []}])
    exercise({**reference, "SemanticConstructor": "Korda.Orm.Missing.Recipe"}, "missing SemanticConstructor")
    exercise({**reference, "SemanticConstructor": "Korda.Orm.Sql.False"}, "unreachable semantic constructor")
    exercise({**reference, "Renderer": None}, "unregistered renderer")
    exercise({**reference, "Renderer": "Korda.Orm.AggregateSqlWriter.TryWrite"}, "unregistered renderer")
    exercise({**reference, "Renderer": "Korda.Orm.Missing.Renderer"}, "missing Renderer")
    exercise({**reference, "OrderedChildRoles": [""]}, "missing ordered semantic operand roles")
    exercise({**reference, "Fixtures": []}, "missing acceptance fixture")
    exercise({**reference, "Fixtures": ["NoSuchSuite/InventedCases.cs#Run"]}, "unknown executable fixture")
    exercise({**reference, "Fixtures": ["Ddl/StatementCases.cs#Run"]}, "no executable fixture selected")
    label = next(label for label in reference["Fixtures"] if covers_family(family["FamilyId"], label))
    grouped = {k: v for k, v in reference.items() if k != "Fixtures"}
    exercise({**grouped, "Acceptance": {"Positive": [label], "Negative": [label]}})
    for evidence in ({}, {"Positive": [label]}, {"positive": [label], "negative": [label]},
                     {"Positive": [], "Negative": []}, {"Positive": [label], "Negative": []},
                     {"Positive": [label], "Negative": label}):
        exercise({**grouped, "Acceptance": evidence}, "missing acceptance fixture")
    exercise({**reference, "Fixtures": {"Positive": []}}, "missing acceptance fixture")
    for invalid in ("", "NoSuchSuite/Absent.cs#Run", 1, None, {"Label": label}):
        exercise({**grouped, "Acceptance": {"Positive": [label], "Negative": [invalid]}}, "unknown executable fixture")
    exercise(reference, "unbound source", sources=[{**source, "OperationId": None}])
