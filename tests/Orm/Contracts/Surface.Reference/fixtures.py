"""Mechanical degree-1..22 and terminal overloads in the frozen Foundation surface."""

from pathlib import Path


def row_sources(directory: Path, role: str) -> None:
    facade = ["    public static RowExpressionN Row(params IField[] fields) => throw null!;"]
    operations = []
    insert_values = []
    consumers = []
    for degree in range(1, 23):
        parameters = [f"T{i}" for i in range(1, degree + 1)]
        generics = "<" + ", ".join(parameters) + ">"
        row = "Row" + generics
        expression = "RowExpression" + generics
        query = "Query<" + (parameters[0] if degree == 1 else row) + ">"
        fields = ", ".join(f"Field<{t}> f{i}" for i, t in enumerate(parameters, 1))
        values = ", ".join(f"Field<{t}> value{i}" for i, t in enumerate(parameters, 1))
        insert_values.append(f"    public static InsertBuilder Values{generics}(this InsertBuilder command, {values}) => throw null!;")
        arguments = ", ".join(f"f{i}" for i in range(1, degree + 1))
        facade.append(f"    public static {expression} Row{generics}({fields}) => throw null!;")
        if degree > 2:
            facade.append(f"    public static {query} Select{generics}({fields}) => throw null!;")
        checks = [
            f"    internal static void Degree{degree}{generics}(InsertBuilder insert, {fields}, {row} row)",
            "    {",
            f"        {query} query = Sql.Select({arguments});",
            f"        {expression} left = Sql.Row({arguments});",
            f"        InsertBuilder appended = insert.Values{generics}({arguments});",
        ]
        for name in ("Eq", "Ne", "Lt", "Le", "Gt", "Ge"):
            for typ, variable in ((expression, "left"), (row, "row")):
                operations.append(f"    public static Condition {name}{generics}(this {expression} left, {typ} right) => throw null!;")
                checks.append(f"        _ = left.{name}({variable});")
        for name in ("IsNull", "IsNotNull"):
            operations.append(f"    public static Condition {name}{generics}(this {expression} row) => throw null!;")
            checks.append(f"        _ = left.{name}();")
        for name in ("In", "NotIn"):
            operations.append(f"    public static Condition {name}{generics}(this {expression} row, {query} query) => throw null!;")
            checks.append(f"        _ = left.{name}(query);")
        checks.extend(f"        {t} item{i} = row.Value{i};" for i, t in enumerate(parameters, 1))
        consumers.extend([*checks, "    }", ""])
    facade.extend(["}", "", "public static class RowOperations", "{", *operations, "}"])
    any_degree = ["public static class ExtendedRowOperations", "{"]
    dynamic_checks = ["    internal static void UnknownDegree(IField[] fields, Query<DynamicRecord> query)", "    {",
                      "        RowExpressionN row = Sql.Row(fields);",
                      "        int degree = row.Degree;", "        _ = row.Types;"]
    for name in ("Eq", "Ne", "Lt", "Le", "Gt", "Ge", "IsDistinctFrom", "IsNotDistinctFrom"):
        any_degree.append(f"    public static Condition {name}(this RowExpressionN left, RowExpressionN right) => throw null!;")
        dynamic_checks.append(f"        _ = row.{name}(row);")
    for name in ("IsNull", "IsNotNull"):
        any_degree.append(f"    public static Condition {name}(this RowExpressionN row) => throw null!;")
        dynamic_checks.append(f"        _ = row.{name}();")
    for name in ("In", "NotIn"):
        any_degree.append(f"    public static Condition {name}(this RowExpressionN row, Query<DynamicRecord> query) => throw null!;")
        dynamic_checks.append(f"        _ = row.{name}(query);")
    if role == "language":
        (directory / "RowOverloads.cs").write_text("\n".join([
            "namespace Korda.Orm;", "", "public static partial class Sql", "{", *facade, "",
            *any_degree, "}", "", "public static partial class DmlOperations", "{", *insert_values, "}", ""
        ]))
        return
    (directory / "RowConsumer.cs").write_text("\n".join([
        "using Korda.Orm;", "", "namespace PublicConsumer;", "", "internal static class RowConsumer", "{",
        *consumers, *dynamic_checks, "    }", "}", ""
    ]))


def cardinalities(directory: Path) -> None:
    body = []
    for name in ("First", "Single", "FirstOrDefault", "SingleOrDefault"):
        result = "T?" if name.endswith("OrDefault") else "T"
        for receiver, method, arguments in (
            ("query", name, "session"),
            ("returning", name, "session"),
            ("bound", name, "session"),
            ("bound", name, "session, mapping"),
            ("compiled", name, "session, args"),
            ("session", "Query" + name + "<T>", '"select x", parameters, options'),
            ("grid", "Read" + name + "<T>", ""),
        ):
            async_method = method.replace("<T>", "") + "Async" + ("<T>" if "<T>" in method else "")
            async_args = arguments + (", " if arguments else "") + "token"
            body.extend(["        {", f"            {result} value = {receiver}.{method}({arguments});",
                         f"            Task<{result}> later = {receiver}.{async_method}({async_args});", "        }"])
    (directory / "Cardinalities.cs").write_text("\n".join([
        "using Korda.Orm;", "using Korda.Orm.Execution;", "namespace PublicConsumer;",
        "internal static class Cardinalities", "{",
        "    internal static void Check<T>(Query<T> query, ReturningMutation<T> returning, BoundCommand<T> bound,",
        "        OrmSession session, CompiledMapping<T> mapping, CompiledQuery<int, T> compiled, int args,",
        "        ResultReader grid, object? parameters, CommandOptions options, CancellationToken token)",
        "    {", *body, "    }", "}", ""
    ]))


if __name__ == "__main__":
    import argparse
    from expression_fixtures import write_expressions

    parser = argparse.ArgumentParser()
    parser.add_argument("role", choices=["language", "consumer"])
    parser.add_argument("directory", type=Path)
    args = parser.parse_args()
    args.directory.mkdir(parents=True, exist_ok=True)
    row_sources(args.directory, args.role)
    write_expressions(args.directory, args.role)
    if args.role == "consumer":
        cardinalities(args.directory)
