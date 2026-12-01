using System.Collections.Immutable;

namespace Korda.Orm.Compilation;

public static partial class CompiledSqlReplay
{
    /// <summary>Checks and snapshots each proved single-column record using the original cell's descriptor and policy.</summary>
    public static ImmutableArray<CapturedParameter<T>> CaptureMembershipRecords<T>(Field<T> field, IEnumerable<DynamicRecord> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        var tokens = ImmutableArray.CreateBuilder<CapturedParameter<T>>();
        foreach (var record in records)
        {
            if (FieldOperations.MembershipCell(field, record) is not DynamicCell<T> cell)
                throw SqlSemanticBuilder.TypeMismatch("In.RecordType");
            tokens.Add(cell.CaptureToken());
        }
        return tokens.DrainToImmutable();
    }

    /// <summary>Reconstructs a materialized-record membership predicate from its independently frozen cells.</summary>
    public static Condition MembershipRecords<T>(Field<T> field, ImmutableArray<CapturedParameter<T>> tokens, bool negate)
    {
        var items = ImmutableArray.CreateBuilder<SqlNode>(tokens.Length + 1);
        items.Add(field.Node);
        var captures = field.Captured;
        foreach (var token in tokens)
        {
            var operand = CompiledSqlValues.FromCaptured(in token);
            items.Add(operand.Node);
            captures = ParameterValues.MergeCaptured(captures, operand.Captured);
        }
        return FieldOperations.MembershipResult(items.MoveToImmutable(), captures, negate);
    }
}
