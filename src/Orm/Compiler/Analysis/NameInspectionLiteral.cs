using System.Collections.Immutable;
using Korda.Orm.Compiler.Lowering;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

// Evaluate only built-in SQL name operations with structural operands. Application
// enumerables, getters and conversions retain their ordinary execution path.
internal static partial class NameInspectionLiteral
{
    internal static StructuralMetadataLiteral? Read(IOperation operand, KnownMethodMatcher matcher, out string? diagnostic)
    {
        diagnostic = null;
        if (operand is IConversionOperation
            {
                OperatorMethod: null, Type.SpecialType: SpecialType.System_Int32,
                Operand: IInvocationOperation quoted
            } && quoted.TargetMethod.Name is nameof(NameOperations.Quoted) or nameof(CteModel.GetMaterialized) or
                nameof(SortFieldModel.GetSortOrder) or nameof(SortFieldModel.GetNullOrdering))
            operand = quoted;
        if (operand is IConversionOperation { OperatorMethod: null, Type.SpecialType: SpecialType.System_Int32,
                Operand: IPropertyReferenceOperation { Property.GetMethod: { } getter } member } &&
            matcher.Match(getter).Binding is { } binding &&
            (binding.OperationId is "order.operand.direction" or "order.operand.nulls" ||
             binding.ResultRuleId == "metadata.routine" && member.Property.Name == nameof(RoutineParameterMetadata.Mode)))
            operand = member;
        var bindings = ImmutableArray.CreateBuilder<MethodBinding>();
        try
        {
            var declared = Declaration(operand, matcher, bindings);
            if (declared is RoutineParameterMode mode) return new((int)mode, bindings.ToImmutable());
            if (declared is SortDirection direction) return new((int)direction, bindings.ToImmutable());
            if (declared is NullOrder nulls) return new((int)nulls, bindings.ToImmutable());
            if (declared is string or int or bool) return new(declared, bindings.ToImmutable());
            if (operand is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { ResultRuleId: "metadata.identifier-inspection" } read)
                return null;
            var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
            var name = Name(args[0].Value, matcher, bindings);
            if (name is null) { diagnostic = "ORMPC004"; return null; }
            object result = call.TargetMethod.Name switch
            {
                nameof(NameOperations.First) => name.First(),
                nameof(NameOperations.Last) => name.Last(),
                nameof(NameOperations.Qualified) => name.Qualified(),
                nameof(NameOperations.QualifierQualified) => name.QualifierQualified(),
                nameof(NameOperations.PartsCount) => name.PartsCount(),
                nameof(NameOperations.Empty) => name.Empty(),
                nameof(NameOperations.Quoted) => (int)name.Quoted(),
                nameof(NameOperations.CompareTo) when Name(args[1].Value, matcher, bindings) is { } right => name.CompareTo(right),
                nameof(NameOperations.EqualsIgnoreCase) when Name(args[1].Value, matcher, bindings) is { } right => name.EqualsIgnoreCase(right),
                _ => throw new UnprovenOperand()
            };
            bindings.Add(read);
            return new(result, bindings.ToImmutable());
        }
        catch (UnprovenOperand) { diagnostic = "ORMPC004"; return null; }
        catch (Exception e) when (e is KordaOrmException or ArgumentException) { diagnostic = "ORMPC008"; return null; }
    }

    internal static SqlName? ReadIdentifier(IOperation expression, KnownMethodMatcher matcher,
        ImmutableArray<MethodBinding>.Builder bindings, out string diagnostic)
    {
        diagnostic = "ORMPC004";
        try { return Name(expression, matcher, bindings); }
        catch (UnprovenOperand) { return null; }
        catch (Exception error) when (error is KordaOrmException or ArgumentException)
        {
            diagnostic = "ORMPC008";
            return null;
        }
    }

    private static SqlName? Name(IOperation operand, KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
    {
        if (operand is IInvocationOperation alias && matcher.Match(alias.TargetMethod).Binding is
            { OperationId: "relation.table-alias-model", ReplayRecipeId: "Korda.Orm.TableAliases.GetAlias" })
        {
            var recipes = ImmutableArray.CreateBuilder<string>();
            var reader = new StructuralSqlOperand(matcher, recipes);
            try
            {
                if (reader.Read(alias, alias.Type!) is not SqlName name || reader.TableReads.Count != 0)
                    throw new UnprovenOperand();
                var proved = recipes.ToHashSet(StringComparer.Ordinal);
                foreach (var callInAlias in alias.DescendantsAndSelf().OfType<IInvocationOperation>().Reverse())
                    if (matcher.Match(callInAlias.TargetMethod).Binding is { ReplayRecipeId: { } recipe } selected && proved.Contains(recipe))
                        bindings.Add(selected);
                return name;
            }
            catch (StructuralSqlOperand.Unproved) { throw new UnprovenOperand(); }
        }
        if (operand is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { ResultRuleId: "metadata.identifier" } operation)
            return Declaration(operand, matcher, bindings) as SqlName;
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
        SqlName result;
        if (call.TargetMethod.ContainingType.Name == nameof(Sql))
        {
            if (call.TargetMethod.Parameters[0].Type.Name == nameof(SqlName))
            {
                var first = Name(args[0].Value, matcher, bindings) ?? throw new UnprovenOperand();
                var parts = Elements(args[1].Value, "Korda.Orm.SqlName").Select(x => Name(x, matcher, bindings) ?? throw new UnprovenOperand()).ToArray();
                result = Sql.Name(first, parts);
            }
            else
            {
                string[] parts = call.TargetMethod.Parameters[0].Type.SpecialType == SpecialType.System_String
                    ? [Text(args[0].Value)] : Elements(args[0].Value, "string").Select(Text).ToArray();
                result = call.TargetMethod.Name switch
                {
                    nameof(Sql.Name) => Sql.Name(parts),
                    nameof(Sql.QuotedName) => Sql.QuotedName(parts),
                    nameof(Sql.UnquotedName) => Sql.UnquotedName(parts),
                    nameof(Sql.SystemName) => Sql.SystemName(parts),
                    _ => throw new UnprovenOperand()
                };
            }
        }
        else
        {
            var left = Name(args[0].Value, matcher, bindings) ?? throw new UnprovenOperand();
            result = call.TargetMethod.Name switch
            {
                nameof(NameOperations.Append) when call.TargetMethod.Parameters[1].Type.SpecialType == SpecialType.System_String => left.Append(Text(args[1].Value)),
                nameof(NameOperations.Append) when Name(args[1].Value, matcher, bindings) is { } suffix => left.Append(suffix),
                nameof(NameOperations.UnqualifiedName) => left.UnqualifiedName(),
                nameof(NameOperations.Qualifier) => left.Qualifier() ?? throw new UnprovenOperand(),
                nameof(NameOperations.QuotedName) => left.QuotedName(),
                nameof(NameOperations.UnquotedName) => left.UnquotedName(),
                _ => throw new UnprovenOperand()
            };
        }
        bindings.Add(operation);
        return result;
    }

    private static string Text(IOperation value) => value.ConstantValue is { HasValue: true, Value: string text } ? text : throw new UnprovenOperand();

    private static ImmutableArray<IOperation> Elements(IOperation input, string elementType)
    {
        if (input is IConversionOperation { OperatorMethod: null, Operand.Type: IArrayTypeSymbol, Conversion.IsReference: true } toEnumerable &&
            toEnumerable.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T })
            input = toEnumerable.Operand;
        if (input.Type is not IArrayTypeSymbol { Rank: 1 } array ||
            array.ElementType.ToDisplayString() != elementType)
            throw new UnprovenOperand();
        return input switch
        {
            IArrayCreationOperation { Initializer: { } items } => items.ElementValues,
            IArrayCreationOperation { Initializer: null, DimensionSizes: [{ ConstantValue: { HasValue: true, Value: 0 } }] } => [],
            ICollectionExpressionOperation collection => collection.Elements,
            _ => throw new UnprovenOperand()
        };
    }

    private sealed class UnprovenOperand : Exception;
}
