using System.Collections.Immutable;

namespace Korda.Orm;

public sealed partial class SqlTemplatePart
{
    /// <summary>Composes a comma-separated sequence of typed SQL parts.</summary>
    public static SqlTemplatePart List(params SqlTemplatePart[] parts) => List((IEnumerable<SqlTemplatePart>)parts);

    /// <summary>Freezes a sequence of SQL parts in enumeration order.</summary>
    public static SqlTemplatePart List(IEnumerable<SqlTemplatePart> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        var nodes = ImmutableArray.CreateBuilder<SqlNode>();
        var captured = ParameterValues.Empty;
        foreach (var part in parts)
        {
            ArgumentNullException.ThrowIfNull(part);
            nodes.Add(part.Node);
            captured = ParameterValues.MergeCaptured(captured, part.Captured);
        }
        return new(new SqlPartListNode(nodes.ToImmutable()), captured);
    }
}

public sealed partial class SqlFragment
{
    /// <summary>Recovers the descriptor of a single typed scalar hole with no surrounding SQL.</summary>
    public IField AsField()
    {
        if (scalarWitness is null)
            throw new KordaOrmException("KORM-QUERY-002", "SqlFragment.AsField", "An opaque SQL expression requires a declared SQL type.");
        var payload = QueryProjection.Payload(scalarWitness);
        var declared = SqlSemanticBuilder.FragmentResult(node, scalarWitness.TypeDescriptor) with
        { ConversionId = SqlSemanticBuilder.EffectiveConversion(payload.Node) };
        return payload.WithExpression(declared, captured);
    }

    /// <summary>Recovers a closed scalar carrier after checking it against the original typed hole.</summary>
    public Field<T> AsField<T>() => AsField() as Field<T> ??
        throw new KordaOrmException("KORM-QUERY-002", "SqlFragment.AsField", "The requested CLR carrier differs from the declared field.");
}
