using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private static ImmutableArray<TableKeyDefinition> ReadDeclaredKeys(IOperation input, Microsoft.CodeAnalysis.Compilation compilation)
    {
        static ImmutableArray<IOperation> Entries(IOperation source)
        {
            if (source is IConversionOperation { OperatorMethod: null, Operand: ICollectionExpressionOperation literal }) source = literal;
            if (source is ICollectionExpressionOperation collection && collection.Elements.All(item => item is not ISpreadOperation))
                return collection.Elements;
            throw new UnprovenOperand();
        }
        var keyType = compilation.GetTypeByMetadataName(typeof(TableKeyDefinition).FullName!) ?? throw new UnprovenOperand();
        if (keyType.ContainingAssembly.Identity.GetDisplayName() != typeof(TableKeyDefinition).Assembly.FullName)
            throw new UnprovenOperand();
        var keys = ImmutableArray.CreateBuilder<TableKeyDefinition>();
        foreach (var entry in Entries(input))
        {
            // Target-typed new has an implicit conversion to its constructor's own type.
            var value = entry is IConversionOperation { IsImplicit: true, OperatorMethod: null, Operand: IObjectCreationOperation creation } wrap &&
                SymbolEqualityComparer.Default.Equals(wrap.Type, creation.Type) ? creation : entry;
            if (value is not IObjectCreationOperation { Constructor: { } ctor, Initializer: null } key ||
                !SymbolEqualityComparer.Default.Equals(ctor.ContainingType, keyType)) throw new UnprovenOperand();
            var parameters = key.Arguments.OrderBy(a => a.Parameter!.Ordinal).ToArray();
            if (parameters.Length != 4 || parameters[1].Value.ConstantValue is not { HasValue: true, Value: bool primary } ||
                parameters[2].Value.ConstantValue is not { HasValue: true, Value: bool nonNull } || parameters[3].Value.ConstantValue is not { HasValue: true, Value: bool partial })
                throw new UnprovenOperand();
            var columns = Entries(parameters[0].Value).Select(column => column.ConstantValue is { HasValue: true, Value: string name } ?
                name : throw new UnprovenOperand()).ToImmutableArray();
            keys.Add(new(columns, primary, nonNull, partial));
        }
        return keys.ToImmutable();
    }
}
