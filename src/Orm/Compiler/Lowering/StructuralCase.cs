using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

// Retain the actual typed builder until Else. This permits the enclosing renderer
// and explicit Bind to see the same CASE branches and parameter occurrences as C#.
internal static class StructuralCase
{
    internal static ScalarValueType? ConditionalCarrier(ITypeSymbol? type)
    {
        if (DocumentScalar.Field(type) is { } document) return document;
        if (type is not INamedTypeSymbol { Name: "Field", Arity: 1, ContainingAssembly.Name: "Korda.Orm.Contracts",
                TypeArguments: [var carrier] }) return null;
        var scalar = ScalarValueType.Find(carrier);
        return scalar?.Descriptor.Id.Value is "date" or "time" or "timestamp" or "timestamptz" or "decimal" or
            "int8" or "uint8" or "int16" or "uint16" or "int32" or "uint32" or "int64" ? scalar : null;
    }

    internal sealed record Pairs((object? First, object? Second)[] Items);
    internal interface IStage
    {
        SqlTypeDescriptor OperandType { get; }
        SqlTypeDescriptor ResultType { get; }
        object Advance(string method, object?[] args, IOperation at);
    }

    private sealed record Searched<T>(CaseBuilder<T> Builder) : IStage
    {
        public SqlTypeDescriptor OperandType => throw new InvalidOperationException("A searched CASE has no operand.");
        public SqlTypeDescriptor ResultType => Builder.ResultType.Descriptor;
        public object Advance(string method, object?[] args, IOperation at) => (method, args) switch
        {
            (nameof(CaseOperations.When), [Condition predicate, Field<T> field]) => new Searched<T>(Builder.When(predicate, field)),
            (nameof(CaseOperations.Else), [Field<T> field]) => Builder.Else(field),
            (nameof(CaseOperations.End), []) when ConditionalCarrier(at.Type) is { } carrier =>
                StructuralDocumentConstructor.WithType(carrier.Descriptor with { Facets = ResultType.Facets },
                    new CloseCase(Builder.Node, Builder.Captured), at),
            _ => throw Unknown(at)
        };
    }

    private sealed record Simple<TValue,T>(SimpleCaseBuilder<TValue,T> Builder) : IStage
    {
        public SqlTypeDescriptor OperandType => Builder.OperandType.Descriptor;
        public SqlTypeDescriptor ResultType => Builder.ResultType.Descriptor;
        public object Advance(string method, object?[] args, IOperation at) => (method, args) switch
        {
            (nameof(CaseOperations.When), [Field<TValue> search, Field<T> result]) => new Simple<TValue,T>(Builder.When(search, result)),
            (nameof(CaseOperations.Else), [Field<T> result]) => Builder.Else(result),
            (nameof(CaseOperations.End), []) when ConditionalCarrier(at.Type) is { } carrier =>
                StructuralDocumentConstructor.WithType(carrier.Descriptor with { Facets = ResultType.Facets },
                    new CloseCase(Builder.Node, Builder.Captured), at),
            (nameof(CaseOperations.MapFields), [Pairs fields]) => new Simple<TValue,T>(Builder.MapFields(FieldMap<TValue,T>(fields, at))),
            _ => throw Unknown(at)
        };
    }

    private sealed record CloseCase(CaseNode Node, ParameterValues Captured) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => CaseOperations.Close(Node, Captured, type);
    }

    internal static object Start(SqlTypeDescriptor result, IField? operand, IOperation at) =>
        StructuralDocumentConstructor.WithType(result, new StartCase(operand, at), at);

    private sealed record StartCase(IField? Operand, IOperation At) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => Operand is null ? new Searched<T>(Sql.Case(type)) :
            StructuralFieldDispatch.Visit(Operand, new SimpleStart<T>(type), At)!;
    }

    private sealed record SimpleStart<T>(SqlType<T> Result) : IStructuralFieldOperation
    {
        public object Run<TValue>(Field<TValue> operand) => new Simple<TValue,T>(Sql.Case(operand, Result));
    }

    internal static object FirstMap(IField operand, Pairs fields, SqlTypeDescriptor result, IOperation at) =>
        StructuralDocumentConstructor.WithType(result, new FirstMapResult(operand, fields, at), at);

    private sealed record FirstMapResult(IField Operand, Pairs Fields, IOperation At) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => StructuralFieldDispatch.Visit(Operand, new DeferredMap<T>(Fields, At), At)!;
    }

    private sealed record DeferredMap<T>(Pairs Fields, IOperation At) : IStructuralFieldOperation
    {
        public object Run<TValue>(Field<TValue> operand) => new Simple<TValue,T>(Sql.Case(operand).MapFields(FieldMap<TValue,T>(Fields, At)));
    }

    private static KeyValuePair<Field<TValue>,Field<T>>[] FieldMap<TValue,T>(Pairs pairs, IOperation at) =>
        [.. pairs.Items.Select(p => p is (Field<TValue> key, Field<T> result)
            ? KeyValuePair.Create(key, result) : throw Unknown(at))];

    internal sealed record BranchModel(string Method, object? Parts, IOperation At) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field) => Method switch
        {
            nameof(CaseModel.GetSearchedBranches) => field.GetSearchedBranches(),
            nameof(CaseModel.GetValueBranches) => field.GetValueBranches(),
            nameof(CaseModel.WithSearchedBranches) => field.WithSearchedBranches(Branches<Condition>(Parts, At)),
            nameof(CaseModel.WithValueBranches) => field.WithValueBranches(Branches<SqlFieldOperand>(Parts, At)),
            _ => throw Unknown(At)
        };

        private static IEnumerable<SqlModelPair<TFirst,SqlFieldOperand>> Branches<TFirst>(object? source, IOperation at) where TFirst : class =>
            source switch
            {
                IEnumerable<SqlModelPair<TFirst,SqlFieldOperand>> branches => branches,
                object?[] elements => elements.Select(e => e as SqlModelPair<TFirst,SqlFieldOperand> ?? throw Unknown(at)),
                null => null!,
                _ => throw Unknown(at)
            };
    }

    internal sealed record DecodeResult(IField Operand, Pairs Branches, IOperation At) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> alternative) => StructuralFieldDispatch.Visit(Operand, new Decode<T>(alternative, Branches, At), At)!;
    }

    private sealed record Decode<T>(Field<T> Alternative, Pairs Branches, IOperation At) : IStructuralFieldOperation
    {
        public object Run<TValue>(Field<TValue> operand) =>
            Sql.Decode(operand, Alternative, [.. FieldMap<TValue,T>(Branches, At).Select(p => (p.Key, p.Value))]);
    }

    internal sealed record RawDecode(IField Search, IField Result, IField[]? More, IOperation At) : IStructuralFieldOperation
    {
        public object Run<TValue>(Field<TValue> value)
        {
            if (Search is not Field<TValue> search) throw Unknown(At);
            return Result switch
            {
                Field<short> f => Apply(f), Field<int> f => Apply(f), Field<long> f => Apply(f),
                Field<float> f => Apply(f), Field<double> f => Apply(f), Field<decimal> f => Apply(f),
                Field<bool> f => Apply(f),
                Field<string?> f => More is null ? Sql.DecodeReference(value, search, f) : Sql.DecodeReference(value, search, f, More),
                _ => throw Unknown(At)
            };
            IField Apply<T>(Field<T> result) where T : struct =>
                More is null ? Sql.Decode(value, search, result) : Sql.Decode(value, search, result, More);
        }
    }

    internal sealed record Choices(Field<int> Index, IField[] Fields, SqlTypeDescriptor Result, IOperation At) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => StructuralDocumentConstructor.WithType(Result, new ChoiceResult<T>(Index,
            [.. Fields.Select(f => f as Field<T> ?? throw Unknown(At))]), At);
    }

    private sealed record ChoiceResult<T>(Field<int> Index, Field<T>[] Fields) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<TResult>(SqlType<TResult> type) => Sql.Choose(Index, type, Fields);
    }

    internal static IField NullFunction(string method, IField first, IField second, IOperation at)
    {
        if (method == nameof(FieldOperations.CoalesceReference) && first is Field<string?> text && second is Field<string> fallback)
            return text.CoalesceReference(fallback!);
        if (method == nameof(FieldOperations.NullIfReference) && first is Field<string?> input && second is Field<string?> other)
            return input.NullIfReference(other);
        return second switch
        {
            Field<short> => Apply<short>(), Field<short?> => Apply<short>(),
            Field<int> => Apply<int>(), Field<int?> => Apply<int>(),
            Field<long> => Apply<long>(), Field<long?> => Apply<long>(),
            Field<float> => Apply<float>(), Field<float?> => Apply<float>(),
            Field<double> => Apply<double>(), Field<double?> => Apply<double>(),
            Field<decimal> => Apply<decimal>(), Field<decimal?> => Apply<decimal>(),
            Field<bool> => Apply<bool>(), Field<bool?> => Apply<bool>(),
            Field<JsonText> or Field<JsonText?> => Apply<JsonText>(),
            Field<JsonbText> or Field<JsonbText?> => Apply<JsonbText>(),
            _ => throw Unknown(at)
        };

        IField Apply<T>() where T : struct => (method, first, second) switch
        {
            (nameof(FieldOperations.Coalesce), Field<T?> f, Field<T> v) => f.Coalesce(v),
            (nameof(FieldOperations.NullIf), Field<T> f, Field<T> v) => f.NullIf(v),
            (nameof(FieldOperations.NullIf), Field<T?> f, Field<T?> v) => f.NullIf(v),
            _ => throw Unknown(at)
        };
    }

    internal static StructuralSqlOperand.Unproved Unknown(IOperation at) =>
        new(at, "ORMPC004", "The conditional expression requires a known CASE shape and ordered, typed operands.");
}
