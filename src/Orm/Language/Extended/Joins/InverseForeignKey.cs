using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A parent-to-child view of a fully declared foreign key.</summary>
public sealed class InverseForeignKey
{
    private readonly SqlConstraint foreignKey;
    private readonly ImmutableArray<SqlFieldOperand> fields;
    internal InverseForeignKey(SqlConstraint foreignKey)
    {
        var key = foreignKey.Node;
        if (key.Kind != DdlConstraintKind.ForeignKey || key.SourceRelation is null || key.ReferencedRelation is null ||
            key.SourceFields.IsEmpty || key.SourceFields.Length != key.TargetFields.Length ||
            key.SourceFields.Any(c => c is null) || key.TargetFields.Any(c => c is null))
            throw new KordaOrmException("KORM-QUERY-002", "InverseForeignKey", "An inverse relationship requires a completed, typed foreign key.");
        this.foreignKey = foreignKey;
        fields = [.. key.SourceFields.Select(column => new SqlFieldOperand(column!, ParameterValues.Empty))];
    }

    /// <summary>Gets the forward constraint underlying this inverse relationship.</summary>
    public SqlConstraint GetForeignKey() => foreignKey;
    /// <summary>Gets the immutable child fields in foreign-key declaration order.</summary>
    public ImmutableArray<SqlFieldOperand> GetForeignKeyFields() => fields;
    /// <summary>Returns a newly allocated array of the declared child fields.</summary>
    public SqlFieldOperand[] GetForeignKeyFieldsArray() => fields.ToArray();
}

public static partial class JoinOperations
{
    /// <summary>Views a completed foreign key from its referenced parent.</summary>
    public static InverseForeignKey Inverse(this SqlConstraint key) => new(key);
}
