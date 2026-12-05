using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Renders an immutable SQL model against the rules attached to its profile.</summary>
public static class SqlRenderer
{
    /// <summary>Renders a query without reading its captured values.</summary>
    public static RenderedTemplate<T> Render<T>(Query<T> query, SqlProfile profile, RenderShape? shape = null) =>
        QueryTemplate<T>(query, profile, shape);

    /// <summary>Renders the rows produced by a mutation.</summary>
    public static RenderedTemplate<T> Render<T>(ReturningMutation<T> mutation, SqlProfile profile, RenderShape? shape = null) =>
        QueryTemplate<T>(mutation, profile, shape);

    /// <summary>Renders a nonreturning mutation.</summary>
    public static RenderedMutationTemplate Render(Mutation mutation, SqlProfile profile, RenderShape? shape = null) =>
        CommandTemplate(mutation, profile, shape);

    /// <summary>Renders a complete data-definition command.</summary>
    public static RenderedMutationTemplate Render(DdlCommand command, SqlProfile profile, RenderShape? shape = null) =>
        CommandTemplate(command, profile, shape);

    /// <summary>Renders a typed statement, retaining the required session admission policy.</summary>
    public static RenderedMutationTemplate Render(SqlStatement statement, SqlProfile profile, RenderShape? shape = null) =>
        CommandTemplate(statement, profile, shape);

    /// <summary>Renders a declared DML command and its physical parameter holes.</summary>
    public static RenderedMutationTemplate Render(DeclaredSqlCommand command, SqlProfile profile, RenderShape? shape = null) =>
        CommandTemplate(command, profile, shape);

    /// <summary>Renders a query and binds its frozen captures and explicit parameter values.</summary>
    public static BoundCommand<T> RenderAndBind<T>(Query<T> query, SqlProfile profile, ParameterValues? explicitValues = null) =>
        BindQuery<T>(query, profile, explicitValues);

    /// <summary>Renders and binds a row-returning mutation.</summary>
    public static BoundCommand<T> RenderAndBind<T>(ReturningMutation<T> mutation, SqlProfile profile, ParameterValues? explicitValues = null) =>
        BindQuery<T>(mutation, profile, explicitValues);

    /// <summary>Renders and binds a nonreturning mutation.</summary>
    public static BoundMutation RenderAndBind(Mutation mutation, SqlProfile profile, ParameterValues? explicitValues = null) =>
        BindCommand(mutation, profile, explicitValues);

    /// <summary>Renders and binds a data-definition command.</summary>
    public static BoundMutation RenderAndBind(DdlCommand command, SqlProfile profile, ParameterValues? explicitValues = null) =>
        BindCommand(command, profile, explicitValues);

    /// <summary>Renders and binds a typed statement.</summary>
    public static BoundMutation RenderAndBind(SqlStatement statement, SqlProfile profile, ParameterValues? explicitValues = null) =>
        BindCommand(statement, profile, explicitValues);

    /// <summary>Renders and binds a declared DML command.</summary>
    public static BoundMutation RenderAndBind(DeclaredSqlCommand command, SqlProfile profile, ParameterValues? explicitValues = null) =>
        BindCommand(command, profile, explicitValues);

    private static BoundCommand<T> BindQuery<T>(IStatementPart part, SqlProfile profile, ParameterValues? explicitValues)
    {
        var values = Merge(part, profile, explicitValues);
        return QueryTemplate<T>(part, profile, values.GetRenderShape()).Bind(values);
    }

    private static BoundMutation BindCommand(IStatementPart part, SqlProfile profile, ParameterValues? explicitValues)
    {
        var values = Merge(part, profile, explicitValues);
        return CommandTemplate(part, profile, values.GetRenderShape()).Bind(values);
    }

    private static ParameterValues Merge(IStatementPart part, SqlProfile profile, ParameterValues? values)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(profile);
        return ParameterValues.MergeCaptured(part.StatementCaptures, values ?? ParameterValues.Empty);
    }

    private static RenderedTemplate<T> QueryTemplate<T>(IStatementPart part, SqlProfile profile, RenderShape? shape)
    {
        var plan = Compile(part, profile, shape);
        return new(plan.Id, plan.Sql, profile, plan.Parameters, plan.Lists, plan.Result!, plan.AppliedRules);
    }

    private static RenderedMutationTemplate CommandTemplate(IStatementPart part, SqlProfile profile, RenderShape? shape)
    {
        var plan = Compile(part, profile, shape);
        return new(plan.Id, plan.Sql, profile, plan.Parameters, plan.Lists, plan.Requirement, plan.AppliedRules,
            part is DeclaredSqlCommand);
    }

    internal sealed record Plan(TemplateId Id, string Sql, ImmutableArray<ParameterOccurrence> Parameters,
        ImmutableArray<ListParameterShape> Lists, ResultShape? Result, StatementSessionRequirement Requirement, ImmutableArray<string> AppliedRules);

    internal static Plan Compile(IStatementPart part, SqlProfile profile, RenderShape? shape)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(profile);
        var root = part.StatementNode;
        SemanticValidation.Validate(root, profile);
        var dialect = profile.Rules ?? throw new KordaOrmException("KORM-DIALECT-001", "render.requires-profile-factory",
            $"Fluent rendering requires a profile from {profile.Family}Profile.Create.") { Profile = profile };
        var snapshot = dialect.DescribeCapabilities(profile);
        var active = profile with { Rules = new Capability(dialect, snapshot) };
        shape ??= RenderShape.Empty;
        var applied = ImmutableArray.CreateBuilder<string>();
        var before = ExpansionLowering.BeforeDialect(root, active, snapshot, applied.Add);
        var dialectOutput = dialect.Lower(before, active, rule =>
        {
            if (string.IsNullOrWhiteSpace(rule) || !snapshot.Entries.Any(entry =>
                entry.State == SqlCapabilityState.Emulated && entry.Phase == ExpansionPhase.Dialect && entry.LoweringRuleId == rule))
                throw ExpansionSelect.Unsupported(active, "dialect.unknown-applied-rule");
            applied.Add(rule);
        }) ?? throw ExpansionSelect.Unsupported(active, "dialect.missing-lowered-model");
        var lowered = ExpansionLowering.AfterDialect(dialectOutput, active, snapshot, applied.Add);
        var appliedRules = applied.ToImmutable();
        SemanticValidation.Validate(lowered, active);
        var lists = SemanticValidation.Lists(lowered, shape);
        var context = new RenderContext(active, snapshot, shape, lowered);
        context.Visit(lowered, 0);
        var sql = context.Sql;
        var parameters = context.Parameters;
        SqlTemplates.ValidateCommand(sql, active, parameters);
        var result = SemanticValidation.Result(lowered, part.DeclaredResult, active);
        var requirement = StatementSessionPolicy.Classify(root, active);
        var id = TemplateFingerprint.Fluent(root, lowered, active, snapshot, new TemplateLayout(parameters, lists, active, appliedRules),
            result, part is SqlStatement ? requirement : null);
        return new(id, sql, parameters, lists, result, requirement, appliedRules);
    }
}
