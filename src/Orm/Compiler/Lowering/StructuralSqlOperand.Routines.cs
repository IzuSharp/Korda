using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;

namespace Korda.Orm.Compiler.Lowering;

internal sealed partial class StructuralSqlOperand
{
    private Dictionary<TextSpan, (IInvocationOperation Call, IField Field, bool Comparison, bool Assignment)>? routineValues;
    private HashSet<TextSpan>? readRoutineValues;
    internal RelationId.AllocationScope? RoutineRelationScope { get; init; }
    internal int RelationsBeforeRoutineValue { get; private set; }
    internal void AddRoutineValue(IInvocationOperation value, IField field, bool comparison, bool assignment) =>
        (routineValues ??= []).Add(value.Syntax.Span, (value, field, comparison, assignment));
    internal bool ReadAllRoutineValues => readRoutineValues?.Count == routineValues?.Count;

    private abstract class DeclaredRoutine
    {
        internal abstract IField Call(string name, object? alias, IReadOnlyList<IField> arguments, bool enumerable, IOperation at);
    }

    private sealed class DeclaredRoutine<T>(SqlFunctionSignature<T> signature) : DeclaredRoutine
    {
        internal override IField Call(string name, object? alias, IReadOnlyList<IField> arguments, bool enumerable, IOperation at)
        {
            if (enumerable && name == nameof(Sql.Function))
                return alias switch
                {
                    SqlName identifier => Sql.Function(identifier, signature, arguments),
                    string identifier => Sql.Function(identifier, signature, arguments),
                    _ => throw UnknownRoutine(at)
                };
            var fields = arguments.ToArray();
            return (name, alias) switch
            {
                (nameof(Sql.Function), null) => Sql.Function(signature, fields),
                (nameof(Sql.Function), SqlName identifier) => Sql.Function(identifier, signature, fields),
                (nameof(Sql.Function), string identifier) => Sql.Function(identifier, signature, fields),
                (nameof(Sql.Aggregate), null) => Sql.Aggregate(signature, fields),
                (nameof(Sql.Aggregate), SqlName identifier) => Sql.Aggregate(identifier, signature, fields),
                (nameof(Sql.Aggregate), string identifier) => Sql.Aggregate(identifier, signature, fields),
                (nameof(Sql.AggregateDistinct), null) => Sql.AggregateDistinct(signature, fields),
                (nameof(Sql.AggregateDistinct), SqlName identifier) => Sql.AggregateDistinct(identifier, signature, fields),
                (nameof(Sql.AggregateDistinct), string identifier) => Sql.AggregateDistinct(identifier, signature, fields),
                _ => throw UnknownRoutine(at)
            };
        }
    }

    private sealed record CreateRoutine(SqlName Name, string Capability, RoutineVolatility Volatility, SqlTypeDescriptor[] Parameters)
        : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => new DeclaredRoutine<T>(new(Name, type, Capability, Volatility, Parameters));
    }

    private sealed class RoutineArguments : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field) => field.GetFunctionArguments();
    }

    private bool TryReadRoutine(IOperation input, out object? result)
    {
        result = null;
        if (input is IObjectCreationOperation { Constructor: { } constructor } creation &&
            constructor.ContainingAssembly.Name == "Korda.Orm.Language" && constructor.OriginalDefinition.GetDocumentationCommentId() ==
                "M:Korda.Orm.SqlFunctionSignature`1.#ctor(Korda.Orm.SqlName,Korda.Orm.SqlType{`0},System.String,Korda.Orm.RoutineVolatility,Korda.Orm.SqlTypeDescriptor[])")
        {
            var supplied = new object?[constructor.Parameters.Length];
            foreach (var arg in creation.Arguments) supplied[arg.Parameter!.Ordinal] = Read(arg.Value, arg.Parameter.Type);
            if (supplied is not [SqlName name, SqlTypeDescriptor descriptor, string capability, RoutineVolatility volatility, SqlTypeDescriptor[] parameters])
                throw UnknownRoutine(input);
            result = StructuralDocumentConstructor.WithType(descriptor, new CreateRoutine(name, capability, volatility, parameters), input);
            return true;
        }
        if (input is IPropertyReferenceOperation { Instance: IInvocationOperation getter } property &&
            property.Property.ContainingAssembly.Name == "System.Collections.Immutable" &&
            property.Property.ContainingType.OriginalDefinition.ToDisplayString() == "System.Collections.Immutable.ImmutableArray<T>" &&
            matcher.Match(getter.TargetMethod).Binding?.ResultRuleId == "routine.arguments" &&
            Read(getter, getter.Type!) is ImmutableArray<SqlFieldOperand> operands)
        {
            result = (property.Property.Name, property.Arguments) switch
            {
                ("Length", []) => operands.Length,
                (_, [var index]) when property.Property.IsIndexer && index.Value.ConstantValue is { HasValue: true, Value: int i } =>
                    (uint)i < (uint)operands.Length ? operands[i] : throw new Unproved(input, "ORMPC008", "The declared routine argument index is outside the signature."),
                _ => throw UnknownRoutine(input)
            };
            return true;
        }
        if (input is not IInvocationOperation call || matcher.Match(call.TargetMethod).Binding is not { } binding ||
            binding.ResultRuleId is not ("routine.closed" or "routine.arguments") || binding.SemanticRecipeId != binding.ReplayRecipeId ||
            binding.ReplayRecipeId != call.TargetMethod.ContainingType.ToDisplayString() + "." + call.TargetMethod.Name) return false;

        var args = new object?[call.TargetMethod.Parameters.Length];
        foreach (var arg in call.Arguments) args[arg.Parameter!.Ordinal] = Read(arg.Value, arg.Parameter.Type);
        if (binding.ResultRuleId == "routine.arguments" && args is [IField source])
            result = StructuralFieldDispatch.Visit(source, new RoutineArguments(), input);
        else
        {
            bool enumerable = call.TargetMethod.Parameters[^1].Type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Collections_Generic_IEnumerable_T };
            result = args switch
            {
                [DeclaredRoutine routine, IReadOnlyList<IField> fields] => routine.Call(call.TargetMethod.Name, null, fields, enumerable, input),
                [SqlName or string, DeclaredRoutine routine, IReadOnlyList<IField> fields] =>
                    routine.Call(call.TargetMethod.Name, args[0], fields, enumerable, input),
                _ => throw UnknownRoutine(input)
            };
        }
        IncludesStructuralQuery = true;
        recipes.Add(binding.ReplayRecipeId);
        return true;
    }

    private static Unproved UnknownRoutine(IOperation at) =>
        new(at, "ORMPC004", "A SQL routine requires its closed declaration, fixed identifier and an ordered sequence of typed fields.");
}
