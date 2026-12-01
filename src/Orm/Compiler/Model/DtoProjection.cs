using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal sealed record DtoProjection(IInvocationOperation Select, IInvocationOperation Field, string Alias,
    ScalarValueType ColumnType, string ResultTypeName, bool ReferenceResult, MethodBinding AliasBinding, MethodBinding ProjectBinding);
