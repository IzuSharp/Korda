using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Analysis;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

// Scalar functions consume immutable nodes. Typed handles connect their results to projection and predicate builders.
internal sealed partial class ScalarFieldCompiler(ImmutableArray<CaptureSlot> captures, SqlTypeDescriptor int32, SqlTypeDescriptor text)
{
    internal sealed record Builders(Func<ScalarExpressionPlan, IField> Field, Func<ScalarExpressionPlan, IStatementPart> Query);

    internal Builders For(ScalarValueType type)
    {
        IField Field(ScalarExpressionPlan expression) => ProjectedField(expression, type, null);
        return new(Field, expression => Query(expression, Field));
    }

    private Field<T> ReplacedOperand<T>(ScalarExpressionPlan expression, ScalarModelSlot slot)
    {
        try
        {
            var original = (Field<T>)ProjectedField(expression.Operands[0], FieldCarrier(expression.Operands[0])!, null);
            IField? replacement = expression.Operands.Length == 1 && slot.Optional ? null :
                ProjectedField(expression.Operands[1], FieldCarrier(expression.Operands[1])!, null);
            return ScalarModel.Replace(original, slot.Function, slot.Ordinal, replacement, slot.Optional);
        }
        catch (Exception error) when (error is KordaOrmException or ArgumentException)
        {
            throw new ScalarValidationException(expression.Invocation, error);
        }
    }

    internal Field<T> Leaf<T>(ScalarExpressionPlan expression, SqlType<T> type)
    {
        if (expression.AtomWitness is { } atomWitness) type = SqlTypes.Define(atomWitness.Descriptor, type);
        if (expression.NamedParameter is { } named) type = SqlTypes.Define(named.Type, type);
        if (DocumentScalar.ModelReplace(expression.Binding.OperationId)) return ReplaceDocumentModel<T>(expression);
        if (expression.ConstantValue is DocumentOption option) return ApplyDocumentOption(expression, type, option);
        if (DocumentScalar.Function(expression.Binding.OperationId) is { } document)
        {
            if (document is FunctionId.JsonArrayLength or FunctionId.JsonbArrayLength)
                return (Field<T>)(IField)DocumentFunction(expression, document, SqlTypes.NullableInt32);
            if (document is FunctionId.JsonValue or FunctionId.JsonQuery) return (Field<T>)(IField)DocumentFunction(expression, document, Sql.NullableJsonType);
            if (document is FunctionId.JsonbValue or FunctionId.JsonbQuery) return (Field<T>)(IField)DocumentFunction(expression, document, Sql.NullableJsonbType);
        }
        if (ConditionalFieldRecipe.Matches(expression.Binding)) return ConditionalFields<T>(expression);
        if (expression.ConstantValue is ScalarFieldModel) return (Field<T>)ReadConditionalModel(expression);
        if (ScalarModelSlot.Replacement(expression.Binding) is { } slot) return ReplacedOperand<T>(expression, slot);
        if (AggregateFieldRecipes.Function(expression.Binding) is { } aggregate) return Aggregate(expression, aggregate, type);
        if (TemporalFieldRecipes.Function(expression.Binding) is { } temporal)
            return new(type, TemporalNode(expression, temporal, type.Descriptor), ParameterValues.Empty);
        if (expression.ConstantValue is ScalarCaseStage)
        {
            var state = CaseStage(expression);
            return new(type, state.Case!, ParameterValues.Empty);
        }
        if (expression.ConstantValue is ScalarConditional conditional)
            return new(type, Conditional(expression, conditional, type.Descriptor), ParameterValues.Empty);
        if (expression.ConstantValue is ScalarCastModel cast)
        {
            var original = QueryProjection.Payload(ProjectedField(expression.Operands[0], cast.Receiver, null));
            try
            {
                var source = global::Korda.Orm.CastModel.Source(original.Node);
                if (cast.Replacement is { } replacement)
                {
                    var field = ProjectedField(expression.Operands[1], replacement, null);
                    return global::Korda.Orm.CastModel.Rebuild(original.Node, QueryProjection.Payload(field).Node, field.TypeDescriptor,
                        type, ParameterValues.Empty);
                }
                return global::Korda.Orm.CastModel.Rebuild(original.Node, source, new SqlFieldOperand(source, ParameterValues.Empty).Type, type, ParameterValues.Empty);
            }
            catch (KordaOrmException error) { throw new ScalarValidationException(expression.Invocation, error); }
        }
        if (expression.ConstantValue is ScalarConversion conversion)
        {
            if (expression.Operands.LastOrDefault() is { Binding.OperationId: "model.a03.castmodel.getcasttype" } getter)
            {
                var original = getter.Operands[0];
                var value = QueryProjection.Payload(ProjectedField(original, ((ScalarCastModel)getter.ConstantValue!).Receiver, null));
                global::Korda.Orm.CastModel.Source(value.Node);
            }
            if (conversion.FieldWitness)
            {
                // Its SQL is erased, but building a witness still performs the original SQL type checks.
                var witness = expression.Operands[^1];
                _ = ProjectedField(witness, FieldCarrier(witness)!, null);
            }
            var input = conversion.RawMember is null ? ProjectedField(expression.Operands[0], conversion.Source, null) : null;
            var descriptor = input?.TypeDescriptor ?? captures[expression.RawOperands.Single().CaptureOrdinal].Descriptor;
            var inputNode = input is null ? Captured(expression.RawOperands.Single().CaptureOrdinal, descriptor) : QueryProjection.Payload(input).Node;
            try
            {
                var node = expression.Binding.OperationId switch
                {
                    "atom.a03.cast" => SqlSemanticBuilder.ExplicitCast(inputNode, descriptor, type.Descriptor),
                    "atom.a03.tryCast" => SqlSemanticBuilder.TryCastOperand(inputNode, descriptor, type.Descriptor),
                    "atom.a03.coerce" => Sql.CoerceNode(inputNode, descriptor, type.Descriptor),
                    _ => SqlSemanticBuilder.Nullability(inputNode, type.Descriptor, SqlSemanticBuilder.EffectiveConversion(inputNode))
                };
                return new(type, node, ParameterValues.Empty);
            }
            catch (KordaOrmException error) { throw new ScalarValidationException(expression.Invocation, error); }
        }
        if (expression.Binding.OperationId == "model.a00.field-operand.typed")
        {
            var witness = Witness(expression.Operands[0]);
            try { return witness.AsField(type); }
            catch (KordaOrmException error) when (error.Code == "KORM-TYPE-003")
            {
                throw new ScalarValidationException(expression.Invocation, error);
            }
        }
        if (FixedRowComparison.IsComponent(expression.Binding.OperationId)) return Component<T>(expression);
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

    internal static SqlType<string> TextType(ScalarExpressionPlan expression) =>
        expression.AtomWitness is { } witness ? SqlTypes.Define(witness.Descriptor, SqlTypes.Text) :
        expression.NamedParameter is { } named ? SqlTypes.Define(named.Type, SqlTypes.Text) :
        expression.ConditionalResult is { } conditional ? new(conditional) :
        expression.ConstantValue is ScalarFieldModel or DocumentOption { TargetMember: null } || DocumentScalar.ModelReplace(expression.Binding.OperationId) || ScalarModelSlot.Replacement(expression.Binding) is not null ? TextType(expression.Operands[0]) :
        expression.ConstantValue is DocumentOption { TargetMember: nameof(SqlTypes.NullableText) } or ScalarConversion { TargetMember: nameof(SqlTypes.NullableText) } or ScalarCastModel { TargetMember: nameof(SqlTypes.NullableText) } or ScalarConditional { ResultMember: nameof(SqlTypes.NullableText) } or ScalarCaseStage { Result.Nullability: SqlNullability.Nullable } ||
        expression.ExplicitNullableReference || expression.Binding.ResultRuleId == "scalar.nullable-text" ||
        ScalarValueType.UsesInferredReference(expression.Binding, expression.Invocation.TargetMethod) ? Sql.GetDataType<string>() : SqlTypes.Text;

    internal Field<string> Text(ScalarExpressionPlan expression) => ConditionalFieldRecipe.Matches(expression.Binding) ? ConditionalFields<string>(expression) :
        FixedRowComparison.IsComponent(expression.Binding.OperationId)
        ? Component<string>(expression) : new(TextType(expression), TextNode(expression), ParameterValues.Empty);

    internal Field<byte[]> Binary(ScalarExpressionPlan expression) => Leaf(expression,
        expression.ExplicitNullableReference || expression.Binding.ResultRuleId == "scalar.nullable-binary" || ScalarValueType.UsesInferredReference(expression.Binding, expression.Invocation.TargetMethod)
            ? Sql.GetDataType<byte[]>() : SqlTypes.Binary);

    private SqlNode TextNode(ScalarExpressionPlan expression)
    {
        if (ConditionalFieldRecipe.Matches(expression.Binding)) return ConditionalFields<string>(expression).Node;
        if (ScalarModelSlot.Replacement(expression.Binding) is { } slot) return ReplacedOperand<string>(expression, slot).Node;
        if (expression.Binding.OperationId == "atom.a06.escape.field")
        {
            try { return Sql.Escape(Text(expression.Operands[0]), ((ScalarPattern)expression.ConstantValue!).Escape!.Value).Node; }
            catch (KordaOrmException error) { throw new ScalarValidationException(expression.Invocation, error); }
        }
        if (expression.ConstantValue is ScalarConversion or ScalarCastModel or ScalarConditional or ScalarCaseStage or ScalarFieldModel or DocumentOption || DocumentScalar.ModelReplace(expression.Binding.OperationId))
            return Leaf(expression, TextType(expression)).Node;
        if (expression.Binding.OperationId == "model.a00.field-operand.typed")
            return Leaf(expression, SqlTypes.Text).Node;
        if (FixedRowComparison.IsComponent(expression.Binding.OperationId)) return Component<string>(expression).Node;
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
            return Function(function, ScalarFunctionRecipes.SqlOperandOrder(expression.Invocation.TargetMethod, operands.MoveToImmutable()), result);
        }
        catch (Exception error) when (error is KordaOrmException { Code: "KORM-QUERY-002" or "KORM-TYPE-001" } ||
            error is ArgumentException && error.Data["KordaCode"] is "KORM-QUERY-002")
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

    internal IField ProjectedField(ScalarExpressionPlan operand, ScalarValueType type, string? alias) =>
        VisitField<IField>(operand, type, new ProjectedAlias(alias));

    private TResult VisitField<TResult>(ScalarExpressionPlan operand, ScalarValueType type, IFieldReader<TResult> reader)
    {
        // The registered UnaryPlus returns the same field, including its descriptor and capture slots.
        if (ArithmeticRecipe.IsUnaryPlus(operand.Binding)) return VisitField(operand.Operands.Single(), type, reader);
        TResult Project<T>(Func<ScalarExpressionPlan, Field<T>> makeField)
        {
            if (operand.Declaration is { DomainName: { } name } domain)
            {
                var descriptor = domain.ValueType.Descriptor;
                var declared = Sql.PostgresType<T>(PostgresTypeFamily.Domain, name, domain.CodecId,
                    static value => value, descriptor.Nullability, descriptor.Facets);
                return reader.Read(Declared(operand, declared));
            }
            return reader.Read(operand.ConstantValue is WindowValueCall ? (Field<T>)ValueWindow(operand) : makeField(operand));
        }
        return type.Member switch
        {
            nameof(SqlXml.Type) when operand.Binding.OperationId is "atom.a02.literal" or "atom.a02.value" =>
                Project<SqlXml?>(e => Leaf(e, SqlTypes.NullableReference(SqlXml.Type))),
            nameof(Sql.JsonType) => Project<JsonText>(e => Leaf(e, Sql.JsonType)),
            nameof(Sql.NullableJsonType) => Project<JsonText?>(e => Leaf(e, Sql.NullableJsonType)),
            nameof(Sql.JsonbType) => Project<JsonbText>(e => Leaf(e, Sql.JsonbType)),
            nameof(Sql.NullableJsonbType) => Project<JsonbText?>(e => Leaf(e, Sql.NullableJsonbType)),
            nameof(AdvancedTypeCatalog.Int4Range) when type.Descriptor == PostgresDeclarationRecipe.NullableInt4Range.Descriptor =>
                Project<SqlRange<int>?>(e => Leaf(e, PostgresDeclarationRecipe.NullableInt4Range)),
            nameof(AdvancedTypeCatalog.Int8Range) when type.Descriptor == PostgresDeclarationRecipe.NullableInt8Range.Descriptor =>
                Project<SqlRange<long>?>(e => Leaf(e, PostgresDeclarationRecipe.NullableInt8Range)),
            nameof(AdvancedTypeCatalog.Cidr) when type.Descriptor == PostgresNetworkTypes.NullableCidr.Descriptor =>
                Project<System.Net.IPNetwork?>(e => Leaf(e, PostgresNetworkTypes.NullableCidr)),
            nameof(AdvancedTypeCatalog.Inet) when type.Descriptor == PostgresNetworkTypes.NullableInet.Descriptor =>
                Project<SqlInet?>(e => Leaf(e, PostgresNetworkTypes.NullableInet)),
            nameof(AdvancedTypeCatalog.Cidr) => Project<System.Net.IPNetwork>(e => Declared(e, AdvancedTypeCatalog.Cidr)),
            nameof(AdvancedTypeCatalog.Citext) => Project<string>(e => Declared(e, AdvancedTypeCatalog.Citext)),
            nameof(AdvancedTypeCatalog.Hstore) => Project<ImmutableDictionary<string, string?>>(e => Declared(e, AdvancedTypeCatalog.Hstore)),
            nameof(AdvancedTypeCatalog.Ltree) => Project<string>(e => Declared(e, AdvancedTypeCatalog.Ltree)),
            nameof(AdvancedTypeCatalog.Inet) => Project<SqlInet>(e => Declared(e, AdvancedTypeCatalog.Inet)),
            nameof(AdvancedTypeCatalog.Int4Range) => Project<SqlRange<int>>(e => Declared(e, AdvancedTypeCatalog.Int4Range)),
            nameof(AdvancedTypeCatalog.Int8Range) => Project<SqlRange<long>>(e => Declared(e, AdvancedTypeCatalog.Int8Range)),
            nameof(SqlTypes.Int8) => Project<sbyte>(e => Leaf(e, SqlTypes.Int8)),
            nameof(SqlTypes.NullableInt8) => Project<sbyte?>(e => Leaf(e, SqlTypes.NullableInt8)),
            nameof(SqlTypes.UInt8) => Project<byte>(e => Leaf(e, SqlTypes.UInt8)),
            nameof(SqlTypes.DecimalInteger) => Project<System.Numerics.BigInteger>(e => Leaf(e, SqlTypes.DecimalInteger)),
            nameof(SqlTypes.NullableDecimalInteger) => Project<System.Numerics.BigInteger?>(e => Leaf(e, SqlTypes.NullableDecimalInteger)),
            nameof(SqlTypes.NullableUInt8) => Project<byte?>(e => Leaf(e, SqlTypes.NullableUInt8)),
            nameof(SqlTypes.Int16) => Project<short>(e => Leaf(e, SqlTypes.Int16)),
            nameof(SqlTypes.NullableInt16) => Project<short?>(e => Leaf(e, SqlTypes.NullableInt16)),
            nameof(SqlTypes.UInt16) => Project<ushort>(e => Leaf(e, SqlTypes.UInt16)),
            nameof(SqlTypes.NullableUInt16) => Project<ushort?>(e => Leaf(e, SqlTypes.NullableUInt16)),
            nameof(SqlTypes.UInt32) => Project<uint>(e => Leaf(e, SqlTypes.UInt32)),
            nameof(SqlTypes.NullableUInt32) => Project<uint?>(e => Leaf(e, SqlTypes.NullableUInt32)),
            nameof(SqlTypes.UInt64) => Project<ulong>(e => Leaf(e, SqlTypes.UInt64)),
            nameof(SqlTypes.NullableUInt64) => Project<ulong?>(e => Leaf(e, SqlTypes.NullableUInt64)),
            nameof(SqlTypes.NullableInt32) => Project<int?>(e => Leaf(e, SqlTypes.NullableInt32)),
            nameof(SqlTypes.Int32) => Project(Int32),
            nameof(SqlTypes.NullableInt64) => Project<long?>(e => Leaf(e, SqlTypes.NullableInt64)),
            nameof(SqlTypes.Int64) => Project(Int64),
            nameof(SqlTypes.Boolean) => Project(Boolean),
            nameof(SqlTypes.NullableBoolean) => Project(NullableBoolean),
            nameof(SqlTypes.Text) => Project(Text),
            nameof(SqlTypes.Binary) => Project(Binary),
            nameof(SqlTypes.Float32) => Project<float>(e => Leaf(e, SqlTypes.Float32)),
            nameof(SqlTypes.NullableFloat32) => Project<float?>(e => Leaf(e, SqlTypes.NullableFloat32)),
            nameof(SqlTypes.OffsetTime) => Project<SqlOffsetTime>(e => Leaf(e, SqlTypes.OffsetTime)),
            nameof(SqlTypes.NullableOffsetTime) => Project<SqlOffsetTime?>(e => Leaf(e, SqlTypes.NullableOffsetTime)),
            nameof(SqlTypes.TupleId) => Project<SqlTupleId>(e => Leaf(e, SqlTypes.TupleId)),
            nameof(SqlTypes.NullableTupleId) => Project<SqlTupleId?>(e => Leaf(e, SqlTypes.NullableTupleId)),
            nameof(SqlTypes.DayToSecond) => Project<TimeSpan>(e => Leaf(e, SqlTypes.DayToSecond)),
            nameof(SqlTypes.NullableDayToSecond) => Project<TimeSpan?>(e => Leaf(e, SqlTypes.NullableDayToSecond)),
            nameof(SqlTypes.Date) => Project<System.DateOnly>(e => Leaf(e, SqlTypes.Date)),
            nameof(SqlTypes.NullableDate) => Project<System.DateOnly?>(e => Leaf(e, SqlTypes.NullableDate)),
            nameof(SqlTypes.Time) => Project<System.TimeOnly>(e => Leaf(e, SqlTypes.Time)),
            nameof(SqlTypes.NullableTime) => Project<System.TimeOnly?>(e => Leaf(e, SqlTypes.NullableTime)),
            nameof(SqlTypes.Timestamp) => Project<System.DateTime>(e => Leaf(e, SqlTypes.Timestamp)),
            nameof(SqlTypes.NullableTimestamp) => Project<System.DateTime?>(e => Leaf(e, SqlTypes.NullableTimestamp)),
            nameof(SqlTypes.TimestampTz) => Project<System.DateTimeOffset>(e => Leaf(e, SqlTypes.TimestampTz)),
            nameof(SqlTypes.NullableTimestampTz) => Project<System.DateTimeOffset?>(e => Leaf(e, SqlTypes.NullableTimestampTz)),
            nameof(SqlTypes.Uuid) => Project<System.Guid>(e => Leaf(e, SqlTypes.Uuid)),
            nameof(SqlTypes.NullableUuid) => Project<System.Guid?>(e => Leaf(e, SqlTypes.NullableUuid)),
            nameof(SqlTypes.NullableFloat64) => Project<double?>(e => Leaf(e, SqlTypes.NullableFloat64)),
            nameof(SqlTypes.Float64) => Project<double>(e => Leaf(e, SqlTypes.Float64)),
            nameof(SqlTypes.NullableDecimal) => Project<decimal?>(e => Leaf(e, SqlTypes.NullableDecimal)),
            nameof(SqlTypes.Decimal) => Project<decimal>(e => Leaf(e, SqlTypes.Decimal)),
            _ => throw new InvalidOperationException("Unknown scalar projection carrier.")
        };
    }

    internal Query<object> Query(ScalarExpressionPlan expression, Func<ScalarExpressionPlan, IField> field)
    {
        IField Projection(ScalarExpressionPlan projected) => projected.Binding.OperationId == "metadata.a01.field.as"
            ? Field(projected) : field(projected);
        return expression.Binding.OperationId switch
        {
            "query.order" when expression.ConstantValue is RetainedOrderedQuery ordered => ordered.Query,
            var id when ScalarExpressionPlan.IsQueryLayer(id) => ApplyQueryLayer(expression, input => Query(input, field)),
            "select.where" => Query(expression.Operands[0], field).Where(Predicate(expression.Operands[1])),
            "select.projection" => Sql.Select(Sql.Project<object>(Projection(expression.Operands[0]))),
            "select.distinct-projection" => Sql.Select(Sql.Project<object>(Projection(expression.Operands[0]))).Distinct(),
            _ => Sql.Select(Sql.Project<object>(Projection(expression)))
        };
    }

    internal Field<bool> Boolean(ScalarExpressionPlan expression) => expression.Binding.OperationId == "atom.a04.not"
        ? Sql.Not(Boolean(expression.Operands[0])) : Leaf(expression, SqlTypes.Boolean);

    internal Field<bool?> NullableBoolean(ScalarExpressionPlan expression) => expression.Binding.OperationId switch
    {
        "atom.a04.not" => Sql.Not(NullableBoolean(expression.Operands[0])),
        "atom.a01.field.condition" => Sql.Field(Predicate(expression.Operands[0])),
        "model.a04.conditionoperations.withcondition" => NullableBoolean(expression.Operands[0]).WithCondition(Predicate(expression.Operands[1])),
        _ => Leaf(expression, SqlTypes.NullableBoolean)
    };

    private static ScalarValueType? FieldCarrier(ScalarExpressionPlan expression) =>
        expression.Declaration?.ValueType ?? (expression.Invocation.Type is INamedTypeSymbol { TypeArguments: [var carrier] } ? ScalarValueType.Find(carrier) ?? DocumentScalar.Find(carrier) : null);

    private Condition ConditionOperand(ScalarExpressionPlan expression) => FieldCarrier(expression)?.Member switch
    {
        nameof(SqlTypes.Boolean) => Sql.Condition(Boolean(expression)),
        nameof(SqlTypes.NullableBoolean) => Sql.Condition(NullableBoolean(expression)),
        _ => Predicate(expression)
    };

    private Condition TruthTest(ScalarExpressionPlan operand, bool positive)
    {
        Condition Test<T>(Field<T> field) => positive ? field.IsTrue() : field.IsFalse();
        return FieldCarrier(operand)?.Member switch
        {
            nameof(SqlTypes.Boolean) => Test(Boolean(operand)),
            nameof(SqlTypes.NullableBoolean) => Test(NullableBoolean(operand)),
            nameof(SqlTypes.Int16) => Test(Leaf(operand, SqlTypes.Int16)),
            nameof(SqlTypes.NullableInt16) => Test(Leaf(operand, SqlTypes.NullableInt16)),
            nameof(SqlTypes.Int32) => Test(Int32(operand)),
            nameof(SqlTypes.Int64) => Test(Int64(operand)),
            nameof(SqlTypes.Decimal) => Test(Leaf(operand, SqlTypes.Decimal)),
            nameof(SqlTypes.Float64) => Test(Leaf(operand, SqlTypes.Float64)),
            nameof(SqlTypes.Text) => Test(Text(operand)),
            _ => throw new InvalidOperationException("Unplanned truth-test carrier.")
        };
    }

    private SqlFieldOperand Witness(ScalarExpressionPlan expression)
    {
        var operand = expression.Operands[0];
        try
        {
            if (ScalarModelSlot.Operand(expression.Binding) is { } slot)
            {
                var field = ProjectedField(operand, FieldCarrier(operand)!, null);
                return ScalarModel.Read(field, slot.Function, slot.Ordinal, slot.Optional)
                    ?? throw new ScalarValidationException(expression.Invocation, new NullReferenceException("The optional scalar operand is absent."));
            }
            return expression.Binding.OperationId switch
            {
                _ when expression.ConstantValue is ScalarFieldModel => (SqlFieldOperand)ReadConditionalModel(expression),
                _ when DocumentScalar.ModelRead(expression.Binding.OperationId) => ReadDocumentModel(expression),
                "model.e13.isjson.read-field" or "model.e13.isnotjson.read-field" => Predicate(operand).GetIsJsonField(),
                "model.a06.patternmodel.getpattern" => Predicate(operand).GetPattern(),
                "model.a06.patternmodel.getpatternvalue" => Predicate(operand).GetPatternValue(),
                "model.a03.castmodel.getcastfield" => new SqlFieldOperand(global::Korda.Orm.CastModel.Source(
                    QueryProjection.Payload(ProjectedField(operand, ((ScalarCastModel)expression.ConstantValue!).Receiver, null)).Node), ParameterValues.Empty),
                "model.a00.field-operand.capture" => SqlFieldOperand.From(ProjectedField(operand, FieldCarrier(operand)!, null)),
                "model.a04.conditionoperations.getbooleanfield" => Predicate(operand).GetBooleanField(),
                "model.a04.conditionoperations.getnotfield" => Predicate(operand).GetNotField(),
                _ => throw new InvalidOperationException("Unplanned scalar operand source.")
            };
        }
        catch (KordaOrmException error) when (error.Code is "KORM-QUERY-002" or "KORM-QUERY-004")
        {
            throw new ScalarValidationException(expression.Invocation, error);
        }
    }

    private SqlFragment Fragment(ScalarExpressionPlan expression)
    {
        var declared = (DeclaredPredicate)expression.ConstantValue!;
        var parts = expression.Operands.Skip(expression.Binding.OperationId == "declared.fragment" ? 0 : 1)
            .Select(part =>
            {
                var field = part.Operands[0];
                return SqlTemplatePart.From(ProjectedField(field, FieldCarrier(field)!, null));
            }).ToArray();
        try { return Sql.Fragment(declared.Profile, declared.Text, parts); }
        catch (Exception error) when (error is KordaOrmException or ArgumentException)
        {
            throw new ScalarValidationException(expression.Invocation, error);
        }
    }

    private Query<object> ScalarSubquery(ScalarExpressionPlan operand) =>
        Query(operand, field => ProjectedField(field, FieldCarrier(field)!, null));

    private Condition Exists(ScalarExpressionPlan operand, bool negated)
    {
        if (operand.Invocation.Type is INamedTypeSymbol { TypeArguments: [var result] } && FixedRowComparison.IsDynamicRecord(result))
        {
            var query = Subquery(operand);
            return negated ? Sql.NotExists(query) : Sql.Exists(query);
        }
        var scalar = ScalarSubquery(operand);
        return negated ? Sql.NotExists(scalar) : Sql.Exists(scalar);
    }

    internal Condition Predicate(ScalarExpressionPlan expression)
    {
        var operands = expression.Operands;
        if (expression.ConstantValue is ScalarPattern pattern) return Pattern(expression, pattern);
        if (expression.ConstantValue is ConditionMap or RecordPredicate)
        {
            var condition = Sql.NoCondition();
            for (int i = 0; i < operands.Length; i++)
            {
                var raw = expression.RawOperands[i];
                var type = expression.ConstantValue is RecordPredicate record ? record.Fields[i].Type : ((ConditionMap)expression.ConstantValue).ValueType;
                var field = ProjectedField(operands[i], type, null);
                var captured = Captured(raw.CaptureOrdinal, field.TypeDescriptor);
                var comparison = SqlSemanticBuilder.CheckedCompare(ComparisonKind.Eq, QueryProjection.Payload(field).Node,
                    field.TypeDescriptor, captured, captured.Type);
                condition = condition.And(new Condition(comparison, ParameterValues.Empty));
            }
            return condition;
        }
        if (DocumentScalar.Function(expression.Binding.OperationId) is { } documentFunction)
        {
            var result = DocumentFunction(expression, documentFunction, SqlTypes.NullableBoolean);
            return new(result.Node, result.Captured);
        }
        if (BooleanRecipe.IsFold(expression.Binding))
        {
            if (expression.Binding.OperationId == "model.a04.conditionoperations.addconditions")
            {
                var receiver = Predicate(operands[0]);
                var added = operands.Skip(1).Select(Predicate).ToArray();
                return expression.ConstantValue is ConditionOperator op ? receiver.AddConditions(op, added) : receiver.AddConditions(added);
            }
            var conditions = operands.Select(Predicate).ToArray();
            return expression.Binding.OperationId switch
            {
                "atom.a04.and" => Sql.And(conditions),
                "atom.a04.or" => Sql.Or(conditions),
                "atom.a04.xor" => Sql.Xor(conditions),
                _ => Sql.Condition((ConditionOperator)expression.ConstantValue!, conditions)
            };
        }
        if (expression.Binding.OperationId is "model.a04.conditionoperations.getcondition" or
            "model.a04.conditionoperations.getnotcondition" or "model.a04.conditionoperations.withnotcondition" or
            "model.a04.conditionoperations.withnotfield" or "model.a04.conditionoperations.withbooleanfield")
            return ModelPredicate(expression);
        switch (expression.Binding.OperationId)
        {
            case "model.a07.casemodel.getifcondition": return (Condition)ReadConditionalModel(expression);
            case "model.a04.operatormetadata.identity.connective": return ((ConditionOperator)expression.ConstantValue!).Identity();
            case "declared.condition": return Fragment(operands[0]).AsCondition();
            case "model.a04.conditionoperations.and.text": return ConditionOperand(operands[0]).And(Fragment(expression));
            case "model.a04.conditionoperations.or.text": return ConditionOperand(operands[0]).Or(Fragment(expression));
            case "model.a04.conditionoperations.xor.text": return ConditionOperand(operands[0]).Xor(Fragment(expression));
            case "model.a04.conditionoperations.and.template": return ConditionOperand(operands[0]).And(Fragment(operands[1]));
            case "model.a04.conditionoperations.or.template": return ConditionOperand(operands[0]).Or(Fragment(operands[1]));
            case "model.a04.conditionoperations.xor.template": return ConditionOperand(operands[0]).Xor(Fragment(operands[1]));
            case "model.e13.jsonbkeyexists.replace-key":
            case "model.e13.jsonbkeyexists.replace-json":
            case "model.e13.jsonkeyexists.replace-key":
            case "model.e13.jsonkeyexists.replace-json": return ReplaceDocumentKeyTest(expression);
            case "document.is-json":
            case "document.is-not-json":
            case "model.e13.isjson.replace-field":
            case "model.e13.isnotjson.replace-field": return DocumentTest(expression);
            case "advanced.range.contains": return AdvancedRangeContains(expression);
            case "pg-type.range-contains": return PostgresRangeContains(expression);
            case "model.operator-converse":
                try { return Predicate(operands.Single()).Converse(); }
                catch (KordaOrmException invalid) { throw new ScalarValidationException(expression.Invocation, invalid); }
            case "row.overlaps":
            case "row.compare":
            case "row.subquery-compare":
            case "row.quantified":
            case "row.membership":
            case "row.null-test":
            case "row.range": return RowComparison(expression);
            case "atom.a04.true": return Sql.True();
            case "atom.a04.false": return Sql.False();
            case "atom.a04.unknown": return Sql.Unknown();
            case "atom.a04.andExists": return ConditionOperand(operands[0]).AndExists(ScalarSubquery(operands[1]));
            case "atom.a04.andNotExists": return ConditionOperand(operands[0]).AndNotExists(ScalarSubquery(operands[1]));
            case "atom.a04.orExists": return ConditionOperand(operands[0]).OrExists(ScalarSubquery(operands[1]));
            case "atom.a04.orNotExists": return ConditionOperand(operands[0]).OrNotExists(ScalarSubquery(operands[1]));
            case "atom.a04.xorExists": return ConditionOperand(operands[0]).XorExists(ScalarSubquery(operands[1]));
            case "atom.a04.xorNotExists": return ConditionOperand(operands[0]).XorNotExists(ScalarSubquery(operands[1]));
            case "atom.a05.exists": return Exists(operands[0], negated: false);
            case "atom.a05.notExists": return Exists(operands[0], negated: true);
            case "atom.a05.unique": return Sql.Unique(ScalarSubquery(operands[0]));
            case "atom.a05.notUnique": return Sql.NotUnique(ScalarSubquery(operands[0]));
            case "atom.a04.noCondition": return Sql.NoCondition();
            case "atom.a04.and": return ConditionOperand(operands[0]).And(ConditionOperand(operands[1]));
            case "atom.a04.or": return ConditionOperand(operands[0]).Or(ConditionOperand(operands[1]));
            case "atom.a04.not": return ConditionOperand(operands[0]).Not();
            case "atom.a04.andNot": return ConditionOperand(operands[0]).AndNot(ConditionOperand(operands[1]));
            case "atom.a04.orNot": return ConditionOperand(operands[0]).OrNot(ConditionOperand(operands[1]));
            case "atom.a04.xor": return ConditionOperand(operands[0]).Xor(ConditionOperand(operands[1]));
            case "atom.a04.xorNot": return ConditionOperand(operands[0]).XorNot(ConditionOperand(operands[1]));
            case "atom.a04.condition" when expression.RawOperands is [{ CaptureOrdinal: var raw }]:
                return Sql.Condition(new Field<bool?>(SqlTypes.NullableBoolean, Captured(raw, SqlTypes.NullableBoolean.Descriptor), ParameterValues.Empty));
            case "atom.a04.condition": return ConditionOperand(operands[0]);
            case "atom.a04.isTrue": return TruthTest(operands[0], true);
            case "atom.a04.isFalse": return TruthTest(operands[0], false);
        }
        return Comparison(expression);
    }

    private SqlNode Conditional(ScalarExpressionPlan expression, ScalarConditional conditional, SqlTypeDescriptor resultType)
    {
        string? op = expression.Binding.OperationId;
        int child = 0;
        SqlNode? test = null;
        if (op is "atom.a07.if" or "atom.a07.iif") test = Predicate(expression.Operands[child++]).Node;
        if (op == "atom.a07.nvl2")
        {
            var tested = expression.Operands[child++];
            var value = ProjectedField(tested, FieldCarrier(tested)!, null);
            test = SqlSemanticBuilder.NullTest(QueryProjection.Payload(value).Node, true);
        }
        (SqlNode Node, SqlTypeDescriptor Type) Field(int index)
        {
            var raw = expression.RawOperands.SingleOrDefault(r => r.ParameterOrdinal == index);
            if (raw is not null)
            {
                var descriptor = captures[raw.CaptureOrdinal].Descriptor;
                return (Captured(raw.CaptureOrdinal, descriptor), descriptor);
            }
            var operand = expression.Operands[child++];
            var field = ProjectedField(operand, FieldCarrier(operand)!, null);
            return (QueryProjection.Payload(field).Node, field.TypeDescriptor);
        }
        int first = test is null ? 0 : 1;
        var a = Field(first);
        var b = Field(first + 1);
        try
        {
            if (test is not null)
            {
                var start = SqlSemanticBuilder.Case(CaseKind.Searched, null, [], null, a.Type, null);
                var when = SqlSemanticBuilder.CaseWhen(start, test, a.Node, a.Type);
                return SqlSemanticBuilder.CaseElse(when, b.Node, b.Type);
            }
            if (op == "atom.a07.nullIf")
                return SqlSemanticBuilder.NullFunction(FunctionId.NullIf, a.Node, a.Type, b.Node, b.Type, resultType);
            SqlSemanticBuilder.CheckCoalesceOperand(a.Node, a.Type, b.Node, b.Type);
            return SqlSemanticBuilder.Function(FunctionId.Coalesce, [a.Node, b.Node], resultType, SqlSemanticBuilder.EffectiveConversion(a.Node), false);
        }
        catch (KordaOrmException error) { throw new ScalarValidationException(expression.Invocation, error); }
    }

    private Condition Pattern(ScalarExpressionPlan expression, ScalarPattern pattern)
    {
        var operands = expression.Operands;
        try
        {
            if (expression.Binding.OperationId == "atom.a06.escape")
                return Predicate(operands[0]).Escape(pattern.Escape!.Value);
            switch (expression.Binding.OperationId)
            {
                case "model.a06.patternmodel.withpatternescape": return Predicate(operands[0]).WithPatternEscape(pattern.Escape);
                case "model.a06.patternmodel.withpattern": return Predicate(operands[0]).WithPattern(ProjectedField(operands[1], FieldCarrier(operands[1])!, null));
                case "model.a06.patternmodel.withpatternvalue": return Predicate(operands[0]).WithPatternValue(ProjectedField(operands[1], FieldCarrier(operands[1])!, null));
            }
            var left = Text(operands[0]);
            if (expression.Binding.OperationId?.EndsWith(".quantified", StringComparison.Ordinal) == true)
            {
                var quantified = operands[1];
                var query = ScalarSubquery(quantified.Operands[0]);
                var quantifiedOperation = expression.Binding.OperationId switch
                {
                    "atom.a06.like.quantified" => PredicateOperation.Like,
                    "atom.a06.notLike.quantified" => PredicateOperation.NotLike,
                    "atom.a06.similarTo.quantified" => PredicateOperation.Similar,
                    "atom.a06.notSimilarTo.quantified" => PredicateOperation.NotSimilar,
                    _ => throw new InvalidOperationException("Unknown quantified text pattern.")
                };
                var quantifier = quantified.Invocation.TargetMethod.Name == nameof(Sql.Any) ? Quantifier.Any : Quantifier.All;
                return new(SqlSemanticBuilder.QuantifiedPattern(left.Node, left.TypeDescriptor, query.Node, query.Projection.Shape, quantifier, quantifiedOperation), ParameterValues.Empty);
            }
            var right = expression.RawOperands is [{ CaptureOrdinal: var slot }]
                ? new Field<string>(left.Type, Captured(slot, left.TypeDescriptor), ParameterValues.Empty)
                : Text(operands[1]);
            if (expression.Invocation.TargetMethod.ContainingType.Name == nameof(TextFields))
            {
                var node = SqlSemanticBuilder.Pattern(left.Node, left.TypeDescriptor, right.Node, right.TypeDescriptor,
                    pattern.Escape!.Value, expression.Binding.OperationId == "atom.a06.notLike",
                    expression.Invocation.TargetMethod.Name.EndsWith("Nullable", StringComparison.Ordinal));
                return new(node, ParameterValues.Empty);
            }
            var (operation, negated) = expression.Binding.OperationId switch
            {
                "atom.a06.contains" => (PredicateOperation.Contains, false),
                "atom.a06.containsIgnoreCase" => (PredicateOperation.ContainsIgnoreCase, false),
                "atom.a06.endsWith" => (PredicateOperation.EndsWith, false),
                "atom.a06.endsWithIgnoreCase" => (PredicateOperation.EndsWithIgnoreCase, false),
                "atom.a06.equalIgnoreCase" => (PredicateOperation.EqualIgnoreCase, false),
                "atom.a06.like" => (PredicateOperation.Like, false),
                "atom.a06.likeIgnoreCase" => (PredicateOperation.LikeIgnoreCase, false),
                "atom.a06.likeRegex" => (PredicateOperation.Regex, false),
                "atom.a06.notContains" => (PredicateOperation.Contains, true),
                "atom.a06.notContainsIgnoreCase" => (PredicateOperation.ContainsIgnoreCase, true),
                "atom.a06.notEqualIgnoreCase" => (PredicateOperation.EqualIgnoreCase, true),
                "atom.a06.notLike" => (PredicateOperation.NotLike, false),
                "atom.a06.notLikeIgnoreCase" => (PredicateOperation.LikeIgnoreCase, true),
                "atom.a06.notLikeRegex" => (PredicateOperation.Regex, true),
                "atom.a06.notSimilarTo" => (PredicateOperation.Similar, true),
                "atom.a06.similarTo" => (PredicateOperation.Similar, false),
                "atom.a06.startsWith" => (PredicateOperation.StartsWith, false),
                "atom.a06.startsWithIgnoreCase" => (PredicateOperation.StartsWithIgnoreCase, false),
                _ => throw new InvalidOperationException("Unknown scalar pattern recipe.")
            };
            var scalar = SqlSemanticBuilder.ScalarPattern(left.Node, left.TypeDescriptor, right.Node, right.TypeDescriptor, operation);
            var result = new Condition(negated ? SqlSemanticBuilder.Not(scalar) : scalar, ParameterValues.Empty);
            return pattern.Escape is char escape ? result.Escape(escape) : result;
        }
        catch (KordaOrmException error) { throw new ScalarValidationException(expression.Invocation, error); }
    }

    private Condition ModelPredicate(ScalarExpressionPlan expression)
    {
        var operation = expression.Binding.OperationId;
        var source = expression.Operands[0];
        if (operation == "model.a04.conditionoperations.getcondition") return NullableBoolean(source).GetCondition();
        var condition = Predicate(source);
        try
        {
            if (operation == "model.a04.conditionoperations.getnotcondition") return condition.GetNotCondition();
            var replacement = expression.Operands[1];
            if (operation == "model.a04.conditionoperations.withnotcondition") return condition.WithNotCondition(Predicate(replacement));
            bool negated = operation == "model.a04.conditionoperations.withnotfield";
            if (FieldCarrier(replacement)?.Member == nameof(SqlTypes.Boolean))
            {
                var field = Boolean(replacement);
                return negated ? condition.WithNotField(field) : condition.WithBooleanField(field);
            }
            var nullable = NullableBoolean(replacement);
            return negated ? condition.WithNotField(nullable) : condition.WithBooleanField(nullable);
        }
        catch (KordaOrmException e) when (e.Code == "KORM-QUERY-002")
        {
            throw new ScalarValidationException(expression.Invocation, e);
        }
    }

    internal Field<int> Int32(ScalarExpressionPlan expression) => ConditionalFieldRecipe.Matches(expression.Binding) ?
        ConditionalFields<int>(expression) : new(SqlTypes.Int32, Int32Node(expression), ParameterValues.Empty);

    private SqlNode Int32Node(ScalarExpressionPlan expression)
    {
        if (expression.ConstantValue is DocumentOption || DocumentScalar.ModelReplace(expression.Binding.OperationId)) return Leaf(expression, SqlTypes.Int32).Node;
        if (ConditionalFieldRecipe.Matches(expression.Binding)) return ConditionalFields<int>(expression).Node;
        if (ScalarModelSlot.Replacement(expression.Binding) is { } slot) return ReplacedOperand<int>(expression, slot).Node;
        if (TemporalFieldRecipes.Function(expression.Binding) is { } temporal) return TemporalNode(expression, temporal, int32);
        if (expression.ConstantValue is ScalarConversion or ScalarCastModel or ScalarConditional or ScalarCaseStage or ScalarFieldModel || expression.Binding.OperationId == "model.a00.field-operand.typed")
            return Leaf(expression, SqlTypes.Int32).Node;
        if (FixedRowComparison.IsComponent(expression.Binding.OperationId)) return Component<int>(expression).Node;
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
