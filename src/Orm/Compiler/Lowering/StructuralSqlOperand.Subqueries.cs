using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private object ReadSubqueryComparison(IInvocationOperation call)
    {
        var receiver = call.Instance is { } instance ? Read(instance, instance.Type!) : null;
        var arguments = new object?[call.TargetMethod.Parameters.Length];
        var binding = matcher.Match(call.TargetMethod).Binding!;
        if (binding.ResultRuleId == "subquery.captured-comparison")
        {
            var slots = ImmutableArray.CreateBuilder<StructuralInputSlot>();
            if (receiver is ISubqueryRange retained && call.Arguments is [var upperArgument])
            {
                var scalar = ScalarValueType.Find(upperArgument.Parameter!.Type);
                if (scalar is null || retained.Descriptor != scalar.Descriptor &&
                    !(scalar.Descriptor == SqlTypes.Text.Descriptor && retained.Descriptor == SqlTypes.NullableText.Descriptor))
                    throw ComparisonFailure(call);
                CapturedSlots = [new(0, upperArgument, retained.Descriptor, StructuralInputType.StagedUpper)];
                return retained.Finish(retained.Parameter(0), call);
            }
            var declaration = call.Arguments.Single(a => a.Parameter!.Ordinal == 0);
            if (Read(declaration.Value, declaration.Parameter!.Type) is not Query<object> left || left.Projection.Fields is not [var column])
                throw ComparisonFailure(call);
            arguments[0] = left;
            foreach (var arg in call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Skip(1))
            {
                int index = arg.Parameter!.Ordinal;
                if (binding.ParameterRoles[index].Role == ArgumentRole.RuntimeValue)
                {
                    arguments[index] = StructuralFieldDispatch.Visit(column, new ComparisonParameter(slots.Count), call);
                    slots.Add(new(slots.Count, arg, column.TypeDescriptor, StructuralInputType.QueryColumn));
                }
                else arguments[index] = Read(arg.Value, arg.Parameter.Type);
            }
            CapturedSlots = slots.ToImmutable();
        }
        else
            foreach (var arg in call.Arguments)
                arguments[arg.Parameter!.Ordinal] = Read(arg.Value, arg.Parameter.Type);

        if (!binding.ReceiverOperations.IsDefaultOrEmpty && arguments is [_, ComparisonKind op, QuantifiedQuery<object>])
            RecordReceiverOperation(binding, call, op is ComparisonKind.IsDistinctFrom or ComparisonKind.IsNotDistinctFrom ? "null-safe" : "ordered-or-equality");
        if (receiver is ISubqueryRange stage && arguments is [var upper])
            return stage.Finish(upper, call);
        if (arguments.FirstOrDefault() is not Query<object> source || source.Projection.Fields is not [var field])
            throw ComparisonFailure(call);
        return StructuralFieldDispatch.Visit(field, new CompareSubquery(source, call.TargetMethod.Name, arguments, call), call)
            ?? throw ComparisonFailure(call);
    }

    private static Query<T> TypedQuery<T>(Query<object> source) =>
        new(new(source.Projection.Shape, source.Projection.Fields), source.Node, source.Captured);

    private static IField ScalarField(Query<object> query, IField field, IOperation at)
    {
        IField Value<T>() where T : struct => field is Field<T?> ? Sql.Scalar<T>(TypedQuery<T?>(query)) : Sql.Scalar(TypedQuery<T>(query));
        return field switch
        {
            Field<string> => Sql.ScalarReference(TypedQuery<string>(query)),
            Field<byte[]> => Sql.ScalarReference(TypedQuery<byte[]>(query)),
            Field<SqlXml> => Sql.ScalarReference(TypedQuery<SqlXml>(query)),
            Field<bool> or Field<bool?> => Value<bool>(),
            Field<byte> or Field<byte?> => Value<byte>(),
            Field<sbyte> or Field<sbyte?> => Value<sbyte>(),
            Field<short> or Field<short?> => Value<short>(),
            Field<ushort> or Field<ushort?> => Value<ushort>(),
            Field<int> or Field<int?> => Value<int>(),
            Field<uint> or Field<uint?> => Value<uint>(),
            Field<long> or Field<long?> => Value<long>(),
            Field<ulong> or Field<ulong?> => Value<ulong>(),
            Field<float> or Field<float?> => Value<float>(),
            Field<double> or Field<double?> => Value<double>(),
            Field<decimal> or Field<decimal?> => Value<decimal>(),
            Field<Guid> or Field<Guid?> => Value<Guid>(),
            Field<System.Numerics.BigInteger> or Field<System.Numerics.BigInteger?> => Value<System.Numerics.BigInteger>(),
            Field<DateOnly> or Field<DateOnly?> => Value<DateOnly>(),
            Field<TimeOnly> or Field<TimeOnly?> => Value<TimeOnly>(),
            Field<DateTime> or Field<DateTime?> => Value<DateTime>(),
            Field<DateTimeOffset> or Field<DateTimeOffset?> => Value<DateTimeOffset>(),
            Field<TimeSpan> or Field<TimeSpan?> => Value<TimeSpan>(),
            Field<JsonText> or Field<JsonText?> => Value<JsonText>(),
            Field<JsonbText> or Field<JsonbText?> => Value<JsonbText>(),
            Field<SqlTupleId> or Field<SqlTupleId?> => Value<SqlTupleId>(),
            Field<SqlOffsetTime> or Field<SqlOffsetTime?> => Value<SqlOffsetTime>(),
            _ => throw ComparisonFailure(at)
        };
    }

    private interface ISubqueryRange
    {
        SqlTypeDescriptor Descriptor { get; }
        IField Parameter(int ordinal);
        Condition Finish(object? upper, IOperation at);
    }

    private sealed record SubqueryRange<T>(SelectBetweenStep<T> Step, SqlType<T> Type) : ISubqueryRange
    {
        public SqlTypeDescriptor Descriptor => Type.Descriptor;
        public IField Parameter(int ordinal) => ParameterField(Type, ordinal);
        public Condition Finish(object? upper, IOperation at) => upper switch
        {
            Query<object> query => Step.And(TypedQuery<T>(query)),
            Field<T> field => Step.And(field),
            _ => throw ComparisonFailure(at)
        };
    }

    private sealed record CompareSubquery(Query<object> Source, string Name, object?[] Arguments, IOperation At) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field)
        {
            var left = TypedQuery<T>(Source);
            if (Name is nameof(ExtendedRelationalOperations.Between) or nameof(ExtendedRelationalOperations.BetweenSymmetric) or
                nameof(ExtendedRelationalOperations.NotBetween) or nameof(ExtendedRelationalOperations.NotBetweenSymmetric))
            {
                var start = new SubqueryRange<T>(Arguments[1] switch
                {
                    Query<object> lower => Name switch
                    {
                        nameof(ExtendedRelationalOperations.Between) => left.Between(TypedQuery<T>(lower)),
                        nameof(ExtendedRelationalOperations.BetweenSymmetric) => left.BetweenSymmetric(TypedQuery<T>(lower)),
                        nameof(ExtendedRelationalOperations.NotBetween) => left.NotBetween(TypedQuery<T>(lower)),
                        _ => left.NotBetweenSymmetric(TypedQuery<T>(lower))
                    },
                    Field<T> lower => Name switch
                    {
                        nameof(ExtendedRelationalOperations.Between) => left.Between(lower),
                        nameof(ExtendedRelationalOperations.BetweenSymmetric) => left.BetweenSymmetric(lower),
                        nameof(ExtendedRelationalOperations.NotBetween) => left.NotBetween(lower),
                        _ => left.NotBetweenSymmetric(lower)
                    },
                    _ => throw ComparisonFailure(At)
                }, field.Type);
                return Arguments.Length == 2 ? start : start.Finish(Arguments[2], At);
            }
            if (Arguments is [_, Query<object> inside] && Name is nameof(ExtendedRelationalOperations.In) or nameof(ExtendedRelationalOperations.NotIn))
                return Name == nameof(ExtendedRelationalOperations.In) ? left.In(TypedQuery<T>(inside)) : left.NotIn(TypedQuery<T>(inside));
            var comparison = Name switch
            {
                nameof(ExtendedRelationalOperations.IsDistinctFrom) => ComparisonKind.IsDistinctFrom,
                nameof(ExtendedRelationalOperations.IsNotDistinctFrom) => ComparisonKind.IsNotDistinctFrom,
                nameof(ExtendedRelationalOperations.Compare) when Arguments is [_, ComparisonKind kind, _] => kind,
                _ => throw ComparisonFailure(At)
            };
            return Arguments[^1] switch
            {
                Query<object> other => left.Compare(comparison, TypedQuery<T>(other)),
                QuantifiedQuery<object> quantified => left.Compare(comparison, quantified.GetQuantifier() == Quantifier.Any
                    ? Sql.Any(TypedQuery<T>(quantified.GetQuery())) : Sql.All(TypedQuery<T>(quantified.GetQuery()))),
                Field<T> other => left.Compare(comparison, other),
                _ => throw ComparisonFailure(At)
            };
        }
    }
}
