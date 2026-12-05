using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Threading;

namespace Korda.Orm;

/// <summary>The validation applied to one specific use of a parameter.</summary>
public enum ParameterValueConstraint
{
    /// <summary>No additional use-site constraint.</summary>
    None = 0,
    /// <summary>A direct Int64 count or frame offset must be nonnegative.</summary>
    NonNegativeInt64 = 1,
    /// <summary>A direct Int32 row count must be nonnegative.</summary>
    NonNegativeInt32 = 2,
    /// <summary>A direct Int32 percentage must be between zero and one hundred inclusive.</summary>
    PercentageInt32 = 3,
    /// <summary>A SQLite SQL/JSON path composed of a root, named members and nonnegative array indices.</summary>
    SqliteJsonMemberIndexPath = 4,
    /// <summary>A MySQL-family bound JSON path with ASCII members and nonnegative array indices.</summary>
    MySqlJsonMemberIndexPath = 5,
    /// <summary>A SQLite SQL/JSON temporal conversion selects an item from this frozen document.</summary>
    SqliteJsonTemporalMember = 6,
    /// <summary>A MySQL-family SQL/JSON temporal conversion selects an item from a frozen document.</summary>
    MySqlJsonTemporalMember = 7,
    /// <summary>A member, index or array wildcard selector paired with a frozen SQLite JSON temporal operand.</summary>
    SqliteJsonTemporalPath = 8,
    /// <summary>A frozen date member of a projection that may see no SQLite rows.</summary>
    SqliteJsonConditionalDateMember = 9,
    /// <summary>A frozen JSON date source selected by a path supplied by each SQLite row.</summary>
    SqliteJsonRowPathDate = 10,
    /// <summary>A frozen DATE member in a MySQL-family projection over a possibly empty table.</summary>
    MySqlJsonConditionalDateMember = 11,
    /// <summary>A frozen JSON DATE source selected by a member or array path in a MySQL-family table row.</summary>
    MySqlJsonRowPathDate = 12
}

/// <summary>The selector, receiver and result descriptor for an item selected from a frozen JSON parameter.</summary>
public sealed record JsonTemporalMemberConstraint(string? Name, SqlTypeDescriptor ResultType, bool IsQuery)
{
    /// <summary>The immutable path capture when this occurrence uses a parameterized selector.</summary>
    public SlotId? PathSlot { get; init; }
    /// <summary>A fixed root, member or index path when no single lax member name identifies the selector.</summary>
    public string? LiteralPath { get; init; }
    /// <summary>Multiple items take this unwrapped JSON_QUERY's path error before its result conversion.</summary>
    public bool UnwrappedQuery { get; init; }
    internal string? ResolvedPath { get; init; }

    internal int FrozenSelectorCount => (Name is null ? 0 : 1) + (PathSlot.HasValue ? 1 : 0) + (LiteralPath is null ? 0 : 1);
}

/// <summary>One physical parameter occurrence, in final SQL order.</summary>
public sealed record ParameterOccurrence(SlotId Slot, int ElementIndex, int Ordinal, string Name, SqlTypeDescriptor Type)
{
    /// <summary>Additional constraint imposed at this SQL use.</summary>
    public ParameterValueConstraint Constraint { get; init; }
    /// <summary>The fixed member, receiver and result type for a temporal conversion at this physical occurrence.</summary>
    public JsonTemporalMemberConstraint? JsonTemporalMember { get; init; }
}

/// <summary>The logical list retained by the query even when it has no surviving SQL placeholders.</summary>
public sealed record ListParameterShape(SlotId Slot, SqlTypeDescriptor ElementType, int Count);

/// <summary>Declared arities used when rendering expanded lists.</summary>
public sealed class RenderShape
{
    private readonly ImmutableDictionary<SlotId, ListParameterShape> lists;
    private RenderShape(ImmutableDictionary<SlotId, ListParameterShape> lists) => this.lists = lists;

    /// <summary>A rendering shape without expanded lists.</summary>
    public static RenderShape Empty { get; } = new(ImmutableDictionary<SlotId, ListParameterShape>.Empty);

    /// <summary>Returns an independent shape with a count for the specified list.</summary>
    public RenderShape WithList<T>(ListParam<T> slot, int count)
    {
        ArgumentNullException.ThrowIfNull(slot);
        return WithList(slot.Id, slot.ElementType.Descriptor, count);
    }

    internal RenderShape WithList(SlotId slot, SqlTypeDescriptor elementType, int count)
    {
        if (count < 0)
            throw Diagnostics.Range("KORM-BIND-003", nameof(count), "A list count must be nonnegative.");
        if (lists.TryGetValue(slot, out var existing) && existing.ElementType != elementType)
            throw Diagnostics.Conflict();
        return new(lists.SetItem(slot, new(slot, elementType, count)));
    }

    internal ListParameterShape GetList(SlotId slot) =>
        lists.TryGetValue(slot, out var shape) ? shape : throw Diagnostics.Missing();
}

/// <summary>A reusable row-returning template carrying SQL and structural metadata only.</summary>
public sealed class RenderedTemplate<TRow>
{
    private readonly TemplateLayout layout;
    /// <summary>Stable structural template identity.</summary>
    public TemplateId Id { get; }
    /// <summary>Rendered SQL with provider placeholders.</summary>
    public string Sql { get; }
    /// <summary>The profile for which the SQL was rendered.</summary>
    public SqlProfile Profile { get; }
    /// <summary>Ordered physical occurrences.</summary>
    public ImmutableArray<ParameterOccurrence> Parameters => layout.Parameters;
    /// <summary>Logical expanded lists, including empty ones.</summary>
    public ImmutableArray<ListParameterShape> ListParameters => layout.ListParameters;
    /// <summary>Lowering rules actually applied to this template, in application order.</summary>
    public ImmutableArray<string> AppliedRuleIds => layout.AppliedRuleIds;
    /// <summary>Declared physical and logical row metadata.</summary>
    public ResultShape Result { get; }

    internal RenderedTemplate(TemplateId id, string sql, SqlProfile profile,
        ImmutableArray<ParameterOccurrence> parameters, ResultShape result)
        : this(id, sql, profile, parameters, [], result) { }

    internal RenderedTemplate(TemplateId id, string sql, SqlProfile profile,
        ImmutableArray<ParameterOccurrence> parameters, ImmutableArray<ListParameterShape> listParameters,
        ResultShape result)
        : this(id, sql, profile, parameters, listParameters, result, []) { }

    internal RenderedTemplate(TemplateId id, string sql, SqlProfile profile,
        ImmutableArray<ParameterOccurrence> parameters, ImmutableArray<ListParameterShape> listParameters,
        ResultShape result, ImmutableArray<string> appliedRuleIds)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(result);
        layout = new TemplateLayout(parameters, listParameters, profile, appliedRuleIds);
        Id = id;
        Sql = sql;
        Profile = profile with { Rules = null };
        Result = result;
    }
}

/// <summary>Session preflight required by a typed SQL statement.</summary>
public enum StatementSessionRequirement : byte
{
    /// <summary>The ordinary nonquery admission rules apply.</summary>
    None = 0,
    /// <summary>The session must borrow an active caller transaction.</summary>
    CallerTransaction = 1,
    /// <summary>The session must borrow an active caller transaction with native savepoint support.</summary>
    CallerSavepoints = 2,
    /// <summary>The operation belongs to the driver or requires unverified session effects.</summary>
    DriverOnly = 3
}

/// <summary>A reusable nonquery template carrying SQL and structural metadata only.</summary>
public sealed class RenderedMutationTemplate
{
    private readonly TemplateLayout layout;
    /// <inheritdoc cref="RenderedTemplate{TRow}.Id"/>
    public TemplateId Id { get; }
    /// <inheritdoc cref="RenderedTemplate{TRow}.Sql"/>
    public string Sql { get; }
    /// <inheritdoc cref="RenderedTemplate{TRow}.Profile"/>
    public SqlProfile Profile { get; }
    /// <inheritdoc cref="RenderedTemplate{TRow}.Parameters"/>
    public ImmutableArray<ParameterOccurrence> Parameters => layout.Parameters;
    /// <inheritdoc cref="RenderedTemplate{TRow}.ListParameters"/>
    public ImmutableArray<ListParameterShape> ListParameters => layout.ListParameters;
    /// <summary>Lowering rules actually applied to this template, in application order.</summary>
    public ImmutableArray<string> AppliedRuleIds => layout.AppliedRuleIds;

    /// <summary>Gets the execution admission requirement of a typed statement.</summary>
    public StatementSessionRequirement SessionRequirement { get; }

    /// <summary>Requires execution to observe and reject any result set from a declared DML command.</summary>
    public bool RequiresZeroRowsets { get; }

    internal RenderedMutationTemplate(TemplateId id, string sql, SqlProfile profile, ImmutableArray<ParameterOccurrence> parameters)
        : this(id, sql, profile, parameters, []) { }

    internal RenderedMutationTemplate(TemplateId id, string sql, SqlProfile profile,
        ImmutableArray<ParameterOccurrence> parameters, ImmutableArray<ListParameterShape> listParameters)
        : this(id, sql, profile, parameters, listParameters, StatementSessionRequirement.None) { }

    internal RenderedMutationTemplate(TemplateId id, string sql, SqlProfile profile,
        ImmutableArray<ParameterOccurrence> parameters, ImmutableArray<ListParameterShape> listParameters,
        StatementSessionRequirement sessionRequirement)
        : this(id, sql, profile, parameters, listParameters, sessionRequirement, []) { }

    internal RenderedMutationTemplate(TemplateId id, string sql, SqlProfile profile,
        ImmutableArray<ParameterOccurrence> parameters, ImmutableArray<ListParameterShape> listParameters,
        StatementSessionRequirement sessionRequirement, ImmutableArray<string> appliedRuleIds, bool requiresZeroRowsets = false)
    {
        if (!Enum.IsDefined(sessionRequirement)) throw Diagnostics.Conflict();
        if (requiresZeroRowsets && sessionRequirement != StatementSessionRequirement.None) throw Diagnostics.Conflict();
        RequiresZeroRowsets = requiresZeroRowsets;
        SessionRequirement = sessionRequirement;
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        ArgumentNullException.ThrowIfNull(profile);
        layout = new TemplateLayout(parameters, listParameters, profile, appliedRuleIds);
        Id = id;
        Sql = sql;
        Profile = profile with { Rules = null };
    }

    /// <summary>Validates the frozen arguments and creates a fresh invocation.</summary>
    public BoundMutation Bind(ParameterValues values) => new(this, values);
}

internal sealed class TemplateLayout
{
    internal ImmutableArray<ParameterOccurrence> Parameters { get; }
    internal ImmutableArray<ListParameterShape> ListParameters { get; }

    internal ImmutableArray<string> AppliedRuleIds { get; }

    internal TemplateLayout(ImmutableArray<ParameterOccurrence> parameters,
        ImmutableArray<ListParameterShape> listParameters, SqlProfile profile, ImmutableArray<string> appliedRuleIds)
    {
        if (parameters.IsDefault || listParameters.IsDefault)
            throw Diagnostics.Conflict();
        if (appliedRuleIds.IsDefault || appliedRuleIds.Any(string.IsNullOrWhiteSpace))
            throw Diagnostics.Argument("KORM-MODEL-001", nameof(appliedRuleIds), "Applied rules require stable nonempty identifiers.");
        AppliedRuleIds = ImmutableArray.Create(appliedRuleIds.AsSpan());
        Parameters = ImmutableArray.Create(parameters.AsSpan());
        ListParameters = ImmutableArray.Create(listParameters.AsSpan());
        var lists = new Dictionary<SlotId, ListParameterShape>();
        foreach (var shape in ListParameters)
        {
            if (shape is null || shape.ElementType is null || shape.Count < 0 || !lists.TryAdd(shape.Slot, shape))
                throw Diagnostics.Conflict();
        }

        var scalarTypes = new Dictionary<SlotId, SqlTypeDescriptor>();
        HashSet<SlotId>? pathInputs = null;
        HashSet<SlotId>? requiredTemporalPaths = null;
        for (int i = 0; i < Parameters.Length; i++)
        {
            var occurrence = Parameters[i];
            string expectedName = profile.Placeholders == PlaceholderStyle.Numbered
                ? string.Empty : "p" + i.ToString(CultureInfo.InvariantCulture);
            if (occurrence is null || occurrence.Type is null || occurrence.Ordinal != i || occurrence.Name != expectedName)
                throw Diagnostics.Conflict();
            ParameterConstraintValidator.ValidateMetadata(occurrence);
            if (profile.Family == DatabaseFamily.Sqlite
                ? occurrence.Constraint is ParameterValueConstraint.SqliteJsonMemberIndexPath or ParameterValueConstraint.SqliteJsonTemporalPath
                : occurrence.Constraint == ParameterValueConstraint.MySqlJsonMemberIndexPath)
                (pathInputs ??= []).Add(occurrence.Slot);
            if (occurrence.Constraint == ParameterValueConstraint.SqliteJsonTemporalPath)
            {
                if (profile.Family != DatabaseFamily.Sqlite) throw Diagnostics.Conflict();
                (requiredTemporalPaths ??= []).Add(occurrence.Slot);
            }
            if (occurrence.JsonTemporalMember is not null && (occurrence.Constraint is ParameterValueConstraint.SqliteJsonTemporalMember or ParameterValueConstraint.SqliteJsonConditionalDateMember or ParameterValueConstraint.SqliteJsonRowPathDate
                ? profile.Family != DatabaseFamily.Sqlite : profile.Family is not (DatabaseFamily.MySql or DatabaseFamily.MariaDb)))
                throw Diagnostics.Conflict();
            if (occurrence.Constraint == ParameterValueConstraint.MySqlJsonRowPathDate &&
                occurrence.JsonTemporalMember is { IsQuery: true } && profile.Family != DatabaseFamily.MySql)
                throw Diagnostics.Conflict();
            if (lists.TryGetValue(occurrence.Slot, out var list))
            {
                if (occurrence.Type != list.ElementType || occurrence.ElementIndex < 0 || occurrence.ElementIndex >= list.Count)
                    throw Diagnostics.Conflict();
            }
            else
            {
                if (occurrence.ElementIndex != -1 || scalarTypes.TryGetValue(occurrence.Slot, out var type) && type != occurrence.Type)
                    throw Diagnostics.Conflict();
                scalarTypes[occurrence.Slot] = occurrence.Type;
            }
        }
        foreach (var occurrence in Parameters)
        {
            if (occurrence.JsonTemporalMember?.PathSlot is not { } path) continue;
            if (pathInputs?.Contains(path) != true) throw Diagnostics.Conflict();
            requiredTemporalPaths?.Remove(path);
        }
        if (requiredTemporalPaths is { Count: > 0 }) throw Diagnostics.Conflict();
    }
}

/// <summary>A validated row-returning invocation with single-consumption ownership.</summary>
public sealed class BoundCommand<TRow>
{
    private readonly InvocationState admission = new();
    /// <summary>The reusable SQL and result metadata.</summary>
    public RenderedTemplate<TRow> Template { get; }
    /// <summary>The frozen invocation arguments.</summary>
    public ParameterValues Values { get; }
    internal BoundCommand(RenderedTemplate<TRow> template, ParameterValues values)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(values);
        values.ValidateBinding(template.ListParameters, template.Parameters);
        Template = template;
        Values = values;
    }
    internal bool TryConsume() => admission.TryConsume();
}

/// <summary>A validated mutation invocation with single-consumption ownership.</summary>
public sealed class BoundMutation
{
    private readonly InvocationState admission = new();
    /// <summary>The reusable SQL and parameter metadata.</summary>
    public RenderedMutationTemplate Template { get; }
    /// <summary>The frozen invocation arguments.</summary>
    public ParameterValues Values { get; }
    internal BoundMutation(RenderedMutationTemplate template, ParameterValues values)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(values);
        values.ValidateBinding(template.ListParameters, template.Parameters);
        Template = template;
        Values = values;
    }
    internal bool TryConsume() => admission.TryConsume();
}

internal sealed class InvocationState
{
    private int consumed;
    internal bool TryConsume() => Interlocked.CompareExchange(ref consumed, 1, 0) == 0;
}
