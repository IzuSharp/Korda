using Microsoft.CodeAnalysis;

namespace Korda.Orm.Compiler.Lowering;

internal sealed record StructuralOperatorFactory(string Name, object? Source, SqlTypeDescriptor[] Types, IOperation At)
{
    internal object Create()
    {
        if (Types.Length == 0) return Create(SqlTypes.Int32, SqlTypes.Int32, SqlTypes.Int32, SqlTypes.Int32);
        return StructuralDocumentConstructor.WithType(Types[0], new First(this), At);
    }

    private sealed record First(StructuralOperatorFactory Factory) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => Factory.Types.Length == 1
            ? Factory.Create(type, SqlTypes.Int32, SqlTypes.Int32, SqlTypes.Int32)
            : StructuralDocumentConstructor.WithType(Factory.Types[1], new Second<T>(Factory, type), Factory.At);
    }

    private sealed record Second<T1>(StructuralOperatorFactory Factory, SqlType<T1> First) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => Factory.Types.Length == 2
            ? Factory.Create(First, type, SqlTypes.Int32, SqlTypes.Int32)
            : StructuralDocumentConstructor.WithType(Factory.Types[2], new Third<T1, T>(Factory, First, type), Factory.At);
    }

    private sealed record Third<T1, T2>(StructuralOperatorFactory Factory, SqlType<T1> First, SqlType<T2> Second) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => Factory.Types.Length == 3
            ? Factory.Create(First, Second, type, SqlTypes.Int32)
            : StructuralDocumentConstructor.WithType(Factory.Types[3], new Fourth<T1, T2, T>(Factory, First, Second, type), Factory.At);
    }

    private sealed record Fourth<T1, T2, T3>(StructuralOperatorFactory Factory, SqlType<T1> First, SqlType<T2> Second,
        SqlType<T3> Third) : StructuralDocumentConstructor.ITypeOperation
    {
        public object Run<T>(SqlType<T> type) => Factory.Create(First, Second, Third, type);
    }

    private object Create<T1, T2, T3, T4>(SqlType<T1> first, SqlType<T2> second, SqlType<T3> third, SqlType<T4> fourth)
    {
        if (Name == nameof(StructuredOperatorModels.GetSampleOperator) && Source is SampleTable sample && Types.Length == 2)
            return StructuralOperatorView.From(sample.GetSampleOperator(first, second), At);
        return StructuralFieldDispatch.Visit(Source, new FieldModel<T1, T2, T3, T4>(Name, Types.Length, first, second, third, fourth, At), At)!;
    }

    private sealed record FieldModel<T1, T2, T3, T4>(string Name, int Arity, SqlType<T1> First, SqlType<T2> Second,
        SqlType<T3> Third, SqlType<T4> Fourth, IOperation At) : IStructuralFieldOperation
    {
        public object Run<T>(Field<T> field)
        {
            if (Name == nameof(ScalarOperatorModels.GetScalarOperator))
                return Arity switch
                {
                    0 => StructuralOperatorView.From(field.GetScalarOperator(), At),
                    1 => StructuralOperatorView.From(field.GetScalarOperator(First), At),
                    2 => StructuralOperatorView.From(field.GetScalarOperator(First, Second), At),
                    3 => StructuralOperatorView.From(field.GetScalarOperator(First, Second, Third), At),
                    4 => StructuralOperatorView.From(field.GetScalarOperator(First, Second, Third, Fourth), At),
                    _ => throw StructuralOperatorView.Unproved(At)
                };
            if (Arity != 3) throw StructuralOperatorView.Unproved(At);
            var view = Name switch
            {
                nameof(StructuredOperatorModels.GetJsonQueryOperator) => StructuralOperatorView.From(field.GetJsonQueryOperator(First, Second, Third), At),
                nameof(StructuredOperatorModels.GetJsonValueOperator) => StructuralOperatorView.From(field.GetJsonValueOperator(First, Second, Third), At),
                _ => throw StructuralOperatorView.Unproved(At)
            };
            // The host represents declared SqlType values by their complete descriptors. Keep absent RETURNING distinct.
            return view.ReadWitnesses((index, value) => value is null ? null : index == 0 ? First.Descriptor :
                index == view.Count - 1 ? field.Type.Descriptor : value);
        }
    }
}
