using System.Collections.Immutable;
using System.Runtime.CompilerServices;
using Korda.Orm;

internal static partial class Program
{
    private static readonly Table Users = Table.Define(new(["users"]), [new(["id"], true, true)]);
    private static readonly Field<long> Id = Users.Column("id", SqlTypes.Int64);
    private static readonly Field<long> Score = Users.Column("score", SqlTypes.Int64);
    private static readonly Field<string> Name = Users.Column("name", SqlTypes.Text);
    private static readonly Table Other = Users.As("other");
    private static readonly Condition Yes = new(SqlSemanticBuilder.Truth(true), ParameterValues.Empty);

    public static void Main()
    {
        Check(!RuntimeFeature.IsDynamicCodeSupported, "Native AOT execution");
        InsertRows();
        OldRowAndFilters();
        AssignmentNames();
        PostgreSqlIdentifiers();
        Conflicts();
        ReturningAndCtes();
        Console.WriteLine("Typed DML, capture order, query scopes and profile validation passed.");
    }

    private static void InsertRows()
    {
        IField[] targets = [Id, Name, Score];
        var empty = Sql.InsertInto(Users, targets);
        targets[0] = Name;
        var p = Sql.Value(1L, SqlTypes.Int64);
        var q = Sql.Value(2L, SqlTypes.Int64);
        var firstName = Sql.Value("one", SqlTypes.Text);
        var secondName = Sql.Value("two", SqlTypes.Text);
        IField[] row = [p, firstName, q];
        var single = empty.Values(row);
        row[1] = secondName;
        var repeated = single.Values<long, string, long>(q, secondName, p);
        var insert = (InsertNode)repeated.Node;
        var rows = ((ValuesSource)insert.Source!).Rows;
        Check(((InsertNode)empty.Node).Source is null && ((ValuesSource)((InsertNode)single.Node).Source!).Rows.Length == 1,
            "prior builders are immutable");
        Check(insert.Columns[0].Name.Segments[0] == "id" && rows.Length == 2, "copied target list");
        var occurrences = rows.SelectMany(r => r).Cast<ParameterNode>().Select(n => n.Slot);
        Check(occurrences.SequenceEqual(new[] { Slot(p), Slot(firstName), Slot(q), Slot(q), Slot(secondName), Slot(p) }),
            "row-major parameter occurrences including repeated slots");
        var firstSlot = new Param<string>(Slot(firstName), "read", SqlTypes.Text);
        Check(repeated.Captured.GetCaptured(firstSlot).Value == "one", "captured value survived caller mutation");

        // A compiler already has erased expression/type arrays. Both entry points share the row checks and construction.
        var compiler = SqlSemanticBuilder.AppendInsertRow((InsertNode)single.Node, [q.Node, secondName.Node, p.Node],
            [q.TypeDescriptor, secondName.TypeDescriptor, p.TypeDescriptor]);
        Check(((ValuesSource)compiler.Source!).Rows.SelectMany(r => r).SequenceEqual(rows.SelectMany(r => r)),
            "runtime and non-generic semantic builder parameter order");
        Validate(repeated);
        Fails("KORM-QUERY-002", () => Validate(empty));
        Fails("KORM-QUERY-002", () => empty.Values());
        Fails("KORM-QUERY-002", () => empty.Values(p));
        Fails("KORM-QUERY-002", () => Sql.InsertInto(Users, Id, Users.Column("id", SqlTypes.Int64)));
        Fails("KORM-QUERY-002", () => Sql.InsertInto(Users, Other.Column("id", SqlTypes.Int64)));
        Fails("KORM-QUERY-002", () => Sql.InsertInto(Users, p));
        Fails("KORM-QUERY-002", () => empty.DefaultValues());
        Fails("KORM-QUERY-002", () => repeated.FromSelect(Sql.Select(Id)));
        Fails("KORM-QUERY-002", () => Sql.InsertInto(Users, Name).FromSelect(Sql.Select(Id)));
        var domain = SqlTypes.Define<long>(new(new("account_id"), typeof(long), SqlNullability.NonNull, new(Domain: "account")), SqlTypes.Int64);
        Fails("KORM-QUERY-002", () => Sql.InsertInto(Users, Id).FromSelect(Sql.Select(Users.Column("x", domain))));
        Fails("KORM-QUERY-002", () => Sql.Set(Id, Sql.Value(1L, domain)));
        Validate(Sql.InsertInto(Users).DefaultValues());
        Fails("KORM-QUERY-002", () => Sql.InsertInto(Users).DefaultValues().Values(p));
        Fails("KORM-SCOPE-001", () => Validate(Sql.InsertInto(Users, Id).Values(Sql.Excluded(Id))));
    }

    private static void OldRowAndFilters()
    {
        var original = Sql.Update(Users);
        var increment = Sql.Value(1L, SqlTypes.Int64);
        var bumped = new Field<long>(SqlTypes.Int64,
            SqlSemanticBuilder.Arithmetic(ArithmeticKind.Add, Score.Node, increment.Node,
                Score.TypeDescriptor, null), increment.Captured);
        var update = original.Set(Score, bumped).AllRows();
        Validate(update);
        Profile(update.Node, DatabaseFamily.MySql);
        var rhs = (ArithmeticNode)((UpdateNode)update.Node).Assignments[0].Value;
        Check(rhs.Left == Score.Node, "self assignment reads the original column");
        Fails("KORM-QUERY-002", () => update.Set(Users.Column("score", SqlTypes.Int64), 9L));
        Fails("KORM-QUERY-002", () => original.Set(Other.Column("score", SqlTypes.Int64), 3L));
        Fails("KORM-QUERY-003", () => Validate(original.Set(Score, Id)));
        Fails("KORM-QUERY-003", () => Validate(Sql.DeleteFrom(Users)));
        Fails("KORM-QUERY-002", () => Validate(original.AllRows()));
        var filtered = update.Where(Yes);
        Check(((UpdateNode)filtered.Node) is { Where: TruthNode, AllowAllRows: false } &&
            ((UpdateNode)filtered.AllRows().Node) is { Where: null, AllowAllRows: true }, "UPDATE filters replace");
        var delete = Sql.DeleteFrom(Users).Where(Yes).AllRows();
        Check(((DeleteNode)delete.Node) is { Where: null, AllowAllRows: true } &&
            ((DeleteNode)delete.Where(Yes).Node) is { Where: TruthNode, AllowAllRows: false }, "DELETE filters replace");
        Validate(delete);
        var swap = original.Set(Id, Score).Set(Score, Id).AllRows();
        Validate(swap);
        Profile(swap.Node, DatabaseFamily.PostgreSql);
        foreach (var family in new[] { DatabaseFamily.MySql, DatabaseFamily.MariaDb })
            Fails("KORM-DIALECT-007", () => Profile(swap.Node, family));

        var from = original.Set(Score, Other.Column("score", SqlTypes.Int64)).AllRows().From(Other);
        Validate(from);
        Fails("KORM-SCOPE-001", () => Validate(from.From()));
        Fails("KORM-SCOPE-002", () => Validate(from.From(Other, Other)));
        var usingSource = delete.Using(Other);
        Validate(usingSource);
        Fails("KORM-DIALECT-001", () => Profile(usingSource.Node, DatabaseFamily.Sqlite));
    }

    private static void Conflicts()
    {
        var insert = Sql.InsertInto(Users, Id).Values(Sql.Value(1L, SqlTypes.Int64));
        var excluded = Sql.Set(Name, Sql.Excluded(Name));
        var update = insert.OnConflict(Id).TargetWhere(Yes).DoUpdate(excluded).ConflictUpdateWhere(Yes);
        Validate(update);
        Profile(update.Node, DatabaseFamily.PostgreSql);
        Profile(update.Node, DatabaseFamily.Sqlite);
        Check(((InsertNode)update.Node).Conflict!.Assignments[0].Value is ExcludedNode { Target: var id } &&
            id == Users.Id, "excluded keeps target identity");
        Fails("KORM-QUERY-002", () => insert.OnConflict());
        Fails("KORM-QUERY-002", () => insert.OnConflict(Id, Id));
        var upperId = Users.Column("ID", SqlTypes.Int64);
        Profile(insert.OnConflict(upperId).DoNothing().Node, DatabaseFamily.Sqlite);
        Fails("KORM-DIALECT-004", () => Profile(insert.OnConflict(upperId).DoNothing().Node, DatabaseFamily.PostgreSql));
        Fails("KORM-QUERY-002", () => Profile(insert.OnConflict(Id, upperId).DoNothing().Node, DatabaseFamily.Sqlite));

        var composite = Table.Define(new(["names"]), [new(["id", "é"], true, true)]);
        var number = composite.Column("ID", SqlTypes.Int64);
        var accented = composite.Column("é", SqlTypes.Int64);
        var accentedUpper = composite.Column("É", SqlTypes.Int64);
        var pair = Sql.InsertInto(composite, number, accented).Values(Sql.Value(1L, SqlTypes.Int64), Sql.Value(2L, SqlTypes.Int64));
        Profile(pair.OnConflict(accented, number).DoNothing().Node, DatabaseFamily.Sqlite);
        Fails("KORM-DIALECT-004", () => Profile(pair.OnConflict(accentedUpper, number).DoNothing().Node, DatabaseFamily.Sqlite));

        Fails("KORM-QUERY-002", () => insert.OnConflict(Id).DoUpdate());
        Fails("KORM-QUERY-002", () => insert.OnConflict(Id).DoUpdate(excluded, excluded));
        Fails("KORM-QUERY-002", () => update.OnAnyUniqueKey());
        Fails("KORM-QUERY-002", () => insert.OnAnyUniqueKey().TargetWhere(Yes));
        Fails("KORM-QUERY-002", () => insert.OnConflictConstraint(new(["users_pk"])).TargetWhere(Yes));
        Fails("KORM-QUERY-002", () => insert.OnConflictConstraint(new(["schema", "users_pk"])));
        Fails("KORM-QUERY-002", () => insert.OnConflict(Id).DoNothing().ConflictUpdateWhere(Yes));
        Fails("KORM-SCOPE-001", () => Validate(insert.OnConflict(Id).DoUpdate(
            Sql.Set(Name, Sql.Excluded(Other.Column("name", SqlTypes.Text))))));
        Fails("KORM-SCOPE-001", () => Validate(Sql.Update(Users).Set(Name, Sql.Excluded(Name)).AllRows()));
        Fails("KORM-DIALECT-004", () => Profile(insert.OnConflict(Name).DoNothing().Node, DatabaseFamily.Sqlite));
        Fails("KORM-DIALECT-004", () => Profile(insert.OnConflictConstraint(new(["pk"])).DoNothing().Node, DatabaseFamily.Sqlite));
        var any = insert.OnAnyUniqueKey().DoUpdate(excluded);
        Profile(any.Node, DatabaseFamily.MySql);
        Profile(any.Node, DatabaseFamily.MariaDb);
        Fails("KORM-DIALECT-004", () => Profile(any.Node, DatabaseFamily.PostgreSql));
        Fails("KORM-DIALECT-004", () => Profile(update.Node, DatabaseFamily.MySql));
        var source = Sql.InsertInto(Users, Id).FromSelect(Sql.Select(Id).From(Users));
        var sourceUpsert = source.OnAnyUniqueKey().DoUpdate(excluded);
        Fails("KORM-DIALECT-004", () => Profile(sourceUpsert.Node, DatabaseFamily.MySql));
        Profile(sourceUpsert.Node, DatabaseFamily.MariaDb);
    }

    private static void ReturningAndCtes()
    {
        var insert = Sql.InsertInto(Users, Id).Values(Sql.Value(20L, SqlTypes.Int64));
        var projected = Sql.Project<User>(Id, Name);
        var returning = insert.Returning(projected);
        DmlValidator.Validate(returning.Node, [], "Insert");
        Check(returning.Projection == projected && ((InsertNode)returning.Node).Returning!.Items
            .Select(item => item.Alias).SequenceEqual(["id", "name"]), "exact returning shape");
        Fails("KORM-DIALECT-005", () => Profile(returning.Node, DatabaseFamily.MySql));
        Profile(returning.Node, DatabaseFamily.MariaDb);
        var delete = Sql.DeleteFrom(Users).Where(Yes).Returning(projected);
        Profile(delete.Node, DatabaseFamily.MariaDb);
        Fails("KORM-DIALECT-005", () => Profile(Sql.DeleteFrom(Users).Using(Other).AllRows().Returning(projected).Node,
            DatabaseFamily.MariaDb));

        var score = Sql.Value(30L, SqlTypes.Int64);
        var result = Sql.Value("returned", SqlTypes.Text);
        var update = Sql.Update(Users).Set(Score, score).AllRows().Returning(Sql.Project<string>(result));
        var capturedScore = new Param<long>(Slot(score), "read", SqlTypes.Int64);
        var capturedResult = new Param<string>(Slot(result), "read", SqlTypes.Text);
        Check(update.Captured.GetCaptured(capturedScore).Value == 30L &&
            update.Captured.GetCaptured(capturedResult).Value == "returned", "assignment and projection sidecars");
        Fails("KORM-DIALECT-005", () => Profile(update.Node, DatabaseFamily.MariaDb));

        var cte = Sql.Cte("changed", returning);
        Check(cte.Node.Body == returning.Node && cte.Node.Columns == returning.Projection.Shape &&
            !cte.Node.Recursive && cte.Node.Materialization == CteMaterialization.Default, "returning CTE shape");
        var outer = Sql.DeleteFrom(Users).With(cte).AllRows();
        Validate(outer);
        Profile(outer.Node, DatabaseFamily.PostgreSql);
        foreach (var family in new[] { DatabaseFamily.Sqlite, DatabaseFamily.MySql, DatabaseFamily.MariaDb })
            Fails("KORM-DIALECT-001", () => Profile(outer.Node, family));
        var duplicate = Sql.Cte("changed", delete);
        Fails("KORM-SCOPE-002", () => outer.With(duplicate));
        var nested = Sql.DeleteFrom(Users).With(Sql.Cte("nested", returning.With(cte))).AllRows();
        Fails("KORM-DIALECT-001", () => Profile(nested.Node, DatabaseFamily.PostgreSql));

        var otherName = Other.Column("name", SqlTypes.Text);
        var foreignReturning = Sql.Update(Users).Set(Name, otherName).From(Other).AllRows()
            .Returning(Sql.Project<string>(otherName));
        Fails("KORM-DIALECT-005", () => Profile(foreignReturning.Node, DatabaseFamily.Sqlite));
    }

    private static SlotId Slot<T>(Field<T> value) => ((ParameterNode)value.Node).Slot;
    private static void Validate(Mutation command) => DmlValidator.Validate(command.Node, [], command.Node.Kind.ToString());
    private static void Profile(SqlNode node, DatabaseFamily family) =>
        DmlValidator.ValidateProfile(node, new SqlProfile(family, new(1, 0), new(2, 0), PlaceholderStyle.Numbered,
            ImmutableDictionary<string, string>.Empty));

    private static void Fails(string expected, Action action)
    {
        try { action(); }
        catch (KordaOrmException error) when (error.Code == expected) { return; }
        catch (ArgumentException error) when (Equals(error.Data["KordaCode"], expected)) { return; }
        throw new InvalidOperationException("Expected " + expected);
    }

    private static void Check(bool passed, string message)
    {
        if (!passed) throw new InvalidOperationException(message);
    }

    private sealed record User(long Id, string Name);
}
