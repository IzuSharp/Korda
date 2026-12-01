namespace Korda.Orm;

public static partial class ConditionOperations
{
    /// <summary>Combines a condition with a profile-owned SQL predicate.</summary>
    public static Condition And(this Condition left,SqlFragment right)=>left.And(right.AsCondition());
    /// <summary>Combines a condition with profile-owned text and explicit typed template children.</summary>
    public static Condition And(this Condition left,SqlProfile profile,string sql,params SqlTemplatePart[] children)=>
        left.And(Sql.Fragment(profile,sql,children));

    /// <summary>Combines a condition with a profile-owned SQL predicate.</summary>
    public static Condition Or(this Condition left,SqlFragment right)=>left.Or(right.AsCondition());
    /// <summary>Combines a condition with profile-owned text and explicit typed template children.</summary>
    public static Condition Or(this Condition left,SqlProfile profile,string sql,params SqlTemplatePart[] children)=>
        left.Or(Sql.Fragment(profile,sql,children));

    /// <summary>Combines a condition with a profile-owned SQL predicate.</summary>
    public static Condition Xor(this Condition left,SqlFragment right)=>left.Xor(right.AsCondition());
    /// <summary>Combines a condition with profile-owned text and explicit typed template children.</summary>
    public static Condition Xor(this Condition left,SqlProfile profile,string sql,params SqlTemplatePart[] children)=>
        left.Xor(Sql.Fragment(profile,sql,children));

    /// <summary>Appends conditions to an immutable predicate using AND.</summary>
    public static Condition AddConditions(this Condition left,params Condition[] added)=>left.AddConditions(ConditionOperator.And,added);
    /// <summary>Appends the ordered sequence of conditions using AND.</summary>
    public static Condition AddConditions(this Condition left,IEnumerable<Condition> added)=>left.AddConditions(ConditionOperator.And,added);
    /// <summary>Appends conditions using the requested connective and source grouping.</summary>
    public static Condition AddConditions(this Condition left,ConditionOperator op,params Condition[] added)=>
        left.AddConditions(op,(IEnumerable<Condition>)added);
    /// <summary>Appends one enumeration of conditions as a group joined by the requested connective.</summary>
    public static Condition AddConditions(this Condition left,ConditionOperator op,IEnumerable<Condition> added)
    {
        ArgumentNullException.ThrowIfNull(added);
        var values=added.ToArray();
        if(values.Length==0)return left;
        var right=values.Length==1?values[0]:Sql.Condition(op,values);
        if(left.Node is NoConditionNode)return right;
        return Sql.Condition(op,left,right);
    }

    /// <summary>Reads the condition used to create a Boolean field.</summary>
    public static Condition GetCondition(this Field<bool?> field)=>field.SourceCondition??new(field.Node,field.Captured);
    /// <summary>Replaces the condition of a Boolean field.</summary>
    public static Field<bool?> WithCondition(this Field<bool?> field,Condition replacement)=>Sql.Field(replacement);

    /// <summary>Reads the Boolean field used to construct a condition.</summary>
    public static SqlFieldOperand GetBooleanField(this Condition condition)=>condition.SourceField is { } field
        ? SqlFieldOperand.From(field):throw new KordaOrmException("KORM-QUERY-002","Condition.Field","Expected a condition constructed from a Boolean field.");
    /// <summary>Replaces the Boolean field tested by a field condition.</summary>
    public static Condition WithBooleanField(this Condition condition,Field<bool> replacement)
    {
        condition.GetBooleanField();
        return Sql.Condition(replacement);
    }
    /// <summary>Replaces the nullable Boolean field tested by a field condition.</summary>
    public static Condition WithBooleanField(this Condition condition,Field<bool?> replacement)
    {
        condition.GetBooleanField();
        return Sql.Condition(replacement);
    }

    /// <summary>Reads the logical operand of NOT, including an operand simplified by truth folding.</summary>
    public static Condition GetNotCondition(this Condition condition)=>condition.NegatedCondition??
        (condition.Node is NotNode n ? new(n.Expression,ModelCaptures.From(condition.Captured,[n.Expression])):
        throw new KordaOrmException("KORM-QUERY-002","Not","Expected a negated condition."));
    /// <summary>Replaces the logical operand of NOT.</summary>
    public static Condition WithNotCondition(this Condition condition,Condition replacement)
    {
        condition.GetNotCondition();
        return replacement.Not();
    }

    /// <summary>Reads the SQL Boolean field beneath NOT.</summary>
    public static SqlFieldOperand GetNotField(this Condition condition)=>condition.GetNotCondition().GetBooleanField();
    /// <summary>Replaces the SQL Boolean field beneath NOT.</summary>
    public static Condition WithNotField(this Condition condition,Field<bool> replacement)=>condition.WithNotCondition(Sql.Condition(replacement));
    /// <summary>Replaces the nullable SQL Boolean field beneath NOT.</summary>
    public static Condition WithNotField(this Condition condition,Field<bool?> replacement)=>condition.WithNotCondition(Sql.Condition(replacement));
}

public static partial class Sql
{
    /// <summary>Builds a conjunction of non-NULL record values against the supplied ordered source fields.</summary>
    public static Condition Condition(DynamicRecord record,params IField[] fields)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(fields);
        RequireRecordDegree(record, fields.Length);
        var result=NoCondition();
        for(int index=0;index<fields.Length;index++)
        {
            var field=fields[index];
            var input=QueryProjection.Payload(field);
            RequireRecordColumn(record, index, field.TypeDescriptor, SqlSemanticBuilder.EffectiveConversion(input.Node));
            if(record.Cells[index].IsNull)continue;
            var cell=QueryProjection.Payload(DeclaredFieldInputs.Capture(field,record,index));
            var comparison=new CompareNode(ComparisonKind.Eq,input.Node,cell.Node);
            result=result.And(new Condition(comparison,ParameterValues.MergeCaptured(input.Captured,cell.Captured)));
        }
        return result;
    }

    internal static void RequireRecordDegree(DynamicRecord record, int degree)
    {
        if (record.Cells.Length != degree) throw SqlSemanticBuilder.TypeMismatch("Condition.RecordDegree");
    }

    internal static void RequireRecordColumn(DynamicRecord record, int ordinal, SqlTypeDescriptor type, string? conversionId)
    {
        var column = record.Shape.Columns[ordinal];
        if (type != column.Type || conversionId != column.ConversionId)
            throw SqlSemanticBuilder.TypeMismatch("Condition.RecordColumn");
    }
}
