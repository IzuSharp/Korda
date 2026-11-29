using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>References a generated, closed constructor mapping from an ordered SQL row to its result type.</summary>
public sealed class SqlRowMapping<TSource,TResult>
{
    /// <summary>The identifier resolved against the generated mapping manifest.</summary>
    public string MappingId { get; }
    /// <summary>Declares the static mapping identity without invoking application code.</summary>
    public SqlRowMapping(string mappingId)
    {
        if (string.IsNullOrWhiteSpace(mappingId))
            throw new KordaOrmException("KORM-NESTED-001","Row.Mapping","A generated constructor mapping identity is required.");
        MappingId = mappingId;
    }

    internal Field<TResult> Apply(ImmutableArray<IField> fields) =>
        Sql.RowAsField(QueryProjection.Create<TResult>(fields.ToArray(), ordinalAliases:true), MappingId);
}
