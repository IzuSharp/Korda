using Korda.Orm;

internal static class OperatorModels
{
    internal static void Run()
    {
        var x = Sql.Value(2D, SqlTypes.Float64);
        var y = Sql.Value(3D, SqlTypes.Float64);
        var typedOperand = SqlFieldOperand.From(y);
        if (typedOperand.AsField(SqlTypes.Float64).Node != y.Node ||
            typedOperand.ConversionId != SqlSemanticBuilder.EffectiveConversion(y.Node))
            throw new InvalidOperationException("Typed operand recovery changed the SQL field or its conversion.");
        var empty = Sql.Pi().GetScalarOperator();
        if (!empty.GetArguments().IsEmpty || empty.GetConstructor()(default).Node is not FunctionNode { Function: FunctionId.Pi })
            throw new InvalidOperationException("A zero-operand SQL constructor changed identity.");
        var model = Sql.Power(x, x).GetScalarOperator(SqlTypes.Float64, SqlTypes.Float64);
        if (model.GetArguments().Length != 2 || model.GetArg1().Node != model.GetArg2().Node)
            throw new InvalidOperationException("The model merged a repeated operand.");
        var replacement = model.WithArg1(y);
        var rebuilt = model.GetConstructor()((y, y));
        var left = (ParameterNode)x.Node;
        var right = (ParameterNode)y.Node;
        if (replacement.Node is not FunctionNode { Arguments: [var first, var second] } || first != right || second != left ||
            rebuilt.Node is not FunctionNode { Arguments: [var a, var b] } || a != right || b != right)
            throw new InvalidOperationException("Reconstruction changed the operator's positions or parameters.");
        var removed = new Param<double>(left.Slot, "removed", SqlTypes.Float64);
        try
        {
            rebuilt.Captured.GetCaptured(removed);
            throw new InvalidOperationException("The constructor kept a replaced capture.");
        }
        catch (KordaOrmException e) when (e.Code == "KORM-BIND-001") { }
        if (model.GetConstructor()((x, x)).Captured.GetCaptured(removed).Value != 2D)
            throw new InvalidOperationException("The operator stopped owning its original value.");
        var bucket = Sql.WidthBucket(x, Sql.Value(0D, SqlTypes.Float64), Sql.Value(10D, SqlTypes.Float64), Sql.Value(2, SqlTypes.Int32))
            .GetScalarOperator(SqlTypes.Float64, SqlTypes.Float64, SqlTypes.Float64, SqlTypes.Int32);
        if (bucket.GetArguments().Length != 4 || bucket.WithArg4(Sql.Literal(3)).Node is not FunctionNode { Function: FunctionId.WidthBucket })
            throw new InvalidOperationException("The fourth SQL operand was lost.");
        try
        {
            Sql.Power(x, y).GetScalarOperator(SqlTypes.Int32, SqlTypes.Float64);
            throw new InvalidOperationException("An incorrect closed operand type was accepted.");
        }
        catch (KordaOrmException e) when (e.Code == "KORM-TYPE-003") { }
        var source = Table.Define(Sql.Name("sampled"));
        var five = source.TableSample(50L).GetSampleOperator(SqlTypes.Int64, SqlTypes.Int32);
        if (five.GetArguments().Length != 5 || five.GetArg3() is not null || five.GetArg5() is not null ||
            five.WithArg5(Sql.Literal(7)).GetSeed()!.AsField(SqlTypes.Int32).Node != Sql.Literal(7).Node)
            throw new InvalidOperationException("The sample tuple lost an optional position.");

        var doc = Sql.JsonObject(Sql.Literal(2).As("x"));
        var docPath = Sql.Literal("$.missing", SqlTypes.Text);
        var query = Sql.JsonQuery(doc, docPath);
        var six = query.GetJsonQueryOperator(query.Type, doc.Type, SqlTypes.Text);
        if (six.GetArguments().Length != 6 || six.WithArg4(JsonPathOutcome.EmptyArray).GetJsonOnEmpty() != JsonPathOutcome.EmptyArray ||
            six.GetArg6() is not null)
            throw new InvalidOperationException("The JSON query constructor mixed its empty, error or RETURNING operands.");
        var originalValue = Sql.JsonValue(doc, docPath);
        var value = originalValue.Returning(SqlTypes.Int32).DefaultOnEmpty(Sql.Literal(8));
        var eight = value.GetJsonValueOperator(originalValue.Type, doc.Type, SqlTypes.Text);
        CheckWrongWitness(() => source.TableSample(50L).GetSampleOperator(SqlTypes.Text, SqlTypes.Int32));
        CheckWrongWitness(() => query.GetJsonQueryOperator(query.Type, doc.Type, SqlTypes.Int32));
        CheckWrongWitness(() => value.GetJsonValueOperator(originalValue.Type, SqlTypes.Int64, SqlTypes.Text));
        var args = (eight.GetArg1(), eight.GetArg2(), eight.GetArg3(), JsonPathOutcome.Null, JsonPathOutcome.Value,
            (Field<int>?)null, Sql.Value(12, SqlTypes.Int32), eight.GetArg8());
        var changed = eight.GetConstructor()(args);
        if (eight.GetArguments().Length != 8 || changed.GetJsonOnEmptyDefault() is not null ||
            changed.GetJsonOnErrorDefault()!.AsField(SqlTypes.Int32).Node != args.Item7.Node ||
            changed.GetJsonOnError() != JsonPathOutcome.Value || changed.GetJsonReturning() != SqlTypes.Int32.Descriptor)
            throw new InvalidOperationException("JSON_VALUE did not change its policy and fallback atomically.");
        var compare = (CompareNode)x.Gt(y).Converse().Node;
        var eq = (CompareNode)x.Eq(y).Converse().Node;
        var both = (JunctionNode)x.Gt(y).And(y.Gt(x)).Swap().Node;
        if (compare.Comparison != ComparisonKind.Lt || compare.Left != y.Node || eq.Left != y.Node ||
            both.Left is not CompareNode { Left: var originalRight } || originalRight != y.Node)
            throw new InvalidOperationException("The converse did not preserve comparison semantics and operand order.");
        try
        {
            x.Gt(y).Swap();
            throw new InvalidOperationException("An asymmetric operator accepted a commutative swap.");
        }
        catch (KordaOrmException e) when (e.Code == "KORM-QUERY-002") { }
    }

    private static void CheckWrongWitness(Action inspect)
    {
        try { inspect(); }
        catch (KordaOrmException error) when (error.Code == "KORM-TYPE-003") { return; }
        throw new InvalidOperationException("Structured operator inspection accepted an incompatible SQL type.");
    }

}
