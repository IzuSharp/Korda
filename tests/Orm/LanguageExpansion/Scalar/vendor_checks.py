"""Exercise each of the 33 reviewed cross-language binary-string signature adaptations."""
import json


def consumer(root):
    catalogue = json.loads((root / "src/Orm/Language/Catalog/operations/E04.json").read_text())
    operations = {o["OperationId"] for o in catalogue["Operations"] if "SCALAR-VENDOR-BINARY-ABI-33" in o["Fixtures"]}
    lines = ["    private static void VerifyVendorAbi()", "    {"]
    seen = set()
    for row in catalogue["Signatures"]:
        if row["OperationId"] not in operations:
            continue
        source = row["Signature"].split("(", 1)[1].rsplit(")", 1)[0].split(", ")
        if any("String" not in p.rsplit(" ", 1)[0] for p in source):
            continue
        bind = next((m for m in row["CSharpMethods"] if not m["MethodName"].endswith("Nullable")), None)
        if not bind or len(bind["Parameters"]) != len(source):
            raise ValueError(f"Missing vendor binary adaptation for {row['Id']}")
        field = [p.startswith("Field<") for p in source]
        if any(p["Type"] != ("Korda.Orm.Field`1<System.Byte[]>" if f else "System.Byte[]")
               for p, f in zip(bind["Parameters"], field)):
            raise ValueError(f"Lossy or reordered vendor binary adaptation: {row['Id']}")
        lines += ["        {", "            byte[] data = [0, 255];", "            byte[] key = [1, 2, 3];"]
        args, rows = [], []
        for i, is_field in enumerate(field):
            name = ["data", "key"][i]
            if is_field:
                lines += [f"            var f{i} = ExpressionOperand.Capture({name}, SqlTypes.Binary);"]
                args += [f"f{i}"]
                rows += [f"f{i}.Node"]
            else:
                args += [name]
                rows += ["null"]
        lines += [f"            var result = Sql.{bind['MethodName']}({', '.join(args)});",
                  "            data[1] = 0; key[0] = 0;",
                  f'            VerifyVendorArguments("{row["Id"]}", result, [{", ".join(rows)}]);', "        }"]
        seen.add(row["Id"])
    if len(seen) != 33:
        raise ValueError(f"Expected exactly 33 binary adaptations, found {len(seen)}")
    return [*lines, "    }"]
