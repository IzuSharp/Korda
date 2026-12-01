using System.Collections.Immutable;

namespace Korda.Orm;

internal static class ScalarModel
{
    internal static SqlFieldOperand? Read(IField model, FunctionId operation, int index, bool optional)
    {
        var node = Require(model, operation);
        if (index < node.Arguments.Length) return new SqlFieldOperand(node.Arguments[index], QueryProjection.Payload(model).Captured);
        if (optional && index == node.Arguments.Length) return null;
        throw Invalid();
    }

    internal static Field<TResult> Replace<TResult>(Field<TResult> model, FunctionId operation, int index,
        IField? value, bool optional)
    {
        var node = Require(model, operation);
        if (!optional) ArgumentNullException.ThrowIfNull(value);
        var args = node.Arguments;
        if (index > args.Length || index == args.Length && !optional) throw Invalid();
        if (value is null)
        {
            if (index < args.Length - 1) throw Invalid();
            if (index == args.Length) return model;
            args = args.RemoveAt(index);
        }
        var captures = ParameterValues.Empty;
        if (value is not null)
        {
            var replacement = QueryProjection.Payload(value);
            args = index == args.Length ? args.Add(replacement.Node) : args.SetItem(index, replacement.Node);
            captures = replacement.Captured;
        }
        var retained = ModelCaptures.From(model.Captured, node.Arguments.Where((_, ordinal) => ordinal != index));
        return Rebuild(model, node.Function, args, ParameterValues.MergeCaptured(retained, captures));
    }

    internal static ImmutableArray<SqlFieldOperand> Values<TResult>(Field<TResult> model)
    {
        var node = Require(model, FunctionId.ConcatWs);
        return [.. node.Arguments.Skip(1).Select(n => new SqlFieldOperand(n, model.Captured))];
    }

    internal static Field<TResult> WithValues<TResult>(Field<TResult> model, IReadOnlyCollection<Field<string?>> values)
    {
        var node = Require(model, FunctionId.ConcatWs);
        ArgumentNullException.ThrowIfNull(values);
        var args = ImmutableArray.CreateBuilder<SqlNode>();
        args.Add(node.Arguments[0]);
        var captures = ModelCaptures.From(model.Captured, args);
        foreach (var item in values)
        {
            ArgumentNullException.ThrowIfNull(item);
            args.Add(item.Node);
            captures = ParameterValues.MergeCaptured(captures, item.Captured);
        }
        return Rebuild(model, node.Function, args.ToImmutable(), captures);
    }

    internal static SqlDatePart? DatePart<TResult>(Field<TResult> model, FunctionId operation)
    {
        var node = Require(model, operation);
        if (operation == FunctionId.Extract && CompactPart(node.Function) is { } compact) return compact;
        int index = operation == FunctionId.Extract ? 1 : 2;
        if (node.Arguments.Length == index && operation == FunctionId.DateAdd) return null;
        return ReadPart(node.Arguments[index]);
    }

    internal static Field<TResult> WithDatePart<TResult>(Field<TResult> model, SqlDatePart? part)
    {
        var node = Require(model, FunctionId.DateAdd);
        if (part is not null && !TemporalParts.Truncatable(part.Value)) throw Invalid();
        var args = node.Arguments[..2];
        if (part is { } unit) args = args.Add(TemporalParts.StructuralUnit(unit));
        return Rebuild(model, node.Function, args, model.Captured);
    }

    internal static SqlFieldOperand ModOperand<TResult>(Field<TResult> model, int index)
    {
        var (left, right) = Modulo(model);
        return new(index == 0 ? left : right, model.Captured);
    }

    internal static Field<TResult> WithModOperand<TResult, TValue>(Field<TResult> model, int index, Field<TValue> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var (left, right) = Modulo(model);
        var retained = ModelCaptures.From(model.Captured, [index == 0 ? right : left]);
        if (index == 0) left = value.Node;
        else right = value.Node;
        var node = SqlSemanticBuilder.PromotedArithmetic(ArithmeticKind.Modulo, left, TypeOf(left), right, TypeOf(right), model.TypeDescriptor);
        return new(model.Type, node, ParameterValues.MergeCaptured(retained, value.Captured));
    }

    private static (SqlNode Left, SqlNode Right) Modulo<TResult>(Field<TResult> model)
    {
        ArgumentNullException.ThrowIfNull(model);
        // The promoted arithmetic builder always inserts one numeric widening cast per modulo operand.
        if (model.Node is not ArithmeticNode { Operation: ArithmeticKind.Modulo, Left: CastNode left, Right: CastNode right })
            throw Invalid();
        return (left.Value, right.Value);
    }

    private static Field<TResult> Rebuild<TResult>(Field<TResult> original, FunctionId operation,
        ImmutableArray<SqlNode> args, ParameterValues captures)
    {
        var result = original.TypeDescriptor;
        FunctionNode node;
        if (TemporalParts.IsShift(operation) && (args.Length == 3 || operation is FunctionId.TimestampAdd or FunctionId.LocalDateTimeAdd))
            node = SqlSemanticBuilder.TemporalShift(operation, args[0], TypeOf(args[0]), args[1], TypeOf(args[1]), args.Length == 3 ? ReadPart(args[2]) : null, result);
        else node = SqlSemanticBuilder.ScalarFunction(operation, args, [.. args.Select(TypeOf)], result);
        return new(original.Type, node, captures);
    }

    private static SqlDatePart ReadPart(SqlNode value) =>
        value is LiteralNode { Value: TypedLiteral.IntegerValue { Value: >= 0 and <= (int)SqlDatePart.TimezoneMinute } part, Type: var type }
            && type == SqlTypes.Int32.Descriptor ? (SqlDatePart)part.Value : throw Invalid();

    private static SqlTypeDescriptor TypeOf(SqlNode value) => SqlSemanticBuilder.RelationalFieldType(value) ?? throw Invalid();

    private static FunctionNode Require(IField model, FunctionId operation)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (QueryProjection.Payload(model).Node is not FunctionNode node) throw Invalid();
        bool matches = operation switch
        {
            FunctionId.Trunc => node.Function == operation && node.ResultType.Id.Value is not ("date" or "timestamp"),
            FunctionId.TimestampDiff => node.Function is FunctionId.TimestampDiff or FunctionId.LocalDateTimeDiff &&
                node.Arguments.Length == 2 && node.ResultType.Id.Value == "interval-day-second",
            FunctionId.DateAdd => node.Function is FunctionId.DateAdd or FunctionId.LocalDateAdd or FunctionId.TimestampAdd or FunctionId.LocalDateTimeAdd,
            FunctionId.Extract => node.Function is FunctionId.Extract or FunctionId.ExtractLarge || CompactPart(node.Function) is not null,
            FunctionId.ToDate => node.Function is FunctionId.ToDate or FunctionId.ToLocalDate,
            FunctionId.ToTimestamp => node.Function is FunctionId.ToTimestamp or FunctionId.ToLocalDateTime,
            _ => node.Function == operation
        };
        return matches ? node : throw Invalid();
    }

    private static SqlDatePart? CompactPart(FunctionId operation) => operation switch
    {
        FunctionId.Year => SqlDatePart.Year, FunctionId.Month => SqlDatePart.Month, FunctionId.Day => SqlDatePart.Day,
        FunctionId.Hour => SqlDatePart.Hour, FunctionId.Minute => SqlDatePart.Minute, FunctionId.Second => SqlDatePart.Second,
        FunctionId.Microsecond => SqlDatePart.Microsecond, FunctionId.Millisecond => SqlDatePart.Millisecond,
        FunctionId.Epoch or FunctionId.EpochLarge => SqlDatePart.Epoch, FunctionId.Quarter => SqlDatePart.Quarter,
        FunctionId.Week => SqlDatePart.Week, FunctionId.DayOfYear => SqlDatePart.DayOfYear, FunctionId.DayOfWeek => SqlDatePart.DayOfWeek,
        FunctionId.IsoDayOfWeek => SqlDatePart.IsoDayOfWeek, FunctionId.Century => SqlDatePart.Century,
        FunctionId.Decade => SqlDatePart.Decade, FunctionId.Millennium => SqlDatePart.Millennium,
        FunctionId.Timezone => SqlDatePart.Timezone, FunctionId.TimezoneHour => SqlDatePart.TimezoneHour,
        FunctionId.TimezoneMinute => SqlDatePart.TimezoneMinute, _ => null
    };

    private static KordaOrmException Invalid() => new("KORM-QUERY-002", "ScalarOperand", "The operand does not belong to this scalar model.");
}
