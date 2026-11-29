"""Corrupt a real compiled identity and verify that each change is independently rejected."""
import contextlib
import copy
import io

from generated_api import validate
from source_catalog import public_method_key


def verify_rejections(manifest, families):
    operation = next(o for family in families for o in family["Operations"]
                     if o["CSharpMethods"] and o["CSharpMethods"][0]["Parameters"] and
                     isinstance(o.get("SemanticConstructor"), str) and o.get("Fixtures"))
    method = copy.deepcopy(operation["CSharpMethods"][0])
    surface = {"Methods": [method], "Symbols": manifest["Symbols"], "ClrMetadata": []}
    reference = {**operation, "CSharpMethods": [method]}
    source = {"Id": "compiled fixture", "Disposition": "required-planned", "OperationId": operation["OperationId"], "CSharpMethods": [method]}

    def exercise(op, expected=None, sources=None):
        captured = io.StringIO()
        try:
            with contextlib.redirect_stdout(captured):
                validate(surface, [{"Signatures": [source] if sources is None else sources,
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
    exercise({**reference, "Renderer": "Korda.Orm.Missing.Renderer"}, "missing Renderer")
    exercise({**reference, "OrderedChildRoles": [""]}, "missing ordered semantic operand roles")
    exercise({**reference, "Fixtures": []}, "missing acceptance fixture")
    exercise({**reference, "Fixtures": ["NoSuchSuite/InventedCases.cs#Run"]}, "unknown executable fixture")
    exercise(reference, "unbound source", sources=[{**source, "OperationId": None}])
