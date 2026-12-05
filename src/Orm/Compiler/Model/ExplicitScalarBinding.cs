using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Korda.Orm.Compiler.Model;

internal sealed record RetainedTemplate(ILocalReferenceOperation Read, TypeSyntax DeclaredType, bool FirstUse);
internal sealed record WindowHandle(ILocalSymbol Local, ITypeSymbol Carrier, string SourceType, SqlTypeDescriptor Descriptor, IField Field);
internal sealed record WindowRawInput(IInvocationOperation Call, MethodBinding Method, IArgumentOperation Argument, ScalarValueType Carrier, SqlTypeDescriptor Descriptor);
internal sealed record BoundListHandle(ILocalReferenceOperation Reference, ITypeSymbol Carrier, ListParameterShape Shape);
internal sealed record BoundMembership(Query<object> Body, ImmutableArray<BoundListHandle> Lists,
    ImmutableArray<ILocalReferenceOperation> SourceReads, IOperation ShapeSource);
internal abstract record BoundHandles(ImmutableArray<WindowHandle> Parameters, ImmutableArray<int> Inputs, WindowRawInput? Raw)
{
    internal ImmutableArray<WindowRawInput> ValueCalls { get; init; } = [];
    internal ImmutableArray<WindowRawInput> Captures => Raw is null ? ValueCalls : [Raw];
    internal ImmutableArray<ILocalReferenceOperation> Declarations { get; init; } = [];
}
internal sealed record BoundWindow(IStatementPart Body, ImmutableArray<WindowHandle> Parameters, ImmutableArray<int> Inputs, WindowRawInput? Raw = null)
    : BoundHandles(Parameters, Inputs, Raw);
internal sealed record BoundMutationHandles(Mutation Body, ImmutableArray<WindowHandle> Parameters, ImmutableArray<int> Inputs) : BoundHandles(Parameters, Inputs, null);

internal sealed record ClosedBoundCommand(IStatementPart Body, int RelationCount);

internal sealed record ExplicitScalarBinding(IInvocationOperation Render, IInvocationOperation Bind, IInvocationOperation Query,
    ImmutableArray<ILocalReferenceOperation> Handles, IOperation Profile, IOperation Values,
    MethodBinding BindMethod, ScalarValueType? ValueType, ImmutableArray<string> Recipes)
{
    internal (ControlStatementKind Kind, SqlName Name)? Setting { get; init; }
    internal ClosedBoundCommand? ClosedCommand { get; init; }
    internal ImmutableDictionary<TextSpan, string> ReceiverOperations { get; init; } = ImmutableDictionary<TextSpan, string>.Empty;
    internal BoundMembership? Membership { get; init; }
    internal BoundWindow? Window { get; init; }
    internal DtoProjection? NestedMapping { get; init; }
    internal BoundMutationHandles? Mutation { get; init; }
    internal BoundHandles? ParameterGroup => (BoundHandles?)Mutation ?? Window;
    internal bool IsCommand => Setting.HasValue || Mutation is not null || ClosedCommand is not null;
    internal MethodBinding? Page { get; init; }
    internal bool Combined => ReferenceEquals(Render, Bind);
    internal int ProjectionReads => Handles.Length - (Page is null ? 0 : 1);
    internal RetainedTemplate? Retained { get; init; }
    internal PostgresDeclarationRecipe? Declaration { get; init; }
    internal IOperation? Receiver { get; init; }
}
