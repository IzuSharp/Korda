using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class ExplicitBindingProof
{
    private static ExplicitScalarBinding? RecognizeClosedCommand(IInvocationOperation terminal, SemanticModel model,
        KnownMethodMatcher matcher, CancellationToken token)
    {
        if (!Receiver(terminal, out var bind) || !TerminalOrder(terminal) || !Positional(bind) ||
            matcher.Match(bind.TargetMethod).Binding is not { } bindMethod) return null;
        bool combined = bindMethod.OperationId == "execution.render-and-bind";
        var render = combined ? bind : bind.Instance as IInvocationOperation;
        if (render is null || !Positional(render) || matcher.Match(render.TargetMethod).Binding is not { } renderMethod ||
            render.Arguments is not [{ Value: IInvocationOperation command }, { Value: IInvocationOperation profile }, var third] ||
            !ProviderProfileFactory.IsTrusted(profile) ||
            !combined && (bindMethod.ReplayRecipeId != "Korda.Orm.RenderedMutationTemplate.Bind" ||
                renderMethod.OperationId != "execution.render" || third.ArgumentKind != ArgumentKind.DefaultValue))
            return null;

        if (command.Descendants().Any(op => op switch
        {
            ILocalReferenceOperation { Local.IsConst: false } or IFieldReferenceOperation { Field.IsConst: false } or
                IParameterReferenceOperation or IInstanceReferenceOperation or IAnonymousFunctionOperation or
                IDynamicInvocationOperation or IConversionOperation { OperatorMethod: not null } => true,
            IInvocationOperation call => !ProviderProfileFactory.IsTrusted(call) && matcher.Match(call.TargetMethod).Binding is null,
            IPropertyReferenceOperation property => property.Property.GetMethod is not { } getter || matcher.Match(getter).Binding is null,
            _ => false
        })) return null;
        IStatementPart body;
        int relations = 0;
        var receiverOperations = ImmutableDictionary<TextSpan, string>.Empty;
        var recipes = ImmutableArray.CreateBuilder<string>();
        switch (render.TargetMethod.Parameters[0].Type.ToDisplayString())
        {
            case "Korda.Orm.DdlCommand":
            case "Korda.Orm.SqlStatement":
                if (StaticDdlCompiler.Prove(command, matcher, out _) is not
                    { TableReads.IsEmpty: true, InlineParameters.IsEmpty: true } result ||
                    result.Command is not (DdlCommand or SqlStatement { Node: ControlStatementNode }))
                    return null;
                body = result.Command;
                relations = result.RelationCount;
                receiverOperations = result.ReceiverOperations;
                recipes.AddRange(result.Recipes);
                break;
            case "Korda.Orm.DeclaredSqlCommand":
                if (matcher.Match(command.TargetMethod).Binding is not { OperationId: "declared.command",
                        ReplayRecipeId: "Korda.Orm.Sql.Command" } declared ||
                    command.Arguments is not [var source, { Value.ConstantValue: { HasValue: true, Value: string text } },
                        { ArgumentKind: ArgumentKind.ParamArray, Value: IArrayCreationOperation { IsImplicit: true, Initializer.ElementValues.IsEmpty: true } }] ||
                    !ProviderProfileFactory.IsTrusted(source.Value) || SessionProfileFacts.ExactFactoryProfile(source.Value, model, token) is not { } declaredProfile) return null;
                try { body = Sql.Command(declaredProfile, text); }
                catch (KordaOrmException) { return null; }
                recipes.Add(declared.ReplayRecipeId);
                break;
            default:
                return null;
        }
        if (!ReferenceEquals(body.StatementCaptures, ParameterValues.Empty) || QueryExpressions.CapturedSlots(body.StatementNode).Any())
            return null;
        recipes.Add(renderMethod.ReplayRecipeId!);
        if (!combined) recipes.Add(bindMethod.ReplayRecipeId!);
        return new(render, bind, command, [], profile, combined ? third.Value : bind.Arguments[0].Value,
            bindMethod, ScalarValueType.Of(SqlTypes.Int32.Descriptor), recipes.ToImmutable()) { ClosedCommand = new(body, relations), ReceiverOperations = receiverOperations };
    }
}
