using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Model;

internal enum ReceiverRole
{
    None, Query, Mutation, DdlCommand, DdlBuilder, Statement, Field, Row, Table, Projection,
    Window, Aggregate, SqlLambda, Descriptor
}

internal enum ArgumentRole
{
    SqlChild, RuntimeValue, StructuralConstant, SchemaReference, SqlTypeReference,
    ResultShapeReference, SqlLambda, SqlChildList, RuntimeValueList, ExecutionReceiver, ExecutionOption
}

internal readonly record struct StaticValueDomainId(string Value);
internal sealed record CardinalityRule(int Minimum, int? Maximum);
internal sealed record ArgumentBinding(int ParameterOrdinal, ArgumentRole Role,
    CardinalityRule Cardinality, StaticValueDomainId? StaticDomain);

internal sealed record MethodBinding(
    string? OperationId, string DocumentationId, AssemblyIdentity DeclaringAssembly, int GenericArity,
    ReceiverRole ReceiverRole, ImmutableArray<ArgumentBinding> ParameterRoles, string SemanticRecipeId,
    string ResultRuleId, string EvaluationRecipeId, string? ReplayRecipeId, string? AvailabilityId)
{
    internal ImmutableArray<string> SourceAliases { get; init; } = [];
    internal ImmutableArray<ReceiverOperation> ReceiverOperations { get; init; } = [];
    public ImmutableArray<ArgumentBinding> ParameterRoles { get; } = [.. ParameterRoles];
}

internal sealed record ReceiverOperation(string ReceiverKind, string OperationId, string AvailabilityId);

internal sealed record QuerySite(string SiteId, string SourceLogicalPath, string SourceChecksum,
    TextSpan SourceSpan, string TerminalSymbolId, ITypeSymbol ResultSymbol, SqlPrecompilePolicy Policy,
    IOperation Root)
{
    internal const int DefaultMaxSqlBytes = 4 * 1024 * 1024;
    internal int MaxSqlBytes { get; init; } = DefaultMaxSqlBytes;
    internal LocalQueryRegion? QueryLocal { get; init; }
}

internal sealed record BoundOperation(string BindingId, IOperation? Receiver,
    ImmutableArray<IOperation> Arguments, ImmutableArray<int> ParameterOrdinals,
    ImmutableArray<Conversion> Conversions, ITypeSymbol ResultType, TextSpan SourceSpan)
{
    public ImmutableArray<IOperation> Arguments { get; } = [.. Arguments];
    public ImmutableArray<int> ParameterOrdinals { get; } = [.. ParameterOrdinals];
    public ImmutableArray<Conversion> Conversions { get; } = [.. Conversions];
}
