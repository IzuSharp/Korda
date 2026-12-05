using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Analysis;

internal sealed record FixedCteProjection(IInvocationOperation With, LocalDeclarationStatementSyntax Definition,
    LocalDeclarationStatementSyntax Reference, Query<int> Query, int RelationCount,
    ImmutableArray<string> Recipes, TextSpan Region)
{
    internal static FixedCteProjection? Read(SemanticModel model, IInvocationOperation terminal, IInvocationOperation with, MethodBinding append,
        KnownMethodMatcher matcher, CancellationToken token, out string? diagnostic)
    {
        diagnostic = "ORMPC003";
        if (terminal.Syntax.FirstAncestorOrSelf<StatementSyntax>() is not { Parent: BlockSyntax { Parent: MethodDeclarationSyntax } block } consume ||
            block.Statements.IndexOf(consume) < 2 ||
            block.Statements[block.Statements.IndexOf(consume) - 2] is not LocalDeclarationStatementSyntax definition ||
            block.Statements[block.Statements.IndexOf(consume) - 1] is not LocalDeclarationStatementSyntax reference ||
            !Direct(definition, out var defVar, out var defCall) || !Direct(reference, out var refVar, out var refInit) || refInit is not IInvocationOperation refCall ||
            consume.ContainsDirectives || consume.DescendantNodes().Any(n => n is AnonymousFunctionExpressionSyntax) ||
            block.DescendantNodes().Any(n => n is GotoStatementSyntax or LabeledStatementSyntax))
            return null;
        using var relations = new RelationId.AllocationScope();
        var records = ImmutableArray.CreateBuilder<string>();
        if (NameInspectionLiteral.FreezeCte(defCall, matcher, out var entries, out var invalid) is not { } cte)
        {
            diagnostic = invalid ?? "ORMPC003"; return null;
        }
        records.AddRange(entries.Select(b => b.ReplayRecipeId!));
        if (!Bound(refCall, "cte.reference-alias") || !Local(Arg(refCall, 0), defVar) || Arg(refCall, 1).ConstantValue is not { HasValue: true, Value: string alias } ||
            Arg(with, 1) is not IArrayCreationOperation { Initializer.ElementValues: [var withLocal] } || !Local(withLocal, defVar) ||
            Arg(with, 0) is not IInvocationOperation from || !Bound(from, "select.from") || !Local(Arg(from, 1), refVar) ||
            Arg(from, 0) is not IInvocationOperation select || !Bound(select, "select.projection") || select.Arguments.Length != 1 ||
            Arg(select, 0) is not IInvocationOperation { Instance: ILocalReferenceOperation owner } column ||
            !SymbolEqualityComparer.Default.Equals(owner.Local, refVar) || column.TargetMethod.Name != "Column" ||
            column.TargetMethod.TypeArguments is not [{ SpecialType: SpecialType.System_Int32 }] ||
            !SymbolEqualityComparer.Default.Equals(column.TargetMethod.ContainingType.OriginalDefinition, model.Compilation.GetTypeByMetadataName("Korda.Orm.CteReference`1")) ||
            Arg(column, 0).ConstantValue is not { HasValue: true, Value: string name } || !ScalarExpressionPlanner.KnownDescriptor(model, Arg(column, 1), "Int32"))
            return null;
        if (Uses(defVar) != 2 || Uses(refVar) != 2) return null;
        try
        {
            var rows = cte.As(alias);
            var query = Sql.Select(rows.Column(name, SqlTypes.Int32)).From(rows).With(cte);
            records.Add("Korda.Orm.CteReference.Column");
            records.Add(append.ReplayRecipeId!);
            diagnostic = null;
            return new(with, definition, reference, query, relations.Used, records.ToImmutable(),
                TextSpan.FromBounds(definition.SpanStart, terminal.Syntax.Span.End));
        }
        catch (Exception e) when (e is ArgumentException or KordaOrmException) { diagnostic = "ORMPC008"; return null; }

        bool Bound(IInvocationOperation call, string id)
        {
            if (matcher.Match(call.TargetMethod).Binding is not { ReplayRecipeId: { } replay } method || method.OperationId != id) return false;
            records.Add(replay); return true;
        }
        static IOperation Arg(IInvocationOperation call, int ordinal) => call.Arguments.Single(a => a.Parameter!.Ordinal == ordinal).Value;
        static bool Local(IOperation op, ILocalSymbol symbol)
        {
            if (op is IConversionOperation { IsImplicit: true, Conversion.IsReference: true } reference) op = reference.Operand;
            return op is ILocalReferenceOperation r && SymbolEqualityComparer.Default.Equals(symbol, r.Local);
        }
        int Uses(ILocalSymbol symbol) => block.DescendantNodes().OfType<IdentifierNameSyntax>().Count(n =>
            n.Identifier.ValueText == symbol.Name && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(n, token).Symbol, symbol));
        bool Direct(LocalDeclarationStatementSyntax statement, out ILocalSymbol variable, out IOperation source)
        {
            variable = null!; source = null!;
            if (statement.Modifiers.Count != 0 || statement.UsingKeyword.RawKind != 0 || statement.ContainsDirectives ||
                statement.Declaration.Variables is not [var name] || name.Initializer?.Value is not { } initializer ||
                model.GetDeclaredSymbol(name, token) is not ILocalSymbol local || local.RefKind != RefKind.None ||
                model.GetOperation(initializer, token) is not { } invocation) return false;
            variable = local; source = invocation; return true;
        }
    }
}
