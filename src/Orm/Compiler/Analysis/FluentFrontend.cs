using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal sealed record FrontendSite(QuerySite Site, CompiledSitePlan? Plan, CompilerDiagnostic? Diagnostic)
{
    internal ImmutableArray<RejectedProfile> RejectedProfiles { get; init; } = [];
}

internal static class FluentFrontend
{
    internal static ImmutableArray<FrontendSite> Analyze(CSharpCompilation compilation, SyntaxTree tree,
        string logicalPath, string sourceChecksum, SqlPrecompilePolicy policy, ImmutableArray<ProfileCandidate> profiles,
        IEnumerable<MethodBinding> bindings, Func<IMethodSymbol, MethodBinding, bool> signatureMatches, CancellationToken token,
        ImmutableArray<string>? defaultProfiles = null, ImmutableArray<Diagnostic> missingInputs = default,
        ImmutableArray<CompiledSchemaModel> schemas = default, int maxVariants = 32, int maxSqlBytes = QuerySite.DefaultMaxSqlBytes)
    {
        var model = compilation.GetSemanticModel(tree);
        var matcher = new KnownMethodMatcher(bindings, signatureMatches);
        var result = ImmutableArray.CreateBuilder<FrontendSite>();
        var owned = new HashSet<SyntaxNode>();
        var templateOwners = new Dictionary<SyntaxNode, int>();
        foreach (var terminal in QueryLocator.Find(model, token))
        {
            if (owned.Contains(terminal.Syntax)) continue;
            var id = KnownMethodMatcher.Definition(terminal.TargetMethod).GetDocumentationCommentId()!;
            string key = FormattableString.Invariant($"{logicalPath}\0{sourceChecksum}\0{terminal.Syntax.SpanStart}\0{terminal.Syntax.Span.Length}\0{id}");
            var site = new QuerySite(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key))),
                logicalPath, sourceChecksum, terminal.Syntax.Span, id, terminal.Type!, policy, terminal) { MaxSqlBytes = maxSqlBytes };
            var scope = SitePolicy.Resolve(model, terminal.Syntax, policy, profiles, token, defaultProfiles);
            site = site with { Policy = scope.Policy };
            // The normal compiler runs third-party generators. Only defer name-binding errors
            // already present on an exactly identified terminal, never analyze its missing input.
            if (missingInputs.IsDefault)
                missingInputs = MissingSymbols(model, token);
            ImmutableArray<Diagnostic> unavailable = [.. missingInputs.Where(d => terminal.Syntax.Span.Contains(d.Location.SourceSpan))];
            if (scope.Error is { } error)
                result.Add(Reject(site, terminal, "ORMPC006", error));
            else if (scope.Policy == SqlPrecompilePolicy.Off)
                result.Add(new(site, null, null));
            else if (!unavailable.IsEmpty)
            {
                var missing = unavailable[0];
                result.Add(Reject(site, terminal, "ORMPC016", missing.GetMessage(), missing.Location.SourceSpan));
            }
            else
                result.Add(AnalyzeSite(model, terminal, site, scope.Profiles, matcher, token, missingInputs, schemas, maxVariants));
            if (result[^1].Plan?.ExplicitScalar is { } binding)
            {
                owned.Add(binding.Bind.Syntax);
                owned.Add(binding.Render.Syntax);
                if (binding.Retained?.FirstUse == true) templateOwners[binding.Render.Syntax] = result.Count - 1;
            }
        }
        // A local initializer can precede another candidate's terminal. Check the
        // entire ownership region in start order, including partially overlapping locals.
        var regions = result.Select((candidate, index) => (Index: index, Span: candidate.Plan?.ExplicitScalar?.Retained is { FirstUse: true } local
                ? Microsoft.CodeAnalysis.Text.TextSpan.FromBounds(local.DeclaredType.SpanStart, candidate.Site.SourceSpan.End)
                : candidate.Plan?.FixedCte?.Region ?? candidate.Site.QueryLocal?.Span ?? candidate.Site.SourceSpan))
            .Where(item => !templateOwners.ContainsKey(result[item.Index].Site.Root.Syntax))
            .OrderBy(item => item.Span.Start).ThenByDescending(item => item.Span.End);
        int latest = -1, end = -1;
        foreach (var item in regions.ToArray())
        {
            if (item.Span.Start < end)
            {
                RetainOriginal(latest);
                RetainOriginal(item.Index);
            }
            if (item.Span.End > end) (latest, end) = (item.Index, item.Span.End);
        }
        var absorbed = templateOwners.Where(pair => result[pair.Value].Plan is not null).Select(pair => pair.Key).ToHashSet();
        return [.. result.Where(candidate => !absorbed.Contains(candidate.Site.Root.Syntax))];

        void RetainOriginal(int index)
        {
            var candidate = result[index];
            if (candidate.Plan is not null)
                result[index] = Reject(candidate.Site, candidate.Site.Root, "ORMPC020",
                    "Nested terminal spans need one verified source replacement.");
        }
    }

    internal static ImmutableArray<Diagnostic> MissingSymbols(SemanticModel model, CancellationToken token) =>
        [.. model.GetDiagnostics(cancellationToken: token).Where(d => d.Severity == DiagnosticSeverity.Error &&
            d.Id is "CS0103" or "CS0246" or "CS0234" or "CS0117" or "CS1061")];

    private static FrontendSite AnalyzeSite(SemanticModel model, IInvocationOperation terminal, QuerySite site,
        ImmutableArray<ProfileCandidate> profiles, KnownMethodMatcher matcher, CancellationToken token, ImmutableArray<Diagnostic> missingInputs,
        ImmutableArray<CompiledSchemaModel> schemas, int maxVariants)
    {
        var (endpoint, error) = matcher.Match(terminal.TargetMethod);
        if (error is not null) return Reject(site, terminal, error, "The terminal needs one exact catalogue binding.");
        if (ContextEligibility.UnprovedCapture(terminal) is { } unsupported)
            return Reject(site, unsupported, "ORMPC005", "Dynamic dispatch or a ref-like capture cannot be safely rewritten.");
        if (endpoint!.EvaluationRecipeId == "terminal.bound-command")
        {
            if (site.Root.Syntax.ContainsDirectives || !ContextEligibility.Allows(model, terminal.Syntax, token))
                return Reject(site, terminal, "ORMPC013", "This enclosing C# context cannot be rewritten.");
            if (profiles.IsEmpty) return Reject(site, terminal, "ORMPC027", "No compatible profile is available.");
            var binding = ExplicitBindingProof.Recognize(terminal, model, matcher, token, out var problem);
            if (problem != null) return Reject(site, problem.Origin, problem.Code, problem.Reason);
            return binding is null ? Reject(site, terminal, "ORMPC003", "The bound command and its single-use origin could not be proved.") :
                Lower(rejected => ExplicitScalarCompiler.Compile(model, site, terminal, binding, matcher, profiles, rejected, token));
        }
        bool ddlTerminal = StaticDdlCompiler.IsTerminal(terminal, endpoint.OperationId);
        bool declaredTerminal = DeclaredCommandCompiler.IsTerminal(terminal, endpoint.OperationId);
        if (ddlTerminal || declaredTerminal || SchemaCommandCompiler.IsTerminal(terminal, endpoint.OperationId))
        {
            if (site.Root.Syntax.ContainsDirectives || !ContextEligibility.Allows(model, terminal.Syntax, token))
                return Reject(site, terminal, "ORMPC013", "This enclosing C# context cannot be rewritten.");
            if (profiles.IsEmpty) return Reject(site, terminal, "ORMPC027", "No compatible profile is available.");
            if (declaredTerminal) return Lower(rejected => DeclaredCommandCompiler.Compile(model, site, terminal, endpoint, matcher, profiles, rejected, token));
            if (ddlTerminal)
            {
                var ddl = StaticDdlCompiler.Prove(terminal.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value, matcher, out var problem);
                return ddl is null ? Reject(site, problem!.Origin, problem.Code, problem.Reason) :
                    Lower(rejected => StaticDdlCompiler.Compile(model, site, terminal, endpoint, ddl, matcher, profiles, rejected, token));
            }
            var mutation = terminal.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value;
            if (mutation is IConversionOperation { IsImplicit: true, Conversion.IsReference: true } upcast) mutation = upcast.Operand;
            var command = SchemaCommandCompiler.Prove(mutation, matcher, schemas, out var reason);
            if (command is not null)
                return Lower(rejected => SchemaCommandCompiler.Compile(model, site, terminal, endpoint, command, matcher, profiles, rejected, token), command.Target);
            if (mutation is IInvocationOperation builder && matcher.Match(builder.TargetMethod).Binding is { } recipe &&
                (recipe.OperationId == "insert.defaults" || recipe.ResultRuleId is "mutation.returning-model" or "mutation.closed-source" or "cte.mutation-body" or "merge.declaration" or "insert.closed-rows" or "merge.action-model" or "mutation.captured-limit" or "mutation.captured-set" or "mutation.typed-values" or "insert.closed-model" or "mutation.assignment-stage" or "mutation.condition" or "mutation.guarded-write" or "mutation.write-model" ||
                    recipe.OperationId is "delete.where" or "update.confirm-all-rows" ||
                    recipe is { ResultRuleId: "metadata.cte-mutation", OperationId: "keyed-merge.values" or "keyed-merge.select" }))
            {
                var sourceMutation = StructuralSqlOperand.ContainsWriteSource(builder, matcher);
                var proof = recipe.ResultRuleId is "mutation.returning-model" or "cte.mutation-body" || sourceMutation
                    ? StructuralSqlOperand.ReadWritableCommand(builder, matcher, out var diagnostic)
                    : NameInspectionLiteral.ReadClosedMutationCommand(builder, matcher, out diagnostic);
                if (proof is not null)
                    return Lower(rejected =>
                    {
                        var planner = new ScalarExpressionPlanner(model, site, matcher, token);
                        foreach (var arg in terminal.Arguments.Where(a => a.ArgumentKind != ArgumentKind.DefaultValue))
                        {
                            if (arg.Parameter!.Ordinal != 0) planner.TerminalArgument(arg);
                            else
                            {
                                planner.FreezeAssignments(proof.AssignmentGroups);
                                if (proof.Values is { } values) planner.FreezeWriteArguments(values.InputCall ?? builder, values);
                            }
                        }
                        try
                        {
                            return SchemaCommandCompiler.CompileNonQuery(model, site, terminal, endpoint, planner, proof.Mutation.Node, proof.Recipes,
                                profile => SqlRenderer.Render(proof.Mutation, profile), profiles, rejected, token) with { ClosedMutationCommand = proof };
                        }
                        catch (KordaOrmException invalid) { throw new ScalarValidationException(builder, invalid); }
                    });
                bool capturedSet = builder.DescendantsAndSelf().OfType<IInvocationOperation>()
                    .Any(part => matcher.Match(part.TargetMethod).Binding?.ResultRuleId == "mutation.captured-set");
                if (sourceMutation || capturedSet || recipe.OperationId is not ("insert.defaults" or "update.confirm-all-rows" or "delete.where") || recipe.ResultRuleId == "mutation.condition" || diagnostic == "ORMPC008")
                    return Reject(site, builder, diagnostic, "This mutation requires retained relations and closed typed inputs.");
            }
            return Reject(site, terminal, reason, "This command needs a verified schema target and mutation recipe.");
        }
        if (!ScalarTerminal.TryResolve(terminal, model.Compilation, out var scalarTerminal) ||
            endpoint!.OperationId != scalarTerminal.OperationId)
            return Reject(site, terminal, "ORMPC012", "The terminal has no frozen scalar execution recipe.");

        var query = terminal.Arguments.FirstOrDefault(a => a.Parameter?.Ordinal == 0)?.Value ?? terminal.Instance;
        if (query is ILocalReferenceOperation read && LocalQueryProof.Resolve(model, read, terminal, token) is { } region)
        {
            if (!region.DiscardedDefinitions.IsEmpty && region.DiscardedDefinitions.Append(region.Initializer).Any(d =>
                d.TargetMethod.OriginalDefinition.GetDocumentationCommentId() != "M:Korda.Orm.Sql.Select``1(Korda.Orm.Field{``0})" ||
                matcher.Match(d.TargetMethod).Binding?.OperationId != "select.projection" || d.Arguments is not [{ Value: IInvocationOperation value }] ||
                matcher.Match(value.TargetMethod).Binding is not { OperationId: "atom.a02.value", EvaluationRecipeId: "capture.after-inputs" }))
                return Reject(site, read, "ORMPC003", "A reassigned query requires independent scalar value definitions.");
            site = site with { QueryLocal = region };
            query = region.Initializer;
            var missing = missingInputs.FirstOrDefault(d => region.Initializer.Syntax.Span.Contains(d.Location.SourceSpan) ||
                region.DiscardedDefinitions.Any(old => old.Syntax.Span.Contains(d.Location.SourceSpan)));
            if (missing is not null) return Reject(site, query, "ORMPC016", missing.GetMessage(), missing.Location.SourceSpan);
        }
        if (query is ILocalReferenceOperation branched && scalarTerminal.RowType.SpecialType == SpecialType.System_Int32 &&
            FiniteQueryRegion.Resolve(model, branched, terminal, token) is { } finite)
        {
            site = site with { QueryLocal = finite.Local };
            var missing = missingInputs.FirstOrDefault(d => finite.Local.Span.Contains(d.Location.SourceSpan));
            if (missing is not null) return Reject(site, branched, "ORMPC016", missing.GetMessage(), missing.Location.SourceSpan);
            if (!ContextEligibility.Allows(model, terminal.Syntax, token)) return Reject(site, terminal, "ORMPC013", "This enclosing C# context cannot be rewritten.");
            if (profiles.IsEmpty) return Reject(site, terminal, "ORMPC027", "No compatible profile is available.");
            int product = 1;
            foreach (var branch in finite.Branches)
            {
                if (product > maxVariants / branch.Definitions.Length)
                    return Reject(site, branch.Selector, "ORMPC010", $"The finite selectors exceed KordaOrmMaxVariants={maxVariants}.");
                product *= branch.Definitions.Length;
            }
            ScalarProblem? problem = null;
            var outcome = Lower(rejected => FiniteQueryCompiler.Compile(model, site, finite, terminal, endpoint, scalarTerminal,
                matcher, profiles, rejected, token, out problem), branched);
            return problem is null ? outcome : Reject(site, problem.Origin, problem.Code, problem.Reason);
        }
        if (query is IPropertyReferenceOperation { Property.GetMethod: { } getter } &&
            matcher.Match(getter).Binding is { OperationId: "cte.model.select-body", ResultRuleId: "cte.query-model" } or
                { OperationId: "select.destination.source", ResultRuleId: "query.select-model" })
            return LowerStructural(query);
        if (query is not IInvocationOperation select)
            return Reject(site, query ?? terminal, "ORMPC003", "A query origin and single-use region could not be proved.");
        var (projection, projectionError) = matcher.Match(select.TargetMethod);
        if (projectionError == "ORMPC002" && IsApplicationOperation(model, select))
            return Reject(site, select, "ORMPC003", "An application call owns the query construction.");
        if (projectionError is not null)
            return Reject(site, select, projectionError, "The query constructor needs one exact catalogue binding.");
        var orderedDto = OrderedDtoQuery.Mapping(select, scalarTerminal.RowType, model, matcher);
        if (projection?.OperationId is "select.from" or "query.order" &&
            ScopedNestedQuery.Recognize(select, scalarTerminal.RowType, model, matcher) is { } nested)
            return LowerNested(nested);
        var multiset = orderedDto is null ? ScopedMultisetQuery.Recognize(select, scalarTerminal.RowType, model, matcher) : null;
        if (orderedDto is not null || multiset is not null)
        {
            if (site.QueryLocal is not null || site.Root.Syntax.ContainsDirectives || !ContextEligibility.Allows(model, terminal.Syntax, token))
                return Reject(site, terminal, "ORMPC013", "This enclosing C# context cannot be rewritten.");
            if (profiles.IsEmpty) return Reject(site, terminal, "ORMPC027", "No compatible profile is available.");
            var values = select.Descendants().OfType<IInvocationOperation>().Where(c => matcher.Match(c.TargetMethod).Binding is
                { OperationId: "atom.a02.value", EvaluationRecipeId: "capture.after-inputs" }).ToImmutableArray();
            if (!values.IsEmpty)
            {
                var ordered = RoutineValueInputs.Prove(select, values, matcher, model, site, token, out var problem, orderedDto, multiset);
                if (ordered is null) return Reject(site, problem!.Origin, problem.Code, problem.Reason);
                return Lower(rejected => StructuralInputQueryCompiler.Compile(model, site, terminal, endpoint, scalarTerminal,
                    ordered, matcher, profiles, rejected, token), select);
            }
        }
        bool structuralQuery = StructuralQueryCompiler.IsStructural(select, projection!, matcher, out var capturedCalls);
        if (structuralQuery && projection!.ResultRuleId == "projection.dto" &&
            ScopedNestedQuery.Projection(select, scalarTerminal.RowType, model, matcher, out _) is { } structuralNested)
            return LowerNested(structuralNested);
        if (capturedCalls.Length != 0)
        {
            if (site.QueryLocal is not null || site.Root.Syntax.ContainsDirectives || !ContextEligibility.Allows(model, terminal.Syntax, token))
                return Reject(site, terminal, "ORMPC013", "This enclosing C# context cannot be rewritten.");
            if (profiles.IsEmpty) return Reject(site, terminal, "ORMPC027", "No compatible profile is available.");
            if (!scalarTerminal.HasSupportedRow && !scalarTerminal.IsArrayRow)
                return Reject(site, select, "ORMPC012", "The query with captured operands needs a proved scalar or array result.");
            var inputs = capturedCalls.All(call => RoutineValueInputs.IsInput(call, matcher))
                ? RoutineValueInputs.Prove(select, capturedCalls, matcher, model, site, token, out var problem)
                : StructuralInputPlanner.Prove(select, capturedCalls, matcher, model, out problem);
            if (inputs is not null)
                return Lower(rejected => StructuralInputQueryCompiler.Compile(model, site, terminal, endpoint, scalarTerminal,
                    inputs, matcher, profiles, rejected, token), select);
            // A string path is captured by the public document call itself. Its
            // document and DEFAULT operand can have distinct, ordered captures.
            // The scalar planner checks every argument at its own C# evaluation site.
            if (projection!.OperationId != "select.projection" || select.Arguments.Length != 1 ||
                !select.Descendants().OfType<IInvocationOperation>().Any(call => matcher.Match(call.TargetMethod).Binding is
                    { OperationId: "document.json-value" or "document.json-query" or "document.jsonb-value" or "document.jsonb-query",
                      ParameterRoles: [{ Role: ArgumentRole.SqlChild }, { Role: ArgumentRole.RuntimeValue }] }))
                return Reject(site, problem!.Origin, problem.Code, problem.Reason);
            structuralQuery = false;
        }
        if (structuralQuery) return LowerStructural(select);
        if (projection!.OperationId == "cte.append")
        {
            if (!ContextEligibility.Allows(model, terminal.Syntax, token) || terminal.Syntax.ContainsDirectives)
                return Reject(site, terminal, "ORMPC013", "This enclosing C# context cannot be rewritten.");
            if (profiles.IsEmpty) return Reject(site, terminal, "ORMPC027", "No compatible profile is available.");
            var cte = FixedCteProjection.Read(model,terminal,select,projection,matcher,token,out string? reason);
            return cte is null ? Reject(site,select,reason!, "The fixed CTE needs a closed declaration and exclusive reference.") :
                Lower(rejected => FixedCteCompiler.Compile(model,site,terminal,endpoint,scalarTerminal,cte,profiles,rejected,token),select);
        }
        if (projection!.ReceiverOperations.Length != 0)
        {
            if (site.Root.Syntax.ContainsDirectives || !ContextEligibility.Allows(model, terminal.Syntax, token))
                return Reject(site, terminal, "ORMPC013", "This enclosing C# context cannot be rewritten.");
            if (profiles.IsEmpty) return Reject(site, terminal, "ORMPC027", "No compatible profile is available.");
            var returning = SchemaReturningCompiler.Prove(model, select, projection, matcher, schemas, out var reason);
            if (returning is null && projection.ResultRuleId == "mutation.returning.fixed" &&
                StructuralQueryCompiler.Prove(select, matcher, out _) is { } closedReturning)
                return LowerStructural(select, closedReturning);
            return returning is null ? Reject(site, select, reason, "Cannot prove the RETURNING mutation and its physical column.") :
                Lower(rejected => SchemaReturningCompiler.Compile(model, site, terminal, endpoint, scalarTerminal,
                    returning, matcher, profiles, rejected, token), select);
        }
        bool scopedRow = NameInspectionLiteral.IsScopedRowQuery(select);
        if (projection!.OperationId == "select.from" && !scopedRow)
        {
            if (site.Root.Syntax.ContainsDirectives || !ContextEligibility.Allows(model, terminal.Syntax, token))
                return Reject(site, terminal, "ORMPC013", "This enclosing C# context cannot be rewritten.");
            if (profiles.IsEmpty) return Reject(site, terminal, "ORMPC027", "No compatible profile is available.");
            var schema = SchemaProjectionCompiler.Prove(select, projection, matcher, schemas, out var reason);
            if (schema is null && reason == "ORMPC003" && StructuralQueryCompiler.Prove(select, matcher, out _) is { } declaredFrom)
                return LowerStructural(select, declaredFrom);
            if (schema is null) return Reject(site, select, reason, "The FROM and projected column require one verified generated schema relation.");
            return Lower(rejected => SchemaProjectionCompiler.Compile(model, site, terminal, endpoint, scalarTerminal, schema,
                profiles, rejected, token), select);
        }
        IOperation expressionRoot;
        DtoProjection? dto = null;
        if (projection.ResultRuleId == "projection.dto" && projection.OperationId == "select.projection")
        {
            dto = DtoProjectionProof.Prove(select, scalarTerminal.RowType, model, matcher, out var reason);
            if (dto is null)
            {
                var nestedProjection = ScopedNestedQuery.Projection(select, scalarTerminal.RowType, model, matcher, out var nestedReason);
                if (nestedProjection is null) return Reject(site, select, nestedReason == "ORMPC014" ? nestedReason : reason,
                    "The DTO requires exact mapped field types and constant aliases.");
                return LowerNested(nestedProjection);
            }
            expressionRoot = dto.ExpressionRoot;
        }
        else if (scopedRow || ScalarExpressionPlan.IsQueryLayer(projection.OperationId) || projection.OperationId == "select.where" || projection.OperationId == "select.distinct-projection" && select.Arguments.Length == 1) expressionRoot = select;
        else if (projection.OperationId == "select.projection" && select.Arguments is [{ Value: var field }] && field is IInvocationOperation or IConditionalOperation)
            expressionRoot = field;
        else return Reject(site, select, "ORMPC012", "This projection has no proved scalar lowering.");

        if (!scalarTerminal.HasSupportedRow && dto is null &&
            (projection.OperationId != "select.projection" ||
             PostgresDeclarationFactory.PortableProjection(expressionRoot, scalarTerminal.RowType, matcher, model.Compilation) is null))
            return Reject(site, terminal, "ORMPC012", "This terminal has no proved scalar result recipe.");
        if (projection.ReplayRecipeId is null)
            return Reject(site, select, "ORMPC012", "The catalogue is missing a projection replay recipe.");

        if (expressionRoot is IConditionalOperation choice)
        {
            if (site.Root.Syntax.ContainsDirectives || !ContextEligibility.Allows(model, terminal.Syntax, token))
                return Reject(site, terminal, "ORMPC013", "This enclosing C# context cannot be rewritten.");
            if (profiles.IsEmpty) return Reject(site, terminal, "ORMPC027", "No compatible profile is available.");
            if (site.QueryLocal != null || choice.IsRef || choice.WhenFalse is null || scalarTerminal.RowType.SpecialType != SpecialType.System_Int32)
                return Reject(site, choice, "ORMPC012", "The conditional projection needs a direct Int32 scalar terminal.");
            var proof = new ScalarExpressionPlanner(model, site, matcher, token);
            var yes = proof.Build(choice.WhenTrue);
            if (yes is null) return Reject(site, proof.Problem!.Origin, proof.Problem.Code, proof.Problem.Reason);
            var no = proof.Build(choice.WhenFalse);
            if (no is null) return Reject(site, proof.Problem!.Origin, proof.Problem.Code, proof.Problem.Reason);
            if (!NamedConstant(yes) || !NamedConstant(no))
                return Reject(site, choice, "ORMPC012", "Both structural arms need a frozen constant replay recipe.");
            if (maxVariants < 2)
                return Reject(site, choice, "ORMPC010", $"The conditional requires two variants, exceeding KordaOrmMaxVariants={maxVariants}.");
            return Lower(rejected => TemplateCompiler.CompileConditional(model, site, terminal, endpoint, scalarTerminal.RowType,
                choice, yes, no, projection, matcher, profiles, rejected, token));
        }

        static bool NamedConstant(ScalarExpressionPlan arm) =>
            arm.Binding.OperationId is "atom.a02.zero" or "atom.a02.one" or "atom.a02.two" && arm.Invocation.Arguments.IsEmpty;

        var planner = new ScalarExpressionPlanner(model, site, matcher, token, dto);
        if (site.QueryLocal is { DiscardedDefinitions.IsEmpty: false } rebinding)
        {
            foreach (var discarded in rebinding.DiscardedDefinitions)
            {
                var value = (IInvocationOperation)discarded.Arguments[0].Value;
                int index = planner.Captures.Count;
                var previous = planner.Build(value);
                if (previous is null) return Reject(site, planner.Problem!.Origin, planner.Problem.Code, planner.Problem.Reason);
                if (previous.CaptureOrdinal != index || planner.Captures.Count != index + 1 || previous.Declaration is not null ||
                    ScalarValueType.Find(planner.Captures[index].ValueType) is not { } carrier ||
                    planner.Captures[index].Descriptor != carrier.Descriptor && !(carrier.Member == nameof(SqlTypes.Text) &&
                        planner.Captures[index].Descriptor == SqlTypes.NullableText.Descriptor))
                    return Reject(site, value, "ORMPC004", "The discarded query requires one scalar snapshot with a known descriptor.");
            }
        }
        ScalarExpressionPlan? expression = null;
        if (site.QueryLocal is not null && (expression = PlanProjection()) is null)
            return Reject(site, planner.Problem!.Origin, planner.Problem.Code, planner.Problem.Reason);
        foreach (var argument in terminal.Arguments)
        {
            if (argument.ArgumentKind == ArgumentKind.DefaultValue) continue;
            if (argument.Parameter!.Ordinal != 0)
                planner.TerminalArgument(argument);
            else if (site.QueryLocal is null && (expression = PlanProjection()) is null)
                return Reject(site, planner.Problem!.Origin, planner.Problem.Code, planner.Problem.Reason);
        }
        if (site.Root.Syntax.ContainsDirectives || !ContextEligibility.Allows(model, terminal.Syntax, token))
            return Reject(site, terminal, "ORMPC013", "This enclosing C# context cannot be rewritten.");
        if (profiles.IsEmpty)
            return Reject(site, terminal, "ORMPC027", "No compatible profile is available.");

        return Lower(rejected => TemplateCompiler.CompileScalar(model, site, terminal, endpoint, scalarTerminal.RowType,
            expression!, projection, planner, profiles, rejected, token, dto));

        ScalarExpressionPlan? PlanProjection()
        {
            if (dto is not { IsFlat: true }) return planner.Build(expressionRoot);
            var operands = ImmutableArray.CreateBuilder<ScalarExpressionPlan>(dto.Columns.Length);
            foreach (var column in dto.Columns)
            {
                var operand = planner.Build(column.Field);
                if (operand is null) return null;
                operands.Add(operand);
            }
            return new(dto.ProjectBinding, dto.Project, null, null, operands.MoveToImmutable(), []);
        }

        FrontendSite LowerNested(ScopedNestedQuery nested)
        {
            var values = select.Descendants().OfType<IInvocationOperation>()
                .Where(call => RoutineValueInputs.IsInput(call, matcher)).ToImmutableArray();
            if (values.IsEmpty)
            {
                var closed = nested.Prove(select, matcher, out var failure);
                return closed is null ? Reject(site, failure!.Origin, failure.Code, failure.Reason) : LowerStructural(select, closed, nested.Mapping);
            }
            if (site.QueryLocal is not null || site.Root.Syntax.ContainsDirectives || !ContextEligibility.Allows(model, terminal.Syntax, token))
                return Reject(site, terminal, "ORMPC013", "This enclosing C# context cannot be rewritten.");
            if (profiles.IsEmpty) return Reject(site, terminal, "ORMPC027", "No compatible profile is available.");
            var inputs = RoutineValueInputs.Prove(select, values, matcher, model, site, token, out var issue, nested: nested);
            return inputs is null ? Reject(site, issue!.Origin, issue.Code, issue.Reason) :
                Lower(rejected => StructuralInputQueryCompiler.Compile(model, site, terminal, endpoint, scalarTerminal,
                    inputs, matcher, profiles, rejected, token), select);
        }

        FrontendSite LowerStructural(IOperation source, StructuralQuery? proved = null, DtoProjection? nestedMapping = null)
        {
            if (site.Root.Syntax.ContainsDirectives || !ContextEligibility.Allows(model, terminal.Syntax, token))
                return Reject(site, terminal, "ORMPC013", "This enclosing C# context cannot be rewritten.");
            if (profiles.IsEmpty) return Reject(site, terminal, "ORMPC027", "No compatible profile is available.");
            if (!scalarTerminal.HasSupportedRow && !scalarTerminal.IsDynamicRecord && !scalarTerminal.IsTypedRow &&
                !scalarTerminal.IsArrayRow && nestedMapping is null)
                return Reject(site, source, "ORMPC012", "The structural query needs a proved scalar or dynamic-record result.");
            if (source is IInvocationOperation from)
            {
                var retained = RetainedValuesInputs.Prove(from, matcher, out var problem);
                if (problem is not null) return Reject(site, problem.Origin, problem.Code, problem.Reason);
                if (retained is not null)
                {
                    if (!MatchesResult(retained.Query.DeclaredResult))
                        return Reject(site, source, "ORMPC012", "The retained VALUES projection must preserve its declared CLR result.");
                    return Lower(rejected => StructuralInputQueryCompiler.Compile(model, site, terminal, endpoint, scalarTerminal,
                        retained, matcher, profiles, rejected, token), source);
                }
            }
            ScalarProblem? failure = null;
            var structural = proved ?? StructuralQueryCompiler.Prove(source, matcher, out failure);
            if (structural is null) return Reject(site, failure!.Origin, failure.Code, failure.Reason);
            if (!MatchesResult(structural.Statement.DeclaredResult))
                return Reject(site, source, "ORMPC012", "The positional row requires matching flat members and CLR carriers.");
            return Lower(rejected => ClosedQueryCompiler.Compile(model, site, terminal, endpoint, scalarTerminal, structural.Statement,
                structural.Recipes, source.Syntax.Span, profiles, rejected, token) with { StructuralQuery = structural, DtoProjection = nestedMapping }, source);
        }

        bool MatchesResult(ResultShape? shape)
        {
            if (scalarTerminal.IsArrayRow)
                return shape is { Columns: [var column], Members: [{ Kind: ResultMemberKind.Scalar }] } &&
                    column.Type.Id.Value == "array" && column.Type.ClrIdentity == ClrIdentityBuilder.FromSymbol(scalarTerminal.RowType, model.Compilation);
            if (!scalarTerminal.IsTypedRow) return true;
            var types = ((INamedTypeSymbol)scalarTerminal.RowType).TypeArguments;
            return shape is not null && shape.Columns.Length == types.Length && shape.Members.Length == types.Length &&
                shape.Members.Select((m, i) => m.Kind == ResultMemberKind.Scalar && m.FirstOrdinal == i && m.Width == 1 &&
                    m.Name == "Value" + (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) &&
                    m.LogicalType.ClrIdentity == ClrIdentityBuilder.FromSymbol(types[i], model.Compilation)).All(matches => matches);
        }

        FrontendSite Lower(Func<ImmutableArray<RejectedProfile>.Builder, CompiledSitePlan?> compile, IOperation? source = null)
        {
            var rejected = ImmutableArray.CreateBuilder<RejectedProfile>();
            try
            {
                var plan = compile(rejected);
                return plan is null ? Reject(site, source ?? terminal, "ORMPC012", "This declaration requires a static descriptor outside the supported carriers.") :
                    new FrontendSite(site, plan, null) { RejectedProfiles = rejected.ToImmutable() };
            }
            catch (ProfileLoweringException invalid)
            {
                return Reject(site, terminal, invalid.Code, invalid.Message) with { RejectedProfiles = rejected.ToImmutable() };
            }
            catch (ScalarValidationException invalid)
            {
                return Reject(site, invalid.Origin, "ORMPC008", invalid.Message);
            }
            catch (KordaOrmException invalid) when (invalid is { Code: "KORM-NESTED-004", Operation: "collection.order-not-projectable" or "collection.stability" })
            {
                return Reject(site, source ?? terminal, "ORMPC008", $"{invalid.Code} ({invalid.Operation}) {invalid.Message}");
            }
        }
    }

    internal static bool IsApplicationOperation(SemanticModel model, IInvocationOperation operation) =>
        SymbolEqualityComparer.Default.Equals(operation.TargetMethod.ContainingAssembly, model.Compilation.Assembly) ||
        operation.TargetMethod.ContainingAssembly.Name is not ("Korda.Orm.Language" or "Korda.Orm.AdvancedTypes" or
            "Korda.Orm.Types" or "Korda.Orm.Nested" or "Korda.Orm.Rendering" or "Korda.Orm.Contracts");

    private static FrontendSite Reject(QuerySite site, IOperation origin, string code, string reason,
        Microsoft.CodeAnalysis.Text.TextSpan? diagnosticSpan = null)
    {
        var span = diagnosticSpan ?? origin.Syntax.Span;
        var position = origin.Syntax.SyntaxTree.GetLineSpan(span).Span;
        var range = new SourceRange(site.SourceLogicalPath, span.Start, span.Length,
            position.Start.Line + 1, position.Start.Character + 1, position.End.Line + 1, position.End.Character + 1);
        var severity = site.Policy == SqlPrecompilePolicy.Require || code is "ORMPC006" or "ORMPC008" or "ORMPC009" or "ORMPC014" or "ORMPC026"
            ? ProtocolSeverity.Error : ProtocolSeverity.Info;
        string? id = origin is IInvocationOperation call ?
            KnownMethodMatcher.Definition(call.TargetMethod).GetDocumentationCommentId() : null;
        return new(site, null, new(code, severity, reason, range, id, site.SiteId));
    }
}
