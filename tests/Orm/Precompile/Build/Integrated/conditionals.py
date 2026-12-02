"""Build the declared CASE bindings for exactly the providers this SDK project references."""
from pathlib import Path
import shutil

from text_patterns import FACTORIES


HANDLES = {
    "SimpleParameter": ("string", 'Sql.Case(Sql.One(), SqlTypes.Text).When(match: 1, result: text).Else(Sql.Literal("no"))', '"match"', "atom.a07.when.simple"),
    "MixedParameter": ("string", 'Sql.Case(Sql.One(), SqlTypes.Text).When(result: "match", match: number).Else(Sql.Literal("no"))', '"match"', "atom.a07.when.simple"),
    "MissingAlternative": ("int", 'Sql.Case(SqlTypes.Int32).When(Sql.False(), Sql.Two()).Else(number)', '1', "atom.a07.else.searched"),
    "FallbackParameter": ("int", 'Sql.Literal((int?)null).Coalesce(number)', '1', "atom.a07.coalesce"),
    "EqualParameter": ("int?", 'Sql.Literal((int?)1).NullIf(lifted)', 'null', "atom.a07.nullIf"),
    "ReferenceParameter": ("string?", 'Sql.Literal("match").NullIfReference(text)', 'null', "atom.a07.nullIf"),
}


def prepare(app, families=("Sqlite",)):
    source = Path(__file__).with_name("ConditionalQueries.cs.txt").read_text().rstrip()[:-1]
    switches = []
    for family in families:
        checks = []
        for name, (carrier, expression, expected, _) in HANDLES.items():
            method = name + family
            source += f'''    internal static {carrier} {method}(OrmSession session) {{
        var text = Sql.Param("text", SqlTypes.Text);
        var number = Sql.Param("number", SqlTypes.Int32);
        var lifted = Sql.Param("lifted", SqlTypes.NullableInt32);
        return SqlRenderer.RenderAndBind(Sql.Select({expression}), {FACTORIES[family]},
            ParameterValues.Empty.With(text, "match").With(number, 1).With(lifted, (int?)1)).First(session);
    }}
'''
            checks.append(f"(compiled ? CompiledConditionals.{method}(s) : OrdinaryConditionals.{method}(s)) != {expected}")
        switches.append(f"case DatabaseFamily.{family}: if (" + " ||\n               ".join(checks) +
                        ') throw new Exception("Conditional parameters changed their bound branch or result."); break;')
    source += "}\n"
    (app / "CompiledConditionals.cs").write_text(source)
    (app / "OrdinaryConditionals.cs").write_text(source.replace("internal static class CompiledConditionals",
        '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason = "Ordinary conditional controls.")]\ninternal static class OrdinaryConditionals'))
    (app / "ConditionalHandles.cs").write_text("using Korda.Orm; using Korda.Orm.Execution;\n" +
        "internal static class ConditionalHandles { internal static void Verify(OrmSession s, DatabaseFamily family, bool compiled) { switch(family) {\n" +
        "\n".join(switches) + "\ndefault: throw new ArgumentOutOfRangeException(nameof(family)); } } }\n")
    shutil.copyfile(Path(__file__).with_name("ConditionalConsumer.cs.txt"), app / "ConditionalConsumer.cs")


def verify_manifest(app, manifest, families=("Sqlite",)):
    expected = {
        "Searched": "model.a07.casemodel.withsearchedbranches", "Simple": "model.a07.casemodel.withvaluebranches",
        "ReadSearch": "model.a07.casemodel.getsearchedbranches", "MatchPair": "atom.a07.mapFields.first",
        "MapValue": "atom.a07.mapValues.first", "Append": "atom.a07.mapValues.simple", "Choose": "atom.a07.choose",
        "EmptyChoice": "atom.a07.choose", "DeclaredDecode": "atom.a07.decode", "NullSafe": "atom.a07.decode",
        "DecodeValue": "atom.a07.decode", "Tail": "model.a07.sql.decode.raw", "ImplicitNull": "model.a07.sql.decode.raw",
        "FieldTail": "model.a07.fieldoperations.decode.raw", "FieldDefault": "model.a07.fieldoperations.decode.raw",
    }
    expected.update({name + family: row[-1] for family in families for name, row in HANDLES.items()})
    lines = (app / "CompiledConditionals.cs").read_text().splitlines()
    observed = []
    for site in manifest["sites"]:
        if site["source"]["logicalPath"] != "CompiledConditionals.cs":
            continue
        line = next(line for line in reversed(lines[:site["source"]["startLine"]]) if "    internal static " in line)
        name = line.split("(")[0].split()[-1]
        assert site["classification"] == "Compiled" and expected[name] in site["bindingIds"], (name, site)
        assert {t["profileIdentity"] for t in site["templates"]} == {c["profileIdentity"] for c in site["candidates"]}, name
        observed.append(name)
    assert sorted(observed) == sorted(expected), observed
