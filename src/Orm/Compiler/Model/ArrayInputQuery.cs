using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Model;

internal enum ArrayInputType { ArrayType, ElementType, Int32, Text }

internal sealed record ArrayInputSlot(int Ordinal, IArgumentOperation Argument, SqlTypeDescriptor Descriptor, ArrayInputType TypeSource);

internal sealed record ArrayInputQuery(IInvocationOperation Root, IInvocationOperation Call, MethodBinding Method,
    ImmutableArray<IArgumentOperation> Arguments, ImmutableArray<ArrayInputSlot> Slots, Query<object> Query, ImmutableArray<string> Recipes)
{
    internal ImmutableDictionary<TextSpan, string> ReceiverOperations { get; init; } = ImmutableDictionary<TextSpan, string>.Empty;
    internal IArgumentOperation Declaration => Arguments.Single(argument => argument.Parameter!.Ordinal == 0);
}
