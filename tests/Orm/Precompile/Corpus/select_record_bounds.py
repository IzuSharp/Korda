"""Exercise the degree-one SELECT range adapters with record and query endpoints."""
from pathlib import Path
import sys


def write(destination):
    destination.mkdir(parents=True, exist_ok=True)
    methods = []
    checks = []
    for operation in ("BetweenSymmetric", "NotBetween", "NotBetweenSymmetric"):
        for kind in ("Record", "Select"):
            method = operation + kind
            source = "first" if kind == "Record" else "Sql.Select(Sql.Literal(2))"
            declarations = []
            for name, number in ([("first", 2), ("last", 7)] if kind == "Record" else [("last", 7)]):
                declarations.extend([
                    f'        var {name}Table = Table.Define(Sql.Name("record_bounds"));',
                    f'        var {name}Value = {name}Table.Column("n", SqlTypes.Int32);',
                    f'        var {name} = Sql.SelectDynamic({name}Value).From({name}Table).Where({name}Value.Eq({number})).First(s);'
                ])
            methods.extend([f"    internal static List<int> {method}(OrmSession s)", "    {", *declarations,
                f"        return Sql.Select(Sql.Literal(41)).Where(Sql.Select(Sql.Literal(4)).{operation}({source}).And(last)).ToList(s);", "    }"])
            checks.append(f'        if (SIDE.{method}(s).Count != {int(operation=="BetweenSymmetric")}) throw new Exception("SIDE.{method}");')
    for name, args, degree in (("Empty", "new IField[] { }", 0), ("Two", 'Sql.One().As("same"), Sql.Two().As("same")', 2)):
        methods.extend([f"    internal static int {name}(OrmSession s) =>",
            f"        Sql.Select(Sql.Literal(Sql.RecordType({args}).Fields.Length)).Single(s);"])
        checks.append(f'        if (SIDE.{name}(s) != {degree}) throw new Exception("SIDE.{name}");')
    source = ["using System;", "using System.Collections.Generic;", "using Korda.Orm;", "using Korda.Orm.Execution;"]
    for owner in ("CompiledSelectBounds", "OriginalSelectBounds"):
        if owner.startswith("Original"):
            source.append('[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Compare the ordinary record bounds and descriptor size.")]')
        source.extend([f"internal static class {owner}", "{", *methods, "}"])
    source.extend(["internal static class SelectBoundsChecks", "{", "    internal static void Run(OrmSession s)", "    {"])
    for owner in ("CompiledSelectBounds", "OriginalSelectBounds"):
        source.extend(check.replace("SIDE", owner) for check in checks)
    source.extend(["    }", "}"])
    (destination/"SelectRecordBounds.cs").write_text("\n".join(source)+"\n")


if __name__ == "__main__":
    write(Path(sys.argv[1]))
