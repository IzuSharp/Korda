using System.Collections.Immutable;
using Korda.Orm.Compiler.Model;

namespace Korda.Orm.Compiler.Lowering;

// Each typed constructor consumes fields from the same site, including text operands
// nested inside integer projections, arithmetic and predicates.
internal sealed class ScalarFieldCompiler(ImmutableArray<CaptureSlot> captures, SqlTypeDescriptor int32)
{
    internal Field<T> Leaf<T>(ScalarExpressionPlan expression, SqlType<T> type)
    {
        if (expression.ConstantValue is T constant) return Sql.Literal(constant, type);
        if (expression.CaptureOrdinal is not int ordinal || captures[ordinal].Descriptor != type.Descriptor)
            throw new InvalidOperationException("Projection capture differs from its planned type.");
        return new(type, SqlSemanticBuilder.Parameter(new SlotId(ordinal + 1L), captures[ordinal].Descriptor), ParameterValues.Empty);
    }

    internal Field<string> Text(ScalarExpressionPlan field) => field.CaptureOrdinal.HasValue || field.ConstantValue is not null
        ? Leaf(field, SqlTypes.Text) : TextFieldRecipes.Construct(field.Binding, TextOperands(field));

    private Field<string>[] TextOperands(ScalarExpressionPlan expression)
    {
        var fields = new Field<string>[expression.Binding.ParameterRoles.Length];
        int child = 0;
        for (int i = 0; i < fields.Length; i++)
        {
            var raw = expression.RawOperands.SingleOrDefault(r => r.ParameterOrdinal == i);
            fields[i] = raw is null ? Text(expression.Operands[child++]) : new(SqlTypes.Text,
                SqlSemanticBuilder.Parameter(new SlotId(raw.CaptureOrdinal + 1L), captures[raw.CaptureOrdinal].Descriptor),
                ParameterValues.Empty);
        }
        return fields;
    }

    internal Query<T> Query<T>(ScalarExpressionPlan expression, Func<ScalarExpressionPlan, Field<T>> field) => expression.Binding.OperationId switch
    {
        "select.where" => Query(expression.Operands[0], field).Where(Predicate(expression.Operands[1])),
        "select.projection" => Sql.Select(field(expression.Operands[0])),
        _ => Sql.Select(field(expression))
    };

    private Condition Predicate(ScalarExpressionPlan expression)
    {
        var operands = expression.Operands;
        switch (expression.Binding.OperationId)
        {
            case "atom.a04.true": return Sql.True();
            case "atom.a04.false": return Sql.False();
            case "atom.a04.unknown": return Sql.Unknown();
            case "atom.a04.and": return Predicate(operands[0]).And(Predicate(operands[1]));
            case "atom.a04.or": return Predicate(operands[0]).Or(Predicate(operands[1]));
            case "atom.a04.not": return Predicate(operands[0]).Not();
        }
        var left = Int32(operands[0]);
        var right = expression.RawOperands is [{ CaptureOrdinal: var capture }] ? Parameter(capture) : Int32(operands[1]);
        return expression.Binding.OperationId switch
        {
            "atom.a05.eq" => left.Eq(right),
            "atom.a05.ne" => left.Ne(right),
            "atom.a05.lt" => left.Lt(right),
            "atom.a05.le" => left.Le(right),
            "atom.a05.gt" => left.Gt(right),
            "atom.a05.ge" => left.Ge(right),
            _ => throw new InvalidOperationException("Unknown scalar predicate recipe.")
        };
    }

    // Lower with the runtime's own field constructors. Host-local slots carry only a
    // descriptor and provenance; no application value or callback is used to render.
    private Field<int> Parameter(int capture) => new(SqlTypes.Int32,
        SqlSemanticBuilder.Parameter(new SlotId(capture + 1L), int32), ParameterValues.Empty);

    internal Field<int> Int32(ScalarExpressionPlan expression)
    {
        if (expression.ConstantValue is int value) return Sql.Literal(value, SqlTypes.Int32);
        if (expression.CaptureOrdinal is { } capture) return Parameter(capture);
        if (TextFieldRecipes.IsMeasure(expression.Binding)) return TextFieldRecipes.Measure(expression.Binding, TextOperands(expression));
        if (!IntegerFieldRecipe.TryGet(expression.Binding, out var recipe) || recipe.Arity != expression.Operands.Length)
            throw new InvalidOperationException("Unregistered Int32 field constructor.");
        Field<int>[] operands = [.. expression.Operands.Select(Int32)];
        try
        {
            return recipe.Construct(operands);
        }
        catch (Exception error) when (error is KordaOrmException { Code: "KORM-QUERY-002" or "KORM-TYPE-001" } ||
            error is ArgumentException && error.Data["KordaCode"] is "KORM-QUERY-002")
        {
            throw new ScalarValidationException(expression.Invocation, error);
        }
    }

    internal Field<long> Int64(ScalarExpressionPlan expression)
    {
        if (expression.CaptureOrdinal.HasValue || expression.ConstantValue is not null) return Leaf(expression, SqlTypes.Int64);
        var left = Int32(expression.Operands[0]);
        var right = expression.RawOperands is [{ CaptureOrdinal: var capture }] ? Parameter(capture) : Int32(expression.Operands[1]);
        return expression.Binding.OperationId switch
        {
            "arithmetic.add" => left.Add(right),
            "arithmetic.subtract" => left.Subtract(right),
            "arithmetic.multiply" => left.Multiply(right),
            _ => throw new InvalidOperationException("Unknown widened arithmetic semantic recipe.")
        };
    }
}
