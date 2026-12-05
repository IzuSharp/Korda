using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal static partial class StructuralDocumentConstructor
{
    internal static string ReceiverKind(object? receiver, IOperation at)
    {
        if (receiver is not IField field) throw Unknown(at);
        return QueryProjection.Payload(field).Node switch
        {
            JsonConstructionNode { Operation: FunctionId.JsonArray or FunctionId.JsonbArray, Arguments: [QueryNode] } => "jsonarrayquery",
            JsonConstructionNode { Operation: FunctionId.JsonArray or FunctionId.JsonbArray } => "jsonarray",
            JsonConstructionNode { Operation: FunctionId.JsonObject or FunctionId.JsonbObject } => "jsonobject",
            JsonConstructionNode { Operation: FunctionId.JsonQuery or FunctionId.JsonbQuery } => "jsonquery",
            JsonConstructionNode { Operation: FunctionId.JsonValue or FunctionId.JsonbValue } => "jsonvalue",
            AggregateCallNode { Operation: AggregateId.JsonArrayAgg or AggregateId.JsonbArrayAgg } => "jsonarrayagg",
            AggregateCallNode { Operation: AggregateId.JsonObjectAgg or AggregateId.JsonbObjectAgg } => "jsonobjectagg",
            _ => throw Unknown(at)
        };
    }

    internal static object? Apply(string name, object? receiver, object?[] args, IOperation at)
    {
        if ((receiver ?? args.FirstOrDefault()) is SqlJsonEntry entry)
        {
            if (name == nameof(JsonModelOperations.GetJsonEntryKey)) return entry.GetJsonEntryKey();
            if (name == nameof(JsonModelOperations.GetJsonEntryValue)) return entry.GetJsonEntryValue();
            var operand = entry.GetJsonEntryValue();
            return StructuralFieldDispatch.Visit(StructuralArrayModel.RecoverField(operand, operand.Type, at), new TypedEntry(name, entry, at), at);
        }
        if (receiver is SqlJsonKey key)
        {
            if (args is [Query<object> member, SqlTypeDescriptor type]) return FromQuery(member, name, key, type, at);
            if (args is [IField field]) return StructuralFieldDispatch.Visit(field, new KeyValue(key), at);
        }
        return (name, args) switch
        {
            (nameof(Sql.Key), [Field<string> field]) => Sql.Key(field),
            (nameof(Sql.NoJsonEntry), []) => Sql.NoJsonEntry(),
            (nameof(Sql.NoJsonEntry), [SqlTypeDescriptor type]) => WithType(type, new OmittedEntry(), at),
            (nameof(Sql.JsonArray), [IField[] fields]) => Sql.JsonArray(fields),
            (nameof(Sql.JsonbArray), [IField[] fields]) => Sql.JsonbArray(fields),
            (nameof(Sql.JsonArray), [IEnumerable<IField> fields]) => Sql.JsonArray(fields),
            (nameof(Sql.JsonbArray), [IEnumerable<IField> fields]) => Sql.JsonbArray(fields),
            (nameof(Sql.JsonObject), [IField[] fields]) => Sql.JsonObject(fields),
            (nameof(Sql.JsonbObject), [IField[] fields]) => Sql.JsonbObject(fields),
            (nameof(Sql.JsonObject), [SqlJsonEntry[] entries]) => Sql.JsonObject(entries),
            (nameof(Sql.JsonbObject), [SqlJsonEntry[] entries]) => Sql.JsonbObject(entries),
            (nameof(Sql.JsonObject), [IEnumerable<SqlJsonEntry> entries]) => Sql.JsonObject(entries),
            (nameof(Sql.JsonbObject), [IEnumerable<SqlJsonEntry> entries]) => Sql.JsonbObject(entries),
            (nameof(Sql.JsonArrayAgg), [IField value]) => Sql.JsonArrayAgg(value),
            (nameof(Sql.JsonbArrayAgg), [IField value]) => Sql.JsonbArrayAgg(value),
            (nameof(Sql.JsonArrayAggDistinct), [IField value]) => Sql.JsonArrayAggDistinct(value),
            (nameof(Sql.JsonbArrayAggDistinct), [IField value]) => Sql.JsonbArrayAggDistinct(value),
            (_, [Field<string> field, Query<object> query, SqlTypeDescriptor type]) => FromQuery(query, name, field, type, at),
            (_, [Query<object> query]) => FromQuery(query, name, null, null, at),
            (_, [Field<string> field, IField value]) when name is nameof(Sql.JsonEntry) or nameof(Sql.JsonObject) or
                nameof(Sql.JsonbObject) or nameof(Sql.JsonObjectAgg) or nameof(Sql.JsonbObjectAgg) =>
                StructuralFieldDispatch.Visit(value, new NamedMember(name, field, at), at),
            (_, [IField field, ..]) => StructuralFieldDispatch.Visit(field, new Model(name, args, at), at),
            _ => throw Unknown(at)
        };
    }

    private sealed record KeyValue(SqlJsonKey Key) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field) => Key.Value(field);
    }

    private sealed record NamedMember(string Name, Field<string> Key, IOperation At) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field) => Name switch
        {
            nameof(Sql.JsonEntry) => Sql.JsonEntry(Key, field),
            nameof(Sql.JsonObject) => Sql.JsonObject(Key, field),
            nameof(Sql.JsonbObject) => Sql.JsonbObject(Key, field),
            nameof(Sql.JsonObjectAgg) => Sql.JsonObjectAgg(Key, field),
            nameof(Sql.JsonbObjectAgg) => Sql.JsonbObjectAgg(Key, field),
            _ => throw Unknown(At)
        };
    }

    private sealed record TypedEntry(string Name, SqlJsonEntry Entry, IOperation At) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field)
        {
            if (Entry is not SqlJsonEntry<T> typed) throw Unknown(At);
            return Name switch
            {
                "get_Key" => typed.Key,
                "get_Value" => typed.Value,
                nameof(Sql.JsonObjectAgg) => Sql.JsonObjectAgg(typed),
                nameof(Sql.JsonbObjectAgg) => Sql.JsonbObjectAgg(typed),
                _ => throw Unknown(At)
            };
        }
    }

    private sealed record Model(string Name, object?[] Args, IOperation At) : IStructuralFieldOperation
    {
        public object? Run<T>(Field<T> model) => (Name, Args) switch
        {
            (nameof(Sql.JsonEntry), [_]) => Sql.JsonEntry(model),
            (nameof(Sql.JsonObjectAgg), [_]) => Sql.JsonObjectAgg(model),
            (nameof(Sql.JsonbObjectAgg), [_]) => Sql.JsonbObjectAgg(model),
            (nameof(Sql.NoJsonEntry), [_]) => Sql.NoJsonEntry(model),
            (nameof(Sql.NullOnNull), [_]) => model.NullOnNull(),
            (nameof(Sql.AbsentOnNull), [_]) => model.AbsentOnNull(),
            (nameof(JsonModelOperations.GetJsonArrayFields), [_]) => model.GetJsonArrayFields(),
            (nameof(JsonModelOperations.WithJsonArrayFields), [_, IEnumerable<IField> fields]) => model.WithJsonArrayFields(fields),
            (nameof(JsonModelOperations.GetJsonArraySelect), [_, SqlTypeDescriptor type]) => WithType(type, new ReadQuery<T>(model), At),
            (nameof(JsonModelOperations.WithJsonArraySelect), [_, Query<object> query]) => model.WithJsonArraySelect(query),
            (nameof(JsonModelOperations.GetJsonObjectEntries), [_]) => model.GetJsonObjectEntries(),
            (nameof(JsonModelOperations.WithJsonObjectEntries), [_, IEnumerable<SqlJsonEntry> entries]) => model.WithJsonObjectEntries(entries),
            (nameof(JsonModelOperations.GetJsonArrayAggField), [_]) => model.GetJsonArrayAggField(),
            (nameof(JsonModelOperations.WithJsonArrayAggField), [_, IField value]) => model.WithJsonArrayAggField(value),
            (nameof(JsonModelOperations.GetJsonArrayAggDistinct), [_]) => model.GetJsonArrayAggDistinct(),
            (nameof(JsonModelOperations.GetJsonObjectAggEntry), [_]) => model.GetJsonObjectAggEntry(),
            (nameof(JsonModelOperations.WithJsonObjectAggEntry), [_, SqlJsonEntry entry]) => model.WithJsonObjectAggEntry(entry),
            (nameof(JsonModelOperations.GetJsonNullOption), [_]) => model.GetJsonNullOption(),
            (nameof(JsonModelOperations.WithJsonNullOption), [_, JsonNullOption option]) => model.WithJsonNullOption(option),
            (nameof(JsonModelOperations.GetJsonBaseType), [_]) => model.GetJsonBaseType(),
            (nameof(JsonModelOperations.WithJsonBaseType), [_, SqlTypeDescriptor type]) => WithType(type, new BaseType<T>(model), At),
            _ => throw Unknown(At)
        };
    }

    private static object? FromQuery(Query<object> query, string name, object? key, SqlTypeDescriptor? type, IOperation at)
    {
        // Each accepting overload checks ScalarField before constructing a document or entry.
        if (query.Projection.Fields is not [var field]) return Sql.JsonArray(query);
        return StructuralFieldDispatch.Visit(field, new QueryConstructor(query, name, key, type, at), at);
    }

    private sealed record QueryConstructor(Query<object> Body, string Name, object? Key, SqlTypeDescriptor? Result, IOperation At) : IStructuralFieldOperation
    {
        public object? Run<T>(Field<T> field)
        {
            Query<T> query = new(Body.Projection.WithCarrier<T>(), Body.Node, Body.Captured);
            if (Result is not null) return WithType(Result, new SubqueryEntry<T>(Name, query, Key, At), At);
            return Name switch
            {
                nameof(Sql.JsonArray) => Sql.JsonArray(query),
                nameof(Sql.JsonbArray) => Sql.JsonbArray(query),
                _ => throw Unknown(At)
            };
        }
    }

    internal interface ITypeOperation { object Run<T>(SqlType<T> type); }

    private sealed record SubqueryEntry<TSource>(string Name, Query<TSource> Query, object? Key, IOperation At) : ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => (Name, Key) switch
        {
            (nameof(Sql.JsonObject), Field<string> key) => Sql.JsonObject(key, Query, type),
            (nameof(Sql.JsonbObject), Field<string> key) => Sql.JsonbObject(key, Query, type),
            (nameof(Sql.JsonEntry), Field<string> key) => Sql.JsonEntry(key, Query, type),
            (nameof(SqlJsonKey.Value), SqlJsonKey key) => key.Value(Query, type),
            _ => throw Unknown(At)
        };
    }

    private sealed record ReadQuery<TSource>(Field<TSource> Source) : ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => StructuralSqlOperand.PreserveShape(Source.GetJsonArraySelect(type));
    }

    private sealed record OmittedEntry : ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => Sql.NoJsonEntry(type);
    }

    private sealed record BaseType<TSource>(Field<TSource> Source) : ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => Source.WithJsonBaseType(type);
    }

    internal static object WithType(SqlTypeDescriptor descriptor, ITypeOperation operation, IOperation at)
    {
        object Apply<T>(SqlType<T> basis) => operation.Run(SqlTypes.Define(descriptor, basis));
        if (descriptor.Id.Value == "array")
        {
            if (PostgresResultArrays.Int32.Matches(descriptor)) return Array(PostgresResultArrays.Int32);
            if (PostgresResultArrays.NullableInt32.Matches(descriptor)) return Array(PostgresResultArrays.NullableInt32);
            if (PostgresResultArrays.Int64.Matches(descriptor)) return Array(PostgresResultArrays.Int64);
            if (PostgresResultArrays.NullableInt64.Matches(descriptor)) return Array(PostgresResultArrays.NullableInt64);
            if (PostgresResultArrays.Text.Matches(descriptor)) return Array(PostgresResultArrays.Text);

            object Array<T>(PostgresResultArrays.Shape<T> shape) => descriptor.Nullability == SqlNullability.Nullable
                ? operation.Run(shape.Optional) : operation.Run(shape.Required);
        }
        if (descriptor.ClrIdentity == SqlTypes.Text.Descriptor.ClrIdentity && SqlTypeInspection.PostgresEnumResultName(descriptor) is not null)
            return Apply(SqlTypes.Text);
        if (PostgresExtensionTypes.Name(descriptor) is { } extension)
            return extension switch
            {
                "citext" => Reference(PostgresExtensionTypes.Citext.Type),
                "ltree" => Reference(PostgresExtensionTypes.Ltree.Type),
                _ => Reference(PostgresExtensionTypes.Hstore.Type)
            };
        object Reference<T>(SqlType<T> type) where T : class => descriptor.Nullability == SqlNullability.Nullable
            ? Apply(SqlTypes.NullableReference(type)) : Apply(type);
        if (descriptor == AdvancedTypeCatalog.Int4Range.Type.Descriptor) return Apply(AdvancedTypeCatalog.Int4Range.Type);
        if (descriptor == PostgresDeclarationRecipe.NullableInt4Range.Descriptor) return Apply(PostgresDeclarationRecipe.NullableInt4Range);
        if (descriptor == AdvancedTypeCatalog.Int8Range.Type.Descriptor) return Apply(AdvancedTypeCatalog.Int8Range.Type);
        if (descriptor == PostgresDeclarationRecipe.NullableInt8Range.Descriptor) return Apply(PostgresDeclarationRecipe.NullableInt8Range);
        if (descriptor == PostgresNetworkTypes.Inet.Type.Descriptor) return Apply(PostgresNetworkTypes.Inet.Type);
        if (descriptor == PostgresNetworkTypes.NullableInet.Descriptor) return Apply(PostgresNetworkTypes.NullableInet);
        if (descriptor == PostgresNetworkTypes.Cidr.Type.Descriptor) return Apply(PostgresNetworkTypes.Cidr.Type);
        if (descriptor == PostgresNetworkTypes.NullableCidr.Descriptor) return Apply(PostgresNetworkTypes.NullableCidr);
        return (descriptor.Id.Value, descriptor.Nullability) switch
        {
            ("int8", SqlNullability.NonNull) => Apply(SqlTypes.Int8),
            ("int8", SqlNullability.Nullable) => Apply(SqlTypes.NullableInt8),
            ("uint8", SqlNullability.NonNull) => Apply(SqlTypes.UInt8),
            ("uint8", SqlNullability.Nullable) => Apply(SqlTypes.NullableUInt8),
            ("uint16", SqlNullability.NonNull) => Apply(SqlTypes.UInt16),
            ("uint16", SqlNullability.Nullable) => Apply(SqlTypes.NullableUInt16),
            ("uint32", SqlNullability.NonNull) => Apply(SqlTypes.UInt32),
            ("uint32", SqlNullability.Nullable) => Apply(SqlTypes.NullableUInt32),
            ("uint64", SqlNullability.NonNull) => Apply(SqlTypes.UInt64),
            ("uint64", SqlNullability.Nullable) => Apply(SqlTypes.NullableUInt64),
            ("decimal-integer", SqlNullability.NonNull) => Apply(SqlTypes.DecimalInteger),
            ("decimal-integer", SqlNullability.Nullable) => Apply(SqlTypes.NullableDecimalInteger),
            ("uuid", SqlNullability.NonNull) => Apply(SqlTypes.Uuid),
            ("uuid", SqlNullability.Nullable) => Apply(SqlTypes.NullableUuid),
            ("date", SqlNullability.NonNull) => Apply(SqlTypes.Date),
            ("date", SqlNullability.Nullable) => Apply(SqlTypes.NullableDate),
            ("time", SqlNullability.NonNull) => Apply(SqlTypes.Time),
            ("time", SqlNullability.Nullable) => Apply(SqlTypes.NullableTime),
            ("timestamp", SqlNullability.NonNull) => Apply(SqlTypes.Timestamp),
            ("timestamp", SqlNullability.Nullable) => Apply(SqlTypes.NullableTimestamp),
            ("timestamptz", SqlNullability.NonNull) => Apply(SqlTypes.TimestampTz),
            ("timestamptz", SqlNullability.Nullable) => Apply(SqlTypes.NullableTimestampTz),
            ("timetz", SqlNullability.NonNull) => Apply(SqlTypes.OffsetTime),
            ("timetz", SqlNullability.Nullable) => Apply(SqlTypes.NullableOffsetTime),
            ("postgresql.tid", SqlNullability.NonNull) => Apply(SqlTypes.TupleId),
            ("postgresql.tid", SqlNullability.Nullable) => Apply(SqlTypes.NullableTupleId),
            ("interval-day-second", SqlNullability.NonNull) => Apply(SqlTypes.DayToSecond),
            ("interval-day-second", SqlNullability.Nullable) => Apply(SqlTypes.NullableDayToSecond),
            ("binary", SqlNullability.NonNull) => Apply(SqlTypes.Binary),
            ("binary", SqlNullability.Nullable) => Apply(SqlTypes.NullableBinary),
            ("xml", SqlNullability.NonNull) => Apply(SqlXml.Type),
            ("xml", SqlNullability.Nullable) => Apply(SqlTypes.NullableReference(SqlXml.Type)),
            ("int16", SqlNullability.NonNull) => Apply(SqlTypes.Int16),
            ("int16", SqlNullability.Nullable) => Apply(SqlTypes.NullableInt16),
            ("int32", SqlNullability.NonNull) => Apply(SqlTypes.Int32),
            ("int32", SqlNullability.Nullable) => Apply(SqlTypes.NullableInt32),
            ("int64", SqlNullability.NonNull) => Apply(SqlTypes.Int64),
            ("int64", SqlNullability.Nullable) => Apply(SqlTypes.NullableInt64),
            ("float32", SqlNullability.NonNull) => Apply(SqlTypes.Float32),
            ("float32", SqlNullability.Nullable) => Apply(SqlTypes.NullableFloat32),
            ("float64", SqlNullability.NonNull) => Apply(SqlTypes.Float64),
            ("float64", SqlNullability.Nullable) => Apply(SqlTypes.NullableFloat64),
            ("decimal", SqlNullability.NonNull) => Apply(SqlTypes.Decimal),
            ("decimal", SqlNullability.Nullable) => Apply(SqlTypes.NullableDecimal),
            ("boolean", SqlNullability.NonNull) => Apply(SqlTypes.Boolean),
            ("boolean", SqlNullability.Nullable) => Apply(SqlTypes.NullableBoolean),
            ("text", SqlNullability.NonNull) => Apply(SqlTypes.Text),
            ("text", SqlNullability.Nullable) => Apply(SqlTypes.NullableText),
            ("json", SqlNullability.NonNull) => Apply(Sql.JsonType),
            ("json", SqlNullability.Nullable) => Apply(Sql.NullableJsonType),
            ("pg.jsonb", SqlNullability.NonNull) => Apply(Sql.JsonbType),
            ("pg.jsonb", SqlNullability.Nullable) => Apply(Sql.NullableJsonbType),
            _ => throw Unknown(at)
        };
    }

    private static StructuralSqlOperand.Unproved Unknown(IOperation at) =>
        new(at, "ORMPC004", "The SQL/JSON constructor requires a known operand and result type.");
}
