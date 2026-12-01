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
            nameof(SqlTypes.Int64) => Typed(Int64),
            nameof(SqlTypes.Boolean) => Typed<bool>(e => Leaf(e, SqlTypes.Boolean)),
            nameof(SqlTypes.Text) => Typed(Text),
            nameof(SqlTypes.Float64) => Typed<double>(e => Leaf(e, SqlTypes.Float64)),
            nameof(SqlTypes.Decimal) => Typed<decimal>(e => Leaf(e, SqlTypes.Decimal)),
            _ => throw new InvalidOperationException("Unknown scalar field carrier.")
        };

        Builders Typed<T>(Func<ScalarExpressionPlan, Field<T>> field) =>
            new(field, expression => Query(expression, field));
    }

    internal Field<T> Leaf<T>(ScalarExpressionPlan expression, SqlType<T> type)
    {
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
        ScalarValueType.UsesInferredText(expression.Binding, expression.Invocation.TargetMethod) ? Sql.GetDataType<string>() : SqlTypes.Text;

    internal Field<string> Text(ScalarExpressionPlan expression) => new(TextType(expression), TextNode(expression), ParameterValues.Empty);

    private SqlNode TextNode(ScalarExpressionPlan expression)
    {
        if (ScalarFunctionRecipes.TryGet(expression.Binding, out var function)) return ScalarNode(expression, function, text);
        var type = TextType(expression);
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
        var signature = ScalarFunctions.Signature(function)!;
        var operands = ImmutableArray.CreateBuilder<SqlNode>(expression.Binding.ParameterRoles.Length);
        int child = 0;
        for (int i = 0; i < expression.Binding.ParameterRoles.Length; i++)
        {
            var type = signature.Inputs[i];
            if (expression.RawOperands.SingleOrDefault(r => r.ParameterOrdinal == i) is { } raw)
                operands.Add(Captured(raw.CaptureOrdinal, ScalarFunctions.Descriptor(type, false)));
            else
            {
                var input = expression.Operands[child++];
                operands.Add(type switch
                {
                    ScalarType.Int32 => Int32Node(input), ScalarType.Text => TextNode(input),
                    ScalarType.Int64 => Int64(input).Node, ScalarType.Float64 => Leaf(input, SqlTypes.Float64).Node,
                    _ => throw new InvalidOperationException("Unexpected registered scalar operand.")
                });
            }
        }
        return Function(function, operands.MoveToImmutable(), result);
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
        var carrier = ArithmeticRecipe.Input(expression.Invocation.TargetMethod)!;
        var input = ScalarValueType.Find(carrier)!.Descriptor;
        SqlNode Child(ScalarExpressionPlan operand) => carrier.SpecialType switch
        {
            SpecialType.System_Int32 => Int32Node(operand),
            SpecialType.System_Int64 => Int64(operand).Node,
            SpecialType.System_Double => Leaf(operand, SqlTypes.Float64).Node,
            SpecialType.System_Decimal => Leaf(operand, SqlTypes.Decimal).Node,
            _ => throw new InvalidOperationException("Unsupported arithmetic input descriptor.")
        };
        var left = Child(expression.Operands[0]);
        var right = expression.RawOperands is [{ CaptureOrdinal: var capture }] ? Captured(capture, input)
            : expression.Operands.Length == 2 ? Child(expression.Operands[1]) : null;
        return SqlSemanticBuilder.PromotedArithmetic(kind, left, input, right, right is null ? null : input, result);
    }
}
