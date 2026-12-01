using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static class ExplicitWindowProof
{
    internal static ExplicitScalarBinding? Read(IInvocationOperation terminal, IInvocationOperation render, IInvocationOperation bind,
        IInvocationOperation query, IInvocationOperation profile, MethodBinding renderMethod, MethodBinding bindMethod, ScalarValueType result,
        SemanticModel model, KnownMethodMatcher matcher, CancellationToken token)
    {
        var handles = query.Descendants().OfType<ILocalReferenceOperation>().OrderBy(r => r.Syntax.SpanStart).ToImmutableArray();
        if (handles.IsEmpty || query.DescendantsAndSelf().Any(op => op is IInstanceReferenceOperation or IParameterReferenceOperation or IAnonymousFunctionOperation))
            return null;
        var inputs = ImmutableArray.CreateBuilder<int>();
        var parameters = ImmutableArray.CreateBuilder<WindowHandle>();
        var known = new Dictionary<ILocalSymbol, WindowHandle>(SymbolEqualityComparer.Default);
        foreach (var read in handles)
        {
            if (!known.TryGetValue(read.Local, out var handle))
            {
                if (read.Local.DeclaringSyntaxReferences.SingleOrDefault()?.GetSyntax(token) is not VariableDeclaratorSyntax variable ||
                    variable.Initializer?.Value is not { } initializer || model.GetOperation(initializer, token) is not IInvocationOperation factory ||
                    matcher.Match(factory.TargetMethod).Binding?.OperationId != "atom.a02.param" ||
                    factory.Arguments is not [{ Value.ConstantValue.Value: string name }, { Value: var descriptor }] ||
                    read.Type is not INamedTypeSymbol { TypeArguments: [var carrier] } type ||
                    !SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, model.Compilation.GetTypeByMetadataName("Korda.Orm.Param`1")) ||
                    ScalarValueType.Find(carrier) is not { } scalar || read.Local.RefKind != RefKind.None ||
                    variable.Ancestors().OfType<BlockSyntax>().FirstOrDefault() is not { } block || !block.Span.Contains(terminal.Syntax.Span) ||
                    ExplicitBindingProof.HasWrite(block, read.Local, model, token)) return null;
                bool optionalText = scalar.Member == nameof(SqlTypes.Text) && ScalarExpressionPlanner.KnownDescriptor(model, descriptor, nameof(SqlTypes.NullableText));
                if (!optionalText && !ScalarExpressionPlanner.KnownDescriptor(model, descriptor, scalar.Member)) return null;
                var id = new SlotId(parameters.Count + 1L);
                IField? field = scalar.Member switch
                {
                    nameof(SqlTypes.Int32) => Field(SqlTypes.Int32), nameof(SqlTypes.NullableInt32) => Field(SqlTypes.NullableInt32),
                    nameof(SqlTypes.Int64) => Field(SqlTypes.Int64), nameof(SqlTypes.NullableInt64) => Field(SqlTypes.NullableInt64),
                    nameof(SqlTypes.Text) when optionalText => Field(SqlTypes.NullableText),
                    nameof(SqlTypes.Text) => Field(SqlTypes.Text), _ => null
                };
                if (field is null) return null;
                handle = new(read.Local, carrier, scalar, field.TypeDescriptor, field);
                parameters.Add(handle);
                known.Add(read.Local, handle);
                IField Field<T>(SqlType<T> sql) => new Field<T>(sql, SqlSemanticBuilder.Parameter(id, sql.Descriptor) with { DeclaredName = name }, ParameterValues.Empty);
            }
            inputs.Add(parameters.IndexOf(handle));
        }

        // The replacement keeps every immutable handle read. Only closed, allocation-free
        // Fluent operations may move into the ordinary profile-replay expression.
        var recipes = ImmutableArray.CreateBuilder<string>();
        using var ids = new RelationId.AllocationScope();
        var reader = new StructuralSqlOperand(matcher, recipes, known);
        try
        {
            if (reader.Read(query, query.Type!) is not Query<object> body || !reader.IncludesStructuralQuery ||
                ids.Used != 0 || reader.TableReads.Count != 0 || body.Projection.Shape.Columns.Length != 1) return null;
            recipes.Add(renderMethod.ReplayRecipeId!);
            recipes.Add(bindMethod.ReplayRecipeId!);
            return new(render, bind, query, handles, profile, bind.Arguments[1].Value, bindMethod, result, recipes.ToImmutable())
                { Window = new(body, parameters.ToImmutable(), inputs.ToImmutable()) };
        }
        catch (Exception e) when (e is StructuralSqlOperand.Unproved or ArgumentException or KordaOrmException) { return null; }
    }
}
