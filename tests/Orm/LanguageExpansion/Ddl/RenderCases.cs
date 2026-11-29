using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Korda.Orm;

internal static partial class RenderCases
{
    private static SqlName N(string x) => new([x]);
    private static void DeclaredQueryCases()
    {
        var pg = new Writer(DatabaseFamily.PostgreSql).Profile;
        var mysql = new Writer(DatabaseFamily.MySql).Profile;
        var outer = Table.Define(N("source"));
        var witness = Sql.Value(19L).As("n");
        var shape = Sql.Project<long>(witness);
        var value = Sql.Value(7L);
        var query = Sql.ResultQuery(pg, "SELECT {0} AS n UNION ALL SELECT {0} AS n", shape, SqlTemplatePart.From(value));
        QueryValidator.Validate(query.Node);
        if (query.Node is not SqlFragmentQueryNode raw || !ReferenceEquals(raw.Shape, shape.Shape) ||
            query.Projection.Fields[0] is not Field<long> { Node: ColumnNode { Name.Segments: ["n"] } } rebound ||
            !ReferenceEquals(rebound.Captured, ParameterValues.Empty) || !ReferenceEquals(query.Captured, value.Captured) ||
            ReferenceEquals(witness, rebound) || SqlSemanticBuilder.QueryOutputs(raw)[0].Alias != "n")
            throw new InvalidOperationException("Declared result metadata or captures changed.");
        var writer = new Writer(DatabaseFamily.PostgreSql, true);
        SqlFragmentWriter.WriteQuery(raw, writer);
        if (writer.Sql != "SELECT $1 AS n UNION ALL SELECT $2 AS n" ||
            writer.Occurrences.Count != 2 || writer.Occurrences.Any(slot => slot != ((ParameterNode)value.Node).Slot))
            throw new InvalidOperationException("Declared query lost lexical parameter order or visited a projection witness.");
        var foreign = outer.Column("n", SqlTypes.Int64);
        QueryValidator.Validate(Sql.Fragment(pg, "WITH a AS (SELECT 'INTO;' AS s) SELECT 7 AS n /* INTO */")
            .AsQuery(Sql.Project<long>(foreign)).Node);
        QueryValidator.Validate(Sql.Fragment(pg, "WITH a AS (SELECT 7 AS n) SELECT n FROM a FOR UPDATE").AsQuery(shape).Node);
        var reference = Sql.Fragment(pg, "SELECT {0} AS n", SqlTemplatePart.From(foreign)).AsQuery(shape);
        RejectQuery(() => QueryValidator.Validate(reference.Node), "KORM-SCOPE-001");
        RejectQuery(() => Sql.Fragment(pg, "UPDATE a SET n = 7").AsQuery(shape), "KORM-QUERY-002");
        foreach (var sql in new[] { "WITH a AS (DELETE FROM t RETURNING n) SELECT n FROM a",
            "WITH a AS (SELECT 1) SELECT * INTO destination FROM a", "SELECT 1; SELECT 2", "SELECT 1 INTO OUTFILE 'a'" })
            RejectQuery(() => Sql.CreateView("v").As(pg, sql, shape), "KORM-QUERY-002");
        RejectQuery(() => Sql.CreateView("v").As(mysql, "SELECT 1 /*! INTO @n */", shape), "KORM-QUERY-002");
        RejectQuery(() => Sql.CreateView("v").As(mysql, "SELECT 1 /*M! INTO @n */", shape), "KORM-QUERY-002");
        RejectQuery(() => Sql.Fragment(pg, "SELECT 'unterminated").AsQuery(shape), "KORM-MODEL-001");
        RejectQuery(() => SqlFragmentWriter.WriteQuery(raw, new Writer(DatabaseFamily.Sqlite)), "KORM-DIALECT-001");
        var wrong = Sql.CreateView("v").As(Sql.Fragment(mysql, "SELECT 7 AS n"), shape).ToCommand();
        var w = new Writer(DatabaseFamily.PostgreSql);
        RejectQuery(() => DdlStatementRenderer.TryWrite(wrong.Node, w), "KORM-DIALECT-001");
        if (w.Sql.Length != 0) throw new InvalidOperationException("A mismatched view wrote a SQL prefix.");
        Reject(DatabaseFamily.PostgreSql, Sql.CreateView("v").As(query).ToCommand().Node);
        var derived = query.AsTable("q");
        QueryValidator.Validate(Sql.Select(derived.Column("n", SqlTypes.Int64)).From(derived).Node);
    }

    private static void RejectQuery(Action action, string code)
    {
        try { action(); }
        catch (KordaOrmException e) when (e.Code == code) { return; }
        throw new InvalidOperationException("Expected " + code);
    }

    private static SqlNode RoutineComment()
    {
        RoutineParameterMetadata[] args = [
            new(N("x"), SqlTypes.Int64.Descriptor, RoutineParameterMode.Input, false, false),
            new(N("label"), SqlTypes.Text.Descriptor, RoutineParameterMode.Output, false, false)
        ];
        var table = Table.Define(new(["a", "source"]), [new(["id"], true, true)]);
        table = table.WithColumns(table.Column("id", SqlTypes.Int64)).WithFinalRowImage(true, false);
        var other = Table.Define(new(["b", "source"]));
        var field = other.Column("id", SqlTypes.Int64, "qualified.role");
        var original = Sql.CommentOnTable(table).WithComment(Sql.Comment(""));
        var mixed = original.WithFunction(N("ddl_routine")).WithProcedure(N("proc")).WithField(field)
            .WithObjectType(SqlCommentObjectType.Function).WithParameters(args);
        if (!ReferenceEquals(mixed.GetTable()?.Node, table.Node) || mixed.GetFunction()?.Segments[0] != "ddl_routine" ||
            mixed.GetProcedure()?.Segments[0] != "proc" || mixed.GetField()?.Field?.ConversionId != "qualified.role" ||
            mixed.GetField()?.Name.Segments is not ["b", "source", "id"] || original.GetComment()?.Text != "" ||
            original.GetField() is not null || mixed.GetParameters().Length != 2 || !mixed.WithIsView(true).GetIsView() ||
            mixed.WithIsView(false).GetObjectType() is not null || !mixed.WithIsMaterializedView(true).GetIsMaterializedView() ||
            mixed.WithIsMaterializedView(false).GetObjectType() != SqlCommentObjectType.Table)
            throw new InvalidOperationException("Independent comment operands or metadata changed.");
        const DatabaseFamily pg = DatabaseFamily.PostgreSql;
        Expect(pg, mixed.ToCommand().Node, "COMMENT ON TABLE \"a\".\"source\" IS ''");
        Expect(pg, mixed.WithTable(null).WithComment(null).ToCommand().Node, "COMMENT ON COLUMN \"b\".\"source\".\"id\" IS NULL");
        RejectQuery(() => mixed.WithField(other.As("alt").Column("id", SqlTypes.Int64)), "KORM-SCOPE-001");
        RejectQuery(() => original.WithTable(null).ToCommand(), "KORM-QUERY-002");
        var comment = mixed.WithTable(null).WithField(null).WithComment(Sql.Comment("ordered roles")).ToCommand();
        if (comment.Node.Actions is not [CommentOn { RoutineParameters:
            [{ Mode: DdlParameterMode.Input }, { Mode: DdlParameterMode.Output, Name.Segments: ["label"] }] }])
            throw new InvalidOperationException("Routine parameter declaration lost.");
        return comment.Node;
    }

    private static SqlNode[] DomainCommands()
    {
        var value = Sql.Value(SqlTypes.Int64);
        var positive = value.Gt(Sql.Literal(0L));
        var small = value.Lt(Sql.Literal(9L));
        return [
            Sql.CreateDomain("ddl_amount").As(SqlTypes.Int64)
                .Constraint(Sql.Constraint("positive").Check(positive.And(positive))).ToCommand().Node,
            Sql.AlterDomain(N("ddl_amount"), SqlTypes.Int64)
                .Add(Sql.Constraint("small").Check(small)).ToCommand().Node
        ];
    }

    private static void SequenceModel()
    {
        var witness = Sql.Value((short)22, SqlTypes.Int16);
        var declaration = Sql.Sequence(N("qom_seq"), SqlTypes.Int16).WithOptions(start: witness, cycle: true);
        var original = Sql.CreateSequence(declaration).StartWith(3).WithIfNotExists(true);
        if (!ReferenceEquals(original.GetSequence(SqlTypes.Int16), declaration) ||
            !ReferenceEquals(original.GetSequence(SqlTypes.Int16).StartWith, witness) ||
            !ReferenceEquals(original.ToCommand().Captured, ParameterValues.Empty))
            throw new InvalidOperationException("A sequence declaration leaked a witness or lost its schema metadata.");
        var two = Sql.Literal((short)2);
        var create = original.WithNoMinValue(true).WithMinValue(two).WithNoCache(true).WithCache(two).WithCycle(false);
        if (!create.GetNoMinValue() || !create.GetNoCache() || !ReferenceEquals(create.GetMinValue()!.Node, two.Node) ||
            !ReferenceEquals(create.GetCache()!.Node, two.Node) || create.WithMinValue(null).GetMinValue() is not null ||
            create.WithMinValue(null).GetNoMinValue() != true || original.GetMinValue() is not null ||
            create.GetCycle() != false || create.WithCycle(null).GetCycle() is not null)
            throw new InvalidOperationException("Independent sequence flags changed.");
        var asInt = create.WithDataType(SqlTypes.Int32.Descriptor);
        if (asInt.GetDataType() != SqlTypes.Int32.Descriptor || asInt.WithDataType(null).GetDataType() is not null)
            throw new InvalidOperationException("Sequence AS type was not independently replaceable.");
        RejectQuery(() => create.WithDataType(SqlTypes.Text.Descriptor), "KORM-QUERY-002");
        RejectQuery(() => create.GetSequence(SqlTypes.Int32), "KORM-QUERY-002");
        var capt = Sql.Value((short)17, SqlTypes.Int16);
        var alter = Sql.AlterSequence(declaration).WithRestartWith(capt).WithRestart(true).WithNoCache(true);
        if (alter.GetRestartWith()?.AsField(SqlTypes.Int16).Node != capt.Node || !alter.GetRestart() ||
            !ReferenceEquals(alter.ToCommand().Captured, ParameterValues.Empty) ||
            ReferenceEquals(alter.WithRestart(false).ToCommand().Captured, ParameterValues.Empty))
            throw new InvalidOperationException("A suppressed restart value leaked into the command or disappeared from the declaration.");
        if (!ReferenceEquals(alter.Node, alter.ToCommand().Node) || !ReferenceEquals(alter.Captured, alter.ToCommand().Captured))
            throw new InvalidOperationException("Completing the sequence changed the active node or captures.");
        Expect(DatabaseFamily.PostgreSql, alter.ToCommand().Node, "ALTER SEQUENCE \"qom_seq\" RESTART CACHE 1");
        Expect(DatabaseFamily.MariaDb, alter.ToCommand().Node, "ALTER SEQUENCE `qom_seq` RESTART NOCACHE");
        var renamed = alter.WithRenameTo(new(["other", "new_name"]));
        if (renamed.GetRenameTo()?.Segments[^1] != "new_name" || !renamed.GetNoCache() ||
            !ReferenceEquals(renamed.ToCommand().Captured, ParameterValues.Empty) || renamed.WithRenameTo(null).GetRenameTo() is not null)
            throw new InvalidOperationException("A sequence rename discarded a distinct operand.");
        Expect(DatabaseFamily.PostgreSql, renamed.ToCommand().Node, "ALTER SEQUENCE \"qom_seq\" RENAME TO \"new_name\"");
        Expect(DatabaseFamily.MariaDb, renamed.ToCommand().Node, "ALTER TABLE `qom_seq` RENAME TO `new_name`");
        var replacement = Sql.Sequence(N("other_seq"), SqlTypes.Int16).WithOptions(increment: two);
        if (!ReferenceEquals(Sql.DropSequence(declaration).WithIfExists(true).WithSequence(replacement).GetSequence(SqlTypes.Int16), replacement) ||
            !ReferenceEquals(renamed.WithSequence(replacement).GetSequence(SqlTypes.Int16), replacement))
            throw new InvalidOperationException("A replacement sequence lost its declaration.");
        RejectQuery(() => alter.WithSequence(Sql.Sequence(N("long_seq"), SqlTypes.Int64)), "KORM-QUERY-002");
        RejectQuery(() => Sql.AlterSequence(declaration).WithRestart(false).ToCommand(), "KORM-QUERY-002");
    }

    private static SqlNode[] IndexModel(DatabaseFamily family)
    {
        var table = Table.Define(N("ddl_index_model"));
        var a = table.Column("a", SqlTypes.Int64, "index-column");
        var c = table.Column("c", SqlTypes.Int64, "include-column");
        var basis = Sql.CreateIndex("old").WithIndex(Sql.Index(N("ddl_mixed"))).WithTable(table);
        var model = basis.WithOn([SqlIndexKey.From(new SortField(a, SortDirection.Descending, NullOrder.Unspecified)),
            SqlIndexKey.From(N("b"))]).WithInclude([SqlKeyColumn.From(c)]);
        var withPredicate = model.WithWhere(a.Gt(Sql.Value(7L)));
        var covered = withPredicate.WithWhere(null).WithExcludeNullKeys(family is DatabaseFamily.PostgreSql or DatabaseFamily.Sqlite);
        if (withPredicate.GetWhere() is null || covered.GetWhere() is not null || covered.GetOn() is not
            [{ Sort.Field.ConversionId: "index-column", Sort.Direction: SortDirection.Descending }, { Name.Segments: ["b"] }] ||
            covered.GetInclude()[0].Field?.ConversionId != "include-column" || !ReferenceEquals(covered.GetTable()?.Node, table.Node) ||
            covered.GetIndex()?.Name.Segments[0] != "ddl_mixed" || covered.WithIndex(null).GetIndex() is not null ||
            !ReferenceEquals(covered.ToCommand().Captured, ParameterValues.Empty) ||
            !model.WithUnique(true).GetUnique() || model.GetUnique() || basis.GetOn().Length != 0)
            throw new InvalidOperationException("Index key order, identity, or capture changed.");
        var foreignTable = Table.Define(N("ddl_index_model"));
        RejectQuery(() => covered.WithTable(foreignTable).ToCommand(), "KORM-QUERY-002");
        RejectQuery(() => basis.ToCommand(), "KORM-QUERY-002");
        if (family is DatabaseFamily.MySql or DatabaseFamily.MariaDb)
            Reject(family, covered.WithExcludeNullKeys(true).ToCommand().Node);
        var owner = Sql.AlterIndex("ddl_mixed").WithOn(table);
        RejectQuery(() => owner.ToCommand(), "KORM-QUERY-002");
        var renamed = owner.WithRenameTo(Sql.Index(N("ddl_renamed")));
        if (!ReferenceEquals(renamed.GetOn()?.Node, table.Node) ||
            renamed.GetRenameTo()?.Name.Segments[0] != "ddl_renamed" || owner.GetRenameTo() is not null ||
            renamed.WithOn(null).GetRenameTo()?.Name.Segments[0] != "ddl_renamed")
            throw new InvalidOperationException("Replacing the index owner discarded the destination.");
        var drop = Sql.DropIndex("old").WithIndex(Sql.Index(N(family == DatabaseFamily.Sqlite ? "ddl_mixed" : "ddl_renamed"))).WithOn(table);
        if (!ReferenceEquals(drop.GetOn()?.Node, table.Node) || drop.WithOn(null).GetOn() is not null)
            throw new InvalidOperationException("The dropped index lost its declared owner.");
        var createTable = Sql.CreateTable(table).Column(N("a"), SqlTypes.Int64).Column(N("b"), SqlTypes.NullableInt64)
            .Column(N("c"), SqlTypes.Int64).ToCommand().Node;
        return family == DatabaseFamily.Sqlite
            ? [createTable, covered.ToCommand().Node, drop.ToCommand().Node]
            : [createTable, covered.ToCommand().Node, renamed.ToCommand().Node, drop.ToCommand().Node];
    }

    private static SqlNode[] DomainTypeModel()
    {
        var witness = Sql.Value(12L);
        var schemaCheck = Sql.Constraint("schema_only").Check(Sql.Value(SqlTypes.Int64).Gt(witness));
        var target = new SqlDomainDeclaration(N("model_amount"), SqlTypes.Int64.Descriptor, schemaCheck);
        var actual = Sql.Constraint("positive").Check(Sql.Value(SqlTypes.Int64).Gt(Sql.Literal(0L)));
        var define = Sql.CreateDomain("ignored").WithDomain(target).WithDataType(SqlTypes.Int64.Descriptor)
            .WithConstraints([actual]).WithDefault(Sql.Literal(5L));
        if (!ReferenceEquals(define.GetDomain(), target) || !ReferenceEquals(define.GetDomain().Checks[0], schemaCheck) ||
            define.GetConstraints()[0].GetName()?.Segments[0] != "positive" || define.GetDefault()?.Type != SqlTypes.Int64.Descriptor ||
            define.GetDataType() != SqlTypes.Int64.Descriptor || !ReferenceEquals(define.ToCommand().Captured, ParameterValues.Empty) ||
            define.WithConstraints([]).GetConstraints().Length != 0)
            throw new InvalidOperationException("Schema witness entered the domain statement or a declaration was lost.");
        var alter = Sql.AlterDomain("ignored").WithDomain(target).WithSetDefault(witness).WithDropDefault(true)
            .WithDropNotNull(true).WithSetNotNull(true).WithAddConstraint(actual).WithDropConstraintIfExists(true)
            .WithDropConstraint(new SqlConstraintReference(actual)).WithCascade(SqlDependencyMode.Restrict);
        if (alter.GetAddConstraint() != actual || alter.GetDropConstraint()?.Definition != actual || !alter.GetDropConstraintIfExists() ||
            alter.GetCascade() != SqlDependencyMode.Restrict || !alter.GetDropDefault() || !alter.GetDropNotNull() || !alter.GetSetNotNull() ||
            !ReferenceEquals(alter.GetSetDefault()?.Node, witness.Node) || !ReferenceEquals(alter.ToCommand().Captured, ParameterValues.Empty))
            throw new InvalidOperationException("ALTER DOMAIN precedence lost an independent operand.");
        var drop = alter.WithAddConstraint(null);
        const DatabaseFamily pg = DatabaseFamily.PostgreSql;
        Expect(pg, drop.ToCommand().Node, "ALTER DOMAIN \"model_amount\" DROP CONSTRAINT IF EXISTS \"positive\" RESTRICT");
        var rename = drop.WithDropConstraint(null).WithRenameConstraint(new SqlConstraintReference(actual))
            .WithRenameConstraintTo(new SqlConstraintReference(N("renamed"))).WithRenameConstraintIfExists(false);
        if (rename.GetRenameConstraint()?.Definition != actual || rename.GetRenameConstraintIfExists() ||
            rename.GetRenameConstraintTo()?.Name.Segments[0] != "renamed" ||
            ReferenceEquals(rename.WithRenameConstraint(null).ToCommand().Captured, ParameterValues.Empty))
            throw new InvalidOperationException("ALTER DOMAIN constraint metadata changed.");
        var renamedTarget = Sql.AlterDomain("x").RenameConstraintIfExists(actual).To(N("y"));
        if (renamedTarget.GetRenameConstraint()?.Definition != actual || !renamedTarget.GetRenameConstraintIfExists())
            throw new InvalidOperationException("The ordinary rename lost its typed constraint source.");
        RejectQuery(() => define.WithDefault(Sql.Literal(1)).ToCommand(), "KORM-QUERY-002");
        RejectQuery(() => Sql.AlterDomain("d").WithRenameConstraintTo(new SqlConstraintReference(N("x"))).ToCommand(), "KORM-QUERY-002");

        var named = new SqlNamedType(N("model_mood"), SqlTypes.Text.Descriptor);
        var rel = Table.Define(N("shape"));
        var x = rel.Column("x", SqlTypes.Int64, "shape.convert");
        var composite = Sql.CreateType("origin").WithType(named).As(x);
        var both = composite.WithValues([Sql.Literal("a"), Sql.Literal("b")]);
        if (both.GetAttributes()[0].SourceField?.ConversionId != "shape.convert" || both.GetAttributes()[0].Name.Segments[0] != "x" ||
            both.GetAttributes()[0].DataType != SqlTypes.Int64.Descriptor || both.GetValues().Length != 2 ||
            !ReferenceEquals(both.GetNamedType(), named) || composite.GetValues().Length != 0)
            throw new InvalidOperationException("CREATE TYPE lost a schema field, type or enum label.");
        var record = both.WithValues([]).WithType(new SqlNamedType(N("model_pair")));
        var change = Sql.AlterType("old").WithType(named).WithRenameValue(Sql.Literal("b")).WithRenameValueTo(Sql.Literal("c"))
            .WithAddValue(Sql.Literal("unused")).WithSetSchema(N("unused"));
        if (change.GetSetSchema()?.Segments[0] != "unused" || change.GetRenameValue() is null || change.GetAddValue() is null ||
            change.GetRenameValueTo() is null || !ReferenceEquals(change.GetNamedType(), named))
            throw new InvalidOperationException("ALTER TYPE model operands changed.");
        var dropTypes = Sql.DropType("old").WithTypes([named, record.GetNamedType()]);
        if (!ReferenceEquals(dropTypes.GetTypes()[0], named) || dropTypes.GetTypes().Length != 2)
            throw new InvalidOperationException("DROP TYPE lost ordered metadata.");
        return [define.ToCommand().Node, drop.ToCommand().Node, both.ToCommand().Node, record.ToCommand().Node,
            change.WithSetSchema(null).WithAddValue(null).ToCommand().Node, dropTypes.ToCommand().Node, Sql.DropDomain("model_amount").WithDomain(target).ToCommand().Node];
    }

    private static void TableOptionDeclarations()
    {
        var value = Sql.Value(23L);
        var original = Sql.Select(value.As("amount"));
        var other = Sql.Select(Sql.Literal(2L).As("amount"));
        int calls = 0;
        var view = SqlTableOptions.View(original, query =>
        {
            calls++;
            if (!ReferenceEquals(query, original)) throw new InvalidOperationException("Incorrect view rendering scope.");
            return " SELECT 23 AS amount ";
        });
        if (calls != 1 || view.Type != SqlTableType.View || view.Source != " SELECT 23 AS amount " ||
            !ReferenceEquals(view.GetSelect<long>(), original) || view.Select?.Columns[0].Alias != "amount" ||
            view.OnCommit is not null || SqlTableOptions.MaterializedView(other, "select 2").GetSelect<long>() != other ||
            SqlTableOptions.View("").Source != "" || SqlTableOptions.Function().Source is not null ||
            SqlTableOptions.Function("body").Source != "body" || SqlTableOptions.Table().Select is not null ||
            SqlTableOptions.Of(SqlTableType.Unknown).Type != SqlTableType.Table ||
            SqlTableOptions.Of(SqlTableType.Temporary).Type != SqlTableType.GlobalTemporary ||
            SqlTableOptions.TemporaryTable(SqlTableCommitAction.DeleteRows).OnCommit != SqlTableCommitAction.DeleteRows ||
            SqlTableOptions.GlobalTemporaryTable(null).OnCommit is not null ||
            SqlTableOptions.LocalTemporaryTable().Type != SqlTableType.LocalTemporary ||
            SqlTableOptions.Expression().Type != SqlTableType.Expression)
            throw new InvalidOperationException("Table kind, frozen source text, typed projection or commit metadata changed.");
        RejectQuery(() => view.GetSelect<int>(), "KORM-QUERY-002");
        RejectQuery(() => SqlTableOptions.Of((SqlTableType)999), "KORM-QUERY-002");
        RejectQuery(() => SqlTableOptions.TemporaryTable((SqlTableCommitAction)999), "KORM-QUERY-002");
        try
        {
            SqlTableOptions.MaterializedView(original, _ => throw new FormatException("render"));
            throw new InvalidOperationException("A table source callback exception was deferred.");
        }
        catch (FormatException e) when (e.Message == "render") { }
    }

    private static void TableModel()
    {
        var physical = Table.Define(N("book"), [new(["a"], true, true)]);
        var key = physical.Column("a", SqlTypes.Int64, "book.id");
        var table = Sql.CreateTable(physical).Columns([key]).WithTableScope(SqlTableScope.LocalTemporary)
            .WithOnCommit(SqlTableCommitAction.Drop).WithComment(Sql.Comment("label"));
        if (!ReferenceEquals(table.GetTable(), physical) || table.GetTableScope() != SqlTableScope.LocalTemporary ||
            !table.GetTemporary() || table.GetComment()?.Text != "label" || table.GetOnCommit() != SqlTableCommitAction.Drop ||
            table.GetTableElements()[0] is not SqlColumnDefinition { SourceField.ConversionId: "book.id" } ||
            table.WithTemporary(true).GetTableScope() != SqlTableScope.Temporary || table.WithComment(null).GetComment() is not null)
            throw new InvalidOperationException("Table options or bound physical column changed.");
        RejectQuery(() => table.WithTemporary(false).ToCommand(), "KORM-QUERY-002");
        var pg = new Writer(DatabaseFamily.PostgreSql).Profile;
        var cap = Sql.Value(77);
        var data = table.WithOnCommit(null).WithTemporary(false).WithComment(null);
        var inline = new SqlInlineIndex(Sql.CreateIndex("ix").On(physical, key));
        var inlineTable = data.WithTableElements([table.GetTableElements()[0], Sql.PrimaryKey(key), inline]);
        if (inlineTable.GetTableElements() is not [SqlColumnDefinition, SqlConstraint, SqlInlineIndex { Index: { } ix }] ||
            ix.GetIndex()?.Name.Segments[0] != "ix" || !ReferenceEquals(ix.GetTable()?.Node, physical.Node))
            throw new InvalidOperationException("Inline index declaration or table element order changed.");
        var storage = data.WithStorage(Sql.Fragment(pg, "WITH (fillfactor = {0})", SqlTemplatePart.From(cap)));
        if (storage.GetStorage() is null || ReferenceEquals(storage.ToCommand().Captured, ParameterValues.Empty) ||
            !ReferenceEquals(storage.WithStorage(null).ToCommand().Captured, ParameterValues.Empty))
            throw new InvalidOperationException("Storage slot was lost or retained after removal.");
        Reject(DatabaseFamily.PostgreSql, storage.ToCommand().Node);
        var restored = data.WithStorage(storage.GetStorage());
        if (ReferenceEquals(restored.ToCommand().Captured, ParameterValues.Empty)) throw new InvalidOperationException("Storage readback lost a capture.");
        var query = Sql.Select(Sql.Literal(7L).As("n"));
        var ctas = data.WithTableElements([new SqlTableOutput(N("out"))]).WithSelect(query).WithDataMode(SqlTableData.WithNoData);
        if (ctas.GetSelect()?.Columns.Length != 1 || ctas.GetWithData() != SqlTableData.WithNoData ||
            ctas.GetTableElements() is not [SqlTableOutput { Name.Segments: ["out"] }] || ctas.WithSelect<long>(null).GetSelect() is not null)
            throw new InvalidOperationException("CTAS lost an independent declaration.");
        RejectQuery(() => ctas.WithSelect<long>(null).ToCommand(), "KORM-QUERY-002");
        var drop = Sql.DropTemporaryTable(physical).WithTableScope(SqlTableScope.GlobalTemporary).WithIfExists(true);
        var other = Table.Define(N("archive"));
        var truncate = Sql.TruncateTable(physical, other).WithRestartIdentity(SqlIdentityRestart.Continue).WithCascade(SqlDependencyMode.Restrict);
        if (!ReferenceEquals(drop.GetTable(), physical) || !drop.GetTemporary() || drop.WithTemporary(false).GetTableScope() is not null ||
            truncate.GetTable() is not [var first, var second] || !ReferenceEquals(first, physical) || !ReferenceEquals(second, other) ||
            truncate.GetRestartIdentity() != SqlIdentityRestart.Continue || truncate.GetCascade() != SqlDependencyMode.Restrict ||
            truncate.WithTable([other]).GetTable().Length != 1)
            throw new InvalidOperationException("Drop or truncate operands changed.");
    }

    private static SqlNode[] ViewModel(DatabaseFamily family)
    {
        var profile = new Writer(family).Profile;
        var table = Table.Define(N("ddl_view_src"));
        var price = table.Column("price", SqlTypes.Int64);
        var physicalView = Table.Define(N("ddl_model_view"));
        var nameWitness = table.Column("price", SqlTypes.Int64, "declared.view").As("amount");
        var query = Sql.ResultQuery(profile, "SELECT price FROM ddl_view_src WHERE price >= 7", Sql.Project<long>(price));
        int calls = 0;
        var start = Sql.CreateView(physicalView, (_, ordinal) =>
        {
            calls++;
            if (ordinal != 0) throw new InvalidOperationException("Wrong output witness ordinal.");
            return nameWitness;
        });
        var view = start.WithQuery(query);
        if (calls != 1 || view.GetFields() is not [{ Name.Segments: ["amount"], Field.ConversionId: "declared.view" }] ||
            !ReferenceEquals(view.GetView(), physicalView) || view.GetQuery()?.Columns.Length != 1 || view.ViewOutputName is not null ||
            !ReferenceEquals(view.Captured, ParameterValues.Empty))
            throw new InvalidOperationException("The query, target, derived output witness or its lifetime changed.");
        var conditional = view.WithIfNotExists(true).WithOrReplace(true);
        if (!conditional.GetOrReplace() || !conditional.GetIfNotExists() || conditional.WithOrReplace(false).GetOrReplace())
            throw new InvalidOperationException("View flags are not independent.");
        RejectQuery(() => conditional.ToCommand(), "KORM-QUERY-002");
        var alter = Sql.AlterView(physicalView).WithFields(view.GetFields()).WithRenameTo(N("ddl_model_renamed"))
            .WithComment(Sql.Comment("model comment")).WithAs(query);
        if (alter.GetComment()?.Text != "model comment" || alter.GetRenameTo()?.Segments[^1] != "ddl_model_renamed" ||
            alter.GetAs()?.Columns.Length != 1 || !ReferenceEquals(alter.GetView(), physicalView) ||
            alter.ToCommand().Node.Requirement != DdlCommandRequirement.Emulation)
            throw new InvalidOperationException("The independent ALTER VIEW actions were lost.");
        if (family is DatabaseFamily.MySql or DatabaseFamily.Sqlite) Reject(family, alter.ToCommand().Node);
        var materialized = view.WithMaterialized(true);
        if (!materialized.GetMaterialized() || materialized.WithMaterialized(false).GetMaterialized() ||
            !ReferenceEquals(materialized.ToCommand().Node, materialized.Node) || materialized.Node.Object != DdlObject.MaterializedView)
            throw new InvalidOperationException("The selected view kind did not reach the completed command.");
        if (family != DatabaseFamily.PostgreSql) Reject(family, materialized.ToCommand().Node);
        var chosen = family == DatabaseFamily.PostgreSql ? materialized : view;
        var rename = alter.WithAs<long>(null).WithComment(null).WithMaterialized(chosen.GetMaterialized());
        var drop = Sql.DropView(physicalView).WithMaterialized(chosen.GetMaterialized());
        if (family != DatabaseFamily.Sqlite) drop = drop.WithView(Table.Define(N("ddl_model_renamed")));
        var statements = new List<SqlNode> { Sql.CreateTable(table).Column(N("price"), SqlTypes.Int64).ToCommand().Node, chosen.ToCommand().Node };
        if (family == DatabaseFamily.PostgreSql) statements.Add(alter.WithAs<long>(null).WithMaterialized(true).ToCommand().Node);
        if (family != DatabaseFamily.Sqlite) statements.Add(rename.ToCommand().Node);
        statements.Add(drop.ToCommand().Node);
        statements.Add(Sql.DropTable(table).ToCommand().Node);
        return [.. statements];
    }

    internal static void Run()
    {
        CheckTableOperands();
        DeclarationGetterCases();
        TableOptionDeclarations();
        TableModel();
        SequenceModel();
        var tableA = Table.Define(N("a"));
        var tableB = Table.Define(N("b"));
        var source = tableA.Column("id", SqlTypes.Int32, "source.i32");
        var target = tableB.Column("id", SqlTypes.Int32);
        var foreign = Sql.ForeignKey(source).References(tableB, target).WithName(N("fk"));
        if (foreign.GetFields()[0].Field?.ConversionId != "source.i32" || foreign.GetReferencesFields()[0].Field?.Type != SqlTypes.Int32.Descriptor ||
            foreign.GetReferencesTable()?.Segments[0] != "b" || !foreign.GetEnforced() || foreign.GetName()?.Segments[0] != "fk")
            throw new InvalidOperationException("Constraint declaration facts lost.");
        var renamed = foreign.WithEnforced(false).WithName(null).WithDeleteRule(ReferentialAction.Cascade).WithUpdateRule(ReferentialAction.SetNull);
        if (renamed.GetEnforced() || renamed.GetName() is not null || foreign.GetDeleteRule() is not null ||
            renamed.GetDeleteRule() != ReferentialAction.Cascade || renamed.WithUpdateRule(null).GetUpdateRule() is not null)
            throw new InvalidOperationException("Constraint replacement changed its source.");
        RejectQuery(() => foreign.WithReferencesTable(tableA), "KORM-SCOPE-001");
        RejectQuery(() => foreign.WithReferencesFields([SqlKeyColumn.From(tableB.Column("wrong", SqlTypes.Text))]), "KORM-QUERY-002");
        var byName = Sql.PrimaryKey(N("id")).WithFields([SqlKeyColumn.From(N("new"))]);
        if (byName.GetFields()[0].Name.Segments[0] != "new" || byName.GetFields()[0].Field is not null)
            throw new InvalidOperationException("An untyped name acquired a field descriptor.");
        var check = Sql.Check(Sql.Value(1L).Gt(Sql.Literal(0L)));
        var newCondition = Sql.Literal(7L).Gt(Sql.Literal(1L));
        if (!ReferenceEquals(check.WithCondition(newCondition).GetCondition().Node, newCondition.Node) ||
            !ReferenceEquals(check.WithCondition(newCondition).Captured, ParameterValues.Empty))
            throw new InvalidOperationException("Old check capture was retained.");
        var original = Sql.Grant(SqlPrivilege.Select).On(N("t")).ToPublic();
        var changedGrant = original.WithTo(Sql.Role(N("reader"))).WithGrantOption(true).WithPrivileges([SqlPrivilege.Update, SqlPrivilege.Select]);
        if (!changedGrant.GetToPublic() || changedGrant.GetTo()?.Name.Segments[0] != "reader" || original.GetTo() is not null ||
            !changedGrant.GetWithGrantOption() || !changedGrant.GetPrivileges().SequenceEqual([SqlPrivilege.Update, SqlPrivilege.Select]))
            throw new InvalidOperationException("Independent privilege operands were lost.");
        Expect(DatabaseFamily.PostgreSql, changedGrant.ToCommand().Node, "GRANT UPDATE, SELECT ON TABLE \"t\" TO \"reader\" WITH GRANT OPTION");
        Expect(DatabaseFamily.PostgreSql, changedGrant.WithTo(null).WithGrantOption(false).ToCommand().Node,
            "GRANT UPDATE, SELECT ON TABLE \"t\" TO PUBLIC");
        RejectQuery(() => changedGrant.WithOn(null).ToCommand(), "KORM-QUERY-002");
        RejectQuery(() => original.WithPrivileges([SqlPrivilege.Select, SqlPrivilege.Select]), "KORM-QUERY-002");
        var revoke = Sql.Revoke(SqlPrivilege.Update).On(N("t")).FromPublic().WithGrantOptionFor(true);
        if (!revoke.GetFromPublic() || !revoke.GetGrantOptionFor() || revoke.GetOn()!.Segments[0] != "t")
            throw new InvalidOperationException("Revocation QOM model failed.");
        var schema = Sql.AlterSchemaIfExists("a").RenameTo(N("b"));
        var copy = schema.WithSchema(new(["catalog", "c"])).WithRenameTo(N("d")).WithIfExists(false);
        if (!schema.GetIfExists() || schema.GetRenameTo()?.Segments[0] != "b" || copy.GetIfExists()
            || copy.GetSchema().Segments[0] != "catalog" || copy.Node.Actions is not [RenameObject { OldName.Segments: ["catalog","c"] }])
            throw new InvalidOperationException("Schema replacement changed the source or left a stale target.");
        Expect(DatabaseFamily.PostgreSql, copy.ToCommand().Node, "ALTER SCHEMA \"catalog\".\"c\" RENAME TO \"d\"");
        RejectQuery(() => copy.WithRenameTo(null).ToCommand(), "KORM-QUERY-002");
        var dropping = Sql.DropSchemaIfExists("a").Restrict();
        var cascade = dropping.WithCascade(SqlDependencyMode.Cascade);
        if (cascade.GetCascade() != SqlDependencyMode.Cascade || dropping.GetCascade() != SqlDependencyMode.Restrict ||
            cascade.WithCascade(SqlDependencyMode.Default).GetCascade() != SqlDependencyMode.Default)
            throw new InvalidOperationException("Dependency mode replacement failed.");
        var createDb = Sql.CreateDatabase("db");
        if (createDb.WithDatabase(N("other")).WithIfNotExists(true).GetDatabase().Segments[0] != "other" ||
            createDb.GetIfNotExists()) throw new InvalidOperationException("Database identity or conditional flag mutated.");
        var setting = Sql.Set(N("original"), Sql.Value(3L));
        var replacement = Sql.Value(7L);
        var changed = setting.WithName(N("new")).WithValue(replacement).WithLocal(true);
        if (setting.GetName().Segments[0] != "original" || setting.GetLocal() || changed.GetName().Segments[0] != "new" ||
            !changed.GetLocal() || !ReferenceEquals(changed.Captured, replacement.Captured) ||
            changed.GetValue().AsField(SqlTypes.Int64).Node != replacement.Node)
            throw new InvalidOperationException("A control model changed its source or retained a replaced parameter.");
        var unbound = changed.WithValue(new Param<long>("p", SqlTypes.Int64));
        if (!ReferenceEquals(unbound.Captured, ParameterValues.Empty) || unbound.GetValue().Type != SqlTypes.Int64.Descriptor)
            throw new InvalidOperationException("A declared slot inherited the prior value.");
        var rollback = Sql.Rollback().WithToSavepoint(N("old"));
        if (rollback.GetToSavepoint()?.Segments[0] != "old" || rollback.WithToSavepoint(null).GetToSavepoint() is not null)
            throw new InvalidOperationException("Optional rollback target lost.");
        if (Sql.SetCatalog("a").WithCatalog(N("b")).GetCatalog().Segments[0] != "b" ||
            Sql.SetSchema("s").WithSchema(N("z")).GetSchema().Segments[0] != "z")
            throw new InvalidOperationException("Wrong setting target.");
        RejectQuery(() => Sql.Commit().WithName(N("x")), "KORM-QUERY-002");
        DeclaredQueryCases();
        StatementCases.Run(new Writer(DatabaseFamily.PostgreSql).Profile, new Writer(DatabaseFamily.MySql).Profile);
        var table = Table.Define(N("Book"));
        var id = table.Column("Id", SqlTypes.Int64);
        var create = Sql.CreateTable(table).Column("Id", SqlTypes.Int64).Column("Price", SqlTypes.NullableInt64).PrimaryKey(N("Id")).ToCommand();
        var index = Sql.CreateIndex("ix").On(table, id).ToCommand();
        foreach (var f in Enum.GetValues<DatabaseFamily>())
        {
            bool mysql = f is DatabaseFamily.MySql or DatabaseFamily.MariaDb;
            char q = mysql ? '`' : '"';
            string I(string s) => q + s + q;
            string type = f == DatabaseFamily.Sqlite ? "INTEGER" : "BIGINT";
            Expect(f, create.Node, $"CREATE TABLE {I("Book")} ({I("Id")} {type} NOT NULL, {I("Price")} {type}, PRIMARY KEY ({I("Id")}))");
            Expect(f, index.Node, $"CREATE INDEX {I("ix")} ON {I("Book")} ({I("Id")} ASC)");
            Expect(f, Sql.Savepoint("sp").Node, $"SAVEPOINT {I("sp")}");
            Expect(f, Sql.Rollback().ToSavepoint("sp").Node, $"ROLLBACK TO SAVEPOINT {I("sp")}");
            Expect(f, Sql.StartTransaction().Node, f == DatabaseFamily.Sqlite ? "BEGIN TRANSACTION" : "START TRANSACTION");
            Expect(f, Sql.Commit().Node, "COMMIT");
            Expect(f, Sql.Rollback().Node, "ROLLBACK");
            Reject(f, Sql.Savepoint(new SqlName(["schema", "sp"])).Node);
            Expect(f, Sql.ReleaseSavepoint("sp").Node, $"RELEASE SAVEPOINT {I("sp")}");
        }
        const DatabaseFamily pg = DatabaseFamily.PostgreSql;
        const DatabaseFamily lite = DatabaseFamily.Sqlite;
        var profile = new Writer(pg).Profile;
        var partial = Sql.CreateIndex("partial_ix").On(table, id);
        var predicate = partial.Where(profile, "{0} = {0}", SqlTemplatePart.From(Sql.Literal(1L))).ToCommand().Node;
        Expect(pg, predicate, "CREATE INDEX \"partial_ix\" ON \"Book\" (\"Id\" ASC) WHERE (1 = 1)");
        Reject(pg, partial.Where(profile, "{0} > 0", SqlTemplatePart.From(Sql.Value(3L))).ToCommand().Node);
        Expect(pg, RoutineComment(), "COMMENT ON FUNCTION \"ddl_routine\"(IN BIGINT, OUT TEXT) IS 'ordered roles'");
        var domains = DomainCommands();
        Expect(pg, domains[0], "CREATE DOMAIN \"ddl_amount\" AS BIGINT CONSTRAINT \"positive\" CHECK ((VALUE) > 0 AND (VALUE) > 0)");
        Expect(pg, domains[1], "ALTER DOMAIN \"ddl_amount\" ADD CONSTRAINT \"small\" CHECK ((VALUE) < 9)");
        foreach (var family in new[] { lite, DatabaseFamily.MySql, DatabaseFamily.MariaDb })
            foreach (var definition in domains) Reject(family, definition);
        var w = new Writer(pg);
        try { DdlStatementRenderer.TryWrite(Sql.Value<long>().Node, w); throw new InvalidOperationException("Unscoped VALUE rendered."); }
        catch (KordaOrmException e) when (e.Code == "KORM-SCOPE-001" && w.Sql.Length == 0) { }
        Expect(pg, Sql.CreateType("mood").AsEnum("can't", "calm").ToCommand().Node, "CREATE TYPE \"mood\" AS ENUM ('can''t', 'calm')");
        var label = Sql.Literal("later", SqlTypes.Text);
        Expect(pg, Sql.AlterType("mood").RenameValue(label).To("next").ToCommand().Node, "ALTER TYPE \"mood\" RENAME VALUE 'later' TO 'next'");
        Expect(pg, Sql.CreateType("mood").AsEnum(label).ToCommand().Node, "CREATE TYPE \"mood\" AS ENUM ('later')");
        Expect(pg, Sql.CommentOnColumn(new(["Book", "Id"])).Is("Joe's ID").ToCommand().Node,
            "COMMENT ON COLUMN \"Book\".\"Id\" IS 'Joe''s ID'");
        Expect(pg, Sql.RevokeGrantOptionFor(SqlPrivilege.Select).On(N("Book")).FromPublic().ToCommand().Node,
            "REVOKE GRANT OPTION FOR SELECT ON TABLE \"Book\" FROM PUBLIC");
        Expect(pg, Sql.CreateSchema("a").Authorization(N("o")).ToCommand().Node, "CREATE SCHEMA \"a\" AUTHORIZATION \"o\"");
        Expect(pg, Sql.CreateSequence("s").StartWith(5).NoMaxValue().NoCycle().ToCommand().Node,
            "CREATE SEQUENCE \"s\" START WITH 5 NO MAXVALUE NO CYCLE");
        Expect(pg, Sql.CreateDomain("price").As(SqlTypes.Int64).Default(9L, SqlTypes.Int64).ToCommand().Node,
            "CREATE DOMAIN \"price\" AS BIGINT DEFAULT 9");
        Expect(pg, Sql.TruncateTable("Book").RestartIdentity().Cascade().ToCommand().Node, "TRUNCATE TABLE \"Book\" RESTART IDENTITY CASCADE");
        Expect(pg, Sql.Begin(Sql.NullStatement()).Node, "DO $$ BEGIN NULL; END $$");
        Expect(pg, Sql.DropTypeIfExists(new SqlName(["library", "state"]), N("mood")).Cascade().ToCommand().Node,
            "DROP TYPE IF EXISTS \"library\".\"state\", \"mood\" CASCADE");
        Expect(pg, Sql.AlterSchema("old").RenameTo(new SqlName(["catalog", "new"])).ToCommand().Node,
            "ALTER SCHEMA \"old\" RENAME TO \"new\"");
        Expect(pg, Sql.SetCatalog(new SqlName(["catalog", "archive"])).Node, "SET search_path = \"archive\"");
        Expect(pg, Sql.SetCatalog("Archive").Node, "SET search_path = \"Archive\"");
        Expect(DatabaseFamily.MariaDb, Sql.SetSchema("Archive").Node, "USE `Archive`");
        Expect(lite, Sql.AlterTable("Book").RenameColumn(N("Price")).To(N("Cost")).ToCommand().Node,
            "ALTER TABLE \"Book\" RENAME COLUMN \"Price\" TO \"Cost\"");
        Expect(lite, Sql.DropViewIfExists("v").ToCommand().Node, "DROP VIEW IF EXISTS \"v\"");
        Reject(lite, Sql.AlterTable("Book").AlterColumn(N("Price")).SetNotNull().ToCommand().Node);
        Reject(lite, Sql.CommentOnTable(N("Book")).Remove().ToCommand().Node);
        Reject(lite, Sql.Begin().Node);
        Reject(DatabaseFamily.MySql, Sql.CreateIndexIfNotExists("ix").On(table, id).ToCommand().Node);
        Reject(pg, Sql.Set("n", new Param<long>("s", SqlTypes.Int64)).Node);
    }

    internal static void WriteDatabaseFixtures(string directory)
    {
        Directory.CreateDirectory(directory);
        WriteControlProfileFixtures(directory);
        WriteTableCapabilities(directory);
        WriteCommentPrivilegeFixtures(directory);
        WriteSequenceProfileFixtures(directory);
        WriteViewProfileFixtures(directory);
        WriteConstraintProfileFixtures(directory);
        WritePublicProfileFixtures(directory);
        WriteOperations(directory, "PostgreSql.domain-type-model.sql", DomainTypeModel(), DatabaseFamily.PostgreSql);
        WriteOperations(directory, "PostgreSql.routine.sql", [RoutineComment()], DatabaseFamily.PostgreSql);
        WriteOperations(directory, "PostgreSql.domain.sql", DomainCommands(), DatabaseFamily.PostgreSql);
        var name = N("ddl_book");
        var table = Table.Define(name);
        var create = Sql.CreateTable(name).Column("id", SqlTypes.Int64).Column("price", SqlTypes.NullableInt64)
            .PrimaryKey(N("id")).ToCommand();
        var view = Sql.CreateView(N("ddl_view"), N("n")).As(Sql.Select(Sql.Literal(19L, SqlTypes.Int64))).ToCommand();
        var index = Sql.CreateIndex("ddl_price_ix").On(table, table.Column("price", SqlTypes.NullableInt64)).ToCommand();
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            if (family is DatabaseFamily.PostgreSql or DatabaseFamily.MariaDb)
            {
                var sequence = Sql.Sequence(N("ddl_seq"), SqlTypes.Int16);
                WriteOperations(directory, family + ".sequence.sql",
                    [Sql.CreateSequence(sequence).WithStartWith(Sql.Literal((short)3)).WithIncrementBy(Sql.Literal((short)2))
                        .WithNoMinValue(true).WithMinValue(Sql.Literal((short)1)).WithNoCache(true).ToCommand().Node,
                     Sql.AlterSequenceIfExists(sequence).WithRestartWith(Sql.Literal((short)9)).WithNoCache(true).WithCycle(false).ToCommand().Node,
                     Sql.AlterSequence(sequence).WithRenameTo(N("ddl_renamed_seq")).ToCommand().Node], family);
            }
            WriteOperations(directory, family + ".view-model.sql", ViewModel(family), family);
            WriteOperations(directory, family + ".index-model.sql", IndexModel(family), family);
            var storageText = family switch { DatabaseFamily.PostgreSql => "WITH (fillfactor = 75)",
                DatabaseFamily.Sqlite => "WITHOUT ROWID", _ => "ENGINE = InnoDB" };
            var storeTable = Table.Define(N("ddl_model_storage"));
            var storageCommand = Sql.CreateTable(storeTable).Column(N("n"), SqlTypes.Int64).PrimaryKey(N("n"))
                .WithStorage(Sql.Fragment(new Writer(family).Profile, storageText)).ToCommand().Node;
            WriteOperations(directory, family + ".table-model.sql", [storageCommand, Sql.DropTable(storeTable).ToCommand().Node], family);
            var parent = Table.Define(N("ddl_parent"));
            var child = Table.Define(N("ddl_child"));
            var fk = Sql.ForeignKey(child.Column("pid", SqlTypes.Int64)).References(parent, parent.Column("id", SqlTypes.Int64))
                .WithName(N("ddl_parent_fk")).WithDeleteRule(ReferentialAction.Cascade);
            WriteOperations(directory, family + ".foreign.sql",
                [Sql.CreateTable(parent).Column("id", SqlTypes.Int64).PrimaryKey(N("id")).ToCommand().Node,
                 Sql.CreateTable(child).Column("pid", SqlTypes.Int64).Constraint(fk).ToCommand().Node,
                 Sql.DropTable(child).ToCommand().Node, Sql.DropTable(parent).ToCommand().Node], family);
            var projection = Sql.Project<long>(Sql.Value(19L).As("n"));
            var declaredView = Sql.CreateView("ddl_raw_view").As(new Writer(family).Profile,
                "SELECT {0} AS n UNION ALL SELECT {0} AS n", projection, SqlTemplatePart.From(Sql.Literal(7L))).ToCommand();
            WriteOperations(directory, family + ".raw-view.sql",
                [declaredView.Node, Sql.DropView("ddl_raw_view").ToCommand().Node], family);
            var dropIndex = Sql.DropIndex("ddl_price_ix");
            if (family is DatabaseFamily.MySql or DatabaseFamily.MariaDb) dropIndex = dropIndex.On(name);
            SqlNode[] operations = [create.Node, view.Node, index.Node, Sql.DropView("ddl_view").ToCommand().Node,
                dropIndex.ToCommand().Node, Sql.DropTable(name).ToCommand().Node];
            if (family is DatabaseFamily.PostgreSql or DatabaseFamily.Sqlite)
                operations[2] = Sql.CreateIndex("ddl_price_ix").On(table, table.Column("price", SqlTypes.NullableInt64))
                    .Where(new Writer(family).Profile, "{0} = {0}", SqlTemplatePart.From(Sql.Literal(1L))).ToCommand().Node;
            WriteOperations(directory, family + ".sql", operations, family);
            WriteOperations(directory, family + ".tx.sql",
                [Sql.StartTransaction().Node, Sql.Savepoint("initial").WithName(N("ddl_sp")).Node, Sql.Rollback().WithToSavepoint(N("ddl_sp")).Node,
                 Sql.ReleaseSavepoint("initial").WithName(N("ddl_sp")).Node, Sql.Commit().Node, Sql.Rollback().Node], family);
        }
    }

    private static void WriteOperations(string directory, string filename, SqlNode[] operations, DatabaseFamily family)
    {
        var lines = new List<string>();
        foreach (var operation in operations)
        {
            var writer = new Writer(family);
            if (!DdlStatementRenderer.TryWrite(operation, writer)) throw new InvalidOperationException("Expected DDL.");
            lines.Add(writer.Sql);
        }
        File.WriteAllLines(Path.Combine(directory, filename), lines);
    }

    private static void Expect(DatabaseFamily family, SqlNode node, string expected)
    {
        var w = new Writer(family);
        if (!DdlStatementRenderer.TryWrite(node, w) || w.Sql != expected)
            throw new InvalidOperationException($"Expected {family} '{expected}', got '{w.Sql}'.");
    }

    private static void Reject(DatabaseFamily family, SqlNode node)
    {
        var w = new Writer(family);
        try { DdlStatementRenderer.TryWrite(node, w); }
        catch (KordaOrmException e) when (e.Code == "KORM-DIALECT-004" && e.Profile == w.Profile && w.Sql.Length == 0) { return; }
        throw new InvalidOperationException("Unsupported grammar reached the writer.");
    }

    private sealed class Writer(DatabaseFamily family, bool allowParameters = false, SqlProfile? active = null, bool dollarLiteral = false) : ISqlWriter, IStaticSqlBuffer
    {
        private readonly StringBuilder sql = new();
        internal List<SlotId> Occurrences { get; } = [];
        public string Sql => sql.ToString();
        public SqlProfile Profile { get; } = active ?? new(family, family switch
        {
            DatabaseFamily.PostgreSql => new Version(18, 0), DatabaseFamily.Sqlite => new Version(3, 45),
            DatabaseFamily.MySql => new Version(8, 4), _ => new Version(11, 8)
        }, family switch
        {
            DatabaseFamily.PostgreSql => new Version(19, 0), DatabaseFamily.Sqlite => new Version(4, 0),
            DatabaseFamily.MySql => new Version(8, 5), _ => new Version(11, 9)
        }, family == DatabaseFamily.PostgreSql ? PlaceholderStyle.Numbered : PlaceholderStyle.Named, ImmutableDictionary<string, string>.Empty);
        public string RenderWithoutParameters(SqlNode node)
        {
            var isolated = new Writer(Profile.Family, false, Profile, dollarLiteral);
            isolated.Visit(node, 0);
            return isolated.Sql;
        }
        public void Write(string s) => sql.Append(s);
        public string Quote(SqlName name)
        {
            string q = Profile.Family is DatabaseFamily.MySql or DatabaseFamily.MariaDb ? "`" : "\"";
            return string.Join(".", name.Segments.Select(s => q + s.Replace(q, q + q, StringComparison.Ordinal) + q));
        }
        public void Visit(SqlNode node, int parentPrecedence)
        {
            switch (node)
            {
                case SelectNode { From: TableNode table, Projection: [{ Expression: ColumnNode column }] }:
                    Write("SELECT "); Write(Quote(column.Name)); Write(" FROM "); Write(Quote(table.Name)); break;
                case InsertNode insert: InsertStatementRenderer.Write(insert, this); break;
                case TableNode table: Write(Quote(table.Name)); break;
                case SelectNode { From: null, Projection: [{ Expression: LiteralNode literal }] }:
                    Write("SELECT "); Visit(literal, 0); break;
                case SqlFragmentQueryNode query: SqlFragmentWriter.WriteQuery(query, this); break;
                case ParameterNode parameter:
                    Write(NextParameter(parameter.Slot, -1, parameter.Type, ParameterValueConstraint.None)); break;
                case SqlFragmentStorageNode storage: SqlFragmentWriter.WriteComplete(storage.Fragment, this); break;
                case SqlFragmentNode fragment: SqlFragmentWriter.Write(fragment, this); break;
                case CompareNode { Comparison: ComparisonKind.Gt or ComparisonKind.Lt } c:
                    Visit(c.Left, 0); Write(c.Comparison == ComparisonKind.Gt ? " > " : " < "); Visit(c.Right, 0); break;
                case JunctionNode { Operation: BooleanKind.And } j:
                    Visit(j.Left, 0); Write(" AND "); Visit(j.Right, 0); break;
                case LiteralNode { Value: TypedLiteral.IntegerValue i }: Write(i.Value.ToString(CultureInfo.InvariantCulture)); break;
                case LiteralNode { Value: TypedLiteral.TextValue s } when dollarLiteral && !s.Value.Contains("$$", StringComparison.Ordinal):
                    Write("$$" + s.Value + "$$"); break;
                case LiteralNode { Value: TypedLiteral.TextValue s }: Write("'" + s.Value.Replace("'", "''", StringComparison.Ordinal) + "'"); break;
                default: throw new InvalidOperationException("Unexpected dialect operand " + node.Kind);
            }
        }
        public void VisitCore(SqlNode node, int parentPrecedence) => Visit(node, parentPrecedence);
        public string NextParameter(SlotId slot, int elementIndex, SqlTypeDescriptor type, ParameterValueConstraint constraint)
        {
            if (!allowParameters) throw new InvalidOperationException("Unexpected DDL parameter.");
            Occurrences.Add(slot);
            return Profile.Family is DatabaseFamily.MariaDb or DatabaseFamily.MySql ? "?" :
                "$" + Occurrences.Count.ToString(CultureInfo.InvariantCulture);
        }
    }
}
