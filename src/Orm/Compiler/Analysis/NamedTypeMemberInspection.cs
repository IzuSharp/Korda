using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;
using Korda.Orm.Compiler.Lowering;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Analysis;

internal static partial class NameInspectionLiteral
{
    private static object NamedTypeMember(IInvocationOperation call, MethodBinding binding,
        KnownMethodMatcher matcher, ImmutableArray<MethodBinding>.Builder bindings)
    {
        var receiver = call.Arguments.Single().Value;
        var retained = receiver as ILocalReferenceOperation;
        var source = retained is null ? receiver : UnchangedLocalInitializer(retained) ?? throw new UnprovenOperand();
        if (call.SemanticModel is not { } model || PostgresDeclarationFactory.Resolve(source, matcher, model.Compilation,
            out var methods) is not { } declaration) throw new UnprovenOperand();
        // An unchanged declaration already evaluated its snapshot factory in the application. If the declaration is removed
        // together with the query, require an ordinary, side-effect-free identity delegate at this position.
        if (retained is null && source is IInvocationOperation direct && direct.Arguments.SingleOrDefault(a => a.Parameter!.Name == "snapshot") is { } argument &&
            !StructuralSqlOperand.IsIdentitySnapshot(argument.Value)) throw new UnprovenOperand();
        bindings.AddRange(methods);
        bindings.Add(binding);
        if (call.TargetMethod.Name == nameof(LogicalDataTypes.AsEnumDataType))
            return declaration.EnumName is null ? throw SqlSemanticBuilder.TypeMismatch("DataType.Enum") : declaration.ValueType.Descriptor;
        if (call.TargetMethod.Name != nameof(LogicalDataTypes.GetDomain)) throw new UnprovenOperand();
        if (declaration.DomainName is not { } name) return MissingMetadataMember.Value;
        if (source is IInvocationOperation { TargetMethod.Name: nameof(LogicalDataTypes.AsDomainDataType) } domain &&
            domain.Arguments.Single(a => a.Parameter!.Ordinal == 0).Value is IInvocationOperation declared &&
            declared.Arguments.Single(a => a.Parameter!.Ordinal == 1).Value is { } baseType)
        {
            var descriptor = ClosedDescriptor(baseType, matcher, bindings);
            return new SqlDomain(name, descriptor, []);
        }
        return Sql.Domain(name);
    }
}
