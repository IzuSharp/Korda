using System.Collections.Immutable;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal static class DeclaredCommandCompiler
{
    internal static bool IsTerminal(IInvocationOperation call, string? operation)
    {
        const string prefix = "M:Korda.Orm.Execution.MutationExecutionExtensions.";
        return call.TargetMethod.ContainingAssembly.Name == "Korda.Orm.Execution" &&
            (operation, call.TargetMethod.OriginalDefinition.GetDocumentationCommentId()) is
            ("execution.execute", prefix + "Execute(Korda.Orm.DeclaredSqlCommand,Korda.Orm.Execution.OrmSession)") or
            ("execution.execute-async", prefix + "ExecuteAsync(Korda.Orm.DeclaredSqlCommand,Korda.Orm.Execution.OrmSession,System.Threading.CancellationToken)");
    }

    internal static CompiledSitePlan? Compile(SemanticModel model, QuerySite site, IInvocationOperation terminal, MethodBinding endpoint,
        KnownMethodMatcher matcher, ImmutableArray<ProfileCandidate> profiles, ImmutableArray<RejectedProfile>.Builder rejected,
        CancellationToken token)
    {
        if (terminal.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value is not IInvocationOperation constructor)
            throw new ProfileLoweringException("ORMPC003", "The declared command has no proved construction.");
        var (binding, error) = matcher.Match(constructor.TargetMethod);
        if (error is not null) throw new ProfileLoweringException(error, "The declared command needs an exact binding.");
        var source = constructor;
        CommandFragmentSource? fragmentSource = null;
        if (binding!.ReplayRecipeId == "Korda.Orm.SqlFragment.AsCommand" &&
            binding.DocumentationId == "M:Korda.Orm.SqlFragment.AsCommand(System.Boolean)")
        {
            if (constructor.Instance is not IInvocationOperation fragment)
                throw new ProfileLoweringException("ORMPC003", "The declared command has no proved fragment source.");
            var (origin, problem) = matcher.Match(fragment.TargetMethod);
            if (problem is not null) throw new ProfileLoweringException(problem, "The fragment source needs an exact binding.");
            if (origin is not ({ OperationId: "declared.raw", ReplayRecipeId: "Korda.Orm.Sql.Raw",
                    DocumentationId: "M:Korda.Orm.Sql.Raw(Korda.Orm.SqlProfile,System.String)" } or
                    { OperationId: "declared.fragment", ReplayRecipeId: "Korda.Orm.Sql.Fragment",
                      DocumentationId: "M:Korda.Orm.Sql.Fragment(Korda.Orm.SqlProfile,System.String,Korda.Orm.SqlTemplatePart[])" }))
                throw new ProfileLoweringException("ORMPC012", "The fragment source has no declared command recipe.");
            if (constructor.Arguments is not [var policy] || policy.Value.ConstantValue is not { HasValue: true, Value: bool allow })
                throw new ProfileLoweringException("ORMPC004", "The all-row permission must be a structural constant.");
            fragmentSource = new(fragment, origin, allow);
            source = fragment;
        }
        bool templateParts = source.TargetMethod.Parameters is [_, _, { IsParams: true }];
        if (fragmentSource is null && (binding.OperationId != "declared.command" || binding.ReplayRecipeId != "Korda.Orm.Sql.Command" ||
            !templateParts && source.TargetMethod.Parameters is not [_, _, { Name: "firstBinding" }, { IsParams: true }])) return null;
        var profileOperand = source.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value;
        var profile = SessionProfileFacts.ExactFactoryProfile(profileOperand, model, token) ??
            throw new ProfileLoweringException("ORMPC004", "The declared SQL needs an exact provider profile.");
        var textOperand = source.Arguments.Single(a => a.Parameter!.Ordinal == 1).Value;
        if (!textOperand.ConstantValue.HasValue) throw new ProfileLoweringException("ORMPC004", "The SQL text must be a structural constant.");
        if (textOperand.ConstantValue.Value is not string text || string.IsNullOrWhiteSpace(text))
            throw new ScalarValidationException(constructor, new ArgumentException("The SQL text must have a value."));

        var planner = new ScalarExpressionPlanner(model, site, matcher, token);
        var operands = ImmutableArray.CreateBuilder<DeclaredCommandOperand>();
        foreach (var argument in terminal.Arguments)
        {
            if (argument.Parameter!.Ordinal == 0)
            {
                foreach (var child in source.Arguments)
                {
                    switch (child.Parameter!.Ordinal)
                    {
                        case 0 or 1:
                            planner.Steps.Add(new(planner.Steps.Count, EvaluationStepKind.Value, child.Value.Syntax.Span, [], child.Value.Type));
                            break;
                        case 2 when !templateParts:
                            // Plan captures in caller order and address SQL holes in formal parameter order.
                            operands.Insert(0, Build(child.Value, null));
                            break;
                        case 2 or 3 when child.ArgumentKind == ArgumentKind.ParamArray &&
                            child.Value is IArrayCreationOperation { IsImplicit: true, Initializer: { } array }:
                            foreach (var item in array.ElementValues)
                            {
                                if (templateParts) AddTemplatePart(item);
                                else operands.Add(Build(item, null));
                            }
                            break;
                        default:
                            throw new ProfileLoweringException("ORMPC003", "The declared SQL field list must have a proved expansion.");
                    }
                }
                if (fragmentSource is not null && constructor.Arguments[0] is { ArgumentKind: not ArgumentKind.DefaultValue } policy)
                    planner.Steps.Add(new(planner.Steps.Count, EvaluationStepKind.Value, policy.Value.Syntax.Span, [], policy.Value.Type));
            }
            else if (argument.ArgumentKind != ArgumentKind.DefaultValue) planner.TerminalArgument(argument);
        }
        var compiler = new ScalarFieldCompiler(planner.Captures.ToImmutable(), planner.Int32Descriptor, planner.TextDescriptor);
        DeclaredSqlCommand command;
        try
        {
            if (fragmentSource?.Binding.OperationId == "declared.raw")
                command = Sql.Raw(profile, text).AsCommand(fragmentSource.AllowAllRows);
            else if (templateParts)
            {
                SqlTemplatePart[] parts = [.. operands.Select(operand => operand.FieldType is { } type
                    ? SqlTemplatePart.From(compiler.For(type).Field(operand.Expression))
                    : SqlTemplatePart.From(compiler.Predicate(operand.Expression)))];
                command = fragmentSource is null ? Sql.Command(profile, text, parts) :
                    Sql.Fragment(profile, text, parts).AsCommand(fragmentSource.AllowAllRows);
            }
            else
            {
                IField[] fields = [.. operands.Select(operand => compiler.For(operand.FieldType!).Field(operand.Expression))];
                command = Sql.Command(profile, text, fields[0], fields[1..]);
            }
        }
        catch (KordaOrmException invalid) when (invalid.Code is "KORM-MODEL-001" or "KORM-QUERY-002" or "KORM-QUERY-003" or "KORM-SCOPE-001")
        { throw new ScalarValidationException(constructor, invalid); }
        var declared = new DeclaredCommandPlan(constructor, binding, text, operands.ToImmutable()) { Fragment = fragmentSource };
        return SchemaCommandCompiler.CompileNonQuery(model, site, terminal, endpoint, planner, command.Node, declared.ReplayRecipes(),
            target => SqlRenderer.Render(command, target), profiles, rejected, token) with { DeclaredCommand = declared };

        void AddTemplatePart(IOperation item)
        {
            if (item is not IInvocationOperation call)
                throw new ProfileLoweringException("ORMPC003", "The declared SQL part must have a proved construction.");
            var (part, problem) = matcher.Match(call.TargetMethod);
            if (problem is not null) throw new ProfileLoweringException(problem, "The SQL template part needs an exact binding.");
            if (part is not { OperationId: "declared.template-child", ReplayRecipeId: "Korda.Orm.SqlTemplatePart.From" } ||
                call.Arguments is not [var argument])
                throw new ProfileLoweringException("ORMPC012", "The SQL part requires a proved replay recipe.");
            var wrapper = new DeclaredTemplatePart(call, part);
            if (part.DocumentationId == "M:Korda.Orm.SqlTemplatePart.From(Korda.Orm.Condition)")
            {
                var predicate = planner.Build(argument.Value);
                if (predicate is null) throw new ProfileLoweringException(planner.Problem!.Code, planner.Problem.Reason);
                operands.Add(new(predicate, null, wrapper));
            }
            else if (part.DocumentationId == "M:Korda.Orm.SqlTemplatePart.From(Korda.Orm.IField)")
                operands.Add(Build(argument.Value, wrapper));
            else throw new ProfileLoweringException("ORMPC012", "The SQL part requires a proved field or condition.");
        }

        DeclaredCommandOperand Build(IOperation part, DeclaredTemplatePart? wrapper)
        {
            if (part is IConversionOperation { IsImplicit: true, Conversion.IsReference: true } upcast) part = upcast.Operand;
            var field = model.Compilation.GetTypeByMetadataName("Korda.Orm.Field`1");
            if (part.Type is not INamedTypeSymbol { TypeArguments: [var carrier] } type ||
                !SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, field) || ScalarValueType.Find(carrier) is not { } scalar)
                throw new ProfileLoweringException("ORMPC012", "The declared binding requires a known scalar SQL field.");
            var expression = planner.Build(part);
            if (expression is null) throw new ProfileLoweringException(planner.Problem!.Code, planner.Problem.Reason);
            return new(expression, scalar, wrapper);
        }
    }
}
