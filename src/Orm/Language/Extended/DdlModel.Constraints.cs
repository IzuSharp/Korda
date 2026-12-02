using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A key column's unqualified name and, for a typed input, its original SQL field.</summary>
public sealed class SqlKeyColumn
{
    /// <summary>The unqualified identifier used in the declaration.</summary>
    public SqlName Name { get; }

    /// <summary>The original relation, exact type and read conversion, when declared by a field.</summary>
    public SqlFieldOperand? Field { get; }

    internal SqlKeyColumn(SqlName name, ColumnNode? field)
    {
        if (name.Segments.Length != 1) throw DdlOperations.Invalid("A constraint column must be unqualified.");
        Name = name;
        Field = field is null ? null : new(field, ParameterValues.Empty);
    }

    /// <summary>Declares a column by its unqualified identifier.</summary>
    public static SqlKeyColumn From(SqlName name) => new(name, null);

    /// <summary>Retains the original typed column reference.</summary>
    public static SqlKeyColumn From(IField field)
    {
        var column = DdlOperations.ColumnNodeOf(field);
        return new(column.Name, column);
    }
}

public static partial class DdlModel
{
    /// <summary>Gets the optional constraint name.</summary>
    public static SqlName? GetName(this SqlConstraint c) => c.Node.Name;

    /// <summary>Replaces or clears the constraint's unqualified name.</summary>
    public static SqlConstraint WithName(this SqlConstraint c, SqlName? name)
    {
        if (name is not null && name.Segments.Length != 1) throw DdlOperations.Invalid("A constraint name must be unqualified.");
        return new(c.Node with { Name = name }, c.Captured);
    }

    /// <summary>Gets the effective enforcement behavior.</summary>
    public static bool GetEnforced(this SqlConstraint c) => c.Node.Enforced ?? true;

    /// <summary>Replaces the enforcement behavior.</summary>
    public static SqlConstraint WithEnforced(this SqlConstraint c, bool enforced) => new(c.Node with { Enforced = enforced }, c.Captured);

    /// <summary>Gets the typed predicate of a CHECK constraint.</summary>
    public static Condition GetCondition(this SqlConstraint c) => c.Node.Check is { } condition
        ? new(condition, ModelCaptures.From(c.Captured, [condition])) : throw DdlOperations.Invalid("A CHECK constraint is required.");

    /// <summary>Replaces a CHECK's predicate and its captured inputs.</summary>
    public static SqlConstraint WithCondition(this SqlConstraint c, Condition condition) => c.Node.Kind == DdlConstraintKind.Check
        ? new(c.Node with { Check = condition.Node }, condition.Captured) : throw DdlOperations.Invalid("A CHECK constraint is required.");

    private static DdlConstraint Foreign(SqlConstraint c) => c.Node.Kind == DdlConstraintKind.ForeignKey
        ? c.Node : throw DdlOperations.Invalid("A foreign key constraint is required.");

    private static ImmutableArray<SqlKeyColumn> KeyFields(SqlConstraint c, bool referenced)
    {
        var n = referenced ? Foreign(c) : c.Node;
        if (n.Kind == DdlConstraintKind.Check) throw DdlOperations.Invalid("A key constraint is required.");
        var names = referenced ? n.ReferencedColumns : n.Columns;
        var fields = referenced ? n.TargetFields : n.SourceFields;
        return [.. names.Select((name, i) => new SqlKeyColumn(name, fields.IsEmpty ? null : fields[i]))];
    }

    /// <summary>Gets the source key columns in declaration order.</summary>
    public static ImmutableArray<SqlKeyColumn> GetFields(this SqlConstraint c) => KeyFields(c, false);

    /// <summary>Gets the foreign key's explicitly listed target columns, or an empty list for its implicit primary key.</summary>
    public static ImmutableArray<SqlKeyColumn> GetReferencesFields(this SqlConstraint c) => KeyFields(c, true);

    private static SqlConstraint KeyFields(SqlConstraint c, IEnumerable<SqlKeyColumn> fields, bool referenced)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var n = referenced ? Foreign(c) : c.Node;
        if (n.Kind == DdlConstraintKind.Check) throw DdlOperations.Invalid("A key constraint is required.");
        var items = fields.ToImmutableArray();
        if (items.Any(f => f is null) || !referenced && items.IsEmpty ||
            items.Select(f => f.Name.Segments[0]).Distinct(StringComparer.Ordinal).Count() != items.Length)
            throw DdlOperations.Invalid("Key columns must be distinct, and the source list must be nonempty.");
        var names = items.Select(f => f.Name).ToImmutableArray();
        var nodes = items.Select(f => f.Field?.Node as ColumnNode).ToImmutableArray();
        var relations = nodes.OfType<ColumnNode>().Select(f => f.Relation).Distinct().ToArray();
        if (relations.Length > 1 || referenced && relations.Length == 1 && n.ReferencedRelation is { } target && target != relations[0])
            throw new KordaOrmException("KORM-SCOPE-001", "Constraint", "A key column belongs to a different relation.");
        var opposite = referenced ? n.SourceFields : n.TargetFields;
        int degree = referenced ? n.Columns.Length : n.ReferencedColumns.Length;
        if (degree != 0 && (referenced ? !items.IsEmpty : true) && items.Length != degree)
            throw DdlOperations.Invalid("The reference degree must equal the source key degree.");
        for (int i = 0; !opposite.IsEmpty && i < nodes.Length; i++)
            if (nodes[i] is { } left && opposite[i] is { } right &&
                (left.Type.Id != right.Type.Id || left.Type.Facets != right.Type.Facets))
                throw DdlOperations.Invalid("Referenced SQL identities and facets must match the foreign key.");
        ImmutableArray<SqlTypeDescriptor> types = nodes.Any(v => v is null) ? [] : [.. nodes.Select(v => v!.Type)];
        RelationId? relation = relations.Length == 1 ? relations[0] : null;
        return new(referenced
            ? n with { ReferencedColumns = names, TargetFields = nodes, ReferencedTypes = types }
            : n with { Columns = names, SourceFields = nodes, ColumnTypes = types, SourceRelation = relation }, c.Captured);
    }

    /// <summary>Replaces the ordered source columns of a key.</summary>
    public static SqlConstraint WithFields(this SqlConstraint c, IEnumerable<SqlKeyColumn> fields) => KeyFields(c, fields, false);

    /// <summary>Replaces the referenced columns while preserving degree, type and scope.</summary>
    public static SqlConstraint WithReferencesFields(this SqlConstraint c, IEnumerable<SqlKeyColumn> fields) => KeyFields(c, fields, true);

    /// <summary>Gets the structured target table name of a foreign key.</summary>
    public static SqlName? GetReferencesTable(this SqlConstraint c) => Foreign(c).ReferencedTable;

    /// <summary>Replaces or clears the target table, retaining its independently declared target columns.</summary>
    public static SqlConstraint WithReferencesTable(this SqlConstraint c, Table? table)
    {
        var n = Foreign(c);
        if (table is not null && n.TargetFields.OfType<ColumnNode>().Any(f => f.Relation != table.Id))
            throw new KordaOrmException("KORM-SCOPE-001", "Constraint", "The declared reference columns belong to another target.");
        return new(n with { ReferencedTable = table is null ? null : DdlOperations.TableName(table), ReferencedRelation = table?.Id,
            DeclaredPrimaryKey = DdlOperations.DeclaredPrimaryColumns(table) }, c.Captured);
    }

    private static ReferentialAction? Rule(DdlReferenceAction rule) =>
        rule == DdlReferenceAction.Default ? null : (ReferentialAction)((int)rule - 1);

    private static DdlReferenceAction Rule(ReferentialAction? rule) => rule is null ? DdlReferenceAction.Default :
        Enum.IsDefined(rule.Value) ? (DdlReferenceAction)((int)rule.Value + 1) : throw DdlOperations.Invalid("Invalid foreign key action.");

    /// <summary>Gets the optional ON UPDATE action.</summary>
    public static ReferentialAction? GetUpdateRule(this SqlConstraint c) => Rule(Foreign(c).OnUpdate);

    /// <summary>Replaces or clears the ON UPDATE action.</summary>
    public static SqlConstraint WithUpdateRule(this SqlConstraint c, ReferentialAction? rule) => new(Foreign(c) with { OnUpdate = Rule(rule) }, c.Captured);

    /// <summary>Gets the optional ON DELETE action.</summary>
    public static ReferentialAction? GetDeleteRule(this SqlConstraint c) => Rule(Foreign(c).OnDelete);

    /// <summary>Replaces or clears the ON DELETE action.</summary>
    public static SqlConstraint WithDeleteRule(this SqlConstraint c, ReferentialAction? rule) => new(Foreign(c) with { OnDelete = Rule(rule) }, c.Captured);
}
