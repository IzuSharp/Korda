using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadClosedFieldAlias(ILocalReferenceOperation read, out IField? field)
    {
        field = null;
        if (read.Type is not INamedTypeSymbol { Name: "Field", ContainingAssembly.Name: "Korda.Orm.Contracts" }) return false;
        if (retainedScalarAliases?.TryGetValue(read.Local, out field) == true) return true;
        if (NameInspectionLiteral.UnchangedLocalInitializer(read) is not IInvocationOperation alias ||
            matcher.Match(alias.TargetMethod).Binding?.ResultRuleId != "field.alias" ||
            alias.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value is not IInvocationOperation scalar ||
            matcher.Match(scalar.TargetMethod).Binding is not { ReplayRecipeId: { } recipe } factory ||
            recipe != "Korda.Orm.Sql." + scalar.TargetMethod.Name ||
            !(scalar.Arguments.IsEmpty || factory.OperationId == "atom.a02.literal" && scalar.Arguments.All(a => a.Value.ConstantValue.HasValue)) ||
            Read(alias, read.Type) is not IField result) return false;
        // Both projection and filter refer to this one original field, including its SQL volatility.
        (retainedScalarAliases ??= new(SymbolEqualityComparer.Default)).Add(read.Local, field = result);
        return true;
    }

    // View and table bodies retain the original projection fields, result shape and captures.
    internal static Query<object> PreserveShape<T>(Query<T> source) =>
        new(source.Projection.WithCarrier<object>(), source.Node, source.Captured);

    private sealed class ArrayProjection : IStructuralFieldOperation
    {
        internal static readonly ArrayProjection Instance = new();
        public object Run<T>(Field<T> field) => PreserveShape(Sql.Select(field));
    }

    private static Query<object>? Projection(IField first, IField? second) => first switch
    {
        Field<byte[]> f => Select(f, second),
        Field<sbyte> f => Select(f, second),
        Field<sbyte?> f => Select(f, second),
        Field<byte> f => Select(f, second),
        Field<byte?> f => Select(f, second),
        Field<ushort> f => Select(f, second),
        Field<ushort?> f => Select(f, second),
        Field<uint> f => Select(f, second),
        Field<uint?> f => Select(f, second),
        Field<ulong> f => Select(f, second),
        Field<ulong?> f => Select(f, second),
        Field<int> f => Select(f, second),
        Field<short> f => Select(f, second),
        Field<short?> f => Select(f, second),
        Field<int?> f => Select(f, second),
        Field<long?> f => Select(f, second),
        Field<float> f => Select(f, second),
        Field<float?> f => Select(f, second),
        Field<double> f => Select(f, second),
        Field<double?> f => Select(f, second),
        Field<decimal> f => Select(f, second),
        Field<decimal?> f => Select(f, second),
        Field<Guid> f => Select(f, second),
        Field<Guid?> f => Select(f, second),
        Field<DateOnly> f => Select(f, second),
        Field<DateOnly?> f => Select(f, second),
        Field<TimeOnly> f => Select(f, second),
        Field<TimeOnly?> f => Select(f, second),
        Field<DateTime> f => Select(f, second),
        Field<DateTime?> f => Select(f, second),
        Field<DateTimeOffset> f => Select(f, second),
        Field<DateTimeOffset?> f => Select(f, second),
        Field<TimeSpan> f => Select(f, second),
        Field<TimeSpan?> f => Select(f, second),
        Field<SqlArray<int>> f => Select(f, second),
        Field<SqlArray<int>?> f => Select(f, second),
        Field<SqlArray<int?>> f => Select(f, second),
        Field<SqlArray<int?>?> f => Select(f, second),
        Field<SqlArray<long>> f => Select(f, second),
        Field<SqlArray<long>?> f => Select(f, second),
        Field<SqlArray<long?>> f => Select(f, second),
        Field<SqlArray<long?>?> f => Select(f, second),
        Field<SqlArray<string?>> f => Select(f, second),
        Field<SqlArray<string?>?> f => Select(f, second),
        Field<SqlRange<int>> f => Select(f, second),
        Field<SqlRange<int>?> f => Select(f, second),
        Field<SqlRange<long>> f => Select(f, second),
        Field<SqlRange<long>?> f => Select(f, second),
        Field<SqlInet> f => Select(f, second),
        Field<SqlInet?> f => Select(f, second),
        Field<System.Net.IPNetwork> f => Select(f, second),
        Field<System.Net.IPNetwork?> f => Select(f, second),
        Field<SqlTupleId> f => Select(f, second),
        Field<SqlTupleId?> f => Select(f, second),
        Field<SqlOffsetTime> f => Select(f, second),
        Field<SqlOffsetTime?> f => Select(f, second),
        Field<System.Collections.Immutable.ImmutableDictionary<string, string?>> f when PostgresExtensionTypes.Name(f.TypeDescriptor) == "hstore" => Select(f, second),
        Field<SqlXml> f => Select(f, second),
        Field<JsonText> f => Select(f, second),
        Field<JsonText?> f => Select(f, second),
        Field<JsonbText> f => Select(f, second),
        Field<JsonbText?> f => Select(f, second),
        Field<long> f => Select(f, second),
        Field<System.Numerics.BigInteger> f => Select(f, second),
        Field<System.Numerics.BigInteger?> f => Select(f, second),
        Field<bool> f => Select(f, second),
        Field<bool?> f => Select(f, second),
        Field<string> f => Select(f, second),
        _ => null
    };

    private static Query<object>? Select<T>(Field<T> first, IField? second) => second switch
    {
        null => PreserveShape(Sql.Select(first)),
        Field<byte[]> f => PreserveShape(Sql.Select(first, f)),
        Field<int> f => PreserveShape(Sql.Select(first, f)),
        Field<int?> f => PreserveShape(Sql.Select(first, f)),
        Field<short> f => PreserveShape(Sql.Select(first, f)),
        Field<long> f => PreserveShape(Sql.Select(first, f)),
        Field<bool> f => PreserveShape(Sql.Select(first, f)),
        Field<string> f => PreserveShape(Sql.Select(first, f)),
        _ => null
    };

    private IField? ReadField(IInvocationOperation call)
    {
        var method = call.TargetMethod;
        if (method.Name == nameof(Sql.Rand) && call.Arguments.IsEmpty && matcher.Match(method).Binding is
            { OperationId: "scalar.rand", SemanticRecipeId: "Korda.Orm.Sql.Rand", ReplayRecipeId: "Korda.Orm.Sql.Rand" } random)
        {
            recipes.Add(random.ReplayRecipeId);
            return Sql.Rand();
        }
        if (method.ContainingType.Name == nameof(NumericFields) &&
            matcher.Match(method).Binding is { ReplayRecipeId: { } recipe } bindingRow &&
            (bindingRow.ResultRuleId == "arithmetic.parameter" && (windowHandles is not null || readingFrozenValues) ||
             bindingRow.ResultRuleId?.StartsWith("arithmetic.promote.", StringComparison.Ordinal) == true &&
             method.Parameters is [{ Type.Name: nameof(Field<int>) }, { Type.Name: nameof(Field<int>) }] &&
             (windowHandles is not null || readingFrozenValues || lambdaArguments.Count != 0 ||
              call.Arguments.Any(a => a.Value is IInvocationOperation window &&
                 window.TargetMethod.Name == nameof(RelationalOperations.Over) &&
                 matcher.Match(window.TargetMethod).Binding?.ResultRuleId == "window.closed"))) &&
            recipe == bindingRow.SemanticRecipeId && recipe == $"Korda.Orm.NumericFields.{method.Name}" &&
            ArithmeticRecipe.Kind(bindingRow) is { } kind && method.ReturnType is INamedTypeSymbol { TypeArguments: [var carrier] } &&
            ScalarValueType.Find(carrier) is { } output)
        {
            var operands = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
            if (operands.Length != 2 || Read(operands[0].Value, operands[0].Parameter!.Type) is not IField left ||
                Read(operands[1].Value, operands[1].Parameter!.Type) is not IField right)
                throw new Unproved(call, "ORMPC004", "Declared arithmetic requires two known typed operands.");
            var leftOperand = SqlFieldOperand.From(left);
            var rightOperand = SqlFieldOperand.From(right);
            var node = SqlSemanticBuilder.PromotedArithmetic(kind, leftOperand.Node, leftOperand.Type, rightOperand.Node, rightOperand.Type, output.Descriptor);
            recipes.Add(recipe);
            IncludesStructuralQuery = true;
            return StructuralArrayModel.RecoverField(new SqlFieldOperand(node,
                ParameterValues.MergeCaptured(leftOperand.Captured, rightOperand.Captured), output.Descriptor), output.Descriptor, call);
        }
        if (method.ContainingType.Name == nameof(Table) && method.ContainingAssembly.Name == "Korda.Orm.Contracts" &&
            method.OriginalDefinition.GetDocumentationCommentId() ==
                "M:Korda.Orm.Table.Column``1(System.String,Korda.Orm.SqlType{``0})" &&
            call.Instance is { } receiver && Read(receiver, receiver.Type!) is Table table)
        {
            var arguments = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
            if (arguments[0].Value.ConstantValue is { HasValue: true, Value: string memberName } &&
                TryReadCompositeColumnType(arguments[1].Value, out var composite))
                return composite!.Column(table, memberName);
            if (arguments[0].Value.ConstantValue is { HasValue: true, Value: string oidName } && DeclaresPostgresOid(arguments[1].Value))
                return table.Column(oidName, SqlTypes.Define<uint>(new(new("postgresql.oid"), typeof(uint), SqlNullability.NonNull, new())));
            if (arguments[0].Value.ConstantValue is not { HasValue: true, Value: string column } ||
                Read(arguments[1].Value, arguments[1].Parameter!.Type) is not SqlTypeDescriptor descriptor)
                throw new Unproved(call, "ORMPC004", "A DDL column requires a closed name and type.");
            return (IField)StructuralDocumentConstructor.WithType(descriptor, new ColumnOperand(table, column), call);
        }
        if (matcher.Match(method).Binding is { OperationId: "atom.a02.literal", DocumentationId:
                "M:Korda.Orm.Sql.Literal``1(``0,Korda.Orm.SqlType{``0})", ReplayRecipeId: "Korda.Orm.Sql.Literal" } typedLiteral)
        {
            // The comparison emitters retain the original receiver (and its copy policy).
            // Only its literal and immutable descriptor are needed for the static SQL template.
            if (call.Parent is IArgumentOperation { Parameter.Ordinal: 0, Parent: IInvocationOperation consumer } &&
                ReferenceEquals(consumer, CapturedCall) &&
                matcher.Match(consumer.TargetMethod).Binding?.ResultRuleId is "comparison.captured" or "comparison.fixed-values" &&
                RecordSourceModel is { } model && method.TypeArguments is [{ } literalCarrier] && ScalarValueType.Find(literalCarrier) is { } scalar &&
                call.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value is { ConstantValue.HasValue: true } constant &&
                ScalarExpressionPlanner.UsesFixedDescriptor(model, call.Arguments.Single(a => a.Parameter!.Ordinal == 1).Value, scalar.Member))
            {
                var retained = ClosedTypedLiteral(scalar.Descriptor, constant.ConstantValue.Value, call);
                recipes.Add(typedLiteral.ReplayRecipeId);
                return (IField)retained;
            }
            object? raw = null;
            SqlTypeDescriptor? descriptor = null;
            foreach (var argument in call.Arguments)
            {
                if (argument.Parameter!.Ordinal == 0)
                {
                    if (DocumentScalar.Find(argument.Parameter.Type) is not null)
                        raw = ReadDocumentLiteral(argument.Value);
                    else
                    {
                        var closed = TemporalLiteralConstant.Read(argument.Value, QuerySite.DefaultMaxSqlBytes, out _);
                        raw = closed.HasValue ? closed.Value : Read(argument.Value, argument.Parameter.Type);
                    }
                }
                else descriptor = Read(argument.Value, argument.Parameter.Type) as SqlTypeDescriptor;
            }
            if (descriptor is null) throw UnknownTypedLiteral(call);
            var typed = ClosedTypedLiteral(descriptor, raw, call);
            recipes.Add(typedLiteral.ReplayRecipeId);
            return (IField)typed;
        }
        if (method.ContainingType.Name != nameof(Sql) || method.Name != nameof(Sql.Literal) ||
            matcher.Match(method).Binding is not { OperationId: "atom.a02.literal", ReplayRecipeId: "Korda.Orm.Sql.Literal" } binding ||
            call.Arguments is not [{ Value: { } input, Parameter: { } parameter }])
            return null;
        if (DocumentScalar.Find(parameter.Type) is { } document)
        {
            var documentField = ClosedTypedLiteral(document.Descriptor, ReadDocumentLiteral(input), call);
            recipes.Add(binding.ReplayRecipeId);
            return documentField;
        }
        var argumentValue = Read(input, parameter.Type);
        IField? field = parameter.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T,
            TypeArguments: [var underlying] } ? underlying.SpecialType switch
        {
            SpecialType.System_Boolean => Sql.Literal((bool?)argumentValue),
            SpecialType.System_SByte => Sql.Literal((sbyte?)argumentValue),
            SpecialType.System_Byte => Sql.Literal((byte?)argumentValue),
            SpecialType.System_UInt16 => Sql.Literal((ushort?)argumentValue),
            SpecialType.System_UInt32 => Sql.Literal((uint?)argumentValue),
            SpecialType.System_Int16 => Sql.Literal((short?)argumentValue),
            SpecialType.System_Int32 => Sql.Literal((int?)argumentValue),
            SpecialType.System_Int64 => Sql.Literal((long?)argumentValue),
            SpecialType.System_Single => Sql.Literal((float?)argumentValue),
            SpecialType.System_Double => Sql.Literal((double?)argumentValue),
            SpecialType.System_Decimal => Sql.Literal((decimal?)argumentValue),
            _ => null
        } : (parameter.Type.SpecialType, argumentValue) switch
        {
            (SpecialType.System_SByte, sbyte n) => Sql.Literal(n),
            (SpecialType.System_Byte, byte n) => Sql.Literal(n),
            (SpecialType.System_UInt16, ushort n) => Sql.Literal(n),
            (SpecialType.System_UInt32, uint n) => Sql.Literal(n),
            (SpecialType.System_Int16, short n) => Sql.Literal(n),
            (SpecialType.System_Int32, int n) => Sql.Literal(n),
            (SpecialType.System_Int64, long n) => Sql.Literal(n),
            (SpecialType.System_Single, float n) => Sql.Literal(n),
            (SpecialType.System_Double, double n) => Sql.Literal(n),
            (SpecialType.System_Decimal, decimal n) => Sql.Literal(n),
            (SpecialType.System_Boolean, bool flag) => Sql.Literal(flag),
            (_, byte[] bytes) when ScalarValueType.IsBinary(parameter.Type) && !method.IsGenericMethod => Sql.Literal(bytes),
            (SpecialType.System_String, null) when method.IsGenericMethod => Sql.Literal<string?>(null),
            (SpecialType.System_String, string value) => method.IsGenericMethod ? Sql.Literal<string>(value) : Sql.Literal(value),
            _ => null
        };
        if (field is not null)
        {
            recipes.Add(binding.ReplayRecipeId);
            if (binding.ResultRuleId == "literal.closed-binary") IncludesStructuralQuery = true;
        }
        return field;
    }
    private object? ReadDocumentLiteral(IOperation source)
    {
        var value = DocumentLiteralConstant.Read(source, matcher, QuerySite.DefaultMaxSqlBytes, out var used, out var diagnostic);
        if (!value.HasValue)
            throw new Unproved(source, diagnostic ?? "ORMPC004", "The document literal requires a valid closed JSON value.");
        if (used?.ReplayRecipeId is { } recipe) recipes.Add(recipe);
        return value.Value;
    }

    internal static IField ClosedTypedLiteral(SqlTypeDescriptor descriptor, object? value, IOperation source) =>
        (IField)StructuralDocumentConstructor.WithType(descriptor, new DeclaredLiteral(value, source), source);

    private sealed record ColumnOperand(Table Table, string Column) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => Table.Column(Column, type);
    }

    private sealed record DeclaredLiteral(object? Value, IOperation Source) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => Value is T typed ? Sql.Literal(typed, type) :
            Value is null && default(T) is null ? Sql.Literal(default(T)!, type) : throw UnknownTypedLiteral(Source);
    }

    private static Unproved UnknownTypedLiteral(IOperation source) =>
        new(source, "ORMPC004", "The literal requires a known value and compatible declared SQL type.");

}
