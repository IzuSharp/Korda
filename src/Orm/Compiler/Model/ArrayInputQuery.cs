using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal enum ArrayInputType { ArrayType, ElementType, Int32, Text }

internal sealed record ArrayInputSlot(int Ordinal, IArgumentOperation Argument, SqlTypeDescriptor Descriptor, ArrayInputType TypeSource);

internal sealed record ArrayInputQuery(IInvocationOperation Root, IInvocationOperation Call, MethodBinding Method,
    ImmutableArray<IArgumentOperation> Arguments, ImmutableArray<ArrayInputSlot> Slots, Query<object> Query, ImmutableArray<string> Recipes)
{
    internal IArgumentOperation Declaration => Arguments.Single(argument => argument.Parameter!.Ordinal == 0);
}
