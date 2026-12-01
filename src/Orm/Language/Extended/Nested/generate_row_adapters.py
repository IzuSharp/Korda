"""Generate the typed jOOQ 3.21 Row1..Row22 and BetweenAndStep1..22 operand forms."""
from pathlib import Path
from textwrap import fill


HERE = Path(__file__).resolve().parent
OPS = ("Eq","Ne","Lt","Le","Gt","Ge","IsDistinctFrom","IsNotDistinctFrom")
RANGES = ("Between","NotBetween","BetweenSymmetric","NotBetweenSymmetric")


def line(items, indent):
    return fill(", ".join(items), width=120, initial_indent=indent, subsequent_indent=indent,
                break_long_words=False, break_on_hyphens=False)


def main():
    factory, methods, collectors = [], [], []
    for degree in range(1, 23):
        ix = range(1, degree+1)
        types = ", ".join(f"T{i}" for i in ix)
        g = f"<{types}>"
        expr, row, step = "RowExpression"+g, "Row"+g, "RowBetweenAnd<RowExpression"+g+">"
        raw = [f"T{i} v{i}" for i in ix]
        fields = [f"Field<T{i}> f{i}" for i in ix]
        values, args = ", ".join(f"v{i}" for i in ix), ", ".join(f"f{i}" for i in ix)

        def emit(name, result, parms, body, documentation, target=methods, public=True):
            target.append("    /// <summary>"+documentation+"</summary>" if public else "")
            target.append(f"    {'public' if public else 'private'} static {result}")
            target.append("        "+name+g+"(")
            target.append(line(parms,"            ")+") =>")
            target.append("        "+body+";")
            target.append("")

        selectors = [f"Func<TItem, Field<T{i}>> get{i}" for i in ix]
        calls = ", ".join(f"get{i}(item)" for i in ix)
        for operation, result, finish in (("ToRowArray",expr+"[]","ToArray"),("ToRowList",f"ImmutableArray<{expr}>","ToImmutableArray")):
            collectors.extend(["    /// <summary>Evaluates the declared field selectors once per input in column order.</summary>",
                        f"    public static {result} {operation}<TItem, {types}>(",
                        line(["IEnumerable<TItem> source",*selectors],"        ")+") =>",
                        f"        source.Select(item => Sql.Row({calls})).{finish}();",""])
        def ext(name, result, parms, body, doc):
            emit(name, result, [f"this {expr} left", *parms], body, doc)

        emit("RowValues",expr,raw,"Row("+", ".join(f"RowValueType<T{i}>.Capture(v{i})" for i in ix)+")",
             "Captures a row using the declared built-in type of each CLR component.",factory)
        emit("BoundRow",expr,[f"{expr} left",f"{row} value"],
             "Sql.Row("+",\n            ".join(f"ExpressionOperand.Capture(value.Value{i}, ((Field<T{i}>)left.Fields[{i-1}]).Type)" for i in ix)+")","",public=False)
        ext("Record",f"SqlRowRecord<{expr}>",[f"{row} values"],"new(left, BoundRow(left, values))","Creates a record with separately retained schema and captured values.")
        methods.extend(["    /// <summary>Uses a statically declared constructor mapping for this row.</summary>",
                        f"    public static Field<TResult> Mapping<{types}, TResult>(",
                        f"        this {expr} left, SqlRowMapping<{row}, TResult> mapping) =>",
                        "        mapping.Apply(left.Fields);",""])
        for i in ix:
            ext(f"Field{i}",f"Field<T{i}>",[],f"(Field<T{i}>)left.Fields[{i-1}]",f"Returns the original typed field at position {i}.")
            emit(f"Field{i}",f"Field<T{i}>",[f"this SqlRowRecord<{expr}> record"],f"record.FieldsRow.Field{i}()",f"Returns the declared record field at position {i}.")
        ext("Fields","ImmutableArray<IField>",[],"left.Fields","Returns the immutable field list in SQL order.")
        ext("Size","int",[],"left.Fields.Length","Returns the fixed number of row components.")
        q = "Query<"+row+">"
        ext("Compare","Condition",["ComparisonKind comparison",f"{expr} right"],"RowCompare(left.Node, left.Captured, comparison, right.Node, right.Captured)","Applies an explicitly selected row comparator.")
        ext("Compare","Condition",["ComparisonKind comparison",f"{row} right"],"left.Compare(comparison, BoundRow(left, right))","Compares a row with captured CLR components.")
        ext("Compare","Condition",["ComparisonKind comparison",q+" right"],"RowQuery(left.Node, left.Captured, comparison, right)","Compares a row with a scalar row subquery.")
        ext("Compare","Condition",["ComparisonKind comparison",f"QuantifiedQuery<{row}> right"],"Quantified(comparison, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right)","Applies an ordinary comparator to a quantified row subquery.")
        ext("Compare","Condition",["ComparisonKind comparison",*fields],f"left.Compare(comparison, Sql.Row({args}))","Compares SQL fields in declared order.")
        ext("Compare","Condition",["ComparisonKind comparison",*raw],f"left.Compare(comparison, new {row}({values}))","Compares CLR values using each left field's capture policy.")
        for op in OPS:
            k="ComparisonKind."+op
            if op.startswith("Is"):
                ext(op,"Condition",[f"{expr} right"],f"left.Compare({k}, right)","Tests SQL null-safe row distinctness.")
                ext(op,"Condition",[f"{row} right"],f"left.Compare({k}, right)","Tests null-safe row distinctness using captured components.")
            ext(op,"Condition",fields,f"left.Compare({k}, Sql.Row({args}))","Compares corresponding SQL fields using SQL row semantics.")
            ext(op,"Condition",raw,f"left.Compare({k}, new {row}({values}))","Captures CLR row components against the corresponding left fields.")
            ext(op,"Condition",[q+" right"],f"RowQuery(left.Node, left.Captured, {k}, right)","Compares the row to the result of a scalar row subquery.")
        for name in RANGES:
            ext(name,step,[f"{expr} lower"],f"new(left, upper => left.{name}(lower, upper))","Starts an inclusive SQL row range.")
            ext(name,step,[f"{row} lower"],f"left.{name}(BoundRow(left, lower))","Starts a range with captured lower components.")
            ext(name,step,fields,f"left.{name}(Sql.Row({args}))","Starts a range with SQL lower components.")
            ext(name,step,raw,f"left.{name}(new {row}({values}))","Starts a range with CLR lower components.")
            ext(name,"Condition",[f"{row} lower",f"{row} upper"],f"left.{name}(BoundRow(left, lower), BoundRow(left, upper))","Checks two captured endpoints against a typed SQL row.")
        for parms,rhs in (([f"{row} upper"],"BoundRow(step.Left, upper)"),(fields,f"Sql.Row({args})"),(raw,f"BoundRow(step.Left, new {row}({values}))")):
            emit("And","Condition",[f"this {step} step",*parms],f"step.And({rhs})","Completes an inclusive row range with matching upper components.")
        for op in ("In","NotIn"):
            ext(op,"Condition",[],"Sql."+("True()" if op=="NotIn" else "False()"),"Tests the row against an empty SQL row list.")
            ext(op,"Condition",[f"IEnumerable<{expr}> rows"],f"left.{op}(rows.ToArray())","Tests an ordered sequence of row expressions.")
            ext(op,"Condition",[f"params {row}[] rows"],f"left.{op}(rows.Select(r => BoundRow(left, r)).ToArray())","Tests captured record values against the SQL row.")
            ext(op,"Condition",[f"IEnumerable<{row}> values"],f"left.{op}(values.Select(r => BoundRow(left, r)).ToArray())","Snapshots a result sequence before applying row membership.")
        if degree==2:
            ext("Overlaps","Condition",fields,f"left.Overlaps(Sql.Row({args}))","Checks overlap against SQL temporal endpoints.")
            ext("Overlaps","Condition",raw,f"left.Overlaps(BoundRow(left, new {row}({values})))","Checks overlap against captured temporal endpoints.")

    expr, step, q = "RowExpressionN","RowBetweenAnd<RowExpressionN>","Query<DynamicRecord>"
    def variable(name, result, params, body, doc):
        methods.extend(["    /// <summary>"+doc+"</summary>",f"    public static {result} {name}(",
                        line(params, "        ")+") =>", "        "+body+";", ""])
    def extn(name,result,params,body,doc):
        variable(name,result,["this RowExpressionN left",*params],body,doc)
    methods.extend(["    /// <summary>Uses a declared constructor mapping for the runtime-degree row.</summary>",
                    "    public static Field<TResult> Mapping<TResult>(this RowExpressionN left, SqlRowMapping<DynamicRecord,TResult> mapping) =>",
                    "        mapping.Apply(Fields(left));",""])
    for form,convert in [("RowExpressionN right","right"),("params IField[] right","Sql.Row(right)"),
                          ("params object?[] right","BindVariable(left, right)"),("DynamicRecord right","BindVariable(left, right)")]:
        body = "RowCompare(left.Node, left.Captured, op, right.Node, right.Captured)" if form=="RowExpressionN right" else f"left.Compare(op, {convert})"
        extn("Compare","Condition",["ComparisonKind op",form],body,"Compares variable-degree rows using their actual SQL descriptors.")
    extn("Compare","Condition",["ComparisonKind op",q+" right"],"RowQuery(left.Node, left.Captured, op, right)","Compares a runtime-degree row with a scalar subquery.")
    extn("Compare","Condition",["ComparisonKind op","QuantifiedQuery<DynamicRecord> right"],"Quantified(op, left.Node, left.Node.Types, left.Node.ConversionIds, left.Captured, right)","Compares a runtime-degree row with a quantified subquery.")
    for op in OPS:
        for form,convert in [("params object?[] right","BindVariable(left, right)"),("params IField[] right","Sql.Row(right)"),("DynamicRecord right","BindVariable(left, right)"),(q+" right","right")]:
            extn(op,"Condition",[form],f"left.Compare(ComparisonKind.{op}, {convert})","Compares a runtime-degree row using typed operands.")
    for op in RANGES:
        for form,convert in [("RowExpressionN lower","lower"),("DynamicRecord lower","BindVariable(left, lower)"),("params IField[] lower","Sql.Row(lower)"),("params object?[] lower","BindVariable(left, lower)")]:
            body=f"new(left, upper => left.{op}(lower, upper))" if form=="RowExpressionN lower" else f"left.{op}({convert})"
            extn(op,step,[form],body,"Starts a variable-degree row range.")
        extn(op,"Condition",["DynamicRecord lower","DynamicRecord upper"],f"left.{op}(BindVariable(left, lower), BindVariable(left, upper))","Checks two captured dynamic records as inclusive endpoints.")
    for form,convert in [("DynamicRecord upper","BindVariable(step.Left, upper)"),("params IField[] upper","Sql.Row(upper)"),("params object?[] upper","BindVariable(step.Left, upper)")]:
        variable("And","Condition",["this "+step+" step",form],f"step.And({convert})","Completes a variable-degree SQL row range.")
    for op in ("In","NotIn"):
        extn(op,"Condition",[],"Sql."+("True()" if op=="NotIn" else "False()"),"Tests the runtime-degree row against an empty SQL row list.")
        extn(op,"Condition",["IEnumerable<RowExpressionN> rows"],f"left.{op}(rows.ToArray())","Tests the runtime-degree row against an ordered sequence.")
        extn(op,"Condition",["params DynamicRecord[] rows"],f"left.{op}(rows.Select(r => BindVariable(left, r)).ToArray())","Tests the row against captured dynamic records.")
        extn(op,"Condition",["IEnumerable<DynamicRecord> rows"],f"left.{op}(rows.Select(r => BindVariable(left, r)).ToArray())","Consumes one sequence of matching dynamic records.")
    header = "// <auto-generated by generate_row_adapters.py from the fixed Row1..22 signatures />\n#nullable enable\nusing System.Collections.Immutable;\n\nnamespace Korda.Orm;\n\n"
    types = []
    scalar = {"short":"Int16","int":"Int32","long":"Int64","ulong":"UInt64","float":"Float32","double":"Float64",
              "decimal":"Decimal","bool":"Boolean","Guid":"Uuid","DateOnly":"Date","TimeOnly":"Time","DateTime":"Timestamp",
              "DateTimeOffset":"TimestampTz","SqlOffsetTime":"OffsetTime"}
    for t,name in scalar.items():
        types.extend(((t,name),(t+"?","Nullable"+name)))
    types.extend((("string","Text"),("byte[]","Binary")))
    checks = "\n".join(f"        if (typeof(T) == typeof({t})) return (SqlType<T>)(object)SqlTypes.{name};" for t,name in types)
    helper = """internal static class RowValueType<T>
{
    internal static Field<T> Capture(T value) => ExpressionOperand.Capture(value, Type());
    internal static SqlType<T> Type()
    {
"""+checks+"""
        throw SqlSemanticBuilder.UnsupportedType("Row.Value");
    }
}
"""
    result=header+"public static partial class Sql\n{\n"+"\n".join(factory)+"}\n\npublic static partial class ExtendedRowOperations\n{\n"+"\n".join(methods)+"}\n\npublic static partial class SqlRows\n{\n"+"\n".join(collectors)+"}\n\n"+helper
    (HERE/"RowAdapters.g.cs").write_text(result)


if __name__ == "__main__":
    main()
