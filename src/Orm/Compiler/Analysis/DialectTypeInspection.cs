using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private sealed record ProfileType(SqlTypeDescriptor Descriptor, SqlProfile Profile);

    private static object InspectDialectType(IInvocationOperation call, MethodBinding binding,
        KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
    {
        var args = call.Arguments.OrderBy(a => a.Parameter!.Ordinal).Select(a => a.Value).ToArray();
        SqlProfile? profile = null;
        SqlTypeDescriptor descriptor;
        if (call.Instance is { } receiver)
        {
            if (Declaration(receiver, matcher, bindings) is not ProfileType known) throw new UnprovenOperand();
            (descriptor, profile) = known;
        }
        else
        {
            if (args.Length is < 1 or > 2) throw new UnprovenOperand();
            if (call.TargetMethod.Parameters[0].Type.Name == "Field")
                descriptor = ClosedIntegerField(args[0], matcher, bindings, allowAlias: true).TypeDescriptor;
            else
            {
                var known = TypeInspectionLiteral.Descriptor(args[0], matcher, bindings, out var diagnostic);
                if (diagnostic == "ORMPC008") throw new ArgumentException("Invalid closed SQL descriptor.");
                descriptor = known ?? Declaration(args[0], matcher, bindings) as SqlTypeDescriptor ?? throw new UnprovenOperand();
            }
            if (args.Length == 2)
            {
                if (args[1] is not IInvocationOperation direct || direct.SemanticModel is not { } model) throw new UnprovenOperand();
                profile = SessionProfileFacts.ExactFactoryProfile(direct, model, default) ?? throw new UnprovenOperand();
            }
        }

        var carrier = descriptor.ClrType;
        object result = carrier == typeof(int) ? Inspect(SqlTypes.Int32) :
            carrier == typeof(string) ? Inspect(SqlTypes.Text) :
            carrier == typeof(decimal) ? Inspect(SqlTypes.Decimal) :
            carrier == typeof(SqlTupleId) ? Inspect(SqlTypes.TupleId) : throw new UnprovenOperand();
        bindings.Add(binding);
        return result;

        object Inspect<T>(SqlType<T> witness)
        {
            var logical = SqlTypes.Define(descriptor, witness);
            var resolved = profile is null ? null : logical.GetDataType(profile);
            return call.TargetMethod.Name switch
            {
                nameof(DialectDataTypes.GetDataType) when resolved is not null => new ProfileType(descriptor, profile!),
                nameof(DialectDataTypes.GetDialect) => (object?)(resolved is null ? logical.GetDialect() : resolved.GetDialect()) ?? MissingMetadataMember.Value,
                nameof(DialectDataTypes.GetSqlDataType) => (object?)(resolved is null ? logical.GetSqlDataType() : resolved.GetSqlDataType())?.Descriptor ?? MissingMetadataMember.Value,
                nameof(DialectDataTypes.GetTypeName) => resolved is null ? logical.GetTypeName() : resolved.GetTypeName(),
                nameof(DialectDataTypes.GetDdlTypeName) => resolved is null ? logical.GetDdlTypeName() : resolved.GetDdlTypeName(),
                nameof(DialectDataTypes.GetCastTypeName) => resolved is null ? logical.GetCastTypeName() : resolved.GetCastTypeName(),
                _ => throw new UnprovenOperand()
            };
        }
    }
}
