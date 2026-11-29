using System.Collections.Immutable;

namespace Korda.Orm;

/// <summary>Tests the NULL state of a scalar or multi-column SQL subquery.</summary>
public static class QueryNullTests
{
    /// <summary>Tests scalar NULL or exactly one all-NULL row for a multi-column result.</summary>
    public static Condition IsNull<T>(this Query<T> query)=>Test(query,false);
    /// <summary>Tests scalar non-NULL or exactly one all-present row for a multi-column result.</summary>
    public static Condition IsNotNull<T>(this Query<T> query)=>Test(query,true);

    private static Condition Test<T>(Query<T> query,bool present)
    {
        ArgumentNullException.ThrowIfNull(query);
        var shape=query.Projection.Shape;
        SqlSemanticBuilder.RequireFlat(shape,shape.Columns.Length);
        if(shape.Columns.Length==1)
        {
            // Execute the scalar subquery itself, preserving the database's empty-
            // result NULL and its native cardinality error for multiple rows.
            var op=present?PredicateOperation.SelectIsNotNull:PredicateOperation.SelectIsNull;
            return new(new PredicateNode(op,[query.Node],PatternQuantifier.One,null),query.Captured) { NullTestSource=query.Node };
        }
        var relation=RelationId.Allocate();
        var from=SqlSemanticBuilder.DerivedTable(query.Node,relation,"null_rows");
        SqlNode? match=null;
        foreach(var column in shape.Columns)
        {
            var field=new ColumnNode(relation,new([column.Alias]),column.Type,column.ConversionId);
            var test=new NullTestNode(field,present);
            match=match is null?test:SqlSemanticBuilder.Junction(BooleanKind.And,match,test);
        }
        var one=Sql.Literal(1L,SqlTypes.Int64).Node;
        var count=SqlSemanticBuilder.SelectProjection([new(Sql.Count().Node,"n",SqlTypes.Int64.Descriptor)]) with {From=from,Where=match};
        var scalar=new ScalarSubqueryNode(count,SqlTypes.Int64.Descriptor,null);
        return new(new CompareNode(ComparisonKind.Eq,one,scalar),query.Captured) {NullTestSource=query.Node};
    }
}

public static partial class Sql
{
    /// <summary>Returns the sole field unchanged, or uses COALESCE on two or more fields.</summary>
    public static Field<T> FirstNonNull<T>(Field<T> first,params Field<T>[] remaining)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(remaining);
        return remaining.Length==0?first:Coalesce([first,..remaining]);
    }

    /// <summary>Captures the supplied values once, preserving the single-value COALESCE identity.</summary>
    public static Field<T> FirstNonNull<T>(T first,params T[] remaining)
    {
        ArgumentNullException.ThrowIfNull(remaining);
        var type=GetDataType<T>();
        return FirstNonNull(Value(first,type),remaining.Select(v=>Value(v,type)).ToArray());
    }
}
