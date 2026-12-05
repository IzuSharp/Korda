"""Compare typed temporal constructors and captured SQL/JSON paths in an installed Native AOT consumer."""
import argparse
from pathlib import Path

from typed_result_matrix import CORPUS

TEMPORALS = (
    ("Time", "TimeOnly", "12:13:14", "new TimeOnly(12, 13, 14)"),
    ("Timestamp", "DateTime", "1999-12-31 12:13:14", "new DateTime(1999, 12, 31, 12, 13, 14)"),
    ("TimestampTz", "DateTimeOffset", "1999-12-31 12:13:14+00", "new DateTimeOffset(1999, 12, 31, 12, 13, 14, TimeSpan.Zero)"),
)


def write(directory):
    directory.mkdir(parents=True, exist_ok=True)
    methods, common, mysql = [], [], []
    for sql, clr, raw, whole in TEMPORALS:
        for digits in range(7):
            fraction = "123456"[:digits]
            ticks = int(fraction.ljust(7, "0"))
            sample = f"{whole}.Add(TimeSpan.FromTicks({ticks}))"
            serial = raw + ("." + fraction if digits else "")
            for required in (False, True):
                target = "SqlTypes." + ("" if required else "Nullable") + sql
                facet = f"{target}.Precision({digits})"
                tag = sql + str(digits) + ("Required" if required else "Optional")
                result = clr if required else clr + "?"
                cast_null = f"({result})null"
                forms = [("Same", facet, "Query", ""), ("Wide", target, "Query", "")]
                if sql == "TimestampTz":
                    forms.extend([("Scalar", target, "Value", ""), ("Wrapped", target, "Query", ".WithUnconditionalWrapper()")])
                for spelling, output, receiver, wrapper in forms:
                    name = spelling + tag
                    methods.append(f"    internal static {result} {name}(OrmSession s, {clr}? v) => "
                                   f'Sql.Select(Sql.Json{receiver}(Sql.JsonArray(Sql.Value(v, SqlTypes.Nullable{sql}.Precision({digits}))), '
                                   f'Sql.Literal("$[0]")){wrapper}.Returning({output}).NullOnError()).Single(s);')
                    compare(common, name, sample, sample)
                    if required:
                        required_null(common, name, "null")
                    else:
                        compare(common, name, "null", cast_null)
                if sql == "TimestampTz":
                    # The reviewed UTC conversion applies to the typed construction above.
                    continue
                for spelling, selector, arguments in (
                    ("Fixed", 'Sql.Literal("$.v")', ""),
                    ("Captured", "Sql.Value(path, SqlTypes.Text)", "string path, "),
                ):
                    name = spelling + tag
                    methods.append(f"    internal static {result} {name}(OrmSession s, JsonText? doc, {arguments}{result} absent, {result} bad) => "
                                   f"Sql.Select(Sql.JsonValue(Sql.Value(doc), {selector}).Returning({facet})"
                                   f".DefaultOnEmpty(Sql.Value(absent, {facet})).DefaultOnError(Sql.Value(bad, {facet}))).Single(s);")
                    path = '"$.v", ' if arguments else ""
                    fallback = whole + ".Add(TimeSpan.FromSeconds(2))"
                    args = f', {path}{whole}, {fallback}'
                    typed = 'JsonText.Parse("""{"v":"' + serial + '"}""")'
                    compare(mysql, name, typed + args, sample)
                    compare(mysql, name, 'JsonText.Parse("{}")' + args, whole)
                    compare(mysql, name, 'JsonText.Parse("""{"v":"invalid"}""")' + args, fallback)
                    json_null = 'JsonText.Parse("""{"v":null}""")' + args
                    if required:
                        required_null(mysql, name, json_null)
                    else:
                        compare(mysql, name, json_null, cast_null)
    for name in ("PrecisionAuto", "PrecisionOff"):
        attr = '[SqlPrecompile(SqlPrecompilePolicy.Off, Reason="Ordinary temporal result control.")]\n' if name == "PrecisionOff" else ""
        (directory / (name + ".cs")).write_text("using Korda.Orm; using Korda.Orm.Execution;\n" + attr +
            "internal static class " + name + " {\n" + "\n".join(methods) + "\n}\n")

    program = (CORPUS / "DocumentPathPolicyProgram.cs.txt").read_text()
    dispatch = 'PathPolicyChecks.Run(connection, session, selected.Family, selected == profile ? "policy" : "replay");'
    if program.count(dispatch) != 1:
        raise ValueError("Expected a single provider dispatch.")
    (directory / "Program.cs").write_text(program.replace(dispatch, 'PrecisionChecks.Run(session, selected.Family, selected == profile ? "native" : "replay");'))
    (directory / "PrecisionChecks.cs").write_text("""using Korda.Orm; using Korda.Orm.Execution;
internal static class PrecisionChecks
{
    internal static void Run(OrmSession s, DatabaseFamily family, string mode)
    {
        int observations = 0;
        void Compare<T>(string label, T expected, Func<T> ordinary, Func<T> compiled)
        {
            T a = ordinary(), b = compiled();
            if (!EqualityComparer<T>.Default.Equals(expected, a) || !EqualityComparer<T>.Default.Equals(expected, b))
                throw new InvalidDataException($"{label}: expected {expected}, ordinary {a}, compiled {b}");
            observations += 2;
        }
        void RequiredNull<T>(string label, Func<T> operation)
        {
            try { _ = operation(); }
            catch (KordaOrmException e) when (e.Code == "KORM-MAP-003" && e.Operation == "Read") { observations++; return; }
            throw new InvalidDataException(label + " returned a required temporal for SQL NULL.");
        }
""" + "\n".join(common) + """
        if (family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
        {
""" + "\n".join(mysql) + """
        }
        Console.WriteLine($"{family} {mode}: {observations} temporal observations");
    }
}
""")


def compare(lines, name, args, expected):
    lines.append(f'        Compare("{name}", {expected}, () => PrecisionOff.{name}(s, {args}), () => PrecisionAuto.{name}(s, {args}));')


def required_null(lines, name, args):
    for cls in ("PrecisionOff", "PrecisionAuto"):
        lines.append(f'        RequiredNull("{name}", () => {cls}.{name}(s, {args}));')


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", required=True, type=Path)
    write(parser.parse_args().write)
