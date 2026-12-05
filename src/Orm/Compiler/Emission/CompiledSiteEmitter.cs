using System.Diagnostics.CodeAnalysis;
using System.Collections.Immutable;
using System.Text;
using Korda.Orm.Compiler.Analysis;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Metadata;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Korda.Orm.Precompile.Protocol;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal static class CompiledSiteEmitter
{
    private const string Orm = "global::Korda.Orm.";
    private const string Exec = Orm + "Execution.";
    private const string SelectField = "M:Korda.Orm.Sql.Select``1(Korda.Orm.Field{``0})";

    internal static bool TryEmit(CSharpCompilation compilation, CompiledSitePlan plan,
        [NotNullWhen(true)] out SiteReplacement? output, [NotNullWhen(false)] out string? missReason)
    {
        if ((plan.ExplicitScalar?.Declaration ?? plan.ScalarExpression?.Declaration) is { UsesPortableCarrier: true } portable &&
            (plan.Site.Root is not IInvocationOperation { TargetMethod.TypeArguments: [var row] } ||
             !ScalarValueType.IsNamedCarrier(row, portable.ValueType.Descriptor) ||
             portable.ValueType.Descriptor.ClrIdentity != ClrIdentityBuilder.FromSymbol(row, compilation)))
            throw RewriteVerifier.Invalid("The terminal no longer returns the declared PostgreSQL carrier.");
        if (plan.ExplicitScalar is { } explicitBinding)
        {
            output = ExplicitScalarEmitter.Write(compilation, plan, explicitBinding);
            missReason = null;
            return true;
        }
        output = null;
        missReason = "The emitter has no verified rewrite for this evaluation or replay recipe.";
        if (plan.Site.Root is not IInvocationOperation call || call.Syntax is not InvocationExpressionSyntax original ||
            !compilation.ContainsSyntaxTree(original.SyntaxTree) || original.ContainsDirectives ||
            original.ArgumentList.Arguments.Count is < 1 or > 3 ||
            plan.Site.Policy == SqlPrecompilePolicy.Off || plan.Variants.IsEmpty || !plan.ExplicitInputs.IsEmpty ||
            !plan.RuntimeValidations.IsEmpty || plan.CaptureReplayPlan is not { ExplicitInputs.IsEmpty: true } replay ||
            (plan.StructuralInputQuery?.MembershipList is { } list
                ? replay.ListShapes is not [{ LogicalSlot: 0, SourceId: 0, ElementIndex: null, ExpectedCount: var count }] || count != list.Count
                : !replay.ListShapes.IsEmpty) ||
            plan.BindingBoundaries is not [{ Kind: BindingBoundaryKind.TerminalInternalBind, RequiresValidationMarker: false } boundary] ||
            boundary.TerminalSiteId != plan.Site.SiteId)
            return false;

        var command = plan.SchemaCommand;
        ScalarTerminal? terminal = null;
        if (!plan.IsNonQuery)
        {
            if (!ScalarTerminal.TryResolve(call, compilation, out terminal) || (!terminal.HasSupportedRow && !((terminal.IsDynamicRecord || terminal.IsTypedRow || terminal.IsArrayRow) && plan.StructuralQuery is not null) &&
                !(terminal.IsArrayRow && plan.StructuralInputQuery is not null) &&
                !(terminal.IsTypedRow && plan.StructuralInputQuery?.RetainedValuesTable is not null) && plan.ScalarExpression?.Declaration?.UsesPortableCarrier != true &&
                plan.StructuralInputQuery?.ProjectedDeclaration is null && plan.DtoProjection is null && plan.StructuralInputQuery?.DtoResultType is null && plan.SchemaReturning is null && plan.SchemaProjection is null) ||
                boundary.Operation.BindingId != terminal.OperationId) return false;
        }
        else if (!(plan.DeclaredCommand is not null ? DeclaredCommandCompiler.IsTerminal(call, boundary.Operation.BindingId) :
            plan.Ddl is not null ? StaticDdlCompiler.IsTerminal(call, boundary.Operation.BindingId) : SchemaCommandCompiler.IsTerminal(call, boundary.Operation.BindingId)))
            return false;
        var queryOperand = call.Arguments.Single(a => a.Parameter?.Ordinal == 0).Value;
        if ((command is not null || plan.ClosedMutationCommand is not null || plan.Ddl?.Command is SqlStatement) && queryOperand is IConversionOperation { IsImplicit: true, OperatorMethod: null, Conversion.IsReference: true } upcast)
            queryOperand = upcast.Operand;
        var local = plan.Site.QueryLocal;
        if (local is not null && (queryOperand is not ILocalReferenceOperation read || read.Syntax != local.Use ||
            !SymbolEqualityComparer.Default.Equals(read.Local, local.Local)))
            throw RewriteVerifier.Invalid("The query local does not match its proved terminal use.");
        var querySource = local?.Initializer ?? queryOperand;
        var queryCall = querySource as IInvocationOperation;
        var sourceMethod = queryCall?.TargetMethod ?? (querySource as IPropertyReferenceOperation)?.Property.GetMethod;
        if (querySource.Syntax is not ExpressionSyntax query || sourceMethod?.ContainingAssembly.Name != "Korda.Orm.Language" ||
            (queryCall is null && plan.StructuralQuery?.Source.Syntax != query) ||
            plan.FiniteQuery is null && plan.Conditional is null && plan.Variants is not [{ VariantIndex: 0, SelectorPath.IsEmpty: true }])
            return false;
        var expression = plan.ScalarExpression;
        var choice = plan.Conditional;
        bool wholeQuery = plan.FiniteQuery is not null || plan.StructuralInputQuery is not null || plan.StructuralQuery is not null || plan.FixedCte is not null || plan.DtoProjection is not null || plan.IsNonQuery || plan.SchemaReturning is not null || plan.SchemaProjection is not null || expression?.IsQuery == true;
        if (plan.FixedCte is { } cte)
        {
            if (cte.With.Syntax != query || !plan.Captures.IsEmpty || !replay.ReplayRecipeIds.SequenceEqual(cte.Recipes)) return false;
        }
        else if (plan.FiniteQuery is { } branches)
        {
            if (local != branches.Region.Local || branches.SelectedDefinition.Length != plan.Variants.Length ||
                plan.Variants.Any(v => v.SelectorPath.Length != branches.Region.Branches.Length)) return false;
        }
        else if (plan.StructuralInputQuery is { } array)
        {
            if (array.Root.Syntax != query || plan.Captures.Length != array.Slots.Length || !replay.ReplayRecipeIds.SequenceEqual(array.Recipes)) return false;
        }
        else if (plan.StructuralQuery is { } structural)
        {
            if (structural.Source.Syntax != query || !plan.Captures.IsEmpty || !replay.ReplayRecipeIds.SequenceEqual(structural.Recipes)) return false;
        }
        else if (plan.ClosedMutationCommand is { } keyed)
        {
            if (keyed.Call.Syntax != query || plan.Captures.Length != (keyed.Values?.SlotCount ?? 0) + keyed.AssignmentGroups.Sum(g => g.Cells.Length) || plan.ResultShape is not null ||
                !replay.ReplayRecipeIds.SequenceEqual(keyed.Recipes)) return false;
        }
        else if (command is not null)
        {
            if (command.Clause.Syntax != query || plan.Captures.Length != (command.Comparison is null && command.Assignment is null ? 0 : 1) || plan.ResultShape is not null) return false;
        }
        else if (plan.DeclaredCommand is { } declared)
        {
            if (declared.Constructor.Syntax != query || plan.ResultShape is not null ||
                declared.Operands.Any(o => !ScalarExpressionEmitter.Supports(o.Expression))) return false;
        }
        else if (plan.Ddl is { } ddl)
        {
            if (ddl.Completion.Syntax != query || !plan.Captures.IsEmpty || plan.ResultShape is not null ||
                !replay.ReplayRecipeIds.SequenceEqual(ddl.Recipes) || ddl.Command is DdlCommand &&
                ddl.Completion.Arguments is not [{ Value: IInvocationOperation }] &&
                !(ddl.Completion is { Arguments.IsEmpty: true, Instance: IInvocationOperation } &&
                  ddl.Completion.TargetMethod.OriginalDefinition.GetDocumentationCommentId() == "M:Korda.Orm.SelectDestination`1.ToCommand"))
                return false;
        }
        else if (plan.SchemaReturning is { } returning)
        {
            if (returning.Call.Syntax != query || returning.Selected is null || plan.Captures.Length != (returning.Command.Assignment is null ? 0 : 1) || plan.ResultShape is null) return false;
        }
        else if (plan.DtoProjection is { } dto)
        {
            if (dto.Select.Syntax != query || expression is null) return false;
            if (dto.IsFlat)
            {
                if (expression.Operands.Length != dto.Columns.Length || !expression.Operands.All(ScalarExpressionEmitter.Supports) ||
                    dto.Project.Syntax != expression.Invocation.Syntax || !dto.Columns.Zip(expression.Operands,
                        (column, operand) => column.Field.Syntax == operand.Invocation.Syntax).All(match => match)) return false;
            }
            else if (!ScalarExpressionEmitter.Supports(expression) ||
                dto.ExpressionRoot.Syntax != expression.Invocation.Syntax) return false;
        }
        else if (plan.SchemaProjection is { } schema)
        {
            if (schema.From.Syntax != query || !plan.Captures.IsEmpty) return false;
        }
        else
        {
            if (choice is null && (expression is null || !ScalarExpressionEmitter.Supports(expression))) return false;
            if (queryCall is null) return false;
            IOperation root = queryCall;
            if (!wholeQuery)
            {
                if (queryCall.TargetMethod.OriginalDefinition.GetDocumentationCommentId() != SelectField ||
                    queryCall.Arguments is not [{ Value: var atom }]) return false;
                root = atom;
            }
            if ((choice?.Source.Syntax ?? expression?.Invocation.Syntax) != root.Syntax) return false;
        }
        if (plan.Site.SiteId.Length != 64 || plan.Site.SiteId.Any(c => !char.IsAsciiDigit(c) && c is not (>= 'a' and <= 'f')) ||
            original.Span != plan.Site.SourceSpan || plan.ProfileCandidates.IsEmpty ||
            plan.Variants.Any(v => v.Templates.Count != plan.ProfileCandidates.Length) ||
            plan.Site.TerminalSymbolId != call.TargetMethod.OriginalDefinition.GetDocumentationCommentId() ||
            replay.MethodIdentity != plan.Site.TerminalSymbolId || replay.ResultMappingId != plan.ResultMappingId)
            throw RewriteVerifier.Invalid("Incomplete site, profile or replay identity.");
        var text = original.SyntaxTree.GetText();
        if (text.ChecksumAlgorithm != SourceHashAlgorithm.Sha256 ||
            !Convert.ToHexStringLower(text.GetChecksum().AsSpan()).Equals(plan.Site.SourceChecksum, StringComparison.OrdinalIgnoreCase))
            throw RewriteVerifier.Invalid("Stale source checksum.");

        string className = "Site_" + plan.Site.SiteId;
        string qualified = Orm + "Generated." + className;
        var session = call.Arguments.Single(a => a.Parameter?.Ordinal == 1);
        var model = compilation.GetSemanticModel(original.SyntaxTree);
        var execution = call.TargetMethod.ContainingAssembly;
        SessionConstruction.Operand? operand;
        if (CallerSessionDispatch.IsAvailable(compilation, execution, plan.ProfileCandidates))
            operand = new(null, "");
        else if (!SessionConstruction.TryDescribe(session, model, execution, qualified, out operand, out missReason))
            return false;
        var operandSyntax = queryOperand.Syntax;
        if (local is null && plan.StructuralQuery is not null)
        {
            while (operandSyntax.Parent is PostfixUnaryExpressionSyntax postfix && postfix.IsKind(SyntaxKind.SuppressNullableWarningExpression) ||
                operandSyntax.Parent is ParenthesizedExpressionSyntax)
                operandSyntax = operandSyntax.Parent!;
            query = (ExpressionSyntax)operandSyntax;
        }
        bool staticCall = operandSyntax.Parent is ArgumentSyntax argument && argument.Parent == original.ArgumentList;
        if (!staticCall && (original.Expression is not MemberAccessExpressionSyntax member || member.Expression != operandSyntax))
        {
            missReason = "The query is not a direct terminal operand.";
            return false;
        }
        var rowFormat = SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
            SymbolDisplayFormat.FullyQualifiedFormat.MiscellaneousOptions | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);
        string resultType = terminal is { IsDynamicRecord: true } or { IsTypedRow: true } or { IsArrayRow: true } || plan.SchemaProjection is not null || plan.SchemaReturning is not null || plan.ResultShape is { Columns.Length: > 1 }
            ? terminal!.RowType.ToDisplayString(rowFormat)
            : plan.DtoProjection?.ResultTypeName ?? plan.StructuralInputQuery?.DtoResultType ?? (plan.IsNonQuery ? "int" : (terminal!.ValueType ?? plan.StructuralInputQuery?.ProjectedDeclaration?.ValueType ?? plan.ScalarExpression!.Declaration!.ValueType).SourceKeyword(terminal.RowType));
        IReadOnlyList<TextChange> edits;
        ImmutableArray<(LocalDeclarationStatementSyntax Original, StatementSyntax Replacement)> declarations = [];
        string helpers, replayQuery;
        ImmutableArray<(InvocationExpressionSyntax, ExpressionSyntax)> branchAssignments = [];
        if (plan.FiniteQuery is { } finite)
        {
            (edits, branchAssignments, helpers) = FiniteQueryEmitter.Build(finite, plan, qualified);
            replayQuery = "field.Replay()";
        }
        else if (plan.FixedCte is { } fixedCte)
        {
            (edits, helpers, declarations) = FixedCteEmitter.Build(fixedCte, qualified);
            replayQuery = "field.Replay()";
        }
        else if (plan.ClosedMutationCommand is { StructuralRelationCount: { } relationCount } writable)
        {
            (edits, helpers) = StructuralReplayEmitter.Build(relationCount, writable.Reads, query, qualified, "global::Korda.Orm.Mutation");
            replayQuery = "field.Replay()";
        }
        else if (plan.ClosedMutationCommand is { } keyedCommand)
            (edits, helpers, replayQuery) = ClosedMutationCommandEmitter.Build(keyedCommand, qualified, plan.Site.SiteId, plan.Captures);
        else if (command is not null)
            (edits, helpers, replayQuery) = SchemaCommandEmitter.Build(command, plan, replay, qualified);
        else if (plan.DeclaredCommand is { } sql)
            (edits, helpers, replayQuery) = DeclaredCommandEmitter.Build(plan, sql, replay, qualified);
        else if (plan.Ddl is { } structuralDdl)
        {
            string carrier = structuralDdl.Command is SqlStatement ? "global::Korda.Orm.SqlStatement" : "global::Korda.Orm.DdlCommand";
            (edits, helpers) = StructuralReplayEmitter.Build(structuralDdl.RelationCount, structuralDdl.TableReads, query, qualified, carrier, structuralDdl.InlineParameters);
            replayQuery = "field.Replay()";
        }
        else if (plan.StructuralInputQuery is { } arrayInput)
            (edits, helpers, replayQuery) = StructuralInputEmitter.Build(arrayInput, plan, qualified, resultType);
        else if (plan.StructuralQuery is { } closedQuery)
        {
            string carrier = closedQuery.Statement is ReturningMutation<object> ? "ReturningMutation" : "Query";
            (edits, helpers) = StructuralReplayEmitter.Build(closedQuery.RelationCount, closedQuery.TableReads, query, qualified, $"global::Korda.Orm.{carrier}<{resultType}>");
            replayQuery = "field.Replay()";
        }
        else if (plan.SchemaReturning is { } rowMutation)
            (edits, helpers, replayQuery) = SchemaCommandEmitter.Build(rowMutation.Command, plan, replay, qualified);
        else if (plan.SchemaProjection is { } projection)
            (edits, helpers, replayQuery) = SchemaProjectionEmitter.Build(projection, replay, qualified, plan.ResultShape!);
        else
        {
            var scalar = choice is null ? ScalarExpressionEmitter.Build(expression!, plan, plan.Variants[0], replay, qualified) :
                ScalarExpressionEmitter.BuildConditional(choice, plan, replay, qualified);
            (edits, helpers, replayQuery) = (scalar.Edits, scalar.Helpers, scalar.Replay);
        }
        LocalQueryReplacement? localReplacement = null;
        InvocationExpressionSyntax replacement;
        if (local is null)
            replacement = QueryExpressionRewriter.Replace(original, qualified, query, edits, operand.Rewrite, staticCall, wholeQuery);
        else
            (replacement, localReplacement) = QueryExpressionRewriter.ReplaceLocal(original, qualified, local, edits,
                operand.Rewrite, staticCall, wholeQuery);
        if (!branchAssignments.IsEmpty) localReplacement = localReplacement! with { OtherDefinitions = branchAssignments };
        if (local is { DiscardedDefinitions.IsEmpty: false } rebound)
        {
            var discarded = ImmutableArray.CreateBuilder<(InvocationExpressionSyntax, ExpressionSyntax)>();
            for (int i = 0; i < rebound.DiscardedDefinitions.Length; i++)
            {
                var definition = rebound.DiscardedDefinitions[i];
                var capture = plan.Captures[i];
                if (definition.Arguments is not [{ Value: IInvocationOperation value }] || value.Syntax.Span != capture.Operation.SourceSpan ||
                    value.Arguments.Single(a => a.Parameter?.Ordinal == capture.ParameterOrdinal) is not { } raw ||
                    !ReferenceEquals(raw.Value, capture.Expression) || ScalarValueType.Find(capture.ValueType) is not { } type)
                    throw RewriteVerifier.Invalid("The discarded definition lost its original value capture.");
                string construction = $"{qualified}.Discard({Orm}ParameterCapture.Capture({Orm}SqlTypes.{type.DescriptorMember(capture.Descriptor)}, {RuntimeValuePlanner.SourceExpression(raw)}))";
                var originalDefinition = (InvocationExpressionSyntax)definition.Syntax;
                discarded.Add((originalDefinition, QueryExpressionRewriter.ReplaceWhole(originalDefinition, construction)));
            }
            localReplacement = localReplacement! with { OtherDefinitions = discarded.ToImmutable() };
            helpers += $"\n    internal static Args Discard<T>({Orm}CapturedParameter<T> value) => default;\n";
        }
        string? columnType = terminal?.IsTypedRow == true || resultType == Orm + nameof(DynamicRecord) || plan.ResultShape is { Columns.Length: > 1 } || plan.DtoProjection is not null || plan.StructuralInputQuery?.DtoResultType is not null
            ? null : terminal?.IsArrayRow == true ? terminal.RowType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)
            : resultType is "string?" or "byte[]?" ? resultType[..^1] : resultType;
        var source = EmitClass(className, plan, boundary, operand, helpers, replayQuery, resultType, call.TargetMethod.ReturnType.ToDisplayString(rowFormat), call.TargetMethod.Name, terminal?.IsAsync ?? call.TargetMethod.Name == "ExecuteAsync", columnType, DispatchInstrumentation.For(compilation));
        output = new(original, replacement, className + ".g.cs", source) { Local = localReplacement, Declarations = declarations };
        missReason = null;
        return true;
    }

    private static string EmitClass(string name, CompiledSitePlan plan,
        BindingBoundaryPlan boundary, SessionConstruction.Operand operand, string helpers, string replayQuery, string resultType, string returnType, string terminal, bool isAsync, string? columnType, DispatchInstrumentation metrics)
    {
        var fields = new StringBuilder();
        var dispatch = new StringBuilder();
        string tokenParameter = isAsync ? ", global::System.Threading.CancellationToken cancellationToken = default" : "";
        string tokenArgument = isAsync ? ", cancellationToken" : "";
        bool guarded = operand.Rewrite is null;
        string sessionType = guarded ? Exec + "OrmSession" : $"({Exec}OrmSession Session, {Orm}SqlProfile Profile)";
        string actual = guarded ? "session" : "session.Session";
        int index = 0;
        foreach (var variant in plan.Variants)
        {
            foreach (var candidate in plan.ProfileCandidates.OrderBy(c => c.Name, StringComparer.Ordinal))
            {
                if (!variant.Templates.TryGetValue(candidate.Name, out var template) || template.Profile != candidate.Profile ||
                    !boundary.Layouts.TryGetValue(new(variant.VariantIndex, candidate.Name), out var layout))
                    throw new ProtocolException("ORMPC022", "The generated dispatch has no matching template and layout for its profile.");
                string checkedFactory = ParameterFactoryEmitter.IdentityGuard(index, template, layout);
                string profile = "Profile" + index;
                fields.AppendLine($"    private static readonly {Orm}SqlProfile {profile} = {StaticTemplateEmitter.Profile(template.Profile, guarded)};");
                if (plan.IsNonQuery)
                {
                    fields.AppendLine($"    private static readonly {Orm}RenderedMutationTemplate Template{index} = {StaticTemplateEmitter.Command(template, profile)};");
                    string commandFactory = plan.ClosedMutationCommand?.Mutation.Node is KeyedMergeNode { Source: QuerySource }
                        ? Exec + "CompiledCommand<Args>.ForKeyedQuery" : "new";
                    fields.AppendLine($"    private static readonly {Exec}CompiledCommand<Args> Plan{index} = {checkedFactory}{commandFactory}(Template{index}, Validate{index}, static s => new Factory{index}(s));");
                }
                else
                {
                    var dto = plan.DtoProjection ?? plan.StructuralInputQuery?.NestedMapping;
                    string initializer = dto is not null && dto.OutputFields.Any(field => field.Member.Nested is not null)
                        ? StaticTemplateEmitter.Nested(template, profile, resultType, dto) : StaticTemplateEmitter.Flat(template, profile, resultType, columnType,
                            plan.ScalarExpression?.Declaration is { UsesPortableCarrier: true } declared ? declared : null, plan.StructuralInputQuery?.ProjectedDeclaration);
                    fields.AppendLine($"    private static readonly {Orm}RenderedTemplate<{resultType}> Template{index} = {initializer};");
                    string create = template.RenderRelationCount == 0 ? "new" : Exec + $"CompiledQuery<Args,{resultType}>.ForRenderedRelations";
                    string relations = template.RenderRelationCount == 0 ? "" : ", " + template.RenderRelationCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    fields.AppendLine($"    private static readonly {Exec}CompiledQuery<Args,{resultType}> Plan{index} = {checkedFactory}{create}(Template{index}, Validate{index}, static s => new Factory{index}(s){relations});");
                }
                fields.AppendLine(ParameterFactoryEmitter.Write(index, template, layout, plan.Captures, sharedBranchToken: plan.FiniteQuery is not null));
                string matches = guarded ? $"{Exec}OrmSession.MatchesCompiledProfile(session, {profile})" : $"session.Profile == {profile}";
                if (plan.FiniteQuery is { } branch)
                    matches = $"field.Path == {variant.VariantIndex} && field.Definition == {branch.SelectedDefinition[variant.VariantIndex]} && " + matches;
                if (plan.Conditional != null) matches = (variant.VariantIndex == 0 ? "field.First" : "!field.First") + " && " + matches;
                dispatch.AppendLine($"        if ({matches}) {{ {metrics.Hit} return Plan{index}.{terminal}({actual}, field{tokenArgument}); }}");
                index++;
            }
        }
        string fallback = plan.Ddl?.Command switch
        {
            SqlStatement => "SqlStatementExecutionExtensions",
            DdlCommand => "DdlExecutionExtensions",
            _ => plan.IsNonQuery ? "MutationExecutionExtensions" : "QueryExecutionExtensions"
        };
        return $$"""
            #nullable enable
            namespace Korda.Orm.Generated;
            internal static class {{name}}
            {
            {{helpers}}
            {{fields}}
                {{operand.Helper}}
                internal static {{returnType}} Run(Args field, {{sessionType}} session{{tokenParameter}})
                {
            {{dispatch}}
                    {{metrics.Miss}}
                    return {{Exec}}{{fallback}}.{{terminal}}({{replayQuery}}, {{actual}}{{tokenArgument}});
                }
            }
            """;
    }
}
