using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A typed child expression of a declared SQL fragment.</summary>
public sealed class SqlTemplatePart
{
    internal SqlNode Node { get; }
    internal ParameterValues Captured { get; }

    private SqlTemplatePart(SqlNode node, ParameterValues captured) => (Node, Captured) = (node, captured);

    /// <summary>Uses a field expression and its frozen parameter values as a template child.</summary>
    public static SqlTemplatePart From(IField field)
    {
        var payload = QueryProjection.Payload(field);
        return new(payload.Node, payload.Captured);
    }

    /// <summary>Uses a three-valued predicate as a template child.</summary>
    public static SqlTemplatePart From(Condition predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return new(predicate.Node, predicate.Captured);
    }
}

/// <summary>A profile-specific SQL expression with explicit typed children.</summary>
public sealed class SqlFragment
{
    private readonly SqlFragmentNode node;
    private readonly ParameterValues captured;
    internal SqlFragment(SqlFragmentNode node, ParameterValues captured) => (this.node, this.captured) = (node, captured);

    /// <summary>Declares the scalar result type, SQL facets and nullability.</summary>
    public Field<T> AsField<T>(SqlType<T> type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return new(type, SqlSemanticBuilder.FragmentResult(node, type.Descriptor), captured);
    }

    /// <summary>Declares a SQL predicate evaluated using database three-valued logic.</summary>
    public Condition AsCondition() => new(node, captured);
}

public static partial class Sql
{
    /// <summary>Composes trusted SQL expression text with indexed or sequential typed expression holes.</summary>
    public static SqlFragment Fragment(SqlProfile profile, string text, params SqlTemplatePart[] children)
    {
        ArgumentNullException.ThrowIfNull(children);
        var nodes = ImmutableArray.CreateBuilder<SqlNode>(children.Length);
        var captures = ParameterValues.Empty;
        foreach (var part in children)
        {
            ArgumentNullException.ThrowIfNull(part);
            nodes.Add(part.Node);
            captures = ParameterValues.MergeCaptured(captures, part.Captured);
        }
        return new(SqlSemanticBuilder.Fragment(profile, text, nodes.MoveToImmutable()), captures);
    }
}

internal static partial class SqlSemanticBuilder
{
    internal static SqlFragmentNode FragmentResult(SqlFragmentNode node, SqlTypeDescriptor result) => node with { ResultType = result };

    internal static SqlFragmentNode Fragment(SqlProfile profile, string text, ImmutableArray<SqlNode> children)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        if (text.Contains('\0')) throw new KordaOrmException("KORM-MODEL-001", "Sql.Fragment", "NUL is invalid in SQL text.");
        if (children.IsDefault || children.Any(n => n is null))
            throw new KordaOrmException("KORM-MODEL-001", "Sql.Fragment", "Every SQL hole must have a typed child.");
        return SqlFragmentLexer.Parse(profile, text, children);
    }
}
