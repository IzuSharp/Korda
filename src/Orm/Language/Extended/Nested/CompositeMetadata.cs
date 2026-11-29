using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A schema-declared qualified SQL composite type.</summary>
public abstract class SqlCompositeDeclaration
{
    /// <summary>The quoted SQL name segments.</summary>
    public SqlName Name { get; }
    /// <summary>The closed carrier and SQL identity.</summary>
    public SqlTypeDescriptor Descriptor { get; }
    /// <summary>The package of the declaration. PostgreSQL composite types are schema-qualified and have no package.</summary>
    public SqlName? Package => null;
    /// <summary>Whether the named composite can occur in SQL expressions.</summary>
    public bool IsSqlUsable => true;
    /// <summary>Whether the declaration came from synthetic schema metadata.</summary>
    public bool IsSynthetic { get; }
    internal SqlCompositeDeclaration(SqlName name, SqlTypeDescriptor descriptor, bool synthetic) =>
        (Name, Descriptor, IsSynthetic) = (name, descriptor, synthetic);
}

/// <summary>Immutable declared inheritance relationships among known composite types.</summary>
public sealed class SqlCompositeHierarchy
{
    private readonly ImmutableDictionary<SqlTypeId,(SqlCompositeDeclaration Type, SqlCompositeDeclaration? Parent)> byId;
    private readonly ImmutableArray<(SqlCompositeDeclaration Type, SqlCompositeDeclaration? Parent)> ordered;

    internal SqlCompositeHierarchy((SqlCompositeDeclaration Type, SqlCompositeDeclaration? Parent)[] declarations)
    {
        ordered = [.. declarations];
        var map = ImmutableDictionary.CreateBuilder<SqlTypeId,(SqlCompositeDeclaration,SqlCompositeDeclaration?)>();
        foreach (var entry in ordered)
        {
            ArgumentNullException.ThrowIfNull(entry.Type);
            if (!map.TryAdd(entry.Type.Descriptor.Id, entry))
                throw SqlSemanticBuilder.TypeMismatch("CompositeHierarchy.Duplicate");
        }
        byId = map.ToImmutable();
        foreach (var (type, _) in ordered)
        {
            var seen = new HashSet<SqlTypeId>();
            for (SqlCompositeDeclaration? current = type; current != null; current = ParentOf(current))
                if (!seen.Add(current.Descriptor.Id)) throw SqlSemanticBuilder.TypeMismatch("CompositeHierarchy.Cycle");
        }
    }
    /// <summary>The direct declared supertype, if any.</summary>
    public SqlCompositeDeclaration? ParentOf(SqlCompositeDeclaration type) =>
        byId.TryGetValue(type.Descriptor.Id, out var entry) && entry.Type.Descriptor == type.Descriptor ? entry.Parent :
            throw SqlSemanticBuilder.TypeMismatch("CompositeHierarchy.Undeclared");

    /// <summary>All direct subtypes in schema declaration order.</summary>
    public ImmutableArray<SqlCompositeDeclaration> SubtypesOf(SqlCompositeDeclaration type)
    {
        ParentOf(type);
        return [.. ordered.Where(e => e.Parent?.Descriptor == type.Descriptor).Select(e => e.Type)];
    }

    /// <summary>Whether the candidate is the declared type or any of its descendants.</summary>
    public bool IsAssignableFrom(SqlCompositeDeclaration type, SqlCompositeDeclaration candidate)
    {
        ParentOf(type);
        for (SqlCompositeDeclaration? t = candidate; t != null;)
        {
            var parent = ParentOf(t);
            if (t.Descriptor == type.Descriptor) return true;
            t = parent;
        }
        return false;
    }
}

/// <summary>The original table and structural parent of a declared composite path.</summary>
public sealed class SqlCompositeQualifier
{
    /// <summary>The owning relation in the query's lexical scope.</summary>
    public TableLike Table { get; }
    /// <summary>The containing path, or null for a table column.</summary>
    public SqlCompositePath? Path { get; }
    internal SqlCompositeQualifier(TableLike table, SqlCompositePath? path) => (Table, Path) = (table, path);
}

/// <summary>A structural composite path that can resolve back to its root table field.</summary>
public abstract class SqlCompositePath
{
    /// <summary>The composite declaration owning this field.</summary>
    public SqlCompositeDeclaration Declaration { get; }
    /// <summary>The qualifier applied to the current field.</summary>
    public SqlCompositeQualifier Qualifier { get; }
    /// <summary>The containing field, or null at the root.</summary>
    public SqlCompositePath? ParentField => Qualifier.Path;
    /// <summary>The original bound table column.</summary>
    public IField TableField { get; }

    internal SqlCompositePath(SqlCompositeDeclaration declaration, SqlCompositeQualifier qualifier, IField root) =>
        (Declaration, Qualifier, TableField) = (declaration, qualifier, root);
}

/// <summary>A composite path retaining the closed SQL field usable in an expression.</summary>
public sealed class SqlCompositePath<T> : SqlCompositePath
{
    /// <summary>Uses this path in typed SQL expressions.</summary>
    public Field<T> Field { get; }
    internal SqlCompositePath(SqlCompositeDeclaration declaration, SqlCompositeQualifier qualifier, IField root, Field<T> field)
        : base(declaration, qualifier, root) => Field = field;

    /// <summary>Uses the path as a qualifier for a member of its declared composite result.</summary>
    public SqlCompositeQualifier AsQualifier(SqlComposite<T> declaration)
    {
        SqlSemanticBuilder.RequireMatch(declaration.Descriptor, Field.TypeDescriptor, "CompositePath.Qualifier");
        return new(Qualifier.Table, this);
    }

    /// <summary>Descends into a declared member while preserving its root relation and immediate parent.</summary>
    public SqlCompositePath<TMember> Member<TMember>(SqlComposite<T> declaration, SqlCompositeAttribute<TMember> attribute) =>
        new(declaration, AsQualifier(declaration), TableField, declaration.Member(Field, attribute));
}

public static partial class Sql
{
    /// <summary>Validates and snapshots the supplied composite inheritance graph.</summary>
    public static SqlCompositeHierarchy CompositeHierarchy(params (SqlCompositeDeclaration Type, SqlCompositeDeclaration? Parent)[] declarations) =>
        new(declarations);

    /// <summary>Binds a composite path to the exact root column and relation identity.</summary>
    public static SqlCompositePath<T> CompositePath<T>(SqlComposite<T> declaration, TableLike table, Field<T> field)
    {
        SqlSemanticBuilder.RequireMatch(declaration.Descriptor, field.TypeDescriptor, "CompositePath.Type");
        if (SqlSemanticBuilder.Unalias(field.Node) is not ColumnNode c || c.Relation != table.Id)
            throw new KordaOrmException("KORM-SCOPE-001", "CompositePath", "The composite root must be a declared column of this table.");
        return new(declaration, new(table,null), field, field);
    }
}
