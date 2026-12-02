"""Materialize the available providers' explicit bindings and verify each text and pattern site."""
from pathlib import Path
import shutil


FACTORIES = {
    "PostgreSql": "PostgreSqlProfile.Create()",
    "Sqlite": "SqliteProfile.Create()",
    "MySql": "MySqlProfile.Create(0)",
    "MariaDb": "MariaDbProfile.Create(0)",
}

HANDLES = {
    "ConcatHandle": ("string", 'TextFields.Concat(Sql.Literal("V"), p)', "Text", "Va!_b", "scalar.concat"),
    "ConcatNullableHandle": ("string?", "TextFields.ConcatNullable(Sql.Literal<string?>(null), p)", "NullableText", None, "scalar.concat"),
    "LikeHandle": ("bool?", '''Sql.Field(TextFields.Like(Sql.Literal("a_b"), p, '!'))''', "Text", True, "atom.a06.like"),
    "NotLikeHandle": ("bool?", '''Sql.Field(TextFields.NotLike(Sql.Literal("a_b"), p, '!'))''', "Text", False, "atom.a06.notLike"),
    "LikeNullableHandle": ("bool?", '''Sql.Field(TextFields.LikeNullable(Sql.Literal<string?>(null), p, '!'))''', "NullableText", None, "atom.a06.like"),
    "NotLikeNullableHandle": ("bool?", '''Sql.Field(TextFields.NotLikeNullable(Sql.Literal<string?>(null), p, '!'))''', "NullableText", None, "atom.a06.notLike"),
}


def prepare(app, families=("Sqlite",)):
    source = Path(__file__).with_name("TextPatternQueries.cs.txt").read_text().rstrip()
    methods = []
    switches = []
    for family in families:
        checks = []
        for name, (kind, expr, parameter_type, expected, _) in HANDLES.items():
            method = name + family
            methods.append(f'''    internal static {kind} {method}(OrmSession s) {{
        var p = Sql.Param("pattern", SqlTypes.{parameter_type});
        return SqlRenderer.Render(Sql.Select({expr}), {FACTORIES[family]}).Bind(ParameterValues.Empty.With(p, "a!_b")).First(s);
    }}''')
            value = "null" if expected is None else str(expected).lower() if isinstance(expected, bool) else f'"{expected}"'
            checks.append(f"(compiled ? CompiledTextPatterns.{method}(s) : OrdinaryTextPatterns.{method}(s)) != {value}")
        switches.append(f"case DatabaseFamily.{family}: if (" + " ||\n                    ".join(checks) +
                        ') throw new Exception("Explicit pattern inputs did not retain their declaration or escape."); break;')
    source = source[:-1] + "\n" + "\n".join(methods) + "\n}\n"
    (app / "OrdinaryTextPatterns.cs").write_text(source.replace(
        "internal static class CompiledTextPatterns",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary text and binary pattern control.")]\ninternal static class OrdinaryTextPatterns'))
    for signature in ("internal static bool? Binary(", "internal static bool? QuantifiedBinary("):
        source = source.replace("    " + signature, "    [SqlPrecompile(SqlPrecompilePolicy.Auto)]\n    " + signature)
    (app / "CompiledTextPatterns.cs").write_text(source)
    (app / "TextPatternHandles.cs").write_text("using Korda.Orm; using Korda.Orm.Execution;\n" +
        "internal static class TextPatternHandles { internal static void Verify(OrmSession s, DatabaseFamily family, bool compiled) { switch(family) {\n" +
        "\n".join(switches) + '\ndefault: throw new ArgumentOutOfRangeException(nameof(family)); } } }\n')
    shutil.copyfile(Path(__file__).with_name("TextPatternConsumer.cs.txt"), app / "TextPatternConsumer.cs")


def verify_manifest(app, manifest, families=("Sqlite",)):
    required = {
        "Joined": "scalar.concatWs", "Empty": "scalar.concat", "NullJoined": "scalar.concatWs", "NullConcat": "scalar.concat",
        "CharSuffix": "scalar.concat", "Separator": "model.scalar.getConcatWsSeparator", "Value": "model.scalar.getConcatWsValues",
        "CharLength": "text.charLength64", "Binary": "atom.a06.binaryLike", "QuantifiedBinary": "atom.a06.notBinaryLike.quantified",
        "ReplaceQuantifier": "model.a06.patternmodel.withquantifiedpattern",
        "ReadQuantifier": "model.a06.patternmodel.getquantifiedpattern", "ReadEscape": "model.a06.patternmodel.getpatternescape",
        "Escaped": "atom.a06.escape",
    }
    required.update({name + family: row[-1] for family in families for name, row in HANDLES.items()})
    lines = (app / "CompiledTextPatterns.cs").read_text().splitlines()
    found = []
    for site in manifest["sites"]:
        if site["source"]["logicalPath"] != "CompiledTextPatterns.cs":
            continue
        declaration = next(line for line in reversed(lines[:site["source"]["startLine"]]) if "    internal static " in line)
        method = declaration.split("(")[0].split()[-1]
        found.append(method)
        candidates = site["candidates"]
        actual = {t["profileIdentity"] for t in site["templates"]}
        assert actual == {c["profileIdentity"] for c in candidates if not c["rejectionReason"]}, method
        if actual:
            assert site["classification"] == "Compiled" and required[method] in site["bindingIds"], (method, site["classification"], site["bindingIds"])
        else:
            assert method in ("Binary", "QuantifiedBinary") and site["classification"] == "RuntimeProfileUnknown", method
            assert any(d["code"] == "ORMPC027" for d in site["diagnostics"]), method
        if method in ("Binary", "QuantifiedBinary"):
            assert [c["rejectionReason"] for c in candidates if c["rejectionReason"]] == ["pattern.binary"], method
    assert sorted(found) == sorted(required), found
