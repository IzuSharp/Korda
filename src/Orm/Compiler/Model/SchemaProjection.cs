using Korda.Orm.Generation.Model;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal sealed record SchemaProjection(IInvocationOperation From, MethodBinding FromBinding, IInvocationOperation Select,
    MethodBinding SelectBinding, IPropertyReferenceOperation Field, IPropertyReferenceOperation Table,
    SchemaTablePlan Relation, SchemaColumnPlan Column);
