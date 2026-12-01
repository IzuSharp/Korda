using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Korda.Orm.Compiler.Lowering;

internal abstract class StructuralQuantifiedArray
{
    internal abstract object? Inspect(string method, object?[] args, IOperation at);
    internal abstract Condition Compare(IField value, string method, SqlComparator? token, IOperation at);

    internal static StructuralQuantifiedArray Create<T>(IInvocationOperation call, SqlArrayType<SqlArray<T>, T> type, object? value)
    {
        bool any = call.TargetMethod.Name == nameof(Sql.Any);
        if (value is Field<SqlArray<T>> field) return new Closed<T>(any ? Sql.Any(type, field) : Sql.All(type, field));
        if (value is IField[] fields && fields.All(f => f is Field<T>))
        {
            var elements = fields.Cast<Field<T>>().ToArray();
            return new Closed<T>(any ? Sql.Any(type.Element, elements) : Sql.All(type.Element, elements));
        }
        throw Unknown(call);
    }

    private sealed class Closed<T>(QuantifiedArray<T> source) : StructuralQuantifiedArray
    {
        internal override object? Inspect(string method, object?[] args, IOperation at) => (method, args) switch
        {
            (nameof(PredicateModel.GetQuantifier), [_]) => source.GetQuantifier(),
            (nameof(PredicateModel.GetArray), [_]) => source.GetArray(),
            (nameof(PredicateModel.WithQuantifier), [_, Quantifier replacement]) => new Closed<T>(source.WithQuantifier(replacement)),
            (nameof(PredicateModel.WithArray), [_, Field<SqlArray<T>> value]) => new Closed<T>(source.WithArray(value)),
            _ => throw Unknown(at)
        };

        internal override Condition Compare(IField value, string method, SqlComparator? token, IOperation at)
        {
            if (value is not Field<T> field) throw Unknown(at);
            return method switch
            {
                nameof(ExtendedRowOperations.Eq) => field.Eq(source),
                nameof(ExtendedRowOperations.Ne) => field.Ne(source),
                nameof(ExtendedRowOperations.Lt) => field.Lt(source),
                nameof(ExtendedRowOperations.Le) => field.Le(source),
                nameof(ExtendedRowOperations.Gt) => field.Gt(source),
                nameof(ExtendedRowOperations.Ge) => field.Ge(source),
                nameof(FieldOperations.CompareWith) when token.HasValue => field.CompareWith(token.Value, source),
                _ => throw Unknown(at)
            };
        }
    }

    private static StructuralSqlOperand.Unproved Unknown(IOperation at) =>
        new(at, "ORMPC004", "A quantified array needs its closed element type and matching field operands.");
}
