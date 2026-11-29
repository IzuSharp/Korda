using System.Runtime.CompilerServices;
using Korda.Orm;

internal static class Program
{
    private static SqlName N(string name) => new([name]);
    private static void Check(bool value, string reason)
    {
        if (!value) throw new InvalidOperationException(reason);
    }

    private static void Reject(Action invalid, string code = "KORM-QUERY-002")
    {
        try { invalid(); }
        catch (KordaOrmException e) when (e.Code == code) { return; }
        throw new InvalidOperationException($"Expected {code}.");
    }

    private static void Main(string[] args)
    {
        Check(!RuntimeFeature.IsDynamicCodeSupported, "Expected Native AOT.");
        if (args is ["--postgres-table-rules", var directory])
        {
            RenderCases.WritePostgresTableFixtures(directory);
            return;
        }
        var book = Table.Define(N("Book"));
        var id = book.Column("Id", SqlTypes.Int64);
        var price = book.Column("Price", SqlTypes.NullableInt64);
        var query = Sql.Select(id).From(book);
        var draft = Sql.CreateTemporaryTableIfNotExists("Archive");
        var table = draft.Column(N("Id"), SqlTypes.Int64).Column(N("Price"), SqlTypes.NullableInt64)
            .PrimaryKey(N("Id")).OnCommitPreserveRows().Comment("archive");
        var created = table.ToCommand().Node;
        Check(created.Existence == DdlExistence.IfNotExists && created.Actions is [DefineTable {
            Scope: DdlTableScope.Temporary, OnCommit: DdlCommitMode.PreserveRows, Elements.Length: 3 }], "Table options and ordering");
        Check(draft.ToCommand().Node.Actions is [DefineTable { Elements.IsEmpty: true }], "Shared receiver mutated");
        Reject(() => table.Column(N("Id"), SqlTypes.Text).ToCommand());
        Reject(() => draft.Columns(N("Id")).ToCommand());
        Reject(() => draft.WithData());
        var ctas = draft.Columns(N("BookId")).As(query).WithNoData().ToCommand();
        Check(ctas.Node.Actions is [DefineTable { As: not null, SourceShape.Columns.Length: 1, Data: DdlDataMode.WithNoData }], "CTAS shape");
        Reject(() => draft.Columns(N("a"), N("b")).As(query).ToCommand());
        Reject(() => Sql.CreateView("v").ToCommand());
        Reject(() => Sql.CreateView("v", N("a"), N("b")).As(query).ToCommand());
        Check(Sql.CreateOrReplaceView("v", N("BookId")).As(query).ToCommand().Node.Existence == DdlExistence.OrReplace, "View replacement");

        var index = Sql.CreateUniqueIndexIfNotExists("ix");
        Reject(() => index.ToCommand());
        Reject(() => index.On(book, book.As("other").Column("Id", SqlTypes.Int64)), "KORM-SCOPE-001");
        var idx = index.On(book, id).Include(price).ExcludeNullKeys().ToCommand();
        Check(idx.Node.Actions is [DefineIndex { Unique: true, ExcludeNullKeys: true, Keys.Length: 1, Include.Length: 1 }], "Index options");
        Reject(() => index.On(book, id).Include(book.As("other").Column("Price", SqlTypes.NullableInt64)));
        Check(Sql.DropIndexIfExists("ix").On(N("Book")).Cascade().ToCommand().Node.Actions is [DropObject { OnTable: not null, Dependencies: DdlDependencyMode.Cascade }], "Drop index qualification");

        var firstSchema = Table.Define(new(["lib_a", "books"]));
        var secondSchema = Table.Define(new(["lib_b", "books"]));
        var firstId = firstSchema.Column("id", SqlTypes.Int64);
        var originalNode = firstId.Node;
        Check(Sql.CommentOnColumn(firstId).Remove().ToCommand().Node.Name!.Segments.SequenceEqual(["lib_a", "books", "id"]) &&
            Sql.CommentOnColumn(secondSchema.Column("id", SqlTypes.Int64)).Remove().ToCommand().Node.Name!.Segments
                .SequenceEqual(["lib_b", "books", "id"]) && ReferenceEquals(firstId.Node, originalNode),
            "Physical owner metadata preserves schema ambiguity and field identity.");
        Reject(() => Sql.CommentOnColumn(firstSchema.As("b").Column("id", SqlTypes.Int64)), "KORM-SCOPE-001");
        Reject(() => Sql.CommentOnColumn(Sql.Literal(1L)), "KORM-SCOPE-001");
        var derived = Sql.Select(firstId).From(firstSchema).AsTable("derived");
        Reject(() => Sql.CommentOnColumn(derived.Column(derived.Shape.Columns[0].Alias, SqlTypes.Int64)), "KORM-SCOPE-001");
        var extra = Sql.Column(N("extra"), SqlTypes.Int64);
        SqlTableElement key = Sql.PrimaryKey(N("extra"));
        var typedAlter = Sql.AlterTable(book);
        Check(typedAlter.Add((SqlTableElement)extra).First().ToCommand().Node.Actions is
            [AddColumn { Position.Kind: DdlPositionKind.First }], "Single table element keeps position transitions.");
        Check(typedAlter.Add(new SqlColumnDefinition[] { extra }).First().ToCommand().Node.Actions is [AddColumn],
            "Single column array uses the single-add branch.");
        Check(typedAlter.Add(new SqlTableElement[] { extra, key }).ToCommand().Node.Actions is
            [AlterTableActions { Actions: [AddColumn, AddConstraint] }], "Mixed ordered table elements.");
        Reject(() => typedAlter.Add(Array.Empty<SqlTableElement>()));
        Check(typedAlter.ChangeColumn(id, price).Set(SqlTypes.NullableInt64).ToCommand().Node.Actions is [ChangeColumnDefinition],
            "Declared replacement carrier.");
        Reject(() => typedAlter.ChangeColumn(id, price).Set(SqlTypes.Text));
        Check(typedAlter.AlterColumn(id).SetDefault(5L).ToCommand().Node.Actions is [ChangeDefault { DefaultValue: LiteralNode }],
            "Selected column literal descriptor.");
        Check(Sql.CreateView("v", (string[])["declared"]).As(query).ToCommand().Node.Actions is
            [DefineView { OutputNames: [{ Segments: ["declared"] }] }], "String view output array.");
        Check(Sql.AlterView(book, new IField[] { price }).As(query).ToCommand().Node.Actions is
            [DefineView { OutputNames: [{ Segments: ["Price"] }] }], "ALTER VIEW AS output names.");
        Check(Sql.AlterView(book, new IField[] { price }).RenameTo(N("v")).ToCommand().Node.Actions is
            [RenameObject], "A view rename does not consume replacement output columns.");
        Reject(() => Sql.AlterView(book, id, price).As(query).ToCommand());
        var domain = Sql.CreateDomain("amount");
        Check(domain.As<long>().Default(5L).ToCommand().Node.Actions is [DefineDomain { Default: LiteralNode }],
            "CLR type witness and domain default.");
        Check(Sql.AlterDomain(N("amount"), SqlTypes.Int64).SetDefault(5L).ToCommand().Node.Actions is [ChangeDefault],
            "Declared ALTER DOMAIN default.");
        Reject(() => Sql.AlterDomain(N("amount"), SqlTypes.Int64).SetDefault(Sql.Literal(5)));

        var value = Sql.Value<long>();
        Check(value.Node is DomainValueNode { Type.Id.Value: "int64" } &&
            ReferenceEquals(value.Captured, ParameterValues.Empty), "CLR domain VALUE is a typed slot-free field.");
        Check(Sql.Value(SqlTypes.NullableInt32).Node is DomainValueNode { Type.Nullability: SqlNullability.Nullable },
              "Nullable domain VALUE descriptor.");
        try { Sql.Value<Version>(); throw new InvalidOperationException("Undefined domain base inferred."); }
        catch (ArgumentException e) when (Equals(e.Data["KordaCode"], "KORM-TYPE-001")) { }
        var checkedValue = value.Gt(Sql.Literal(0L));
        Reject(() => QueryValidator.Validate(Sql.Select(value).Node), "KORM-SCOPE-001");
        Reject(() => domain.As(SqlTypes.Int64).Default(value).ToCommand(), "KORM-SCOPE-001");
        Reject(() => draft.Check(checkedValue).ToCommand(), "KORM-SCOPE-001");
        Reject(() => Sql.AlterDomain("amount").Add(Sql.Check(checkedValue)).ToCommand(), "KORM-SCOPE-001");
        Reject(() => Sql.AlterDomain(N("amount"), SqlTypes.NullableInt64).Add(Sql.Check(checkedValue)).ToCommand(), "KORM-SCOPE-001");
        Reject(() => domain.As(SqlTypes.Int32).Constraint(Sql.Check(checkedValue)).ToCommand(), "KORM-SCOPE-001");
        Reject(() => domain.As(SqlTypes.Int64).Constraint(Sql.Check(id.Gt(Sql.Literal(0L)))).ToCommand(), "KORM-SCOPE-001");
        var subquery = Sql.Select(value);
        Reject(() => domain.As(SqlTypes.Int64).Constraint(Sql.Check(Sql.Exists(subquery))).ToCommand(), "KORM-SCOPE-001");
        Check(ReferenceEquals(new ExpansionTree().Visit(value.Node), value.Node), "VALUE identity survives expansion traversal.");
        Reject(() => domain.ToCommand());
        var d = domain.As(SqlTypes.Int64).Default(5L, SqlTypes.Int64).ToCommand();
        Check(d.Node.Actions is [DefineDomain { BaseType.Id.Value: "int64", Default: LiteralNode }], "Domain base and default");
        Reject(() => domain.As(SqlTypes.Int64).Default(5, SqlTypes.Int32));
        Check(Sql.CreateType("empty").AsEnum().ToCommand().Node.Actions is [DefineEnum { Labels.IsEmpty: true }], "Explicit empty enum");
        Reject(() => Sql.CreateType("t").ToCommand());
        Reject(() => Sql.CreateType("t").AsEnum("a", "a").ToCommand());
        var plain = Sql.Column(N("value"), SqlTypes.Text);
        Check(Sql.CreateType("t").As(plain).ToCommand().Node.Actions is [DefineComposite { Attributes.Length: 1 }], "Composite attribute");
        Reject(() => Sql.CreateType("t").As(plain, plain).ToCommand());
        var smallSequence = Sql.Sequence(N("s"), SqlTypes.Int16);
        var declared = Sql.CreateSequence(smallSequence).StartWith(3).IncrementBy(Sql.Literal((short)2)).ToCommand();
        Check(declared.Node.Actions is [DefineSequence { Type: null, Start.Value: LiteralNode { Type.Id.Value: "int16" },
            Increment.Value: LiteralNode { Type.Id.Value: "int16" } }], "Sequence input type is independent of emitted AS.");
        var retyped = Sql.CreateSequenceIfNotExists(smallSequence).As<int>().StartWith(4).ToCommand();
        Check(retyped.Node.Actions is [DefineSequence { Type.Id.Value: "int32", Start.Value: LiteralNode { Type.Id.Value: "int16" } }],
            "Explicit AS does not change the target's numeric conversion.");
        Reject(() => Sql.CreateSequence(smallSequence).StartWith(32768));
        Reject(() => Sql.AlterSequence(smallSequence).RestartWith(Sql.Literal(3L)));
        Check(Sql.AlterSequenceIfExists(smallSequence).MinValue(new Param<short>("minimum", SqlTypes.Int16)).ToCommand().Node.Actions is
            [DefineSequence { Min.Value: ParameterNode }], "Declared ALTER sequence option preserves its slot type.");
        var sequence = Sql.CreateSequence("s").As(SqlTypes.Int64).StartWith(5).IncrementBy(1).NoMaxValue().NoCycle().ToCommand();
        Check(sequence.Node.Actions is [DefineSequence { Start.Choice: DdlSequenceChoice.Explicit, Max.Choice: DdlSequenceChoice.None, Cycle: false }], "Sequence option tags");
        Reject(() => Sql.CreateSequence("s").IncrementBy(0).ToCommand());
        Reject(() => Sql.CreateSequence("s").MinValue(9).StartWith(1).ToCommand());
        Reject(() => Sql.CreateSequence("s").NoCache().Cache(3));

        var alter = Sql.AlterTable("Book");
        Reject(() => alter.ToCommand());
        var pending = alter.RenameColumnIfExists(N("x"));
        Reject(() => pending.ToCommand());
        Check(pending.To(N("y")).ToCommand().Node.Actions is [RenameColumn { IfColumnExists: true }], "Conditional rename");
        Reject(() => pending.AddColumn(plain));
        Check(alter.AddColumn(plain).First().ToCommand().Node.Actions is [AddColumn { Position.Kind: DdlPositionKind.First }], "Column position");
        Reject(() => alter.AddColumn(plain).First().After(N("x")));
        Check(alter.DropColumns(N("a"), N("b")).ToCommand().Node.Actions is [AlterTableActions { Actions.Length: 2 }], "Multi-action drop");
        Check(Sql.AlterDatabase("db").RenameTo(N("newdb")).ToCommand().Node.Actions is [RenameObject], "Database rename");
        Check(Sql.AlterSchema("archive").RenameTo(N("old")).ToCommand().Node.Actions is [RenameObject], "Schema rename");
        Check(Sql.AlterDomain("d").DropNotNull().ToCommand().Node.Actions is [ChangeDomainNullability { Nullability: SqlNullability.Nullable }], "Domain alteration");
        Reject(() => Sql.AlterType("e").RenameValue("first").ToCommand());
        Check(Sql.AlterType("e").RenameValue("first").To("next").ToCommand().Node.Actions is [RenameEnumLabel("first", "next")], "Enum label rename");
        Check(Sql.Truncate(N("a"), N("b")).RestartIdentity().Restrict().ToCommand().Node.Actions is
            [TruncateTables { Tables.Length: 2, Identity: DdlIdentityRestart.Restart, Dependencies: DdlDependencyMode.Restrict }], "Truncate modes");
        Reject(() => Sql.TruncateTable("t").RestartIdentity().ContinueIdentity());
        Reject(() => Sql.Truncate());

        var fk = Sql.ForeignKey(N("Id"));
        Reject(() => table.Constraint(fk));
        Reject(() => fk.References(N("Target"), N("x"), N("y")));
        Check(table.Constraint(fk.References(N("Other"), N("Id")).OnDelete(ReferentialAction.Cascade)).ToCommand()
            .Node.Actions is [DefineTable { Elements.Length: 4 }], "Ordered foreign key");
        Reject(() => Sql.CommentOnTable(N("Book")).ToCommand());
        Check(Sql.CommentOnTable(N("Book")).Is("it's a book").ToCommand().Node.Actions is [CommentOn { Comment: "it's a book", HasValue: true }], "Quoted text retained as data");
        Check(Sql.CommentOnFunction(N("f"), SqlTypes.Int64.Descriptor).Remove().ToCommand().Node.Actions is [CommentOn { HasValue: true, Comment: null, ParameterTypes.Length: 1 }], "Comment removal and routine identity");
        var privileges = Sql.Grant(SqlPrivilege.Select, SqlPrivilege.Update).On(N("Book"));
        Reject(() => privileges.ToCommand());
        Check(privileges.To(Sql.Role(N("editor"))).WithGrantOption().ToCommand().Node.Actions is [Privileges { PrincipalKind: DdlPrincipalKind.Role, WithGrantOption: true }], "Grant role");
        Check(Sql.RevokeGrantOptionFor(SqlPrivilege.Select).On(book).FromPublic().ToCommand().Node.Actions is [Privileges { PrincipalKind: DdlPrincipalKind.Public, WithGrantOption: true }], "Grant option revocation");
        Reject(() => Sql.Grant());
        Reject(() => privileges.On(N("Author")));
        Reject(() => privileges.ToPublic().ToPublic());

        var changed = Sql.AlterTable(book).ChangeColumnIfExists(N("Price"), N("Cost")).Set(SqlTypes.Decimal).ToCommand();
        Check(changed.Node.Actions is [ChangeColumnDefinition { Existence: DdlExistence.IfExists, Column.Name.Segments: ["Cost"] }],
            "A conditional CHANGE must retain its replacement name and type");
        Reject(() => Sql.AlterTable(book).AlterColumn(id).SetDefault(7, SqlTypes.Int32));
        Check(Sql.AlterTable(book).AlterColumn(id).SetDefault(7L, SqlTypes.Int64).ToCommand().Node.Actions is [ChangeDefault],
            "Typed ALTER default");
        Reject(() => Sql.AlterTable(book).ChangeColumn(N("a"), N("b")).ToCommand());
        var forged = SqlSemanticBuilder.DdlCommand(DdlVerb.Create, DdlObject.Table, N("a"), DdlExistence.Default,
            [new DropObject(null, DdlDependencyMode.Default, DdlTableScope.Persistent)], DdlCommandRequirement.Native);
        Reject(() => SqlSemanticBuilder.CompleteDdl(forged));
        Reject(() => Sql.Privilege("SELECT arbitrary"));
        Check(Sql.CreateIndexIfNotExists().On(book, id).ToCommand().Node.Name is null, "Unnamed conditional index");

        var namedIndex = Sql.CreateIndex("ix_name").On("Book", "Id").Include(N("Price")).ToCommand();
        Check(namedIndex.Node.Actions is [DefineIndex { NamedKeys: [{ Segments: ["Id"] }], Include: [{ Segments: ["Price"] }] }],
            "Untyped index identifiers retained as names");
        var order = Sql.CreateTable("tuple").TableElements(Sql.Column(N("A"), SqlTypes.Int64),
            Sql.Constraint("u").Unique(N("A")), Sql.Column(N("B"), SqlTypes.Text)).ToCommand();
        Check(order.Node.Actions is [DefineTable { Elements: [TableColumnElement, TableConstraintElement, TableColumnElement] }],
            "Mixed table-element order");
        var sig = Sql.CommentOnProcedure(N("p")).Parameters(SqlTypes.Int64.Descriptor).Is(null).ToCommand();
        Check(sig.Node.Actions is [CommentOn { ParametersSpecified: true, HasValue: true, Comment: null }], "Routine comment signature");
        Reject(() => Sql.CommentOnProcedure(N("p")).Parameters().Parameters());

        var author = Table.Define(N("Author"));
        var authorId = author.Column("Id", SqlTypes.Int64);
        var typed = Sql.Constraint("author_fk").ForeignKey(id);
        var complete = typed.References(author, authorId);
        Check(complete.Node.SourceRelation == book.Id && complete.Node.ReferencedRelation == author.Id &&
            complete.Node.ColumnTypes.SequenceEqual([SqlTypes.Int64.Descriptor]) &&
            complete.Node.ReferencedTypes.SequenceEqual([SqlTypes.Int64.Descriptor]), "Typed foreign key lineage");
        Reject(() => typed.References(author, id), "KORM-SCOPE-001");
        var domainId = author.Column("Id", SqlTypes.Define<long>(SqlTypes.Int64.Descriptor with { Id = new("domain-id") }));
        Reject(() => typed.References(author, domainId));
        var degree22 = Sql.ForeignKey(
            book.Column("C0", SqlTypes.Int32), book.Column("C1", SqlTypes.Int32),
            book.Column("C2", SqlTypes.Int32), book.Column("C3", SqlTypes.Int32),
            book.Column("C4", SqlTypes.Int32), book.Column("C5", SqlTypes.Int32),
            book.Column("C6", SqlTypes.Int32), book.Column("C7", SqlTypes.Int32),
            book.Column("C8", SqlTypes.Int32), book.Column("C9", SqlTypes.Int32),
            book.Column("C10", SqlTypes.Int32), book.Column("C11", SqlTypes.Int32),
            book.Column("C12", SqlTypes.Int32), book.Column("C13", SqlTypes.Int32),
            book.Column("C14", SqlTypes.Int32), book.Column("C15", SqlTypes.Int32),
            book.Column("C16", SqlTypes.Int32), book.Column("C17", SqlTypes.Int32),
            book.Column("C18", SqlTypes.Int32), book.Column("C19", SqlTypes.Int32),
            book.Column("C20", SqlTypes.Int32), book.Column("C21", SqlTypes.Int32));
        var fk22 = degree22.References(author,
            author.Column("K0", SqlTypes.Int32), author.Column("K1", SqlTypes.Int32),
            author.Column("K2", SqlTypes.Int32), author.Column("K3", SqlTypes.Int32),
            author.Column("K4", SqlTypes.Int32), author.Column("K5", SqlTypes.Int32),
            author.Column("K6", SqlTypes.Int32), author.Column("K7", SqlTypes.Int32),
            author.Column("K8", SqlTypes.Int32), author.Column("K9", SqlTypes.Int32),
            author.Column("K10", SqlTypes.Int32), author.Column("K11", SqlTypes.Int32),
            author.Column("K12", SqlTypes.Int32), author.Column("K13", SqlTypes.Int32),
            author.Column("K14", SqlTypes.Int32), author.Column("K15", SqlTypes.Int32),
            author.Column("K16", SqlTypes.Int32), author.Column("K17", SqlTypes.Int32),
            author.Column("K18", SqlTypes.Int32), author.Column("K19", SqlTypes.Int32),
            author.Column("K20", SqlTypes.Int32), author.Column("K21", SqlTypes.Int32));
        Check(fk22.Node.Columns.Length == 22 && fk22.Node.Columns[^1].Segments[0] == "C21" &&
            fk22.Node.ReferencedColumns[^1].Segments[0] == "K21", "Degree-22 key order");
        var fkN = Sql.ForeignKey(Enumerable.Range(0, 23).Select(i => (IField)book.Column("f" + i, SqlTypes.Int32)));
        var refN = fkN.References(author, Enumerable.Range(0, 23).Select(i => (IField)author.Column("r" + i, SqlTypes.Int32)));
        Check(refN.Node.ReferencedTypes.Length == 23, "Variable-degree typed foreign key");
        Reject(() => fkN.References(author, new IField[] { authorId }));
        var visited = new List<IField>();
        var twoFields = Sql.Select(id, price).From(book);
        var dynamicNames = Sql.CreateView("new_view", field =>
        {
            visited.Add(field);
            return ReferenceEquals(field, id) ? "book_id" : "book_price";
        });
        Check(visited.Count == 0, "View naming callback ran before As");
        var firstView = dynamicNames.As(twoFields);
        var secondView = dynamicNames.As(twoFields);
        Check(visited.SequenceEqual([id, price, id, price]) && firstView.ViewOutputName is null && secondView.ViewOutputName is null &&
            firstView.ToCommand().Node.Actions is [DefineView { OutputNames: [{ Segments: ["book_id"] }, { Segments: ["book_price"] }] }],
            "View callback order, immutable branch reuse and release after As");
        var sentinel = new InvalidOperationException("name failure");
        int namesVisited = 0;
        var failingNames = Sql.CreateView("v", _ => { namesVisited++; throw sentinel; });
        try { failingNames.As(twoFields); throw new InvalidOperationException("Expected naming callback failure"); }
        catch (InvalidOperationException e) when (ReferenceEquals(e, sentinel)) { }
        Check(namesVisited == 1, "Naming failure must precede later projection field evaluation");

        var routine = Sql.InOut("setting", SqlTypes.NullableText);
        Check(routine.Mode == RoutineParameterMode.InputOutput && routine.Type.Descriptor == SqlTypes.NullableText.Descriptor, "Routine direction and type");
        var slot = new Param<long>("setting", SqlTypes.Int64);
        var block = Sql.Begin(Sql.Savepoint("s"), Sql.SetLocal("n", slot), Sql.Rollback().ToSavepoint("s"), Sql.Commit());
        Check(block.Node is StatementBlockNode { Statements: [ControlStatementNode { Operation: ControlStatementKind.Savepoint },
            ControlStatementNode { Operation: ControlStatementKind.SetLocal, Value: ParameterNode parameter },
            ControlStatementNode { Operation: ControlStatementKind.RollbackToSavepoint }, ControlStatementNode { Operation: ControlStatementKind.Commit }] } &&
            parameter.Slot == slot.Id, "Ordered control graph with original slot identity");
        Check(Sql.Begin().Node is StatementBlockNode { Statements.IsEmpty: true }, "Explicit empty anonymous block");
        Check(Sql.Begin(Sql.Statement(ctas), Sql.NullStatement()).Node is StatementBlockNode { Statements.Length: 2 }, "Completed DDL in block");
        Check(Sql.Constraint("u_price").Unique((IEnumerable<IField>)[price]).NotEnforced().Node is
            { Kind: DdlConstraintKind.Unique, Name: not null, Enforced: false, ColumnTypes.Length: 1 },
            "Enumerated fields retain the named key's descriptor");
        Check(Sql.ForeignKey("price", "id").References("parent", new[] { "p", "k" }).Node.ReferencedColumns.Length == 2,
            "Unqualified composite foreign key and target");
        Reject(() => Sql.ForeignKey("price", "id").References("parent", "p"));
        Reject(() => Sql.PrimaryKey((IEnumerable<IField>)[price, Table.Define(N("other")).Column("id", SqlTypes.Int64)]));
        Check(Sql.AlterTable("Book").RenameColumn("Price").To("Cost").ToCommand().Node.Actions is [RenameColumn],
            "Unqualified ALTER identifiers");
        Check(Sql.Grant((IEnumerable<SqlPrivilege>)[SqlPrivilege.Select]).On("Book").To(Sql.User("reader")).ToCommand()
            .Node.Actions is [Privileges { PrincipalKind: DdlPrincipalKind.User }], "Enumerated grants retain the user identity");
        var fields = new IField[] { price, id };
        var composed = Sql.CreateType("pair").As((IEnumerable<IField>)fields).ToCommand();
        Array.Reverse(fields);
        Check(composed.Node.Actions is [DefineComposite { Attributes: [{ Name.Segments: ["Price"] }, { Name.Segments: ["Id"] }] }],
            "Composite attribute enumeration is frozen");
        Check(Sql.AlterTable("Book").DropColumns(fields).ToCommand().Node.Actions is [AlterTableActions { Actions.Length: 2 }],
            "Drop columns retain ordered field names");
        Check(Sql.TruncateTable((IEnumerable<Table>)[book]).ToCommand().Node.Actions is [TruncateTables { Tables.Length: 1 }],
            "Enumerated truncate targets");
        Reject(() => Sql.DropType(Array.Empty<SqlName>()));
        var partial = Sql.CreateIndex("ix2").On(book, id);
        Check(partial.Where(Array.Empty<Condition>()).ToCommand().Node.Actions is [DefineIndex { Predicate: TruthNode { Value: true } }],
            "An empty conjunction is true");
        var callbackOrdinals = new List<int>();
        var replacement = Sql.CreateOrReplaceView("generated", (field, ordinal) =>
        {
            callbackOrdinals.Add(ordinal);
            return "f" + ordinal;
        });
        var projected = Sql.SelectDynamic(id, price).From(book);
        var completedView = replacement.As(projected);
        Check(replacement.As(projected).ToCommand().Node.Existence == DdlExistence.OrReplace &&
            completedView.ToCommand().Node.Actions is [DefineView { OutputNames.Length: 2 }] &&
            completedView.ViewOutputName is null && callbackOrdinals.SequenceEqual([0, 1, 0, 1]),
            "Indexed view naming is ordered, restarts per branch, and releases the callback at AS");
        RenderCases.Run();
        if (args.Length == 1) RenderCases.WriteDatabaseFixtures(args[0]);
        Console.WriteLine("DDL state, scope, options, control and routine metadata verified.");
    }
}
