using System.Collections.Immutable;

namespace Korda.Orm;

internal static class MySqlBitResults
{
    // These expressions return signed LONG or LONGLONG on the wire for a logical Int32.
    // This includes the explicitly signed bit operators and the emulated WIDTH_BUCKET.
    private static bool Signed(FunctionId function) => function is FunctionId.BitAnd or FunctionId.BitCount or
        FunctionId.BitGet or FunctionId.BitNand or FunctionId.BitNor or FunctionId.BitNot or FunctionId.BitOr or
        FunctionId.Ascii or FunctionId.Sign or FunctionId.CharLength or FunctionId.BitLength or FunctionId.OctetLength or
        FunctionId.Position or FunctionId.BinaryLength or FunctionId.BinaryBitLength or FunctionId.BinaryOctetLength or
        FunctionId.BinaryPosition or FunctionId.VendorUncompressedLength or FunctionId.WidthBucket or FunctionId.BitSet or
        FunctionId.BitXNor or FunctionId.BitXor or FunctionId.Shl or FunctionId.Shr;

    internal static ResultShape Apply(SqlNode root, ImmutableArray<ProjectionItem> items, ResultShape shape)
    {
        ImmutableArray<ResultColumn>.Builder? physical = null;
        ProjectionOrigins? origins = null;
        HashSet<SqlNode>? visited = null;
        for (int i = 0; i < shape.Columns.Length; ++i)
        {
            var column = shape.Columns[i];
            if (column.Type.Id.Value != "int32" || column.ConversionId is not null) continue;
            visited?.Clear();
            bool signed = root is SetNode set ? ProjectionOrigins.Output(set, i, Carries) : Carries(items[i].Expression);
            if (!signed) continue;
            physical ??= shape.Columns.ToBuilder();
            physical[i] = column with { ConversionId = SqlSemanticBuilder.CheckedIntegerConversion(column.Type) };
        }
        return physical is null ? shape : shape with { Columns = physical.MoveToImmutable() };

        bool Carries(SqlNode node)
        {
            node = SqlSemanticBuilder.Unalias(node);
            switch (node)
            {
                case FunctionNode bit when Signed(bit.Function):
                    return true;
                case NullabilityNode lift:
                    return Carries(lift.Value);
                case ScalarSubqueryNode scalar:
                    return ProjectionOrigins.Output(scalar.Query, 0, Carries);
                case CaseNode choice:
                    return choice.Branches.Any(b => Carries(b.Result)) || choice.Else is { } fallback && Carries(fallback);
                case FunctionNode { Function: FunctionId.Coalesce } coalesce:
                    return coalesce.Arguments.Any(Carries);
                case FunctionNode { Function: FunctionId.NullIf } nullIf:
                    return Carries(nullIf.Arguments[0]);
                case ColumnNode column:
                    if (root is SelectNode { From: TableNode table } && table.Relation == column.Relation) return false;
                    visited ??= new(ReferenceEqualityComparer.Instance);
                    if (!visited.Add(column)) return false;
                    origins ??= Collect(root);
                    return origins.Column(column.Relation, column.Name.Segments[^1], visited, Carries);
                default:
                    return false;
            }
        }
    }

    private static ProjectionOrigins Collect(SqlNode root)
    {
        var origins = new ProjectionOrigins();
        var seen = new HashSet<SqlNode>(ReferenceEqualityComparer.Instance);
        Inspect(root);
        return origins;

        void Inspect(SqlNode node)
        {
            if (!seen.Add(node)) return;
            origins.Observe(node);
            foreach (var child in QueryExpressions.Children(node)) Inspect(child);
        }
    }
}
