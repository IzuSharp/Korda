using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Korda.Orm;
using Korda.Orm.Compilation;
using ExpressionConsumer;

if (RuntimeFeature.IsDynamicCodeSupported)
    throw new Exception("Tests must run under Native AOT.");
PublicCalls.Run();
ExpressionChecks.Run();
Console.WriteLine("Native expression contracts passed.");

internal static class ExpressionChecks
{
    private static readonly Table Users = Table.Define(new(["users"]));
    private static readonly Field<int> Id = Users.Column("id", SqlTypes.Int32);
    private static readonly Field<int?> Age = Users.Column("age", SqlTypes.NullableInt32);
    private static readonly SqlProfile Profile = new(DatabaseFamily.Sqlite, new(3, 45), new(4, 0),
        PlaceholderStyle.Named, ImmutableDictionary<string, string>.Empty);

    internal static void Run()
    {
        Conditions();
        OrderedIntegers();
        FrozenValues();
        ArithmeticAndFunctions();
        CasesAndRows();
        Lowerings();
    }

    private static void Check(bool condition, string detail)
    {
        if (!condition) throw new Exception(detail);
    }

    private static KordaOrmException Failure(string code, Action attempt)
    {
        try { attempt(); }
        catch (KordaOrmException e) when (e.Code == code) { return e; }
        throw new Exception($"Expected {code}.");
    }

    private static void OrderedIntegers()
    {
        Verify((sbyte)-128, (sbyte)127, SqlTypes.Int8);
        Verify((byte)127, byte.MaxValue, SqlTypes.UInt8);
        Verify((ushort)32768, ushort.MaxValue, SqlTypes.UInt16);
        Verify(2147483648u, uint.MaxValue, SqlTypes.UInt32);
        Verify(System.Numerics.BigInteger.MinusOne << 112, System.Numerics.BigInteger.One << 113, SqlTypes.DecimalInteger);

        var domain = SqlTypes.Define<int>(SqlTypes.Int32.Descriptor with { Facets = new(Domain: "rating") });
        var custom = Users.Column("rating", domain);
        Failure("KORM-TYPE-004", () => custom.Gt(custom));

        static void Verify<T>(T lower, T upper, SqlType<T> type) where T : struct
        {
            var first = Sql.Literal(lower, type);
            var last = Sql.Literal(upper, type);
            var nullable = Sql.Literal<T?>(null, SqlTypes.Nullable(type));
            Check(first.Lt(last).Node is CompareNode { Comparison: ComparisonKind.Lt } &&
                last.Ge(first).Node is CompareNode { Comparison: ComparisonKind.Ge }, "Scalar integer order");
            Check(nullable.Between((T?)lower, (T?)upper).Node is BetweenNode { Negated: false }, "Nullable integer interval");
            Check(Sql.Row(first, last).Lt(Sql.Row(first, first)).Node is RowCompareNode { Comparison: ComparisonKind.Lt },
                "Lexicographic integer order");
            Check(Sql.Min(first).TypeDescriptor == SqlTypes.Nullable(type).Descriptor, "Ordered aggregate retains the nullable SQL identity");
        }
    }

    private static void Conditions()
    {
        Condition[] values = [Sql.True(), Sql.False(), Sql.Unknown()];
        bool?[,] and = { {true, false, null}, {false, false, false}, {null, false, null} };
        bool?[,] or = { {true, true, true}, {true, false, null}, {true, null, null} };
        bool?[] not = [false, true, null];
        for (int a = 0; a < 3; a++)
        {
            Check(((TruthNode)values[a].Not().Node).Value == not[a], "NOT truth");
            for (int b = 0; b < 3; b++)
            {
                Check(((TruthNode)values[a].And(values[b]).Node).Value == and[a, b], "AND truth");
                Check(((TruthNode)values[a].Or(values[b]).Node).Value == or[a, b], "OR truth");
            }
        }
        var comparison = Age.Eq((int?)null);
        var node = (CompareNode)comparison.Node;
        var right = (ParameterNode)node.Right;
        var slot = new Param<int?>(right.Slot, "age", SqlTypes.NullableInt32);
        Check(comparison.Captured.GetCaptured(slot).Value is null && node.Comparison == ComparisonKind.Eq, "NULL equality keeps its slot");
        Check(Age.IsNull().Node is NullTestNode { Negated: false }, "IS NULL stays distinct from equality");
        Check(Sql.False().And(comparison).Node is JunctionNode, "Do not erase parameter/effect-bearing expressions");

        var lower = Sql.Param("same", SqlTypes.Int32);
        var upper = Sql.Param("same", SqlTypes.Int32);
        var bounds = (BetweenNode)Id.Between(lower, upper).Node;
        Check(bounds.Value == Id.Node && ((ParameterNode)bounds.Lower).Slot != ((ParameterNode)bounds.Upper).Slot,
            "BETWEEN keeps one tested operand and distinct named slots");
        var again = (BetweenNode)Id.NotBetween(lower, lower).Node;
        Check(again.Negated && again.Upper.Equals(again.Lower), "Repeated slot identity");

        var ageSet = Age.NotIn(new int?[] { 1, null });
        var list = (InNode)ageSet.Node;
        var listSlot = new ListParam<int?>(list.ListSlot, "list", SqlTypes.NullableInt32);
        Check(list.Negated && ageSet.Captured.GetCapturedElement(listSlot, 2, 1).Value is null,
            "NOT IN keeps the NULL element");
        var one = Users.Column("name", SqlTypes.Text);
        var like = one.Like("O'Reilly!_%", '!');
        var pattern = (LikeNode)like.Node;
        var text = new Param<string>(((ParameterNode)pattern.Pattern).Slot, "pattern", SqlTypes.Text);
        Check(like.Captured.GetCaptured(text).Value == "O'Reilly!_%" && pattern.Escape == '!', "LIKE captures data and structural escape separately");
        foreach (char escape in new[] { '\0', '\uD800' })
        {
            try { _ = one.Like("", escape); throw new Exception("Invalid escape accepted."); }
            catch (ArgumentException e) when ((string?)e.Data["KordaCode"] == "KORM-QUERY-002") { }
        }

        var metadata = SqlTypeDescriptor.FromMetadata(Id.TypeDescriptor.Id, Id.TypeDescriptor.ClrIdentity,
            Id.TypeDescriptor.Nullability, Id.TypeDescriptor.Facets);
        var runtime = (CompareNode)Id.Ge(lower).Node;
        var portable = SqlSemanticBuilder.CheckedCompare(ComparisonKind.Ge, Id.Node, metadata,
            SqlSemanticBuilder.Parameter(lower.Id, metadata), metadata);
        Check(runtime == portable, "Portable and runtime SQL comparison recipes agree");
    }

    private static void FrozenValues()
    {
        int snapshots = 0;
        var binary = SqlTypes.Define(SqlTypes.Binary.Descriptor, (byte[] bytes) => { snapshots++; return (byte[])bytes.Clone(); });
        byte[] mutable = [7];
        var token = ParameterCapture.Capture(binary, mutable);
        mutable[0] = 42;
        var frozen = CompiledSqlValues.FromCaptured(token);
        var frozenSlot = ((ParameterNode)frozen.Node).Slot;
        var handle = new Param<byte[]>(frozenSlot, "frozen", binary);
        Check(frozen.Captured.GetCaptured(handle).Value[0] == 7, "Frozen source bytes");
        var repeated = frozen.Eq(frozen);
        var pair = (CompareNode)repeated.Node;
        Check(pair.Left == pair.Right && repeated.Captured.GetCaptured(handle).Value[0] == 7, "Repeated source identity");
        Check(((ParameterNode)CompiledSqlValues.FromCaptured(token).Node).Slot != frozenSlot, "Independent replay leaves have distinct identities");
        var condition = CompiledSqlValues.In(frozen, [token, token]);
        var list = (InNode)condition.Node;
        var parameter = new ListParam<byte[]>(list.ListSlot, "list", binary);
        Check(ReferenceEquals(condition.Captured.GetCapturedElement(parameter, 2, 0).Value,
            condition.Captured.GetCapturedElement(parameter, 2, 1).Value) && snapshots == 1, "Replay uses frozen list cells");

        foreach (var expr in new[] { CompiledSqlValues.In(frozen, []), CompiledSqlValues.NotIn(frozen, []),
                                     frozen.In(Array.Empty<byte[]>()), frozen.NotIn(Array.Empty<byte[]>()) })
        {
            var empty = (InNode)expr.Node;
            Check(expr.Captured.GetRenderShape().GetList(empty.ListSlot).Count == 0, "Present empty shape survives lowering");
            Failure("KORM-BIND-001", () => ParameterValues.Empty.GetRenderShape().GetList(empty.ListSlot));
        }
        Failure("KORM-BIND-001", () => CompiledSqlValues.In(frozen, default));
        Failure("KORM-BIND-001", () => CompiledSqlValues.FromCaptured(default(CapturedParameter<int>)));
        Failure("KORM-BIND-001", () => CompiledSqlValues.In(Id, [default]));
        var other = SqlTypes.Define<int>(new(new("custom.int"), typeof(int), SqlNullability.NonNull, new()));
        Failure("KORM-BIND-002", () => CompiledSqlValues.In(Id, [ParameterCapture.Capture(other, 1)]));
        var nullableText = Users.Column("name", SqlTypes.NullableText);
        Failure("KORM-BIND-002", () => CompiledSqlValues.In<string?>(nullableText,
            [ParameterCapture.Capture<string?>(SqlTypes.Define<string?>(SqlTypes.Text.Descriptor), "x")]));

        var captureOrder = new List<int>();
        var traced = SqlTypes.Define(SqlTypes.Int32.Descriptor, (int value) => { captureOrder.Add(value); return value; });
        var left = CompiledSqlValues.FromCaptured(ParameterCapture.Capture(traced, 17));
        var right = CompiledSqlValues.FromCaptured(ParameterCapture.Capture(traced, 29));
        var term = right.Subtract(left).Eq(7L);
        var order = (ArithmeticNode)((CompareNode)term.Node).Left;
        Check(((CastNode)order.Left).Value == right.Node && ((CastNode)order.Right!).Value == left.Node &&
            captureOrder.SequenceEqual([17, 29]), "SQL operand order can differ from CLR evaluation and never resnapshots");

        int enumerations = 0;
        IEnumerable<byte[]> Source()
        {
            if (++enumerations != 1) throw new Exception("Enumerated twice");
            yield return mutable;
            mutable[0] = 66;
            yield return mutable;
        }
        var ordinary = frozen.In(Source());
        var ordinarySlot = new ListParam<byte[]>(((InNode)ordinary.Node).ListSlot, "list", binary);
        Check(ordinary.Captured.GetCapturedElement(ordinarySlot, 2, 0).Value[0] == 42 &&
              ordinary.Captured.GetCapturedElement(ordinarySlot, 2, 1).Value[0] == 66 && snapshots == 3, "Capture before advancing enumeration");
    }

    private static void ArithmeticAndFunctions()
    {
        Field<long> plus = Id.Add(1);
        Field<long?> nullable = Age.Add(1);
        Field<double> product = Sql.Literal(2f, SqlTypes.Float32).Multiply(1f);
        Check(plus.Node is ArithmeticNode { Left: CastNode, Right: CastNode, ConversionId: null } &&
            plus.TypeDescriptor == SqlTypes.Int64.Descriptor && nullable.TypeDescriptor == SqlTypes.NullableInt64.Descriptor &&
            product.Type == SqlTypes.Float64, "Widen operands before arithmetic");
        var divide = (ArithmeticNode)Sql.Literal(-7, SqlTypes.Int32).IntegerDivide(0).Node;
        Check(divide.Operation == ArithmeticKind.IntegerDivide && divide.Right is CastNode { Value: ParameterNode } &&
            divide.ResultType == SqlTypes.NullableInt64.Descriptor, "Native division preserves zero divisor");
        Check(Id.Modulo(-3).Node is ArithmeticNode { Operation: ArithmeticKind.Modulo }, "Native modulo");
        var dec = SqlTypes.Define<decimal>(SqlTypes.Decimal.Descriptor with { Facets = new(Precision: 12, Scale: 3) });
        var money = Users.Column("money", dec);
        Check(money.Multiply(1.2m).TypeDescriptor.Facets == new TypeFacets(), "Arithmetic result has no guessed scale");
        var text = Users.Column("text", SqlTypes.NullableText);
        Check(text.ConcatNullable("x").TypeDescriptor.Nullability == SqlNullability.Nullable &&
            text.LengthNullable().Type == SqlTypes.NullableInt64, "Nullable text result");
        Check(Sql.Count().Node is FunctionNode { Arguments.Length: 0, ConversionId: null } &&
              Sql.CountDistinct(Id).Node is FunctionNode { Distinct: true, Arguments.Length: 1 }, "COUNT argument roles");
        Check(SqlSemanticBuilder.EffectiveConversion(Sql.Sum(Age).Node) == "aggregate.int-sum.decimal" &&
              SqlSemanticBuilder.EffectiveConversion(Sql.Sum(money).Node) == "aggregate.decimal-sum.decimal" &&
              SqlSemanticBuilder.EffectiveConversion(Sql.Avg(money).Node) == "aggregate.numeric-avg.decimal" &&
              SqlSemanticBuilder.EffectiveConversion(Sql.Sum(product).Node) == "aggregate.floating.double", "Aggregate reader conversions");
        Check(Age.Coalesce(1).TypeDescriptor == SqlTypes.Int32.Descriptor && Id.NullIf(Id).TypeDescriptor == SqlTypes.NullableInt32.Descriptor,
            "Null helpers carry their declared SQL nullability");
        Failure("KORM-TYPE-003", () => Sql.Coalesce(Sql.Sum(Age), Users.Column("d", SqlTypes.NullableDecimal)));
        Failure("KORM-TYPE-003", () => Age.Cast(SqlTypes.Int16));
        Check(Sql.Literal(uint.MaxValue).Cast(SqlTypes.Text).Type == SqlTypes.Text &&
            Sql.Value(1.25, SqlTypes.Float64).Cast(SqlTypes.NullableText).Type == SqlTypes.NullableText,
            "Numeric SQL casts keep the requested text result descriptor");
        Failure("KORM-TYPE-003", () => Age.Cast(SqlTypes.Text));
        Failure("KORM-TYPE-004", () => Sql.Literal(new byte[] { 49 }, SqlTypes.Binary).Cast(SqlTypes.Text));
        var domain = SqlTypes.Define<int>(new(new("account.id"), typeof(int), SqlNullability.NonNull, new()));
        Failure("KORM-TYPE-003", () => Id.Eq(Users.Column("account", domain)));
        Failure("KORM-TYPE-004", () => Users.Column("account", domain).Add(1));
        var numericDomain = SqlTypes.Define<int>(SqlTypes.Int32.Descriptor with { Facets = new(Domain: "account_id") });
        Failure("KORM-TYPE-004", () => Users.Column("account", numericDomain).Cast(SqlTypes.Text));
    }

    private static void CasesAndRows()
    {
        var simple = Sql.Case(Age, SqlTypes.Int32).When((int?)null, 1).Else(2);
        var simpleNode = (CaseNode)simple.Node;
        Check(simpleNode is { CaseKind: CaseKind.Simple, Branches.Length: 1 } && simpleNode.Operand == Age.Node &&
            simpleNode.Branches[0].Test is ParameterNode, "Simple CASE NULL uses ordinary equality");
        var open = Sql.Case(SqlTypes.Int32);
        Failure("KORM-QUERY-002", () => open.End());
        var first = open.When(Sql.True(), Id);
        Check(first.End().TypeDescriptor == SqlTypes.NullableInt32.Descriptor &&
            ((CaseNode)first.When(Sql.Unknown(), 2).Else(0).Node).Branches.Length == 2 && first.Node.Branches.Length == 1,
            "Persistent CASE without ELSE is nullable");
        var narrowed = Id.Cast(SqlTypes.Int16);
        var usual = Users.Column("s", SqlTypes.Int16);
        var alias = narrowed.As("small");
        Check(SqlSemanticBuilder.EffectiveConversion(alias.Node) == "cast.int16.checked", "Alias preserves conversion");
        Check(SqlSemanticBuilder.EffectiveConversion(Id.Cast(SqlTypes.Int32).Node) == "cast.int32.checked", "Checked Int32 reader");
        Failure("KORM-TYPE-003", () => Sql.Case(SqlTypes.Int16).When(Sql.True(), narrowed).Else(usual));
        var lhs = Sql.Row(narrowed, Id);
        var error = Failure("KORM-TYPE-003", () => lhs.Eq(Sql.Row(usual, Id)));
        Check(error.ExpressionPath == "Row.Items[0].ConversionId", "Per-component conversion path");
        Failure("KORM-TYPE-003", () => lhs.Eq(new Row<short, int>(2, 4)));
        Check(lhs.Gt(Sql.Row(alias, Id)).Node is RowCompareNode { Comparison: ComparisonKind.Gt }, "Native lexicographic comparison");
        var mixed = Sql.Row(Sql.Literal((int?)null, SqlTypes.NullableInt32), Id);
        Check(mixed.IsNull().Node is RowNullTestNode { Negated: false } &&
              mixed.IsNotNull().Node is RowNullTestNode { Negated: true } &&
              mixed.IsNull().Not().Node is NotNode { Expression: RowNullTestNode { Negated: false } }, "Row null predicates remain distinct");

        int calls = 0;
        var custom = SqlTypes.Define(SqlTypes.Int32.Descriptor, (int value) => { calls++; return value; });
        var source = Sql.Row(Users.Column("a", custom), Users.Column("b", custom));
        var compare = source.Eq(new Row<int, int>(3, 2));
        var row = ((RowCompareNode)compare.Node).Right;
        var a = new Param<int>(((ParameterNode)row.Items[0]).Slot, "a", custom);
        var b = new Param<int>(((ParameterNode)row.Items[1]).Slot, "b", custom);
        Check(calls == 2 && compare.Captured.GetCaptured(a).Value == 3 && compare.Captured.GetCaptured(b).Value == 2,
            "Typed row values keep source policies and SQL order");

        var one = ScalarQuery<int>(Id);
        Check(Sql.Row(Id).In(one).Node is RowInNode && Id.In(one).Node is InSubqueryNode, "Degree-one subquery takes Query<T>");
        var two = ScalarQuery<Row<int, int>>(Id, Id);
        Check(Sql.Row(Id, Id).NotIn(two).Node is RowInNode { Negated: true }, "Degree-two row subquery");
        Failure("KORM-QUERY-002", () => Id.In(ScalarQuery<int>(Id, Id)));
    }

    private static Query<T> ScalarQuery<T>(params IField[] fields)
    {
        var cols = fields.Select((f, i) => new ResultColumn(i, "c" + i, f.TypeDescriptor)).ToImmutableArray();
        var projection = new Projection<T>(ResultShape.Flat(cols), [..fields]);
        var items = fields.Select((f, i) => new ProjectionItem(((IFieldPayload)f).Node, cols[i].Alias, f.TypeDescriptor)).ToImmutableArray();
        return new(projection, SqlSemanticBuilder.Select(items, Users.Node, [], null, [], null, [], null, [], null,
            null, new(SelectDistinctKind.All, []), [], null), projection.Captured);
    }

    private static void Lowerings()
    {
        var volatileNode = new NamedFunctionNode(new(["random"]), FunctionCategory.Scalar, [], SqlTypes.Int32.Descriptor,
            [], SqlVolatility.Volatile, "random");
        var original = SqlSemanticBuilder.CheckedBetween(volatileNode, Id.TypeDescriptor, Id.Node, Id.TypeDescriptor,
            Id.Node, Id.TypeDescriptor, false);
        Check(ReferenceEquals(original.Value, volatileNode), "Native BETWEEN keeps volatile operand once");
        Failure("KORM-DIALECT-001", () => SqlSemanticBuilder.RequireDuplicable(original.Value, "between.duplicate", Profile));
        Failure("KORM-DIALECT-001", () => SqlSemanticBuilder.RequireDuplicable(Id.IntegerDivide(1).Node, "move.failure", Profile));
        SqlSemanticBuilder.RequireDuplicable(Id.Node, "safe.duplicate", Profile);
        SqlSemanticBuilder.RequireDuplicable(Sql.Scalar(Sql.Select(Sql.Literal(4))).Node, "quantifier.duplicate-comparison", Profile);
        Failure("KORM-DIALECT-001", () => SqlSemanticBuilder.RequireDuplicable(
            Sql.Scalar(Sql.Select(Sql.Literal(4)).UnionAll(Sql.Select(Sql.Literal(5)))).Node, "quantifier.duplicate-comparison", Profile));
        Failure("KORM-DIALECT-001", () => SqlSemanticBuilder.RequireDuplicable(
            Sql.Scalar(Sql.Select(Id.IntegerDivide(0))).Node, "quantifier.duplicate-comparison", Profile));

        foreach (var (outcomes, any, all) in new (bool?[], bool?, bool?)[]
        {
            ([], false, true), ([true], true, true), ([false], false, false), ([null], null, null),
            ([true, null], true, null), ([false, null], null, false), ([true, false, null], true, false)
        })
        {
            foreach (var (quantifier, expected) in new[] { (Quantifier.Any, any), (Quantifier.All, all) })
            {
                var final = SqlSemanticBuilder.QuantifiedTruth(quantifier, new TruthNode(outcomes.Contains(true)),
                    new TruthNode(outcomes.Contains(false)), new TruthNode(outcomes.Contains(null)));
                var result = final.Branches.FirstOrDefault(b => b.Test is TruthNode { Value: true })?.Result ?? final.Else;
                bool? truth = ((LiteralNode)result!).Value switch
                {
                    TypedLiteral.BooleanValue v => v.Value,
                    TypedLiteral.NullValue => null,
                    _ => throw new Exception("Invalid quantified result")
                };
                Check(truth == expected && (truth == true) == (expected == true), "Quantified projection and filter semantics");
            }
        }
        foreach (var id in new[] { AggregateId.JsonArrayAgg, AggregateId.ArrayAgg, AggregateId.MultisetAgg })
            Failure("KORM-DIALECT-001", () => SqlSemanticBuilder.RequireNullIgnoringFilter(id, Profile));
        SqlSemanticBuilder.RequireNullIgnoringFilter(AggregateId.Sum, Profile);
    }
}
