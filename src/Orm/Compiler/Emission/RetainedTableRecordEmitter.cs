using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Rewrite;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Emission;

internal sealed partial class ScalarExpressionEmitter
{
    private Group EmitTableRecord(ScalarExpressionPlan node, RetainedRecordSource source, InvocationExpressionSyntax syntax, string function, string type)
    {
        var selection = node.Invocation.Parent;
        var rowGetter = selection switch
        {
            IPropertyReferenceOperation property => property.Property.GetMethod,
            IInvocationOperation key when source.KeyPositions.IsDefault == false => key.TargetMethod,
            _ => null
        };
        if (rowGetter is null || selection?.Parent is not IPropertyReferenceOperation { Property.GetMethod: { } valuesGetter,
                Syntax: MemberAccessExpressionSyntax values } ||
            node.TableRecordRow is not { } tableRow || tableRow.DocumentationId != rowGetter.OriginalDefinition.GetDocumentationCommentId() ||
            node.RecordRowProperty is not { OperationId: "model.n01.record.read-valuesrow" } selected ||
            selected.DocumentationId != valuesGetter.OriginalDefinition.GetDocumentationCommentId() ||
            node.Invocation.Arguments is not [var raw] || syntax.Expression is not MemberAccessExpressionSyntax access ||
            access.Expression.Span != source.Handle.Syntax.Span)
            throw RewriteVerifier.Invalid("The captured table record lost its original value-row selection.");
        edits.Add(new(syntax.Expression.Span, owner + "." + function));
        edits.Add(new(new TextSpan(syntax.ArgumentList.OpenParenToken.Span.End, 0), access.Expression + ", "));
        edits.Add(new(TextSpan.FromBounds(syntax.Span.End, values.Span.End), ""));
        var captured = new SortedDictionary<int, string>();
        var parameter = raw.Parameter!;
        var name = "@" + parameter.Name;
        string replay = EmitDynamicRows(node, parameter, name, function, captured);
        var ordinals = captured.Keys.ToImmutableArray();
        AppendGroup(type, function, ordinals,
            [source.Handle.Type!.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + " tableRow", Orm + "DynamicRecord " + name],
            captured.Values);
        recipes.Add(node.Binding.ReplayRecipeId!);
        recipes.Add(tableRow.ReplayRecipeId!);
        recipes.Add(selected.ReplayRecipeId!);
        return new(type, ordinals, replay);
    }
}
