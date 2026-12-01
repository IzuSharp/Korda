using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal sealed record WindowHandle(ILocalSymbol Local, ITypeSymbol Carrier, ScalarValueType Type, SqlTypeDescriptor Descriptor, IField Field);
internal sealed record WindowRawInput(IInvocationOperation Call, MethodBinding Method, IArgumentOperation Argument, ScalarValueType Carrier, SqlTypeDescriptor Descriptor);
internal sealed record BoundMembership(Query<object> Body, ITypeSymbol Carrier, SqlTypeDescriptor Descriptor,
    int Count, IOperation ShapeSource);
internal sealed record BoundWindow(Query<object> Body, ImmutableArray<WindowHandle> Parameters, ImmutableArray<int> Inputs, WindowRawInput? Raw = null);

internal sealed record ExplicitScalarBinding(IInvocationOperation Render, IInvocationOperation Bind, IInvocationOperation Query,
    ImmutableArray<ILocalReferenceOperation> Handles, IOperation Profile, IOperation Values,
    MethodBinding BindMethod, ScalarValueType ValueType, ImmutableArray<string> Recipes)
{
    internal (ControlStatementKind Kind, SqlName Name)? Setting { get; init; }
    internal BoundMembership? Membership { get; init; }
    internal BoundWindow? Window { get; init; }
    internal MethodBinding? Page { get; init; }
    internal bool Combined => ReferenceEquals(Render, Bind);
    internal int ProjectionReads => Handles.Length - (Page is null ? 0 : 1);
    internal PostgresDeclarationRecipe? Declaration { get; init; }
    internal IOperation? Receiver { get; init; }
}
