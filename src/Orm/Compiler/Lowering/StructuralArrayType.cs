using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal abstract class StructuralArrayType
{
    internal abstract object Declaration { get; }
    internal abstract SqlTypeDescriptor Descriptor { get; }
    internal abstract SqlTypeDescriptor Element { get; }
    internal abstract IField Recover(SqlFieldOperand operand);
    internal abstract IField Column(Table table, string name, bool nullable);
    internal abstract IField Parameter(bool wholeArray, int ordinal);
    internal abstract IField NamedParameter(SlotId id, string name);
    internal abstract StructuralQuantifiedArray Quantify(IInvocationOperation call, object? input);
    internal abstract TableFunction Unnest(object? source, IOperation at);
    internal abstract object Apply(IInvocationOperation call, object?[] values);
    internal abstract object DeclareLambda(string name, string variable, object?[] arguments, IOperation at);
    internal abstract object ApplyLambda(string name, object? array, object?[] arguments, IOperation at);
    internal abstract object MapFrom<TSource>(SqlArrayType<SqlArray<TSource>, TSource> source, Field<SqlArray<TSource>> array,
        object? mapper, IOperation at);

    internal static StructuralArrayType Create(SqlTypeDescriptor type, IOperation at)
    {
        if (type.ClrType == typeof(short)) return Close(SqlTypes.Int16);
        if (type.ClrType == typeof(short?)) return Close(SqlTypes.NullableInt16);
        if (type.ClrType == typeof(int)) return Close(SqlTypes.Int32);
        if (type.ClrType == typeof(int?)) return Close(SqlTypes.NullableInt32);
        if (type.ClrType == typeof(long)) return Close(SqlTypes.Int64);
        if (type.ClrType == typeof(long?)) return Close(SqlTypes.NullableInt64);
        if (type.ClrType == typeof(string)) return type.Nullability == SqlNullability.Nullable ? Close(SqlTypes.NullableText) : Close(SqlTypes.Text);
        if (type.ClrType == typeof(bool)) return Close(SqlTypes.Boolean);
        if (type.ClrType == typeof(decimal)) return Close(SqlTypes.Decimal);
        if (type.ClrType == typeof(float)) return Close(SqlTypes.Float32);
        if (type.ClrType == typeof(double)) return Close(SqlTypes.Float64);
        throw Unknown(at);

        StructuralArrayType Close<T>(SqlType<T> prototype) => new ClosedArray<T>(Sql.ArrayType(SqlTypes.Define(type, prototype)));
    }

    private static StructuralSqlOperand.Unproved Unknown(IOperation at) =>
        new(at, "ORMPC004", "The SQL array requires a known element type and closed operands.");

    private sealed class ClosedArray<T>(SqlArrayType<SqlArray<T>, T> type) : StructuralArrayType
    {
        internal override object Declaration => type;
        internal override SqlTypeDescriptor Descriptor => type.Type.Descriptor;
        internal override SqlTypeDescriptor Element => type.Element.Descriptor;
        internal override IField Recover(SqlFieldOperand operand) => operand.AsField(type.Type);
        internal override IField Column(Table table, string name, bool nullable) =>
            nullable ? table.Column(name, SqlTypes.Nullable(type.Type)) : table.Column(name, type.Type);
        internal override IField Parameter(bool wholeArray, int ordinal) => wholeArray
            ? StructuralSqlOperand.ParameterField(type.Type, ordinal)
            : StructuralSqlOperand.ParameterField(type.Element, ordinal);

        internal override IField NamedParameter(SlotId id, string name) => new Field<SqlArray<T>>(type.Type,
            SqlSemanticBuilder.Parameter(id, Descriptor) with { DeclaredName = name }, ParameterValues.Empty);

        internal override object DeclareLambda(string name, string variable, object?[] arguments, IOperation at) =>
            StructuralArrayLambdas.Declare(name, variable, type.Element, arguments, at);

        internal override object ApplyLambda(string name, object? array, object?[] arguments, IOperation at) =>
            array is Field<SqlArray<T>> typed ? StructuralArrayLambdas.OnArray(name, type, typed, arguments, at) :
                throw StructuralArrayLambdas.Unknown(at);

        internal override object MapFrom<TSource>(SqlArrayType<SqlArray<TSource>, TSource> source, Field<SqlArray<TSource>> array,
            object? mapper, IOperation at) => StructuralArrayLambdas.Map(source, array, type, mapper, at);

        internal override StructuralQuantifiedArray Quantify(IInvocationOperation call, object? input) =>
            StructuralQuantifiedArray.Create(call, type, input);

        internal override TableFunction Unnest(object? source, IOperation at) => source switch
        {
            Field<SqlArray<T>> field => Sql.Unnest(type, field),
            IField[] fields when fields.All(f => f is Field<T>) => Sql.Unnest(type, Sql.Array(type, fields.Cast<Field<T>>().ToArray())),
            _ => throw Unknown(at)
        };

        internal override object Apply(IInvocationOperation call, object?[] values)
        {
            // Different CLR overloads retain their original field sequence, query and optional SQL NULL.
            if (call.TargetMethod.Name == nameof(Sql.Array))
            {
                if (values is [_, Query<object> query])
                {
                    var typed = new Query<T>(query.Projection.WithCarrier<T>(), query.Node, query.Captured);
                    return Sql.Array(type, typed);
                }
                if (values is [_, IEnumerable<IField> fields] && fields.All(field => field is Field<T>))
                {
                    var items = fields.Cast<Field<T>>().ToArray();
                    return call.TargetMethod.Parameters[1].IsParams ? Sql.Array(type, items) : Sql.Array(type, items.AsEnumerable());
                }
                throw Unknown(call);
            }
            if (values is [_, Field<SqlArray<T>> array, Field<int> index, SqlTypeDescriptor shape] &&
                call.TargetMethod.Name == nameof(Sql.ArrayGet))
            {
                if (shape.ClrType == typeof(int?)) return Sql.ArrayGet(type, array, index, SqlTypes.Define(shape, SqlTypes.NullableInt32));
                if (shape.ClrType == typeof(long?)) return Sql.ArrayGet(type, array, index, SqlTypes.Define(shape, SqlTypes.NullableInt64));
                if (shape.ClrType == typeof(short?)) return Sql.ArrayGet(type, array, index, SqlTypes.Define(shape, SqlTypes.NullableInt16));
                if (shape.ClrType == typeof(string)) return Sql.ArrayGet(type, array, index, SqlTypes.Define(shape, SqlTypes.NullableText));
                if (shape.ClrType == typeof(bool?)) return Sql.ArrayGet(type, array, index, SqlTypes.Define(shape, SqlTypes.NullableBoolean));
                if (shape.ClrType == typeof(decimal?)) return Sql.ArrayGet(type, array, index, SqlTypes.Define(shape, SqlTypes.NullableDecimal));
                if (shape.ClrType == typeof(float?)) return Sql.ArrayGet(type, array, index, SqlTypes.Define(shape, SqlTypes.NullableFloat32));
                if (shape.ClrType == typeof(double?)) return Sql.ArrayGet(type, array, index, SqlTypes.Define(shape, SqlTypes.NullableFloat64));
                throw Unknown(call);
            }
            if (call.TargetMethod.Name == nameof(Sql.StringToArray) && (object)type is SqlArrayType<SqlArray<string?>, string?> strings &&
                values is [_, Field<string> text, Field<string> separator, null or Field<string>])
                return Sql.StringToArray(strings, text, separator, (Field<string>?)values[3]);
            return (call.TargetMethod.Name, values) switch
            {
                (nameof(Sql.ArrayAppend), [_, Field<SqlArray<T>> left, Field<T> value]) => Sql.ArrayAppend(type, left, value),
                (nameof(Sql.ArrayPrepend), [_, Field<T> value, Field<SqlArray<T>> right]) => Sql.ArrayPrepend(type, value, right),
                (nameof(Sql.ArrayConcat), [_, Field<SqlArray<T>> left, Field<SqlArray<T>> right]) => Sql.ArrayConcat(type, left, right),
                (nameof(Sql.ArrayCat), [_, Field<SqlArray<T>> left, Field<SqlArray<T>> right]) => Sql.ArrayCat(type, left, right),
                (nameof(Sql.ArrayContains), [_, Field<SqlArray<T>> left, Field<T> value]) => Sql.ArrayContains(type, left, value),
                (nameof(Sql.ArrayOverlap), [_, Field<SqlArray<T>> left, Field<SqlArray<T>> right]) => Sql.ArrayOverlap(type, left, right),
                (nameof(Sql.ArrayLength), [_, Field<SqlArray<T>> left]) => Sql.ArrayLength(type, left),
                (nameof(Sql.Cardinality), [_, Field<SqlArray<T>> left]) => Sql.Cardinality(type, left),
                (nameof(Sql.ArrayRemove), [_, Field<SqlArray<T>> left, Field<T> find]) => Sql.ArrayRemove(type, left, find),
                (nameof(Sql.ArrayReplace), [_, Field<SqlArray<T>> left, Field<T> find, Field<T> replacement]) => Sql.ArrayReplace(type, left, find, replacement),
                (nameof(Sql.ArrayReverse), [_, Field<SqlArray<T>> left]) => Sql.ArrayReverse(type, left),
                (nameof(Sql.ArrayFill), [_, Field<T> value, Field<int> length, null or Field<int>]) => Sql.ArrayFill(type, value, length, (Field<int>?)values[3]),
                (nameof(Sql.ArrayFill), [_, Field<T> value, Field<SqlArray<int>> lengths, null or Field<SqlArray<int>>]) => Sql.ArrayFill(type, value, lengths, (Field<SqlArray<int>>?)values[3]),
                (nameof(Sql.ArrayToString), [_, Field<SqlArray<T>> left, Field<string> delimiter, null or Field<string>]) => Sql.ArrayToString(type, left, delimiter, (Field<string>?)values[3]),
                _ => throw Unknown(call)
            };
        }
    }
}
