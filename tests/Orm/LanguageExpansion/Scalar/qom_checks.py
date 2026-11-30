"""Compile each declared QOM role against public typed accessors and immutable replacements."""
import json
from pathlib import Path

# Explicit fixture model roots. Most public factories share the upstream QOM class name.
PARENTS = {"Degrees": "scalar.deg", "Radians": "scalar.rad", "Mod": "arithmetic.modulo",
           "TimestampDiff": "duration.timestampDiff", "DateAdd": "temporal.dateAdd", "Extract": "temporal.extract"}
TYPES = {
    "System.Double": ("double", "Float64", "2D"), "System.Int32": ("int", "Int32", "2"),
    "System.String": ("string", "Text", '"x"'), "System.Byte[]": ("byte[]", "Binary", "new byte[] { 0, 255 }"),
    "System.DateOnly": ("DateOnly", "Date", "new DateOnly(2024, 2, 29)"),
    "System.DateTime": ("DateTime", "Timestamp", "new DateTime(2024, 2, 29, 12, 30, 0)"),
    "System.Guid": ("Guid", "Uuid", "new Guid()"),
}


def fixture(owner, op, roles):
    count = len(roles)
    if owner == "Mod":
        return ["System.Int32", "System.Int32"], "a0.Modulo(a1)"
    if owner == "ConcatWs":
        return ["System.String"] * 3, "Sql.ConcatWs(a0, new Field<string?>[] { a1, a2 })"
    if owner == "DateAdd":
        return ["System.DateOnly", "System.Int32"], "Sql.DateAdd(a0, a1, SqlDatePart.Month)"
    if owner == "Extract":
        return ["System.DateOnly"], "Sql.Extract(a0, SqlDatePart.Month)"
    methods = [m for m in op["CSharpMethods"] if len(m["Parameters"]) == count and m["GenericArity"] == 0
               and "Nullable" not in m["MethodName"] and all(p["Type"].startswith("Korda.Orm.Field`1<") for p in m["Parameters"])]
    if not methods:
        raise ValueError(f"Missing fixture factory for {owner}")
    m = methods[0]
    types = [p["Type"][len("Korda.Orm.Field`1<"):-1] for p in m["Parameters"]]
    return types, "Sql." + m["MethodName"] + "(" + ", ".join(f"a{i}" for i in range(count)) + ")"


def consumer(root):
    fixture_roles = json.loads((Path(__file__).with_name("qom_roles.json")).read_text())
    lines, groups = [], []
    for family in (f"E0{i}" for i in range(1, 7)):
        doc = json.loads((root / f"src/Orm/Language/Catalog/operations/{family}.json").read_text())
        ops = {o["OperationId"]: o for o in doc["Operations"]}
        rows = [r for r in doc["Signatures"] if ".QOM." in r["DeclaringType"] and r["Disposition"] != "source-unavailable"]
        signatures = {(r["DeclaringType"].split(".")[-1], r["Id"].split(".")[-2][1:], not r["Signature"].endswith("()")) for r in rows}
        seen = set()
        for owner, roles in fixture_roles[family].items():
            group = "VerifyModel" + owner
            groups.append(group)
            lines.extend([f"    private static void {group}(ref int total)", "    {"])
            op = ops[PARENTS.get(owner, "scalar." + owner[0].lower() + owner[1:])]
            types, call = fixture(owner, op, roles)
            for i, metadata in enumerate(types):
                _, sql, value = TYPES[metadata]
                if owner == "ConcatWs":
                    sql, value = "NullableText", '(string?)"value"'
                lines += [f"        var a{i} = ExpressionOperand.Capture({value}, SqlTypes.{sql});",
                          f"        var b{i} = ExpressionOperand.Capture({value}, SqlTypes.{sql});"]
            lines.append("        var model = " + call + ";")
            for role, info in roles.items():
                n, optional, kind = info
                get = "Get" + owner + role[0].upper() + role[1:]
                change = "With" + owner + role[0].upper() + role[1:]
                seen.add((owner, role, False))
                if kind == "part":
                    lines.append(f'        Check(model.{get}() == SqlDatePart.Month, "{owner} structural unit");')
                elif kind == "list":
                    lines.extend([f"        var values = model.{get}();", '        Check(values.Length == 2, "Frozen list shape");',
                                  "        VerifyRole(values[0], a1);", "        VerifyRole(values[1], a2);"])
                else:
                    lines.append(f"        VerifyRole(model.{get}(), a{n});")
                lines += ["        total++;"]
                if (owner, role, True) not in signatures:
                    continue
                seen.add((owner, role, True))
                var = "changed" + str(n)
                if kind == "part":
                    lines += [f"        var {var} = model.{change}(SqlDatePart.Year);",
                              f'        Check({var}.{get}() == SqlDatePart.Year && model.{get}() == SqlDatePart.Month, "Immutable date part");',
                              f'        Check(model.{change}(null).{get}() is null, "Removed date part");']
                elif kind == "list":
                    lines += ['        var replacements = new Field<string?>[] { b2, b1 };',
                              f"        var {var} = model.{change}(replacements);", "        replacements[0] = a0;",
                              f"        VerifyRole({var}.{get}()[0], b2);", f"        VerifyRole({var}.{get}()[1], b1);",
                              f"        VerifyRole(model.{get}()[0], a1);", f"        VerifyModelCaptures(model, {var}, a1, b1);"]
                else:
                    lines += [f"        var {var} = model.{change}(b{n});", f"        VerifyRole({var}.{get}(), b{n});",
                              f"        VerifyRole(model.{get}(), a{n});", f"        VerifyModelCaptures(model, {var}, a{n}, b{n});"]
                    if optional:
                        clr = TYPES[types[n]][0]
                        lines += [f"        var removed{n} = model.{change}((Field<{clr}>?)null);",
                                  f'        Check(removed{n}.{get}() is null, "Omitted optional operand");',
                                  f"        VerifyRole(removed{n}.{change}(b{n}).{get}(), b{n});"]
                lines += ["        total++;"]
            lines.append("    }")
        if signatures != seen:
            raise ValueError(f"Missing or surplus QOM fixture roles: {signatures ^ seen}")
    lines.extend(["    private static void VerifyScalarModels(ref int total)", "    {"])
    lines.extend(f"        {g}(ref total);" for g in groups)
    return [*lines, "    }"]
