using System.Collections.Immutable;

namespace Korda.Orm;

internal static class SemanticValidation
{
    internal static void Validate(SqlNode root, SqlProfile profile)
    {
        switch (root)
        {
            case QueryNode query:
                QueryValidator.Validate(query);
                break;
            case DmlNode mutation:
                DmlValidator.Validate(mutation, [], "Render");
                break;
            case SqlFragmentCommandNode command when command.Command is DeclaredDmlKind.Update or DeclaredDmlKind.Delete &&
                    !command.AllowAllRows && !command.Fragment.HasOuterWhere:
                throw new KordaOrmException("KORM-QUERY-003", "Render", "A mutation requires an outer WHERE or explicit all-row intent.");
            case DdlCommandNode ddl:
                SqlSemanticBuilder.CompleteDdl(ddl);
                break;
        }
        RelationalValidator.ValidateProfile(root, profile);
        DmlValidator.ValidateProfile(root, profile);
        SqlFragmentWriter.ValidateProfiles(root, profile);
    }

    internal static ImmutableArray<ListParameterShape> Lists(SqlNode root, RenderShape shape)
    {
        var logical = new LogicalParameters(shape);
        logical.Visit(root);
        return logical.Lists.ToImmutable();
    }

    private sealed class LogicalParameters(RenderShape shape) : ExpansionTree
    {
        internal ImmutableArray<ListParameterShape>.Builder Lists { get; } = ImmutableArray.CreateBuilder<ListParameterShape>();
        private readonly Dictionary<SlotId, (SqlTypeDescriptor Type, bool IsList)> seen = [];

        protected override SqlNode RewriteNode(SqlNode node)
        {
            switch (node)
            {
                case ParameterNode p:
                    Check(p.Slot, p.Type, false);
                    break;
                case InNode list when Check(list.ListSlot, list.ElementType, true):
                    var declared = shape.GetList(list.ListSlot);
                    if (declared.ElementType != list.ElementType) throw Diagnostics.Conflict();
                    Lists.Add(declared);
                    break;
            }
            return Children(node);
        }

        private bool Check(SlotId id, SqlTypeDescriptor type, bool list)
        {
            if (seen.TryAdd(id, (type, list))) return true;
            if (seen[id] != (type, list)) throw Diagnostics.Conflict();
            return false;
        }
    }

    internal static ResultShape? Result(SqlNode lowered, ResultShape? declared, SqlProfile profile)
    {
        if (declared is null) return null;
        while (lowered is SetNode set) lowered = set.Left;
        if (lowered is SqlFragmentQueryNode fragment) return fragment.Shape;
        var (items, nested) = lowered switch
        {
            SelectNode select => (select.Projection, select.NestedResult),
            DmlNode mutation when DmlValidator.Returning(mutation) is { } returning => (returning.Items, returning.NestedResult),
            _ => throw new KordaOrmException("KORM-MODEL-001", "Projection", "Lowering lost the declared row result.")
        };
        var shape = nested ?? declared;
        if (items.Length != shape.Columns.Length)
            throw new KordaOrmException("KORM-MODEL-001", "Projection", "The physical output and declared shape differ in degree.");
        ImmutableArray<ResultColumn>.Builder? physical = null;
        for (int i = 0; i < items.Length; i++)
        {
            var item = items[i];
            var column = shape.Columns[i];
            if (item.Alias != column.Alias || item.Type != column.Type ||
                SqlSemanticBuilder.EffectiveConversion(item.Expression) != column.ConversionId)
                throw new KordaOrmException("KORM-MODEL-001", "Projection", "The lowered output differs from its physical descriptor.") { ColumnOrdinal = i };
            // The MySQL-family bitwise writer emits CAST(... AS SIGNED). Its wire
            // column can be BIGINT even though the Fluent result is Int32.
            if (profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb &&
                SqlSemanticBuilder.Unalias(item.Expression) is FunctionNode { Function: FunctionId.BitAnd or FunctionId.BitOr or FunctionId.BitXor or FunctionId.BitNot })
            {
                physical ??= shape.Columns.ToBuilder();
                physical[i] = column with { ConversionId = SqlSemanticBuilder.CheckedIntegerConversion(column.Type) };
            }
        }
        return physical is null ? shape : shape with { Columns = physical.MoveToImmutable() };
    }
}
