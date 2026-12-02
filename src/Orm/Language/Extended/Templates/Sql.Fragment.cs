using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>A typed child expression of a declared SQL fragment.</summary>
public sealed partial class SqlTemplatePart
{
    internal SqlNode Node { get; }
    internal ParameterValues Captured { get; }

    internal IField? Scalar { get; }
    private SqlTemplatePart(SqlNode node, ParameterValues captured, IField? scalar = null) =>
        (Node, Captured, Scalar) = (node, captured, scalar);

    /// <summary>Uses a field expression and its frozen parameter values as a template child.</summary>
    public static SqlTemplatePart From(IField field)
    {
        var payload = QueryProjection.Payload(field);
        return new(payload.Node, payload.Captured, field);
    }

    /// <summary>Uses a three-valued predicate as a template child.</summary>
    public static SqlTemplatePart From(Condition predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        return new(predicate.Node, predicate.Captured);
    }
}

/// <summary>A profile-specific SQL expression with explicit typed children.</summary>
public sealed partial class SqlFragment
{
    private readonly SqlFragmentNode node;
    private readonly ParameterValues captured;
    private readonly IField? scalarWitness;
    internal SqlTypeDescriptor? WitnessType => scalarWitness?.TypeDescriptor;
    internal SqlFragment(SqlFragmentNode node, ParameterValues captured, IField? scalarWitness = null) =>
        (this.node, this.captured, this.scalarWitness) = (node, captured, scalarWitness);

    /// <summary>Declares the scalar result type, SQL facets and nullability.</summary>
    public Field<T> AsField<T>(SqlType<T> type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return new(type, SqlSemanticBuilder.FragmentResult(node, type.Descriptor), captured);
    }

    /// <summary>Uses trusted relation text with a separate alias and ordered result columns.</summary>
    public SqlFragmentTable AsTable(string alias, ResultShape shape) =>
        new(SqlSemanticBuilder.FragmentTable(node, RelationId.Allocate(), alias, shape), captured);

    /// <summary>Declares a SQL predicate evaluated using database three-valued logic.</summary>
    public Condition AsCondition() => new(node, captured);
}

/// <summary>A declared table expression with a lexical identity and known column descriptors.</summary>
public sealed class SqlFragmentTable : TableLike
{
    /// <summary>The physical columns and logical members declared by the caller.</summary>
    public ResultShape Shape => ((SqlFragmentTableNode)Node).Shape;
    internal SqlFragmentTable(SqlFragmentTableNode node, ParameterValues captured) : base(node.Relation, node, captured) { }

    /// <summary>Resolves a named column and validates its SQL type against the declaration.</summary>
    public Field<T> Column<T>(string alias, SqlType<T> type) => ProjectedColumn.Create(this, ((SqlFragmentTableNode)Node).Alias, Shape, alias, type);
}

public static partial class Sql
{
    /// <summary>Composes trusted SQL expression text with indexed or sequential typed expression holes.</summary>
    public static SqlFragment Fragment(SqlProfile profile, string text, params SqlTemplatePart[] children) =>
        MakeFragment(profile, text, children, requireQuery: false);

    internal static SqlFragment MakeFragment(SqlProfile profile, string text, SqlTemplatePart[] children, bool requireQuery)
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
        var fragment = SqlSemanticBuilder.Fragment(profile, text, nodes.MoveToImmutable(), requireQuery);
        var scalar = fragment.Slots is [int child] && fragment.TextSegments.All(string.IsNullOrWhiteSpace) ? children[child].Scalar : null;
        return new(fragment, captures, scalar);
    }
}

internal static partial class SqlSemanticBuilder
{
    internal static SqlFragmentTableNode FragmentTable(SqlFragmentNode fragment, RelationId relation, string alias, ResultShape shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        if (shape.Columns.IsEmpty)
            throw new KordaOrmException("KORM-QUERY-002", "SqlFragment.AsTable", "Declared table expressions require named result columns.");
        return new(fragment, relation, SqlName.Segment(alias), shape);
    }

    internal static SqlFragmentNode FragmentResult(SqlFragmentNode node, SqlTypeDescriptor result) => node with { ResultType = result };

    internal static SqlFragmentNode Fragment(SqlProfile profile, string text, ImmutableArray<SqlNode> children, bool requireQuery = false)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        if (text.Contains('\0')) throw new KordaOrmException("KORM-MODEL-001", "Sql.Fragment", "NUL is invalid in SQL text.");
        if (children.IsDefault || children.Any(n => n is null))
            throw new KordaOrmException("KORM-MODEL-001", "Sql.Fragment", "Every SQL hole must have a typed child.");
        return SqlFragmentLexer.Parse(profile, text, children, requireQuery);
    }
}
