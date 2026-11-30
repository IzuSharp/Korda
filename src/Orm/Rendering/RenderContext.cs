using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace Korda.Orm;

// Final occurrence order follows jOOQ 3.21.10 ParamCollector.bindInternal's ordered list.
// The Korda writer carries stable slot handles and never reads a request value.
internal sealed class RenderContext(SqlProfile profile, DialectCapabilitySet capabilities, RenderShape shape)
    : ISqlWriter, IListPredicateWriter, IStaticSqlBuffer
{
    private readonly StringBuilder sql = new();
    private readonly ImmutableArray<ParameterOccurrence>.Builder parameters = ImmutableArray.CreateBuilder<ParameterOccurrence>();
    private readonly int maximumParameters = int.Parse(profile.Settings["max_parameters"], NumberStyles.None, CultureInfo.InvariantCulture);
    private bool staticOnly;
    private ScopeFrame? scope;
    public SqlProfile Profile => profile;
    internal string Sql => sql.ToString();
    internal ImmutableArray<ParameterOccurrence> Parameters => parameters.ToImmutable();
    internal ScopeFrame Scope => scope ?? throw ScopeFrame.Unbound();
    public void Write(string text) => sql.Append(text);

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

    public string NextParameter(SlotId slot, int elementIndex, SqlTypeDescriptor type, ParameterValueConstraint constraint)
    {
        if (staticOnly) throw ExpansionSelect.Unsupported(Profile, "stored-sql.parameter");
        int ordinal = parameters.Count;
        if (ordinal >= maximumParameters) throw SqlTemplates.ParameterLimit(profile, ordinal + 1, maximumParameters);
        var name = profile.Placeholders == PlaceholderStyle.Named ? "p" + ordinal.ToString(CultureInfo.InvariantCulture) : "";
        var occurrence = new ParameterOccurrence(slot, elementIndex, ordinal, name, type) { Constraint = constraint };
        ParameterConstraintValidator.ValidateMetadata(occurrence);
        parameters.Add(occurrence);
        return name.Length == 0 ? "$" + (ordinal + 1).ToString(CultureInfo.InvariantCulture) : "@" + name;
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
