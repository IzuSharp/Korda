using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace Korda.Orm;

// Final occurrence order follows jOOQ 3.21.10 ParamCollector.bindInternal's ordered list.
// The Korda writer carries stable slot handles and never reads a request value.
internal sealed class RenderContext(SqlProfile profile, DialectCapabilitySet capabilities, RenderShape shape, SqlNode? root = null)
    : ISqlWriter, IListPredicateWriter, IStaticSqlBuffer
{
    private readonly StringBuilder sql = new();
    private readonly ImmutableArray<ParameterOccurrence>.Builder parameters = ImmutableArray.CreateBuilder<ParameterOccurrence>();
    private readonly int maximumParameters = int.Parse(profile.Settings["max_parameters"], NumberStyles.None, CultureInfo.InvariantCulture);
    private long occurrenceCount;
    private bool staticOnly;
    private (SlotId Slot, JsonTemporalMemberConstraint Member)? frozenValueContext;
    private ScopeFrame? scope;
    public SqlProfile Profile => profile;
    internal DialectCapabilitySet Capabilities => capabilities;
    internal string Sql => occurrenceCount <= maximumParameters ? sql.ToString() :
        throw SqlTemplates.ParameterLimit(profile, occurrenceCount, maximumParameters);
    internal ImmutableArray<ParameterOccurrence> Parameters => parameters.ToImmutable();
    internal ScopeFrame Scope => scope ?? throw ScopeFrame.Unbound();
    public void Write(string text)
    {
        if (occurrenceCount <= maximumParameters) sql.Append(text);
    }

    public void Visit(SqlNode node, int parentPrecedence)
    {
        var previous = scope;
        scope = ScopeFrame.Enter(node, previous, profile);
        try { profile.Rules!.Write(node, this, parentPrecedence); }
        finally { scope = previous; }
    }

    public void VisitCore(SqlNode node, int parentPrecedence) =>
        CoreSqlWriter.Write(node, this, capabilities, parentPrecedence);

    public string Quote(SqlName name)
    {
        var quote = profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb ? "`" : "\"";
        return string.Join(".", name.Segments.Select(segment =>
            quote + segment.Replace(quote, quote + quote, StringComparison.Ordinal) + quote));
    }

    internal string Identifier(SqlName name) => ((ISqlWriter)this).Identifier(name);

    public string NextParameter(SlotId slot, int elementIndex, SqlTypeDescriptor type, ParameterValueConstraint constraint) =>
        NextParameter(slot, elementIndex, type, constraint, null);

    internal string NextParameter(SlotId slot, int elementIndex, SqlTypeDescriptor type, ParameterValueConstraint constraint, JsonTemporalMemberConstraint? jsonMember)
    {
        string placeholder = CollectParameter(slot, elementIndex, type, constraint, jsonMember);
        return placeholder.Length == 0 ? placeholder : profile.Rules!.FormatParameter(placeholder, type, this);
    }

    // Bind can inspect the selected temporal member only when the projection is certain to execute.
    // A known empty page still needs the original SQL, parameter slots and result metadata.
    internal bool? FrozenProjectionRuns(SqlNode expression) => FrozenProjectionRuns(expression, out _);

    internal bool? FrozenProjectionRuns(SqlNode expression, out bool fromTable, bool allowStoredPathRows = false)
    {
        fromTable = false;
        if (root is not SelectNode
            { Projection: [var projection], From: null or NoTableNode or TableNode,
              Having: null, Qualify: null, Joins.IsEmpty: true, GroupBy.IsEmpty: true, Windows.IsEmpty: true,
              Ctes.IsEmpty: true, Distinct.Kind: SelectDistinctKind.All, Hint: null,
              LockClause: null, Seek: null, LimitPercent: false, LimitWithTies: false } select ||
            !ReferenceEquals(projection.Expression is AliasNode alias ? alias.Expression : projection.Expression, expression))
            return null;
        bool storedRows = allowStoredPathRows && select.From is TableNode;
        if (!storedRows && (select.Where is not (null or TruthNode) || !select.OrderBy.IsEmpty)) return null;
        if (select.Where is TruthNode { Value: false } || select.Limit is LiteralNode { Value: TypedLiteral.IntegerValue { Value: 0 } })
            return false;
        fromTable = select.From is TableNode && (storedRows || select.Limit is null && select.Offset is null);
        if (select.From is null or NoTableNode &&
            select.Limit is null or LiteralNode { Value: TypedLiteral.IntegerValue { Value: > 0 } } &&
            select.Offset is null or LiteralNode { Value: TypedLiteral.IntegerValue { Value: 0 } })
            return true;
        return null;
    }

    internal bool OnlyProjectsNullColumn(SqlNode expression, ColumnNode column) =>
        root is SelectNode { Projection: [var projection], From: TableNode, Joins.IsEmpty: true,
            GroupBy.IsEmpty: true, Where: NullTestNode { Negated: false, Expression: ColumnNode filtered } } &&
        ReferenceEquals(projection.Expression is AliasNode alias ? alias.Expression : projection.Expression, expression) &&
        filtered == column;

    internal void RequireTemporalContext(SlotId slot, JsonTemporalMemberConstraint member) =>
        frozenValueContext = (slot, member);

    internal string CollectParameter(SlotId slot, int elementIndex, SqlTypeDescriptor type, ParameterValueConstraint constraint,
        JsonTemporalMemberConstraint? jsonMember = null)
    {
        if (staticOnly) throw ExpansionSelect.Unsupported(Profile, "stored-sql.parameter");
        if (++occurrenceCount > maximumParameters) return string.Empty;
        int ordinal = parameters.Count;
        var name = profile.Placeholders == PlaceholderStyle.Named ? "p" + ordinal.ToString(CultureInfo.InvariantCulture) : "";
        if (constraint == ParameterValueConstraint.None && frozenValueContext is { } check && slot == check.Slot)
        {
            constraint = ParameterValueConstraint.MySqlJsonTemporalMember;
            jsonMember = check.Member;
        }
        var occurrence = new ParameterOccurrence(slot, elementIndex, ordinal, name, type) { Constraint = constraint, JsonTemporalMember = jsonMember };
        ParameterConstraintValidator.ValidateMetadata(occurrence);
        parameters.Add(occurrence);
        return name.Length == 0 ? "$" + (ordinal + 1).ToString(CultureInfo.InvariantCulture) : "@" + name;
    }

    public void WriteListParameters(ListParameterShape list)
    {
        if (staticOnly) throw ExpansionSelect.Unsupported(Profile, "stored-sql.parameter");
        if (occurrenceCount + list.Count > maximumParameters)
        {
            // Continue counting final occurrences without expanding an unbindable list.
            occurrenceCount += list.Count;
            return;
        }
        ScalarPredicateWriter.WriteListParameters(list, this);
    }

    public ListParameterShape RequireList(SlotId slot, SqlTypeDescriptor element)
    {
        var list = shape.GetList(slot);
        return list.ElementType == element ? list : throw Diagnostics.Conflict();
    }

    public string RenderWithoutParameters(SqlNode node)
    {
        var buffer = new RenderContext(profile, capabilities, shape) { scope = scope, staticOnly = true };
        buffer.Visit(node, 0);
        return buffer.Sql;
    }
}
