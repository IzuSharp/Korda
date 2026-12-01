using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private static object Star(IOperation operation, KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings, MethodBinding binding)
    {
        object result;
        if (operation is IPropertyReferenceOperation { Instance: { } receiver } property && Declaration(receiver, matcher, bindings) is Asterisk star)
            result = property.Property.Name switch
            {
                nameof(Asterisk.Fields) => star.Fields,
                nameof(Asterisk.ExcludedFields) => star.ExcludedFields,
                nameof(Asterisk.HasKnownShape) => star.HasKnownShape,
                nameof(Asterisk.Qualifier) => (object?)star.Qualifier ?? MissingMetadataMember.Value,
                _ => throw new UnprovenOperand()
            };
        else if (operation is IInvocationOperation call)
        {
            var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
            IField[] Fields(IOperation v) => Elements(v, "Korda.Orm.IField").Select(f => ClosedField(f, matcher, bindings)).ToArray();
            if (call.TargetMethod.ContainingType.Name == nameof(Sql))
                result = args.Length == 0 ? Sql.Asterisk() : Sql.Asterisk(Fields(args[0]));
            else if (call.TargetMethod.ContainingType.Name == nameof(AsteriskOperations))
                result = Declaration(args[0], matcher, bindings) is Table table ? table.Asterisk(Fields(args[1])) : throw new UnprovenOperand();
            else if (call.Instance is { } original && Declaration(original, matcher, bindings) is Asterisk known)
                result = args.Length == 0 ? known.Except() : call.TargetMethod.Parameters[0].Type switch
                {
                    IArrayTypeSymbol { ElementType.SpecialType: SpecialType.System_String } => known.Except(Elements(args[0], "string").Select(Text).ToArray()),
                    IArrayTypeSymbol { ElementType.Name: nameof(SqlName) } => known.Except(Elements(args[0], "Korda.Orm.SqlName").Select(n => Name(n, matcher, bindings) ?? throw new UnprovenOperand()).ToArray()),
                    IArrayTypeSymbol => known.Except(Fields(args[0])),
                    _ => known.Except((IEnumerable<IField>)Fields(args[0]))
                };
            else throw new UnprovenOperand();
        }
        else throw new UnprovenOperand();
        bindings.Add(binding);
        return result;
    }
}
