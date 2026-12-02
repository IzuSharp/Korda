using System.Collections;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private bool TryReadModelCollection(IOperation input, out object? result)
    {
        result = null;
        if (input is IObjectCreationOperation { Constructor.ContainingAssembly.Name: "Korda.Orm.Language" } creation &&
            creation.Type is INamedTypeSymbol model && model.ContainingNamespace.ToDisplayString() == "Korda.Orm")
        {
            if (model.Name is not ("SqlModelPair" or "SqlModelMap" or "SqlModelList")) return false;
            result = CollectionConstructor(creation, model);
            return true;
        }
        if (input is IInvocationOperation enumerator && enumerator.TargetMethod.OriginalDefinition.GetDocumentationCommentId() == "M:System.Collections.IEnumerator.MoveNext" &&
            enumerator.Instance is IInvocationOperation declared && matcher.Match(declared.TargetMethod).Binding?.ReplayRecipeId == "Korda.Orm.SqlModelList.GetEnumerator")
        {
            result = Read(declared, declared.Type!) is IEnumerator closed ? closed.MoveNext() : throw UnknownCollection(input);
            return true;
        }
        var (method, owner) = input switch
        {
            IPropertyReferenceOperation p => (p.Property.GetMethod, p.Instance),
            IInvocationOperation i => (i.TargetMethod, i.Instance),
            _ => (null, null)
        };
        if (method is null || owner is null || matcher.Match(method).Binding is not { } binding ||
            binding.ReplayRecipeId != binding.SemanticRecipeId || binding.ReplayRecipeId != "Korda.Orm." + method.ContainingType.Name + "." + method.Name ||
            binding.ResultRuleId != "model.collection" && !(method.ContainingType.Name == "SqlModelList" && binding.ResultRuleId == "comparison.closed"))
            return false;
        var instance = Read(owner, owner.Type!);
        var arguments = input is IInvocationOperation call ? call.Arguments : ((IPropertyReferenceOperation)input).Arguments;
        var values = new object?[arguments.Length];
        foreach (var argument in arguments)
        {
            var parameter = argument.Parameter!;
            values[parameter.Ordinal] = parameter.Type is INamedTypeSymbol { DelegateInvokeMethod: not null }
                ? CollectionSelector(argument.Value)
                : parameter.Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T }
                    ? CollectionElements(argument.Value) : Read(argument.Value, parameter.Type);
        }
        result = instance switch
        {
            SqlFieldOperand field when method.Name == "get_Type" => field.Type,
            SqlFieldOperand field when method.Name == "get_ConversionId" => field.ConversionId,
            SqlModelList<SqlFieldOperand> list => ListOperation(list, method.Name, values, input),
            SqlModelList<SqlModelPair<string, SqlFieldOperand>> list => ListOperation(list, method.Name, values, input),
            SqlModelList<SqlModelPair<SqlFieldOperand, SqlFieldOperand>> list => ListOperation(list, method.Name, values, input),
            SqlModelList<SqlModelPair<Condition, SqlFieldOperand>> list => ListOperation(list, method.Name, values, input),
            SqlModelPair<string, SqlFieldOperand> pair => PairOperation(pair, method.Name, values, input),
            SqlModelPair<SqlFieldOperand, SqlFieldOperand> pair => PairOperation(pair, method.Name, values, input),
            SqlModelPair<Condition, SqlFieldOperand> pair => PairOperation(pair, method.Name, values, input),
            SqlModelMap<string, SqlFieldOperand> map when method.Name == "get_Tuples" => map.Tuples,
            _ => throw UnknownCollection(input)
        };
        recipes.Add(binding.ReplayRecipeId);
        IncludesStructuralQuery = true;
        return true;
    }

    private object CollectionConstructor(IObjectCreationOperation creation, INamedTypeSymbol type)
    {
        if (creation.Initializer is not null) throw UnknownCollection(creation);
        if (type.Name == "SqlModelList" && type.TypeArguments is [var element] && creation.Arguments is [var source] &&
            element.ToDisplayString() == typeof(SqlFieldOperand).FullName && element.ContainingAssembly.Name == "Korda.Orm.Language")
            return new SqlModelList<SqlFieldOperand>(Parts<SqlFieldOperand>(CollectionElements(source.Value), source));
        if (type.Name == "SqlModelMap" && type.TypeArguments is [{ SpecialType: SpecialType.System_String }, var part] &&
            part.ToDisplayString() == typeof(SqlFieldOperand).FullName && part.ContainingAssembly.Name == "Korda.Orm.Language" &&
            creation.Arguments is [var dictionary]) return ReadModelMap(dictionary.Value);
        if (type.Name != "SqlModelPair" || creation.Arguments.Length != 2) throw UnknownCollection(creation);
        var cells = new object?[2];
        foreach (var arg in creation.Arguments) cells[arg.Parameter!.Ordinal] = Read(arg.Value, arg.Parameter.Type);
        return (type.TypeArguments[0].ToDisplayString(), type.TypeArguments[1].ToDisplayString(), cells) switch
        {
            ("string", "Korda.Orm.SqlFieldOperand", [var first, var second]) => new SqlModelPair<string, SqlFieldOperand>(Part<string>(first, creation), Part<SqlFieldOperand>(second, creation)),
            ("Korda.Orm.Condition", "Korda.Orm.SqlFieldOperand", [var first, var second]) => new SqlModelPair<Condition, SqlFieldOperand>(Part<Condition>(first, creation), Part<SqlFieldOperand>(second, creation)),
            ("Korda.Orm.SqlFieldOperand", "Korda.Orm.SqlFieldOperand", [var first, var second]) => new SqlModelPair<SqlFieldOperand, SqlFieldOperand>(Part<SqlFieldOperand>(first, creation), Part<SqlFieldOperand>(second, creation)),
            _ => throw UnknownCollection(creation)
        };
    }

    private SqlModelMap<string, SqlFieldOperand> ReadModelMap(IOperation source)
    {
        while (source is IConversionOperation { OperatorMethod: null } conversion) source = conversion.Operand;
        if (source is not IObjectCreationOperation { Arguments: [], Type: INamedTypeSymbol declared } dictionary ||
            declared.OriginalDefinition.ToDisplayString() != "System.Collections.Generic.Dictionary<TKey, TValue>" ||
            declared.ContainingAssembly.Name is not ("System.Collections" or "System.Private.CoreLib" or "mscorlib") ||
            !declared.ContainingAssembly.Identity.IsStrongName ||
            declared.TypeArguments is not [{ SpecialType: SpecialType.System_String }, var value] || value.ToDisplayString() != typeof(SqlFieldOperand).FullName)
            throw UnknownCollection(source);
        var entries = new Dictionary<string, SqlFieldOperand>();
        foreach (var item in dictionary.Initializer?.Initializers ?? [])
        {
            if (item is IInvocationOperation { TargetMethod.Name: "Add", Arguments: [var key, var part] } add &&
                SymbolEqualityComparer.Default.Equals(add.TargetMethod.ContainingType, declared))
                entries.Add(Part<string>(Read(key.Value, key.Parameter!.Type), key), Part<SqlFieldOperand>(Read(part.Value, part.Parameter!.Type), part));
            else if (item is ISimpleAssignmentOperation { Target: IPropertyReferenceOperation { Property.IsIndexer: true, Arguments: [var index] } setter } assignment &&
                SymbolEqualityComparer.Default.Equals(setter.Property.ContainingType, declared))
                entries[Part<string>(Read(index.Value, index.Parameter!.Type), index)] = Part<SqlFieldOperand>(Read(assignment.Value, value), item);
            else throw UnknownCollection(item);
        }
        return new(entries);
    }

    private object? CollectionElements(IOperation value)
    {
        while (value is IConversionOperation { OperatorMethod: null } conversion) value = conversion.Operand;
        if (value.ConstantValue is { HasValue: true, Value: null }) return null;
        if (value is IArrayCreationOperation { Type: IArrayTypeSymbol { Rank: 1 }, Initializer: { } array })
            return array.ElementValues.Select(i => Read(i, i.Type!)).ToArray();
        if (value is ICollectionExpressionOperation { ConstructMethod: null } list && list.Elements.All(e => e is not ISpreadOperation))
            return list.Elements.Select(i => Read(i, i.Type!)).ToArray();
        return Read(value, value.Type!);
    }

    private sealed record Selector(int? Index);

    private static Selector CollectionSelector(IOperation value)
    {
        if (value is not IDelegateCreationOperation { Target: IAnonymousFunctionOperation lambda } ||
            lambda.Syntax is not LambdaExpressionSyntax { Body: ExpressionSyntax } || lambda.Symbol.IsAsync ||
            lambda.Symbol.Parameters is not [var parameter] || lambda.Body.Operations is not [IReturnOperation { ReturnedValue: IPropertyReferenceOperation property }] ||
            property.Instance is not IParameterReferenceOperation receiver || !SymbolEqualityComparer.Default.Equals(receiver.Parameter, parameter))
            throw UnknownCollection(value);
        if (property.Property.ContainingType.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IReadOnlyCollection_T &&
            property.Property.Name == "Count" && property.Arguments.IsEmpty) return new(null);
        if (property.Property.ContainingType.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IReadOnlyList_T &&
            property.Property.IsIndexer && property.Arguments is [{ Value.ConstantValue.Value: int index }]) return new(index);
        throw UnknownCollection(value);
    }

    private static object? ListOperation<T>(SqlModelList<T> list, string name, object?[] args, IOperation at) where T : class
    {
        try
        {
            return (name, args) switch
            {
                ("get_Count", []) => list.Count, ("get_First", []) => list.First, ("get_Last", []) => list.Last,
                ("get_Item", [int i]) => list[i], ("GetEnumerator", []) => list.GetEnumerator(),
                ("RemoveFirst", []) => list.RemoveFirst(), ("RemoveLast", []) => list.RemoveLast(), ("Remove", [int index]) => list.Remove(index),
                ("Concat", [var elements]) => list.Concat(Parts<T>(elements, at)),
                ("Set", [int index, var part]) => list.Set(index, Part<T>(part, at)),
                ("SetAll", [int index, var elements]) => list.SetAll(index, Parts<T>(elements, at)),
                ("Collect", [Selector { Index: null }]) => list.Collect(parts => parts.Count),
                ("Collect", [Selector { Index: int index }]) => list.Collect(parts => parts[index]),
                _ => throw UnknownCollection(at)
            };
        }
        catch (IndexOutOfRangeException e) { throw new Unproved(at, "ORMPC008", e.Message); }
    }

    private static object? PairOperation<TFirst, TSecond>(SqlModelPair<TFirst, TSecond> pair, string method, object?[] args, IOperation at)
        where TFirst : class where TSecond : class => (method, args) switch
        {
            ("get_First", []) => pair.First, ("get_Second", []) => pair.Second,
            ("WithFirst", [var part]) => pair.WithFirst(Part<TFirst>(part, at)),
            ("WithSecond", [var part]) => pair.WithSecond(Part<TSecond>(part, at)), _ => throw UnknownCollection(at)
        };

    private static T Part<T>(object? value, IOperation at) where T : class => value is null ? null! : value as T ?? throw UnknownCollection(at);
    private static IEnumerable<T> Parts<T>(object? value, IOperation at) where T : class => value switch
    {
        null => null!, IEnumerable<T> exact => exact, object?[] cells => cells.Select(cell => Part<T>(cell, at)), _ => throw UnknownCollection(at)
    };
    private static Unproved UnknownCollection(IOperation source) =>
        new(source, "ORMPC004", "Model collection inspection requires closed ordered parts and a proved selector.");
}
