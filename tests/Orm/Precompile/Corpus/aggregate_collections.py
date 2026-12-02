"""Observable order, separators, insertion of duplicates and binary results for collection aggregates."""


def factory(row, method, column):
    name = method["MethodName"]
    parameters = [item["Type"] for item in method["Parameters"]]
    value = column("Text")
    if name in {"ArrayAgg", "ArrayAggDistinct"}:
        field = column()
        expr = f"Sql.{name}({field}).OrderBy({field}.Desc())"
        count = 2 if name.endswith("Distinct") else 4
        return expr, f"value is SqlArray<int> a && a.Count == {count} && a[0] == 8 && a[{count-1}] == 2"
    if name == "OrderBy":
        array = row["DeclaringType"] == "org.jooq.ArrayAggOrderByStep"
        value = column() if array else value
        key = value + ".Desc()"
        keys = f"(System.Collections.Generic.IEnumerable<SortField>)new SortField[] {{ {key} }}" if "IEnumerable" in parameters[1] else key
        if array:
            return f"Sql.ArrayAgg({value}).OrderBy({keys})", "value is SqlArray<int> a && a.Count == 4 && a[0] == 8 && a[3] == 2"
        return f"Sql.GroupConcat({value}).OrderBy({keys})", 'value?.ToString() == "h,b,b,b"'
    if name == "Separator":
        delimiter = '"|"' if parameters[1] == "System.String" else 'Sql.Literal("|")'
        return f'Sql.GroupConcat(Sql.Literal("z")).Separator({delimiter})', 'value?.ToString() == "z|z|z|z"'
    if name not in {"ListAgg", "ListAggDistinct", "StringAgg", "StringAggDistinct", "BinaryListAgg",
                    "BinaryListAggDistinct", "GroupConcat", "GroupConcatDistinct"}:
        return None
    binary = name.startswith("Binary")
    if binary:
        value = column("Binary", tag="bytes_value")
    distinct = name.endswith("Distinct")
    separator = "," if name.startswith("GroupConcat") else ""
    if len(parameters) == 2:
        separator = "|"
        raw = 'new byte[] { 124 }' if binary else '"|"'
        capture = parameters[1] in {"System.String", "System.Byte[]"}
        arg = raw if capture else f"Sql.Literal({raw})"
        operand = 'Sql.Literal("z")' if capture else value
        expr = f"Sql.{name}({operand}, {arg})"
        values = (["z"] if distinct else ["z"] * 4) if capture else (["h", "b"] if distinct else ["h", "b", "b", "b"])
        if not capture:
            expr += f".OrderBy({value}.Desc())"
    else:
        expr = f"Sql.{name}({value}).OrderBy({value}.Desc())"
        values = ["h", "b"] if distinct else ["h", "b", "b", "b"]
    expected = separator.join(values)
    if binary:
        return expr, f'value is byte[] buffer && Convert.ToHexString(buffer) == "{expected.encode().hex().upper()}"'
    return expr, f'value?.ToString() == "{expected}"'


def refusals(row, method):
    name = method["MethodName"]
    types = [p["Type"] for p in method["Parameters"]]
    sql_type = method["ReturnType"]
    failures = {}
    sqlite = None
    mysql = None
    if types == ["Korda.Orm.Table"]:
        mysql = sqlite = "KORM-DIALECT-001/count.table.nonnull-key"
    if "Distinct" in name and types == ["Korda.Orm.Asterisk"]:
        mysql = sqlite = "KORM-DIALECT-001/aggregate.qualified-asterisk"
    if "Count" in name and types and "RowExpression" in types[0] and not types[0].startswith("Korda.Orm.RowExpression`1<"):
        sqlite = "KORM-DIALECT-001/count.distinct-tuple"
    if (name in {"Avg", "AvgDistinct"} and "System.Decimal" in sql_type or
            name in {"Sum", "SumDistinct"} and "System.Decimal" in types[0]):
        sqlite = "KORM-TYPE-004/Sqlite.Decimal"
    if name in {"ModeReference","MaxByReference","MinByReference"}:
        mysql = "KORM-DIALECT-001/ordered-set.lossless-integer-cell"
    if name == "ModeReference":
        sqlite = "KORM-DIALECT-001/ordered-set.sqlite-coordinate-transport"
    if name in {"ArrayAgg","ArrayAggDistinct"} or row["DeclaringType"] == "org.jooq.ArrayAggOrderByStep":
        sqlite = "KORM-DIALECT-001/aggregate.grammar"
        failures["MySql"] = "KORM-DIALECT-001/mysql.type"
        failures["MariaDb"] = "KORM-DIALECT-001/mariadb.type"
    if name.startswith("BinaryListAgg"):
        sqlite = "KORM-DIALECT-001/binary-concat"
    elif name in {"ListAggDistinct","StringAggDistinct"}:
        sqlite = "KORM-DIALECT-001/sqlite.distinct-separator"
    if name in {"Separator","ListAgg","ListAggDistinct","StringAgg","StringAggDistinct","BinaryListAgg","BinaryListAggDistinct","GroupConcat"} and len(types)==2 and types[1] in {"System.String","System.Byte[]"}:
        mysql = "KORM-DIALECT-001/group-concat.nonliteral-separator"
    if sqlite:
        failures["Sqlite"] = sqlite
    if mysql:
        failures["MySql"] = failures["MariaDb"] = mysql
    return failures
