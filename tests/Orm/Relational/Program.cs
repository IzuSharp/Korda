using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Korda.Orm;

internal static partial class Program
{
    private static void Main()
    {
        Require(!RuntimeFeature.IsDynamicCodeSupported, "The consumer must run as Native AOT.");
        Sets();
        Ctes();
        ScalarsAndScope();
        Windows();
        Console.WriteLine("Relational construction, lexical scope, cardinality, window and profile checks passed under Native AOT.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Reject(string code, Action call, string? path = null)
    {
        try { call(); }
        catch (KordaOrmException e) when (e.Code == code && (path is null || e.ExpressionPath == path)) { return; }
        catch (ArgumentException e) when (Equals(e.Data["KordaCode"], code) && path is null) { return; }
        throw new InvalidOperationException("Expected diagnostic " + code + (path is null ? "" : " at " + path));
    }

    private static void RejectFeature(SqlNode node, SqlProfile profile, string operation, string path)
    {
        try { RelationalValidator.ValidateProfile(node, profile); }
        catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-001")
        {
            Require(e.Operation == operation && e.Profile == profile && e.ExpressionPath == path &&
                e.Message == $"Feature '{operation}' is not supported by profile '{profile.Family}'.",
                $"Unexpected {operation} diagnostic at {e.ExpressionPath}: {e.Message}");
            return;
        }
        throw new InvalidOperationException("Expected an unsupported relational feature: " + operation);
    }

    private static Field<int> Number(int value, string alias = "n") => Sql.Literal(value, SqlTypes.Int32).As(alias);
    private static Table TableNamed(string name) => Table.Define(new([name]));
    private static SqlProfile Profile(DatabaseFamily family, string transport = "mysqlconnector.text") =>
        new(family, new Version(1, 0), new Version(2, 0), PlaceholderStyle.Named,
            ImmutableDictionary<string, string>.Empty.Add("command_transport", transport));

    private static void Sets()
    {
        var left = Sql.Select(Number(10)).LimitLiteral(1);
        var middle = Sql.Select(Number(20, "m"));
        var right = Sql.Select(Number(30));
        var nested = middle.Except(right);
        var compound = left.Union(nested).OrderBy(Number(10).Asc()).LimitLiteral(0);
        Require(compound.Node is SetNode { Operation: SetOperationKind.Union, Right: SetNode { Operation: SetOperationKind.Except } },
            "A UNION (B EXCEPT C) must keep its right operand grouped.");
        var root = (SetNode)compound.Node;
        Require(ReferenceEquals(root.Right, nested.Node) && ReferenceEquals(root.Left, left.Node) &&
            root.OrderBy.Length == 1 && ((SelectNode)root.Left).Limit is LiteralNode && compound.Projection.Shape.Columns[0].Alias == "n",
            "Compound tails and aliases belong to the correct query block.");
        QueryValidator.Validate(compound.Node);
        Reject("KORM-QUERY-001", () => compound.Window(Sql.Window().As("w")));

        var one = Sql.SelectDynamic(Number(1));
        Reject("KORM-QUERY-002", () => one.Union(Sql.SelectDynamic(Number(1), Number(2, "b"))));
        Reject("KORM-QUERY-002", () => one.Union(Sql.SelectDynamic(Sql.Literal("1", SqlTypes.Text))));
        var cast = Sql.Select(Number(3).Cast(SqlTypes.Int32));
        Reject("KORM-QUERY-002", () => left.Union(cast), "Set.Columns[0].ConversionId");

        foreach (var (operation, feature) in new[] { (left.IntersectAll(right), "IntersectAll"), (left.ExceptAll(right), "ExceptAll") })
        {
            foreach (var family in Enum.GetValues<DatabaseFamily>())
            {
                var profile = Profile(family);
                if (family == DatabaseFamily.Sqlite)
                    RejectFeature(operation.Node, profile, feature, "Set.Operation");
                else RelationalValidator.ValidateProfile(operation.Node, profile);
            }
        }
        Require(left.Intersect(right).Node is SetNode { Operation: SetOperationKind.Intersect } &&
            left.UnionAll(right).Node is SetNode { Operation: SetOperationKind.UnionAll }, "Set multiplicity must be retained.");
    }

    private static void Ctes()
    {
        var one = Sql.Select(Sql.Literal(1L, SqlTypes.Int64).As("n"));
        int builds = 0;
        CteReference<long>? escaped = null;
        var numbers = Sql.RecursiveCte<long>("numbers", one.Projection.Shape, self =>
        {
            builds++;
            escaped = self;
            var n = self.Column("n", SqlTypes.Int64);
            return one.UnionAll(Sql.Select(n.Add(1L).As("n")).From(self).Where(n.Lt(3L)));
        });
        var use = numbers.As("r");
        var read = Sql.Select(use.Column("n", SqlTypes.Int64)).From(use);
        Require(builds == 1 && numbers.Node.Recursive && numbers.Node.Body is SetNode { Operation: SetOperationKind.UnionAll },
            "RecursiveCte must run its builder once and retain anchor and term.");
        QueryValidator.Validate(read.With(numbers).Node);
        Reject("KORM-SCOPE-001", () => QueryValidator.Validate(read.Node));
        var leaked = escaped!;
        Reject("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(leaked.Column("n", SqlTypes.Int64)).From(leaked).Node));
        Reject("KORM-QUERY-002", () => Sql.RecursiveCte<long>("x", one.Projection.Shape, _ => one));
        Reject("KORM-SCOPE-001", () => Sql.RecursiveCte<long>("x", one.Projection.Shape, self =>
            Sql.Select(self.Column("n", SqlTypes.Int64)).From(self).UnionAll(one)));
        Reject("KORM-QUERY-002", () => Sql.RecursiveCte<long>("x", Sql.Select(Number(0)).Projection.Shape, _ => one));
        var independent = Sql.Cte("later", one);
        var forward = independent.As("f");
        var dependent = Sql.Cte("early", Sql.Select(forward.Column("n", SqlTypes.Int64)).From(forward));
        QueryValidator.Validate(one.With(independent, dependent).Node);
        Reject("KORM-SCOPE-001", () => QueryValidator.Validate(one.With(dependent, independent).Node));
        var hinted = independent.Materialize(CteMaterialization.Materialized);
        Require(independent.Node.Id == hinted.Node.Id && independent.Node.Materialization == CteMaterialization.Default,
            "A materialization snapshot must retain its identity and leave the original declaration intact.");
        Reject("KORM-SCOPE-002", () => one.With(independent, hinted));
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            var tree = one.With(hinted).Node;
            if (family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
                RejectFeature(tree, Profile(family), "Cte.Materialize", "Cte.Materialization");
            else RelationalValidator.ValidateProfile(tree, Profile(family));
        }
    }

    private static void ScalarsAndScope()
    {
        var key = new TableKeyDefinition(["tenant", "id"], false, true);
        var table = Table.Define(new(["items"]), [key]);
        var id = table.Column("id", SqlTypes.Int32);
        var tenant = table.Column("tenant", SqlTypes.Int32);
        var scan = Sql.Select(id).From(table);
        Field<int?> field = Sql.Scalar(scan.Where(Sql.False()));
        Require(field.TypeDescriptor == SqlTypes.NullableInt32.Descriptor &&
            Sql.Scalar(Sql.Select(id.Nullable())).TypeDescriptor == field.TypeDescriptor &&
            Sql.ScalarReference(Sql.Select(Sql.Literal("x", SqlTypes.Text))).TypeDescriptor == SqlTypes.NullableText.Descriptor,
            "Scalar fields from an empty query have a nullable descriptor in all three overloads.");
        Reject("KORM-QUERY-002", () => Sql.Scalar(Sql.Select(id, tenant)));
        Reject("KORM-QUERY-002", () => Sql.Scalar(Sql.Select(Sql.Project<OneColumnDto>(id))));
        var sqlite = Profile(DatabaseFamily.Sqlite);
        Reject("KORM-DIALECT-006", () => RelationalValidator.ValidateProfile(field.Node, sqlite));
        foreach (var family in new[] { DatabaseFamily.PostgreSql, DatabaseFamily.MySql, DatabaseFamily.MariaDb })
            RelationalValidator.ValidateProfile(field.Node, Profile(family));
        foreach (var safe in new[] { scan.LimitLiteral(0), scan.LimitLiteral(1), Sql.Select(Number(7)),
            scan.Where(tenant.Eq(10).And(id.Eq(2))) })
            RelationalValidator.ValidateProfile(Sql.Scalar(safe).Node, sqlite);
        RelationalValidator.ValidateProfile(Sql.Scalar(Sql.Select(Sql.Count()).From(table)).Node, sqlite);
        foreach (var unsafeQuery in new[] { scan, scan.Limit(1), scan.LimitLiteral(2), scan.Where(id.Eq(1)),
                     scan.Where(tenant.Eq(2).Or(id.Eq(1))), scan.Where(tenant.Eq(2).And(id.Eq(id))) })
            Reject("KORM-DIALECT-006", () => RelationalValidator.ValidateProfile(Sql.Scalar(unsafeQuery).Node, sqlite));

        // A UNIQUE key may use BINARY while the column's NOCASE comparison matches both "a" and "A".
        var terms = Table.Define(new(["terms"]), [new(["word"], false, true)]);
        var word = terms.Column("word", SqlTypes.Text);
        var term = Sql.Select(word).From(terms).Where(word.Eq(Sql.Literal("a")));
        var parent = terms.As("parent");
        var correlatedTerm = Sql.Select(word).From(terms).Where(word.Eq(parent.Column("word", SqlTypes.Text)));
        foreach (var lookup in new[] { term, correlatedTerm })
        {
            Reject("KORM-DIALECT-006", () => RelationalValidator.ValidateProfile(Sql.ScalarReference(lookup).Node, sqlite));
            Reject("KORM-DIALECT-006", () => RelationalValidator.ValidateProfile(lookup.IsNull().Node, sqlite));
            RelationalValidator.ValidateProfile(Sql.ScalarReference(lookup.LimitLiteral(1)).Node, sqlite);
        }

        var outer = table.As("outer_values");
        var mixedStorage = scan.Where(tenant.Eq(Sql.Literal(1)).And(id.Eq(outer.Column("id", SqlTypes.Int32))));
        Reject("KORM-DIALECT-006", () => RelationalValidator.ValidateProfile(Sql.Scalar(mixedStorage).Node, sqlite));
        Reject("KORM-DIALECT-006", () => RelationalValidator.ValidateProfile(mixedStorage.IsNull().Node, sqlite));
        RelationalValidator.ValidateProfile(Sql.Scalar(mixedStorage.LimitLiteral(1)).Node, sqlite);

        var optionalKey = Table.Define(new(["optional_keys"]), [new(["id"], false, false)]);
        var optionalId = optionalKey.Column("id", SqlTypes.NullableInt32);
        var optionalRows = Sql.Select(optionalId).From(optionalKey);
        var nullableSlot = Sql.Param("lookup", SqlTypes.NullableInt32);
        Reject("KORM-DIALECT-006", () => RelationalValidator.ValidateProfile(
            Sql.Scalar(optionalRows.Where(optionalId.Eq(nullableSlot))).Node, sqlite));
        RelationalValidator.ValidateProfile(Sql.Scalar(optionalRows.Where(optionalId.Eq(
            Sql.Literal<int?>(3, SqlTypes.NullableInt32)))).Node, sqlite);

        var converted = Sql.Select(id.Cast(SqlTypes.Int16).As("item")).From(table);
        var rebinding = converted.AsTable("d");
        var rebound = rebinding.Column("item", SqlTypes.Int16);
        Require(rebound.Node is ColumnNode { ConversionId: "cast.int16.checked" } col && col.Relation == rebinding.Id,
            "Rebinding a projection must preserve both physical conversion and alias identity.");
        Require(Sql.Scalar(converted).Node is ScalarSubqueryNode { ConversionId: "cast.int16.checked" },
            "A scalar result must keep the projection's conversion.");
        var cte = Sql.Cte("c", converted).As("x");
        Require(cte.Column("item", SqlTypes.Int16).Node is ColumnNode { ConversionId: "cast.int16.checked" }, "CTE conversion lost.");

        var correlated = Sql.Select(id).AsTable("correlated");
        QueryValidator.Validate(Sql.Select(id).From(table).Join(correlated, Sql.True(), JoinKind.LateralInner).Node);
        Reject("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(id).From(table).Join(correlated, Sql.True()).Node));
        QueryValidator.Validate(Sql.Select(id).From(table).Where(Sql.Exists(Sql.Select(id))).Node);
        var rhs = table.As("rhs");
        var rhsId = rhs.Column("id", SqlTypes.Int32);
        foreach (var kind in new[] { JoinKind.LeftSemi, JoinKind.LeftAnti })
        {
            QueryValidator.Validate(Sql.Select(id).From(table).Join(rhs, rhsId.Eq(id), kind).Node);
            Reject("KORM-SCOPE-001", () => QueryValidator.Validate(Sql.Select(rhsId).From(table).Join(rhs, rhsId.Eq(id), kind).Node));
        }
    }

    private readonly record struct OneColumnDto(int Value);
}
