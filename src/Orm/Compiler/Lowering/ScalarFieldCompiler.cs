using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

// Scalar functions consume immutable nodes. Typed handles connect their results to projection and predicate builders.
internal sealed partial class ScalarFieldCompiler(ImmutableArray<CaptureSlot> captures, SqlTypeDescriptor int32, SqlTypeDescriptor text)
{
    internal sealed record Builders(Func<ScalarExpressionPlan, IField> Field, Func<ScalarExpressionPlan, IStatementPart> Query);

    internal Builders For(ScalarValueType type)
    {
        return type.Member switch
        {
            nameof(AdvancedTypeCatalog.Cidr) => Typed<System.Net.IPNetwork>(e => Declared(e, AdvancedTypeCatalog.Cidr)),
            nameof(AdvancedTypeCatalog.Citext) => Typed<string>(e => Declared(e, AdvancedTypeCatalog.Citext)),
            nameof(AdvancedTypeCatalog.Hstore) => Typed<ImmutableDictionary<string,string?>>(e => Declared(e, AdvancedTypeCatalog.Hstore)),
            nameof(AdvancedTypeCatalog.Ltree) => Typed<string>(e => Declared(e, AdvancedTypeCatalog.Ltree)),
            nameof(AdvancedTypeCatalog.Inet) => Typed<SqlInet>(e => Declared(e, AdvancedTypeCatalog.Inet)),
            nameof(AdvancedTypeCatalog.Int4Range) => Typed<SqlRange<int>>(e => Declared(e, AdvancedTypeCatalog.Int4Range)),
            nameof(AdvancedTypeCatalog.Int8Range) => Typed<SqlRange<long>>(e => Declared(e, AdvancedTypeCatalog.Int8Range)),
            nameof(SqlTypes.Int8) => Typed<sbyte>(e => Leaf(e, SqlTypes.Int8)),
            nameof(SqlTypes.NullableInt8) => Typed<sbyte?>(e => Leaf(e, SqlTypes.NullableInt8)),
            nameof(SqlTypes.UInt8) => Typed<byte>(e => Leaf(e, SqlTypes.UInt8)),
            nameof(SqlTypes.DecimalInteger) => Typed<System.Numerics.BigInteger>(e => Leaf(e, SqlTypes.DecimalInteger)),
            nameof(SqlTypes.NullableDecimalInteger) => Typed<System.Numerics.BigInteger?>(e => Leaf(e, SqlTypes.NullableDecimalInteger)),
            nameof(SqlTypes.NullableUInt8) => Typed<byte?>(e => Leaf(e, SqlTypes.NullableUInt8)),
            nameof(SqlTypes.Int16) => Typed<short>(e => Leaf(e, SqlTypes.Int16)),
            nameof(SqlTypes.NullableInt16) => Typed<short?>(e => Leaf(e, SqlTypes.NullableInt16)),
            nameof(SqlTypes.UInt16) => Typed<ushort>(e => Leaf(e, SqlTypes.UInt16)),
            nameof(SqlTypes.NullableUInt16) => Typed<ushort?>(e => Leaf(e, SqlTypes.NullableUInt16)),
            nameof(SqlTypes.UInt32) => Typed<uint>(e => Leaf(e, SqlTypes.UInt32)),
            nameof(SqlTypes.NullableUInt32) => Typed<uint?>(e => Leaf(e, SqlTypes.NullableUInt32)),
            nameof(SqlTypes.Int32) => Typed(Int32),
            nameof(SqlTypes.NullableInt32) => Typed<int?>(e => Leaf(e, SqlTypes.NullableInt32)),
            nameof(SqlTypes.Binary) => Typed(Binary),
            nameof(SqlTypes.Int64) => Typed(Int64),
            nameof(SqlTypes.NullableInt64) => Typed<long?>(e => Leaf(e, SqlTypes.NullableInt64)),
            nameof(SqlTypes.Float32) => Typed<float>(e => Leaf(e, SqlTypes.Float32)),
            nameof(SqlTypes.NullableFloat32) => Typed<float?>(e => Leaf(e, SqlTypes.NullableFloat32)),
            nameof(SqlTypes.Boolean) => Typed<bool>(e => Leaf(e, SqlTypes.Boolean)),
            nameof(SqlTypes.Text) => Typed(Text),
            nameof(SqlTypes.OffsetTime) => Typed<global::Korda.Orm.SqlOffsetTime>(e => Leaf(e, SqlTypes.OffsetTime)),
            nameof(SqlTypes.NullableOffsetTime) => Typed<global::Korda.Orm.SqlOffsetTime?>(e => Leaf(e, SqlTypes.NullableOffsetTime)),
            nameof(SqlTypes.DayToSecond) => Typed<global::System.TimeSpan>(e => Leaf(e, SqlTypes.DayToSecond)),
            nameof(SqlTypes.NullableDayToSecond) => Typed<global::System.TimeSpan?>(e => Leaf(e, SqlTypes.NullableDayToSecond)),
            nameof(SqlTypes.Date) => Typed<System.DateOnly>(e => Leaf(e, SqlTypes.Date)),
            nameof(SqlTypes.NullableDate) => Typed<System.DateOnly?>(e => Leaf(e, SqlTypes.NullableDate)),
            nameof(SqlTypes.Time) => Typed<System.TimeOnly>(e => Leaf(e, SqlTypes.Time)),
            nameof(SqlTypes.NullableTime) => Typed<System.TimeOnly?>(e => Leaf(e, SqlTypes.NullableTime)),
            nameof(SqlTypes.Timestamp) => Typed<System.DateTime>(e => Leaf(e, SqlTypes.Timestamp)),
            nameof(SqlTypes.NullableTimestamp) => Typed<System.DateTime?>(e => Leaf(e, SqlTypes.NullableTimestamp)),
            nameof(SqlTypes.TimestampTz) => Typed<System.DateTimeOffset>(e => Leaf(e, SqlTypes.TimestampTz)),
            nameof(SqlTypes.NullableTimestampTz) => Typed<System.DateTimeOffset?>(e => Leaf(e, SqlTypes.NullableTimestampTz)),
            nameof(SqlTypes.Uuid) => Typed<System.Guid>(e => Leaf(e, SqlTypes.Uuid)),
            nameof(SqlTypes.NullableUuid) => Typed<System.Guid?>(e => Leaf(e, SqlTypes.NullableUuid)),
            nameof(SqlTypes.Float64) => Typed<double>(e => Leaf(e, SqlTypes.Float64)),
            nameof(SqlTypes.NullableFloat64) => Typed<double?>(e => Leaf(e, SqlTypes.NullableFloat64)),
            nameof(SqlTypes.Decimal) => Typed<decimal>(e => Leaf(e, SqlTypes.Decimal)),
            nameof(SqlTypes.NullableDecimal) => Typed<decimal?>(e => Leaf(e, SqlTypes.NullableDecimal)),
            _ => throw new InvalidOperationException("Unknown scalar field carrier.")
        };

        Builders Typed<T>(Func<ScalarExpressionPlan, Field<T>> field) =>
            new(field, expression => Query(expression, field));
    }

    internal Field<T> Leaf<T>(ScalarExpressionPlan expression, SqlType<T> type)
    {
        if (AggregateFieldRecipes.Function(expression.Binding) is { } aggregate) return Aggregate(expression, aggregate, type);
        if (TemporalFieldRecipes.Function(expression.Binding) is { } temporal)
            return new(type, TemporalNode(expression, temporal, type.Descriptor), ParameterValues.Empty);
        if (ArithmeticRecipe.Kind(expression.Binding) is { } kind)
            return new(type, Arithmetic(expression, kind, type.Descriptor), ParameterValues.Empty);
        if (ScalarFunctionRecipes.TryGet(expression.Binding, out var function))
            return new(type, ScalarNode(expression, function, type.Descriptor), ParameterValues.Empty);
        if (expression.Binding.OperationId == "atom.a02.literal" && expression.ConstantValue is null &&
            type.Descriptor.Nullability == SqlNullability.Nullable)
            return Sql.Literal(default!, type);
        if (expression.ConstantValue is T constant) return Sql.Literal(constant, type);
        if (expression.CaptureOrdinal is not int ordinal) throw new InvalidOperationException("Missing scalar projection capture.");
        return new(type, Captured(ordinal, type.Descriptor), ParameterValues.Empty);
    }

    internal Field<T> Declared<T>(ScalarExpressionPlan expression, PostgresTypeDeclaration<T> declaration)
    {
        if (expression.Declaration?.CodecId != declaration.CodecId || expression.CaptureOrdinal is not int ordinal)
            throw new InvalidOperationException("The scalar capture does not select the declared PostgreSQL type.");
        return new(declaration.Type, Captured(ordinal, declaration.Type.Descriptor) with { ConversionId = declaration.CodecId }, ParameterValues.Empty);
    }

    private ParameterNode Captured(int ordinal, SqlTypeDescriptor expected)
    {
        var descriptor = captures[ordinal].Descriptor;
        if (descriptor != expected)
            throw new InvalidOperationException("Scalar operand differs from its planned capture type.");
        return SqlSemanticBuilder.Parameter(new SlotId(ordinal + 1L), descriptor);
    }

    private static SqlType<string> TextType(ScalarExpressionPlan expression) =>
        (expression.Binding.ResultRuleId == "scalar.nullable-text" ||
        ScalarValueType.UsesInferredReference(expression.Binding, expression.Invocation.TargetMethod)) ? Sql.GetDataType<string>() : SqlTypes.Text;

    internal Field<string> Text(ScalarExpressionPlan expression) => new(TextType(expression), TextNode(expression), ParameterValues.Empty);

    internal Field<byte[]> Binary(ScalarExpressionPlan expression) => Leaf(expression,
        expression.Binding.ResultRuleId == "scalar.nullable-binary" || ScalarValueType.UsesInferredReference(expression.Binding, expression.Invocation.TargetMethod)
            ? Sql.GetDataType<byte[]>() : SqlTypes.Binary);

    private SqlNode TextNode(ScalarExpressionPlan expression)
    {
        var type = TextType(expression);
        if (ScalarFunctionRecipes.TryGet(expression.Binding, out var function)) return ScalarNode(expression, function, type.Descriptor);
        if (expression.Binding.OperationId == "atom.a02.literal")
            return SqlSemanticBuilder.Literal(LiteralValue.Create((string)expression.ConstantValue!, type), type.Descriptor);
        if (expression.CaptureOrdinal is { } capture) return Captured(capture, type.Descriptor);
        return Function(TextFieldRecipes.Function(expression.Binding), TextOperands(expression), text);
    }

    private ImmutableArray<SqlNode> TextOperands(ScalarExpressionPlan expression)
    {
        var nodes = ImmutableArray.CreateBuilder<SqlNode>(expression.Binding.ParameterRoles.Length);
        int child = 0;
        for (int i = 0; i < expression.Binding.ParameterRoles.Length; i++)
        {
            var raw = expression.RawOperands.SingleOrDefault(r => r.ParameterOrdinal == i);
            nodes.Add(raw is null ? TextNode(expression.Operands[child++]) : Captured(raw.CaptureOrdinal, text));
        }
        return nodes.MoveToImmutable();
    }

    private SqlNode ScalarNode(ScalarExpressionPlan expression, FunctionId function, SqlTypeDescriptor result)
    {
        var signature = ScalarFunctionRecipes.Signature(function, expression.Invocation.TargetMethod)!;
        var operands = ImmutableArray.CreateBuilder<SqlNode>(expression.Binding.ParameterRoles.Length);
        int child = 0;
        for (int i = 0; i < expression.Binding.ParameterRoles.Length; i++)
        {
            var type = ScalarFunctionRecipes.Input(signature, i);
            if (expression.RawOperands.SingleOrDefault(r => r.ParameterOrdinal == i) is { } raw)
            {
                var capture = captures[raw.CaptureOrdinal];
                operands.Add(Captured(raw.CaptureOrdinal, ScalarFunctions.Descriptor(type, capture.Descriptor.Nullability == SqlNullability.Nullable)));
            }
            else
            {
                var input = expression.Operands[child++];
                var field = (INamedTypeSymbol)input.Invocation.Type!;
                bool lifted = field.TypeArguments[0].OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
                operands.Add((type, lifted) switch
                {
                    (ScalarType.Int32, false) => Int32Node(input),
                    (ScalarType.Int32, true) => Leaf(input, SqlTypes.NullableInt32).Node,
                    (ScalarType.Binary, false) => Binary(input).Node,
                    (ScalarType.Text, false) => TextNode(input),
                    (ScalarType.Int64, false) => Int64(input).Node,
                    (ScalarType.OffsetTime, false) => Leaf(input, SqlTypes.OffsetTime).Node,
                    (ScalarType.OffsetTime, true) => Leaf(input, SqlTypes.NullableOffsetTime).Node,
                    (ScalarType.Date, false) => Leaf(input, SqlTypes.Date).Node,
                    (ScalarType.Date, true) => Leaf(input, SqlTypes.NullableDate).Node,
                    (ScalarType.Time, false) => Leaf(input, SqlTypes.Time).Node,
                    (ScalarType.Time, true) => Leaf(input, SqlTypes.NullableTime).Node,
                    (ScalarType.Timestamp, false) => Leaf(input, SqlTypes.Timestamp).Node,
                    (ScalarType.Timestamp, true) => Leaf(input, SqlTypes.NullableTimestamp).Node,
                    (ScalarType.TimestampTz, false) => Leaf(input, SqlTypes.TimestampTz).Node,
                    (ScalarType.TimestampTz, true) => Leaf(input, SqlTypes.NullableTimestampTz).Node,
                    (ScalarType.Uuid, false) => Leaf(input, SqlTypes.Uuid).Node,
                    (ScalarType.Uuid, true) => Leaf(input, SqlTypes.NullableUuid).Node,
                    (ScalarType.Int64, true) => Leaf(input, SqlTypes.NullableInt64).Node,
                    (ScalarType.Float64, false) => Leaf(input, SqlTypes.Float64).Node,
                    (ScalarType.Float64, true) => Leaf(input, SqlTypes.NullableFloat64).Node,
                    _ => throw new InvalidOperationException("Unexpected registered scalar operand.")
                });
            }
        }
        try
        {
            return Function(function, operands.MoveToImmutable(), result);
        }
        catch (KordaOrmException error) when (error.Code is "KORM-QUERY-002" or "KORM-TYPE-001")
        {
            throw new ScalarValidationException(expression.Invocation, error);
        }
    }

    private static FunctionNode Function(FunctionId function, ImmutableArray<SqlNode> nodes, SqlTypeDescriptor result)
    {
        var types = nodes.Select(node => SqlSemanticBuilder.RelationalFieldType(node)
            ?? throw new InvalidOperationException("A scalar function operand has no descriptor."));
        return SqlSemanticBuilder.ScalarFunction(function, nodes, [.. types], result);
    }

    internal Query<T> Query<T>(ScalarExpressionPlan expression, Func<ScalarExpressionPlan, Field<T>> field) => expression.Binding.OperationId switch
    {
        "select.where" => Query(expression.Operands[0], field).Where(Predicate(expression.Operands[1])),
        "select.projection" => Sql.Select(field(expression.Operands[0])),
        "select.distinct-projection" => Sql.SelectDistinct(field(expression.Operands[0])),
        _ => Sql.Select(field(expression))
    };

    internal Condition Predicate(ScalarExpressionPlan expression)
    {
        var operands = expression.Operands;
        switch (expression.Binding.OperationId)
        {
            case "pg-type.range-contains": return PostgresRangeContains(expression);
            case "atom.a04.true": return Sql.True();
            case "atom.a04.false": return Sql.False();
            case "atom.a04.unknown": return Sql.Unknown();
            case "atom.a04.and": return Predicate(operands[0]).And(Predicate(operands[1]));
            case "atom.a04.or": return Predicate(operands[0]).Or(Predicate(operands[1]));
            case "atom.a04.not": return Predicate(operands[0]).Not();
        }
        return Comparison(expression);
    }

    internal Field<int> Int32(ScalarExpressionPlan expression) => new(SqlTypes.Int32, Int32Node(expression), ParameterValues.Empty);

    private SqlNode Int32Node(ScalarExpressionPlan expression)
    {
        if (TemporalFieldRecipes.Function(expression.Binding) is { } temporal) return TemporalNode(expression, temporal, int32);
        if (ScalarFunctionRecipes.TryGet(expression.Binding, out var function)) return ScalarNode(expression, function, int32);
        if (expression.ConstantValue is int value) return SqlSemanticBuilder.Literal(LiteralValue.Create(value, SqlTypes.Int32), int32);
        if (expression.CaptureOrdinal is { } capture) return Captured(capture, int32);
        if (TextFieldRecipes.TryMeasure(expression.Binding, out var measure)) return Function(measure, TextOperands(expression), int32);
        if (!IntegerFieldRecipe.TryGet(expression.Binding, out var recipe) || recipe.Arity != expression.Operands.Length)
            throw new InvalidOperationException("Unregistered Int32 field constructor.");
        ImmutableArray<SqlNode> operands = [.. expression.Operands.Select(Int32Node)];
        try
        {
            return Function(recipe.Function, operands, int32);
        }
        catch (Exception error) when (error is KordaOrmException { Code: "KORM-QUERY-002" or "KORM-TYPE-001" } ||
            error is ArgumentException && error.Data["KordaCode"] is "KORM-QUERY-002")
        {
            throw new ScalarValidationException(expression.Invocation, error);
        }
    }

    internal Field<long> Int64(ScalarExpressionPlan expression) => Leaf(expression, SqlTypes.Int64);

    private SqlNode Arithmetic(ScalarExpressionPlan expression, ArithmeticKind kind, SqlTypeDescriptor result)
    {
        var left = NumericOperand(expression.Operands[0]);
        var leftType = SqlSemanticBuilder.RelationalFieldType(left)!;
        SqlNode? right = expression.RawOperands is [{ CaptureOrdinal: var capture }]
            ? Captured(capture, captures[capture].Descriptor)
            : expression.Operands.Length == 2 ? NumericOperand(expression.Operands[1]) : null;
        var rightType = right is null ? null : SqlSemanticBuilder.RelationalFieldType(right);
        return SqlSemanticBuilder.PromotedArithmetic(kind, left, leftType, right, rightType, result);
    }

    private SqlNode NumericOperand(ScalarExpressionPlan operand)
    {
        var field = (INamedTypeSymbol)operand.Invocation.Type!;
        return ScalarValueType.Find(field.TypeArguments[0])?.Member switch
        {
            nameof(SqlTypes.Int16) => Leaf(operand, SqlTypes.Int16).Node,
            nameof(SqlTypes.NullableInt16) => Leaf(operand, SqlTypes.NullableInt16).Node,
            nameof(SqlTypes.Int32) => Int32Node(operand),
            nameof(SqlTypes.NullableInt32) => Leaf(operand, SqlTypes.NullableInt32).Node,
            nameof(SqlTypes.Int64) => Int64(operand).Node,
            nameof(SqlTypes.NullableInt64) => Leaf(operand, SqlTypes.NullableInt64).Node,
            nameof(SqlTypes.Float32) => Leaf(operand, SqlTypes.Float32).Node,
            nameof(SqlTypes.NullableFloat32) => Leaf(operand, SqlTypes.NullableFloat32).Node,
            nameof(SqlTypes.Float64) => Leaf(operand, SqlTypes.Float64).Node,
            nameof(SqlTypes.NullableFloat64) => Leaf(operand, SqlTypes.NullableFloat64).Node,
            nameof(SqlTypes.Decimal) => Leaf(operand, SqlTypes.Decimal).Node,
            nameof(SqlTypes.NullableDecimal) => Leaf(operand, SqlTypes.NullableDecimal).Node,
            _ => throw new InvalidOperationException("Unregistered arithmetic operand.")
        };
    }
}
