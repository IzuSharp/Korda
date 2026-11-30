namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Collects input values in a SQL array, retaining NULL elements and duplicates.</summary>
    public static Field<SqlArray<T>?> ArrayAgg<T>(Field<T> value) => ArrayAggregate(value, false);

    /// <summary>Collects distinct input values in a SQL array, retaining a NULL element if present.</summary>
    public static Field<SqlArray<T>?> ArrayAggDistinct<T>(Field<T> value) => ArrayAggregate(value, true);

    private static Field<SqlArray<T>?> ArrayAggregate<T>(Field<T> value, bool distinct)
    {
        var element = value.Type;
        var descriptor = new SqlTypeDescriptor(new("array"), typeof(SqlArray<T>?), SqlNullability.Nullable,
            new(ElementType: element.Descriptor.Id));
        var result = SqlTypes.Define<SqlArray<T>?>(descriptor, array =>
        {
            if (array is { } present && present.ElementType.Descriptor != element.Descriptor)
                throw SqlSemanticBuilder.TypeMismatch("ArrayAgg.Element");
            return array;
        });
        return AggregateField(AggregateId.ArrayAgg, result, distinct, null, value);
    }

    /// <summary>Counts present table rows using the declared key when the dialect requires it.</summary>
    public static Field<long> Count(Table table) => TableCount(table, false);

    /// <summary>Counts distinct present table rows.</summary>
    public static Field<long> CountDistinct(Table table) => TableCount(table, true);

    /// <summary>Counts present table rows with an Int64 result.</summary>
    public static Field<long> CountLarge(Table table) => TableCount(table, false);

    /// <summary>Counts distinct present table rows with an Int64 result.</summary>
    public static Field<long> CountLargeDistinct(Table table) => TableCount(table, true);

    private static Field<long> TableCount(Table table, bool distinct) =>
        new(SqlTypes.Int64, SqlSemanticBuilder.AggregateCall(AggregateId.Count, [table.Node], distinct, null,
            [], SqlTypes.Int64.Descriptor, null), table.Captured);
}
