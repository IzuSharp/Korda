using System.Collections.Immutable;

namespace Korda.Orm;

public static partial class FieldOperations
{
    /// <summary>Tests membership in the first and only column of each materialized result row.</summary>
    public static Condition In<T>(this Field<T> field,IEnumerable<DynamicRecord> records)=>RecordList(field,records,false);
    /// <summary>Tests non-membership, preserving three-valued comparison with nullable rows.</summary>
    public static Condition NotIn<T>(this Field<T> field,IEnumerable<DynamicRecord> records)=>RecordList(field,records,true);

    private static Condition RecordList<T>(Field<T> field,IEnumerable<DynamicRecord> records,bool negate)
    {
        ArgumentNullException.ThrowIfNull(records);
        var items=ImmutableArray.CreateBuilder<SqlNode>();
        items.Add(field.Node);
        var captured=field.Captured;
        foreach(var record in records)
        {
            var cell = MembershipCell(field, record);
            var part=QueryProjection.Payload(DeclaredFieldInputs.Capture(cell));
            items.Add(part.Node);
            captured=ParameterValues.MergeCaptured(captured,part.Captured);
        }
        return MembershipResult(items.ToImmutable(), captured, negate);
    }

    internal static DynamicCell MembershipCell<T>(Field<T> field, DynamicRecord record)
    {
        if (record.Cells is not [var cell]) throw SqlSemanticBuilder.TypeMismatch("In.RecordDegree");
        SqlSemanticBuilder.RequireMatch(field.TypeDescriptor, cell.Type, "In.RecordType", allowNullablePair: true);
        if (record.Shape.Columns[0].ConversionId != SqlSemanticBuilder.EffectiveConversion(field.Node))
            throw SqlSemanticBuilder.TypeMismatch("In.RecordConversion");
        return cell;
    }

    internal static Condition MembershipResult(ImmutableArray<SqlNode> items, ParameterValues captures, bool negate)
    {
        if (items.Length == 1) return negate ? Sql.True() : Sql.False();
        var node = new PredicateNode(PredicateOperation.InFields, items, PatternQuantifier.One, null);
        return new(negate ? SqlSemanticBuilder.Not(node) : node, captures);
    }
}
