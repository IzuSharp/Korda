using System.Collections.Immutable;
using Korda.Orm;
using Korda.Orm.Compiler.Model;
using Microsoft.CodeAnalysis.CSharp;

internal static partial class WindowQueryCases
{
    internal static void VerifyDeclaredArithmetic(CSharpCompilation basis, ImmutableArray<ProfileCandidate> profiles)
    {
        var cases = new List<ExplicitCase>();
        Numeric("Int16", SqlTypes.Int16, SqlTypes.NullableInt16, true);
        Numeric("Int32", SqlTypes.Int32, SqlTypes.NullableInt32, true);
        Numeric("Int64", SqlTypes.Int64, SqlTypes.NullableInt64, true);
        Numeric("Float32", SqlTypes.Float32, SqlTypes.NullableFloat32, false);
        Numeric("Float64", SqlTypes.Float64, SqlTypes.NullableFloat64, false);
        Numeric("Decimal", SqlTypes.Decimal, SqlTypes.NullableDecimal, false);
        var low = Sql.Param("low", SqlTypes.Int16);
        var high = Sql.Param("high", SqlTypes.Int16);
        var names = new Dictionary<SlotId, string> { [low.Id] = "low", [high.Id] = "high" };
        var field = Sql.Literal((short)17);
        foreach (string method in new[] { "Eq", "Ne", "Lt", "Le", "Gt", "Ge", "IsDistinctFrom", "IsNotDistinctFrom" })
        {
            var overload = typeof(FieldOperations).GetMethods().Single(m => m.Name == method && m.IsGenericMethodDefinition &&
                m.GetParameters() is [_, var second] && second.ParameterType.IsGenericType && second.ParameterType.GetGenericTypeDefinition() == typeof(Param<>));
            var condition = (Condition)overload.MakeGenericMethod(typeof(short)).Invoke(null, [field, low])!;
            RegisterComparison($"Sql.Literal((short)17).{method}(low)", condition);
        }
        foreach (string method in new[] { "Between", "NotBetween" })
        {
            RegisterComparison($"Sql.Literal((short)17).{method}(upper: high, lower: low)",
                method == "Between" ? field.Between(low, high) : field.NotBetween(low, high));
            RegisterComparison($"Sql.Literal((short)17).{method}(Sql.Literal((short)1), high)",
                method == "Between" ? field.Between(Sql.Literal((short)1), high) : field.NotBetween(Sql.Literal((short)1), high));
            RegisterComparison($"Sql.Literal((short)17).{method}(low, Sql.Literal((short)29))",
                method == "Between" ? field.Between(low, Sql.Literal((short)29)) : field.NotBetween(low, Sql.Literal((short)29)));
        }
        var mixed = new List<ExplicitCase>();
        foreach (string method in new[] { "Between", "NotBetween" })
        {
            Mixed($"Sql.Literal((short)17).{method}(upper: high, lower: (short)4)",
                method == "Between" ? field.Between((short)4, high) : field.NotBetween((short)4, high));
            Mixed($"Sql.Literal((short)17).{method}(upper: (short)29, lower: low)",
                method == "Between" ? field.Between(low, (short)29) : field.NotBetween(low, (short)29));
        }
        VerifyExplicitCases(basis, profiles, [.. cases, .. cases.Select(fixture => fixture with { Combined = true, CaptureCount = 0 }),
            .. mixed, .. mixed.Select(fixture => fixture with { Combined = true })],
            ["arithmetic.parameter", "comparison.parameter", "comparison.mixed"]);

        void Mixed(string expression, Condition predicate) =>
            mixed.Add(new($"Sql.Select(Sql.One()).Where({expression})", profile =>
                Inspect(Sql.Select(Sql.One()).Where(predicate), profile, names, containsRaw: true), false,
                "var low = Sql.Param(\"low\", SqlTypes.Int16); var high = Sql.Param(\"high\", SqlTypes.Int16);", 1));

        void RegisterComparison(string expression, Condition predicate) =>
            cases.Add(new($"Sql.Select(Sql.One()).Where({expression})", profile =>
                Inspect(Sql.Select(Sql.One()).Where(predicate), profile, names), false,
                "var low = Sql.Param(\"low\", SqlTypes.Int16); var high = Sql.Param(\"high\", SqlTypes.Int16);"));

        void Numeric<T>(string member, SqlType<T> type, SqlType<T?> nullable, bool integral) where T : struct
        {
            Register(member, member, type, type);
            Register(member, "Nullable" + member, type, nullable);
            Register("Nullable" + member, member, nullable, type);
            Register("Nullable" + member, "Nullable" + member, nullable, nullable);

            void Register<TLeft, TRight>(string leftType, string rightType, SqlType<TLeft> leftSql, SqlType<TRight> rightSql)
            {
                var left = Sql.Param("left", leftSql);
                var right = Sql.Param("right", rightSql);
                var locals = new Dictionary<SlotId, string> { [left.Id] = "left", [right.Id] = "right" };
                string declared = $"var left = Sql.Param(\"left\", SqlTypes.{leftType}); var right = Sql.Param(\"right\", SqlTypes.{rightType});";
                foreach (var method in integral ? new[] { "Add", "Subtract", "Multiply", "IntegerDivide", "Modulo" } :
                    new[] { "Add", "Subtract", "Multiply", "Divide" })
                {
                    var overload = typeof(NumericFields).GetMethod(method, [typeof(Field<TLeft>), typeof(Param<TRight>)])!;
                    var field = (IField)overload.Invoke(null, [Sql.Value(left), right])!;
                    string expression = $"Sql.Select(NumericFields.{method}(right: right, left: Sql.Value(left)))";
                    cases.Add(new(expression, profile => field switch
                    {
                        Field<long> f => Inspect(Sql.Select(f), profile, locals),
                        Field<long?> f => Inspect(Sql.Select(f), profile, locals),
                        Field<double> f => Inspect(Sql.Select(f), profile, locals),
                        Field<double?> f => Inspect(Sql.Select(f), profile, locals),
                        Field<decimal> f => Inspect(Sql.Select(f), profile, locals),
                        Field<decimal?> f => Inspect(Sql.Select(f), profile, locals),
                        _ => throw new InvalidDataException("An undeclared arithmetic promotion entered the test matrix.")
                    }, false, declared));
                }
            }
        }
        static (Expected, string[]) Inspect<T>(Query<T> source, SqlProfile profile, Dictionary<SlotId, string> slots, bool containsRaw = false)
        {
            var template = SqlRenderer.Render(source, profile);
            return (new(template.Id, template.Sql, template.Result, template.AppliedRuleIds, template.Parameters, template.ListParameters),
                template.Parameters.Select(p => containsRaw ? slots.GetValueOrDefault(p.Slot, "raw") : slots[p.Slot]).ToArray());
        }
    }
}
