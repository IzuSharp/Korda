using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Model;

internal sealed record WindowHandle(ILocalSymbol Local, ITypeSymbol Carrier, ScalarValueType Type, SqlTypeDescriptor Descriptor, IField Field);
internal sealed record BoundWindow(Query<object> Body, ImmutableArray<WindowHandle> Parameters, ImmutableArray<int> Inputs);

internal sealed record ExplicitScalarBinding(IInvocationOperation Render, IInvocationOperation Bind, IInvocationOperation Query,
    ImmutableArray<ILocalReferenceOperation> Handles, IOperation Profile, IOperation Values,
    MethodBinding BindMethod, ScalarValueType ValueType, ImmutableArray<string> Recipes)
{
    internal BoundWindow? Window { get; init; }
    internal MethodBinding? Page { get; init; }
    internal int ProjectionReads => Handles.Length - (Page is null ? 0 : 1);
    internal PostgresDeclarationRecipe? Declaration { get; init; }
    internal IOperation? Receiver { get; init; }
}
