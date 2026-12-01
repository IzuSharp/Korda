using System.Collections.Immutable;
using Korda.Orm.Generation.Model;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Model;

internal sealed record SchemaProjection(IInvocationOperation From, MethodBinding FromBinding, IInvocationOperation Select,
    MethodBinding SelectBinding, ImmutableArray<SchemaProjectionField> Fields, IPropertyReferenceOperation Table,
    SchemaTablePlan Relation);

internal sealed record SchemaProjectionField(IPropertyReferenceOperation Getter, SchemaColumnPlan Column);
