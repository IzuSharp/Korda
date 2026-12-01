using System.Collections.Immutable;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal sealed record DtoColumn(IInvocationOperation Field, string Alias, ScalarValueType Type, MethodBinding AliasBinding);

internal sealed record DtoProjection(IInvocationOperation Select, IInvocationOperation Project, ImmutableArray<DtoColumn> Columns,
    string ResultTypeName, bool ReferenceResult, MethodBinding ProjectBinding);
