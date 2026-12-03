using System.Collections.Immutable;
using System.Globalization;

namespace Korda.Orm;

// Static grammar from jOOQ 3.21.10 Create*Impl, Alter*Impl, Drop*Impl, CommentOnImpl,
// GrantImpl, RevokeImpl, SetSchema and StartTransaction (3c58109e7ab69772de75e640852935ee7e284177).
// Each SQL operand is visited by the active writer; identifiers keep their original segment boundaries.
internal sealed partial class DdlStatementRenderer
{
    private readonly ISqlWriter writer;
    private readonly DatabaseFamily family;
    private readonly List<(string? Text, SqlNode? Child)> parts = [];

    private DdlStatementRenderer(ISqlWriter writer) => (this.writer, family) = (writer, writer.Profile.Family);
    private bool Pg => family == DatabaseFamily.PostgreSql;
    private bool Lite => family == DatabaseFamily.Sqlite;
    private bool Mysql => family is DatabaseFamily.MySql or DatabaseFamily.MariaDb;

    internal static bool TryWrite(SqlNode node, ISqlWriter writer)
    {
        if (node is DomainValueNode)
            throw new KordaOrmException("KORM-SCOPE-001", "DDL.Domain", "VALUE requires a validated enclosing domain CHECK.");
        if (node is not (DdlCommandNode or ControlStatementNode or StatementBlockNode)) return false;
        var renderer = new DdlStatementRenderer(writer);
        var profile = writer.Profile;
        var (firstMajor, firstMinor, endMajor, endMinor) = profile.Family switch
        {
            DatabaseFamily.PostgreSql => (18, 0, 19, 0),
            DatabaseFamily.Sqlite => (3, 45, 4, 0),
            DatabaseFamily.MySql => (8, 4, 8, 5),
            DatabaseFamily.MariaDb => (11, 8, 11, 9),
            _ => (0, 0, 0, 0)
        };
        static bool Boundary(Version version, int major, int minor) =>
            version.Major == major && version.Minor == minor && version.Build <= 0 && version.Revision <= 0;
        if (endMajor == 0 || !Boundary(profile.MinimumVersion, firstMajor, firstMinor) ||
            !Boundary(profile.MaximumExclusive, endMajor, endMinor))
            renderer.Missing("ddl.profile.version");
        switch (node)
        {
            case DdlCommandNode ddl:
                SqlSemanticBuilder.CompleteDdl(ddl);
                renderer.Command(ddl);
                break;
            case ControlStatementNode control:
                renderer.Control(control);
                break;
            case StatementBlockNode block:
                renderer.Block(block);
                break;
        }
        // Queue syntax and children until every selected option has passed its grammar checks.
        foreach (var (text, child) in renderer.parts)
            if (child is not null) writer.Visit(child, 0);
            else writer.Write(text!);
        return true;
    }

    private void Text(string sql) => parts.Add((sql, null));
    private void Name(SqlName name) => Text(writer.Identifier(name));
    private void Words(string keyword, SqlName name) { Text(keyword); Name(name); }
    private void Need(bool permitted, string operation)
    {
        if (!permitted) throw new KordaOrmException("KORM-DIALECT-004", operation, "The selected profile cannot render this statement variant.")
            { Profile = writer.Profile };
    }
    private void Missing(string operation) =>
        throw new KordaOrmException("KORM-DIALECT-001", operation, "The selected statement variant has no verified renderer.")
            { Profile = writer.Profile };

    private void Items<T>(IReadOnlyList<T> items, Action<T> write)
    {
        for (int i = 0; i < items.Count; i++)
        {
            if (i > 0) Text(", ");
            write(items[i]);
        }
    }

    private void Names(IReadOnlyList<SqlName> names) { Text("("); Items(names, Name); Text(")"); }
    private void Literal(string value) =>
        parts.Add((null, SqlSemanticBuilder.Literal(LiteralValue.Create(value, SqlTypes.Text), SqlTypes.Text.Descriptor)));

    private void Child(SqlNode node)
    {
        // Durable object definitions cannot contain request parameters in place of stored SQL text.
        static bool HasSlot(SqlNode n) => n is ParameterNode or InNode || QueryExpressions.Children(n).Any(HasSlot);
        SqlFragmentWriter.ValidateProfiles(node, writer.Profile);
        Need(!HasSlot(node), "ddl.stored-expression.parameter");
        parts.Add((null, node));
    }

    private static string ObjectName(DdlObject obj) => obj switch
    {
        DdlObject.Table => "TABLE", DdlObject.View => "VIEW", DdlObject.MaterializedView => "MATERIALIZED VIEW",
        DdlObject.Index => "INDEX", DdlObject.Schema => "SCHEMA", DdlObject.Database => "DATABASE",
        DdlObject.Domain => "DOMAIN", DdlObject.Type => "TYPE", DdlObject.Sequence => "SEQUENCE",
        _ => throw DdlOperations.Invalid("Unknown DDL object.")
    };

    private void Existence(DdlExistence existence)
    {
        if (existence == DdlExistence.IfExists) Text("IF EXISTS ");
        else if (existence == DdlExistence.IfNotExists) Text("IF NOT EXISTS ");
    }

    private void Command(DdlCommandNode d)
    {
        switch (d.Verb)
        {
            case DdlVerb.Create: Create(d); return;
            case DdlVerb.Drop: Drop(d, (DropObject)d.Actions[0]); return;
            case DdlVerb.Alter: Alter(d); return;
            case DdlVerb.Comment: Comment(d, (CommentOn)d.Actions[0]); return;
            case DdlVerb.Grant or DdlVerb.Revoke: Privilege(d, (Privileges)d.Actions[0]); return;
            case DdlVerb.Truncate:
                Need(!Lite, "truncate.identity-and-triggers");
                var truncate = (TruncateTables)d.Actions[0];
                Need(Pg || (truncate.Tables.Length == 1 && truncate.Identity == DdlIdentityRestart.Default &&
                    truncate.Dependencies == DdlDependencyMode.Default), "truncate.options");
                Text("TRUNCATE TABLE "); Items(truncate.Tables, Name);
                if (truncate.Identity == DdlIdentityRestart.Restart) Text(" RESTART IDENTITY");
                if (truncate.Identity == DdlIdentityRestart.Continue) Text(" CONTINUE IDENTITY");
                Dependency(truncate.Dependencies);
                return;
            default: Missing("ddl.verb"); return;
        }
    }

    private void Create(DdlCommandNode d)
    {
        var action = d.Actions[0];
        if (action is DefineTable declaration)
        {
            var table = PhysicalTable(declaration);
            if (Pg && (table.Comment is not null || table.Elements.Any(e => e is TableIndexElement)))
            {
                PostgreSqlTableWithObjects(d, table);
                return;
            }
            action = table;
        }
        if (Pg && d.Object == DdlObject.View && d.Existence == DdlExistence.IfNotExists)
        {
            // jOOQ Tools.tryCatch(CREATE_VIEW) handles only duplicate_table.
            var wrappedView = new DdlStatementRenderer(writer);
            wrappedView.Text("BEGIN ");
            wrappedView.Create(d with { Existence = DdlExistence.Default });
            wrappedView.Text("; EXCEPTION WHEN SQLSTATE '42P07' THEN NULL; END");
            wrappedView.WrapPostgreSqlBody();
            parts.AddRange(wrappedView.parts);
            return;
        }
        if (action is DefineNamespace) Need(!Lite, "create.namespace");
        if (action is DefineDomain or DefineEnum or DefineEnumExpressions or DefineComposite || d.Object == DdlObject.MaterializedView)
            Need(Pg, "create.postgresql-object");
        if (action is DefineSequence) Need(Pg || family == DatabaseFamily.MariaDb, "create.sequence");
        if (d.Existence == DdlExistence.OrReplace)
            Need(d.Object == DdlObject.View && !Lite, "create.or-replace");
        if (d.Existence == DdlExistence.IfNotExists)
        {
            if (Pg && d.Object is DdlObject.Type or DdlObject.Domain or DdlObject.Database or DdlObject.View)
                Need(false, "create.if-not-exists");
            if (family == DatabaseFamily.MySql && d.Object is DdlObject.Index or DdlObject.View)
                Need(false, "create.if-not-exists");
        }
        Text(d.Existence == DdlExistence.OrReplace ? "CREATE OR REPLACE " : "CREATE ");
        if (action is DefineView { As: { } body } && ViewQueryWriter.Access(body) == ViewAccess.ReadOnly && Mysql)
            Text("ALGORITHM=TEMPTABLE ");
        if (action is DefineTable t && t.Scope != DdlTableScope.Persistent)
        {
            if (t.Scope is DdlTableScope.GlobalTemporary or DdlTableScope.LocalTemporary)
                Need(Pg, "create.temporary.scope");
            Text(t.Scope switch { DdlTableScope.GlobalTemporary => "GLOBAL TEMPORARY ",
                DdlTableScope.LocalTemporary => "LOCAL TEMPORARY ", _ => "TEMPORARY " });
        }
        if (action is DefineIndex { Unique: true }) Text("UNIQUE ");
        Text(ObjectName(d.Object)); Text(" "); Existence(d.Existence);
        if (d.Name is { } targetName)
            Name(action is DefineIndex && Pg ? targetName.Slice(targetName.Segments.Length - 1, 1) : targetName);
        else if (action is DefineIndex anonymous && !Pg) Name(GeneratedIndexName(anonymous));
        else Need(Pg && d.Existence == DdlExistence.Default, "index.unnamed");
        switch (action)
        {
            case DefineTable table: Table(table, d.Name); break;
            case DefineIndex index: Index(index); break;
            case DefineView v:
                if (!v.OutputNames.IsEmpty) Names(v.OutputNames);
                var access = ViewQueryWriter.Access(v.As!);
                Need(access == ViewAccess.Default || d.Object == DdlObject.View, "view.access.materialized");
                Need(access != ViewAccess.CheckOption || !Lite, "view.check-option.sqlite");
                Need(access != ViewAccess.ReadOnly || !Pg || d.Existence != DdlExistence.OrReplace, "view.readonly.retained-update-rules");
                Text(" AS ");
                Child(ViewQueryWriter.Body(v.As!, family));
                if (access == ViewAccess.CheckOption) Text(" WITH CASCADED CHECK OPTION");
                if (v.Data != DdlDataMode.Default) Text(v.Data == DdlDataMode.WithData ? " WITH DATA" : " WITH NO DATA");
                break;
            case DefineDomain dom:
                Text(" AS "); TypeName(dom.BaseType!);
                if (dom.Default is { } def) { Text(" DEFAULT "); Child(def); }
                foreach (var constraint in dom.Constraints) { Text(" "); Constraint(constraint, dom.BaseType); }
                break;
            case DefineEnum e:
                Text(" AS ENUM ("); Items(e.Labels, Literal); Text(")"); break;
            case DefineEnumExpressions e:
                Text(" AS ENUM ("); Items(e.Labels, StructuralLabel); Text(")"); break;
            case DefineComposite c:
                Text(" AS ("); Items(c.Attributes, a => { Name(a.Name); Text(" "); TypeName(a.Type); }); Text(")"); break;
            case DefineSequence s: Sequence(s); break;
            case DefineNamespace ns when ns.Authorization is not null:
                Need(Pg && d.Object == DdlObject.Schema, "schema.authorization");
                Words(" AUTHORIZATION ", ns.Authorization); break;
        }
    }

    private DefineTable PhysicalTable(DefineTable t)
    {
        var omitted = t.Elements.OfType<TableColumnElement>().Where(c => ColumnGeneration.Virtual(c.Column, writer.Profile))
            .Select(c => c.Column.Name).ToHashSet();
        if (omitted.Count > 0)
        {
            var physical = t.Elements.Where(e => e is not TableColumnElement c || !omitted.Contains(c.Column.Name)).ToImmutableArray();
            bool References(SqlNode? operand) => operand != null && (operand is ColumnNode column && omitted.Contains(column.Name) ||
                QueryExpressions.Children(operand).Any(References));
            foreach (var element in physical)
            {
                bool usesVirtual = element switch
                {
                    TableConstraintElement c => c.Constraint.Columns.Any(omitted.Contains) || References(c.Constraint.Check),
                    TableIndexElement i => i.Definition.OrderedKeys().Any(k => k.Name != null && omitted.Contains(k.Name) || References(k.Sort?.Expression)) ||
                        i.Definition.Include.Any(omitted.Contains) || References(i.Definition.Predicate),
                    TableColumnElement c => References(c.Column.Default) || !ColumnGeneration.Client(c.Column, writer.Profile) && References(c.Column.GeneratedExpression),
                    _ => false
                };
                Need(!usesVirtual, "table.client-virtual-reference");
            }
            t = t with { Elements = physical };
        }
        return t;
    }

    private void Table(DefineTable t, SqlName? name)
    {
        if (t.Elements.IsEmpty && t.As is null) Need(Pg, "create.empty-table");
        if (t.As is not null && t.Elements.Any(e => e is not TableOutputName))
            Missing("ctas.typed-column-lowering");
        bool derivedNames = t.As is not null && !t.Elements.IsEmpty && !Pg;
        if (!derivedNames && (!t.Elements.IsEmpty || t.As is null))
        {
            var selfKeys = Mysql ? t.Elements.OfType<TableConstraintElement>()
                .Select(element => element.Constraint).Where(constraint => constraint.Kind == DdlConstraintKind.PrimaryKey)
                .Select(constraint => constraint.Columns).Take(2).ToArray() : [];
            Text(" (");
            Items(t.Elements, element =>
            {
                switch (element)
                {
                    case TableColumnElement c: Column(c.Column); break;
                    case TableOutputName n: Name(n.Name); break;
                    case TableConstraintElement { Constraint: var constraint }:
                        ImmutableArray<SqlName> selfKey = default;
                        if (Mysql && constraint.Kind == DdlConstraintKind.ForeignKey && constraint.ReferencedTable == name)
                            selfKey = selfKeys is [var primary] ? primary : [];
                        Constraint(constraint, selfPrimaryKey: selfKey);
                        break;
                    case TableIndexElement i: InlineIndex(i); break;
                    default: Missing("create.table-element"); break;
                }
            });
            Text(")");
        }
        if (t.OnCommit != DdlCommitMode.Default)
        {
            Need(Pg, "table.on-commit");
            Text(t.OnCommit switch { DdlCommitMode.Drop => " ON COMMIT DROP", DdlCommitMode.DeleteRows => " ON COMMIT DELETE ROWS",
                _ => " ON COMMIT PRESERVE ROWS" });
        }
        if (t.Comment is not null)
        {
            Need(!Lite, "sqlite.table-comment.no-catalog-metadata");
            if (!Mysql) Missing("table.inline-comment-separate-statement");
            Text(" COMMENT "); Literal(t.Comment);
        }
        if (t.Storage is { } storage)
        {
            Need(t.As is null && t.OnCommit == DdlCommitMode.Default && t.Comment is null, "table.storage-combination");
            Text(" ");
            Child(storage);
        }
        if (t.As is not null)
        {
            Text(" AS ");
            if (derivedNames || !Pg && t.Data == DdlDataMode.WithNoData) TableSelect(t, derivedNames);
            else Child(t.As);
        }
        if (Pg && t.Data != DdlDataMode.Default)
        {
            Text(t.Data == DdlDataMode.WithNoData ? " WITH NO DATA" : " WITH DATA");
        }
    }

    private void Column(DdlColumn column)
    {
        Name(column.Name); Text(" "); TypeName(column.Type);
        if (column.CharacterSet is { } charset)
        {
            Need(Mysql, "column.character-set");
            Text(" CHARACTER SET "); Name(charset);
        }
        if (column.Collation is { } collation)
        {
            Need(Pg || collation.Segments.Length == 1, "column.qualified-collation");
            Text(" COLLATE "); Name(collation);
        }
        bool required = column.Type.Nullability == SqlNullability.NonNull;
        Need(!ColumnGeneration.Virtual(column, writer.Profile), "column.client-virtual-alter");
        var serverExpression = ColumnGeneration.Client(column, writer.Profile) ? null : column.GeneratedExpression;
        bool mysqlGenerated = family == DatabaseFamily.MySql && serverExpression is not null;
        Need(family != DatabaseFamily.MariaDb || !required || serverExpression is null, "column.generated-not-null");
        if (required && !mysqlGenerated) Text(" NOT NULL");
        if (column.Identity != DdlIdentity.Default)
        {
            Need(Pg, "column.identity-mode");
            Text(column.Identity == DdlIdentity.Always ? " GENERATED ALWAYS AS IDENTITY" : " GENERATED BY DEFAULT AS IDENTITY");
        }
        if (column.Default is { } def) { Text(" DEFAULT "); Child(def); }
        if (serverExpression is { } expression)
        {
            Text(" GENERATED ALWAYS AS ("); Child(expression); Text(")");
            Text(column.Generation == DdlGeneration.Virtual ? " VIRTUAL" : " STORED");
            if (mysqlGenerated && required) Text(" NOT NULL");
        }
    }

    private void TypeName(SqlTypeDescriptor type)
    {
        var f = type.Facets;
        if (f.Domain is not null || f.ElementType is not null) Missing("ddl.custom-type-name");
        if (Pg && type.Id.Value is "time" or "timestamp" or "timestamptz" && f.Precision > 6)
            Need(false, "postgresql.time.precision");
        string? sql = SqlTypeSpellings.Declaration(type, family);
        if (sql is null) Missing("ddl.type." + type.Id.Value);
        Text(sql!);
    }

    // Domain VALUE has already been scope- and type-checked by CompleteDdl. Only this
    // stored CHECK gets a keyword; all other children keep using the active scalar writer.
    private sealed class DomainCheckTokens(SqlProfile profile) : ExpansionTree
    {
        protected override SqlNode RewriteNode(SqlNode node) => node is DomainValueNode value
            ? new SqlFragmentNode(profile, ["VALUE"], [], [], value.Type)
            : base.RewriteNode(node);
    }

    private void Constraint(DdlConstraint c, SqlTypeDescriptor? domainBaseType = null, ImmutableArray<SqlName> selfPrimaryKey = default)
    {
        if (c.Kind is DdlConstraintKind.PrimaryKey or DdlConstraintKind.Unique or DdlConstraintKind.ForeignKey)
        {
            if (family == DatabaseFamily.MySql) Need(c.Columns.Length <= 16, "mysql.index.maximum-key-parts");
            if (Pg || family == DatabaseFamily.MariaDb) Need(c.Columns.Length <= 32, "index.maximum-key-parts");
        }
        if (c.Name is not null) { Words("CONSTRAINT ", c.Name); Text(" "); }
        switch (c.Kind)
        {
            case DdlConstraintKind.PrimaryKey: Text("PRIMARY KEY "); Names(c.Columns); break;
            case DdlConstraintKind.Unique: Text("UNIQUE "); Names(c.Columns); break;
            case DdlConstraintKind.Check:
                Text("CHECK (");
                Child(domainBaseType is null ? c.Check! : new DomainCheckTokens(writer.Profile).Visit(c.Check!));
                Text(")");
                break;
            case DdlConstraintKind.ForeignKey:
                var targets = c.ReferencedColumns;
                bool implicitTarget = Mysql && targets.IsEmpty;
                if (implicitTarget)
                {
                    // An omitted MariaDB target can silently resolve to a same-named secondary key.
                    // The CREATE TABLE definition or a declared parent supplies the ordered primary columns.
                    targets = selfPrimaryKey.IsDefault ? c.DeclaredPrimaryKey : selfPrimaryKey;
                    if (family == DatabaseFamily.MySql)
                        Need(!targets.IsDefaultOrEmpty, "mysql.foreign-key.explicit-target-columns");
                }
                Need(!Mysql || (c.OnDelete != DdlReferenceAction.SetDefault && c.OnUpdate != DdlReferenceAction.SetDefault),
                    "innodb.foreign-key.set-default");
                if (implicitTarget)
                {
                    if (family == DatabaseFamily.MariaDb)
                        Need(!targets.IsDefaultOrEmpty, "mariadb.foreign-key.unknown-primary-key");
                    Need(c.Columns.Length == targets.Length, family == DatabaseFamily.MySql
                        ? "mysql.foreign-key.primary-degree" : "mariadb.foreign-key.primary-degree");
                }
                Text("FOREIGN KEY "); Names(c.Columns); Words(" REFERENCES ", c.ReferencedTable!);
                if (!targets.IsEmpty) Names(targets);
                if (c.OnDelete != DdlReferenceAction.Default) { Text(" ON DELETE "); Text(ReferentialAction(c.OnDelete)); }
                if (c.OnUpdate != DdlReferenceAction.Default) { Text(" ON UPDATE "); Text(ReferentialAction(c.OnUpdate)); }
                break;
        }
        // The source serializes the flag only when enforcement is disabled.
        if (c.Enforced == false)
        {
            Need(Pg && c.Kind is DdlConstraintKind.ForeignKey or DdlConstraintKind.Check ||
                family == DatabaseFamily.MySql && c.Kind == DdlConstraintKind.Check, "constraint.not-enforced");
            Text(" NOT ENFORCED");
        }
        if (c.Deferrable is not null)
        {
            Need((Pg && c.Kind != DdlConstraintKind.Check) || (Lite && c.Kind == DdlConstraintKind.ForeignKey), "constraint.deferrable");
            Text(c.Deferrable.Value ? " DEFERRABLE" : " NOT DEFERRABLE");
            if (c.Timing == DdlTiming.InitiallyImmediate) Text(" INITIALLY IMMEDIATE");
            if (c.Timing == DdlTiming.InitiallyDeferred) Text(" INITIALLY DEFERRED");
        }
    }

    private static string ReferentialAction(DdlReferenceAction action) => action switch
    {
        DdlReferenceAction.NoAction => "NO ACTION", DdlReferenceAction.Restrict => "RESTRICT",
        DdlReferenceAction.Cascade => "CASCADE", DdlReferenceAction.SetNull => "SET NULL", DdlReferenceAction.SetDefault => "SET DEFAULT",
        _ => throw DdlOperations.Invalid("Unknown referential action.")
    };

    private void Index(DefineIndex index)
    {
        Words(" ON ", index.Table!); IndexKeys(index);
    }

    private void IndexKeys(DefineIndex index)
    {
        Text(" (");
        var keys = index.OrderedKeys().ToArray();
        Items(keys, key =>
        {
            IndexExpression(key);
            if (key.Sort is not { } sort) return;
            Text(sort.Direction.SqlSuffix());
            if (sort.Nulls != NullOrder.Unspecified)
            {
                Need(Pg, "index.null-order"); Text(sort.Nulls == NullOrder.First ? " NULLS FIRST" : " NULLS LAST");
            }
        });
        if (!index.Include.IsEmpty && !Pg)
        {
            Need(!index.Unique, "index.unique-include");
            foreach (var column in index.Include) Words(", ", column);
        }
        Text(")");
        if (!index.Include.IsEmpty && Pg) { Text(" INCLUDE "); Names(index.Include); }
        if (index.Predicate is not null) { Need(Pg || Lite, "index.predicate"); Text(" WHERE "); Child(index.Predicate); }
        else if (index.ExcludeNullKeys)
        {
            Need(Pg || Lite, "index.exclude-null-keys");
            Text(" WHERE ");
            for (var i = 0; i < keys.Length; i++)
            {
                if (i > 0) Text(" AND ");
                IndexExpression(keys[i]); Text(" IS NOT NULL");
            }
        }
    }

    private void IndexExpression((SqlName? Name, SortNode? Sort) key)
    {
        if (key.Name is { } name) Name(name);
        else if (key.Sort!.Expression is ColumnNode column) Name(column.Name);
        else
        {
            Need(Pg || Lite, "index.expression-key");
            Text("("); Child(key.Sort.Expression); Text(")");
        }
    }

    private static SqlName IndexName(SqlName name, SqlName? owner) =>
        name.Segments.Length == 1 && owner is { Segments.Length: > 1 }
            ? new(owner.Segments.RemoveAt(owner.Segments.Length - 1).Add(name.Segments[0])) : name;

    private SqlName GeneratedIndexName(DefineIndex index)
    {
        var names = index.OrderedKeys().Select(key => key.Name ?? (key.Sort?.Expression as ColumnNode)?.Name).ToArray();
        Need(names.All(n => n is not null), "index.unnamed-expression");
        return new([string.Join("_", new[] { index.Table!.Segments[^1] }.Concat(names.Select(n => n!.Segments[^1])).Append("idx"))]);
    }

    private void StructuralLabel(SqlNode node)
    {
        Need(node is LiteralNode { Value: TypedLiteral.TextValue }, "ddl.enum.literal");
        Child(node);
    }

    private void Sequence(DefineSequence s, bool alter = false)
    {
        if (s.Type is not null) { Text(" AS "); TypeName(s.Type); }
        if (!alter) SequenceOption(s.Start, "START WITH");
        SequenceOption(s.Increment, "INCREMENT BY");
        SequenceOption(s.Min, "MINVALUE");
        SequenceOption(s.Max, "MAXVALUE");
        if (alter)
        {
            SequenceOption(s.Start, "START WITH");
            if (s.Restart) Text(" RESTART");
            else if (s.RestartWith is { } restart) SequenceValue("RESTART WITH", restart);
        }
        if (!alter && s.Cycle.HasValue) SequenceCycle(s.Cycle.Value);
        if (s.Cache.Choice == DdlSequenceChoice.None && Pg)
        {
            // PostgreSQL CREATE defaults to CACHE 1. ALTER must explicitly restore that value.
            if (alter) Text(" CACHE 1");
        }
        else SequenceOption(s.Cache, "CACHE");
        if (alter && s.Cycle.HasValue) SequenceCycle(s.Cycle.Value);
        if (s.Owner is not null) { Need(Pg, "sequence.owner"); Words(" OWNED BY ", s.Owner); }
    }

    private void SequenceOption(SequenceOption option, string keyword)
    {
        if (option.Choice == DdlSequenceChoice.Explicit) SequenceValue(keyword, option.Value!);
        else if (option.Choice == DdlSequenceChoice.None)
        {
            Text(family == DatabaseFamily.MariaDb ? " NO" : " NO "); Text(keyword);
        }
    }

    private void SequenceValue(string keyword, SqlNode value)
    {
        if (value is not LiteralNode { Value: TypedLiteral.IntegerValue integer })
        {
            Need(false, "sequence.literal-option");
            return;
        }
        // Sequence option grammar takes a signed integer token even when the field
        // would need a width-preserving cast in a SELECT expression.
        Text(" "); Text(keyword); Text(" "); Text(integer.Value.ToString(CultureInfo.InvariantCulture));
    }

    private void SequenceCycle(bool enabled) =>
        Text(enabled ? " CYCLE" : family == DatabaseFamily.MariaDb ? " NOCYCLE" : " NO CYCLE");

    private void Dependency(DdlDependencyMode d)
    {
        if (d == DdlDependencyMode.Default) return;
        Need(Pg, "ddl.cascade-restrict");
        Text(d == DdlDependencyMode.Cascade ? " CASCADE" : " RESTRICT");
    }

    private void Drop(DdlCommandNode d, DropObject drop)
    {
        if (Lite) Need(d.Object is DdlObject.View or DdlObject.Table or DdlObject.Index, "sqlite.drop.object");
        if (Mysql) Need(d.Object is not (DdlObject.Domain or DdlObject.Type or DdlObject.MaterializedView) &&
            (d.Object != DdlObject.Sequence || family == DatabaseFamily.MariaDb), "mysql.drop.object");
        if ((Pg || Lite) && drop.Scope == DdlTableScope.Temporary)
        {
            string temporarySchema = Pg ? "pg_temp" : "temp";
            var target = d.Name!;
            Need(target.Segments.Length == 1 || target.Segments is [var schema, _] &&
                string.Equals(schema, temporarySchema, Pg ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase),
                "drop.temporary-only.schema");
            Text("DROP TABLE "); Existence(d.Existence); Name(new([temporarySchema,target.Segments[^1]]));
            Dependency(drop.Dependencies);
            return;
        }
        Text("DROP ");
        if (drop.Scope != DdlTableScope.Persistent)
        {
            Need(Mysql && drop.Scope == DdlTableScope.Temporary, "drop.temporary-only");
            Text("TEMPORARY ");
        }
        Text(ObjectName(d.Object)); Text(" "); Existence(d.Existence);
        Name(d.Object == DdlObject.Index && !Mysql ? IndexName(d.Name!, drop.OnTable) : d.Name!);
        foreach (var extra in drop.AdditionalTypes)
        {
            Need(Pg && d.Object == DdlObject.Type, "drop.type-list");
            Text(", "); Name(extra);
        }
        if (d.Object == DdlObject.Index && Mysql)
        {
            Need(drop.OnTable is not null && (family == DatabaseFamily.MariaDb || d.Existence == DdlExistence.Default), "mysql.drop.index-target");
            Words(" ON ", drop.OnTable!);
        }
        else Need(drop.OnTable is null || d.Object == DdlObject.Index, "drop.index.on");
        Dependency(drop.Dependencies);
    }

    private void Alter(DdlCommandNode d)
    {
        var a = d.Actions[0];
        if (Pg && a is ChangeColumnDefinition change &&
            (change.Existence != DdlExistence.Default || change.OldName != change.Column.Name))
        {
            PostgreSqlColumnChange(d, change);
            return;
        }
        if (d.Object == DdlObject.Sequence) Need(Pg || family == DatabaseFamily.MariaDb, "alter.sequence");
        if (d.Object is DdlObject.View or DdlObject.MaterializedView)
        {
            if (d.Object == DdlObject.MaterializedView) Need(Pg, "alter.materialized-view");
            if (a is DefineView)
            {
                // AlterViewImpl accepts its AS operand before the other modifiers.
                // Its replacement drops and recreates the view in source order.
                Need(Pg || family == DatabaseFamily.MariaDb, "alter.view-as.multiple-commands");
                var drop = d with { Verb = DdlVerb.Drop, Existence = DdlExistence.Default,
                    Actions = [new DropObject(null, DdlDependencyMode.Default, DdlTableScope.Persistent)] };
                var create = d with { Verb = DdlVerb.Create, Existence = DdlExistence.Default };
                var compound = new DdlStatementRenderer(writer);
                compound.Block(new StatementBlockNode([drop, create]));
                parts.AddRange(compound.parts);
                return;
            }
            if (a is ChangeTableComment comment)
            {
                Comment(d, new CommentOn(d.Object == DdlObject.View ? DdlTargetKind.View : DdlTargetKind.MaterializedView,
                    [], true, comment.Comment));
                return;
            }
            if (a is RenameObject viewRename && Mysql)
            {
                Need(d.Object == DdlObject.View && (d.Existence == DdlExistence.Default || family == DatabaseFamily.MariaDb),
                    "rename.view.mysql");
                Text("RENAME TABLE "); Existence(d.Existence); Name(d.Name!);
                Words(" TO ", new SqlName([viewRename.NewName.Segments[^1]])); return;
            }
        }
        if (d.Object == DdlObject.Table && a is ChangeTableComment tableComment && Pg)
        {
            Need(d.Existence == DdlExistence.Default, "alter.table-comment.conditional-owner");
            Comment(d, new CommentOn(DdlTargetKind.Table, [], true, tableComment.Comment));
            return;
        }
        if (d.Object == DdlObject.Table && a is RenameIndex tableIndex && Pg)
        {
            Need(d.Existence == DdlExistence.Default, "alter.table-index-rename.conditional-owner");
            Words("ALTER INDEX ", IndexName(tableIndex.OldName, d.Name));
            Words(" RENAME TO ", new SqlName([tableIndex.NewName.Segments[^1]]));
            return;
        }
        if (d.Object == DdlObject.Index && a is AlterIndexOn { NewName: { } destination } renameIndex)
        {
            Need(!Lite, "sqlite.rename-index");
            if (Mysql)
            {
                Need(d.Existence == DdlExistence.Default, "mysql.conditional-index-rename");
                Words("ALTER TABLE ", renameIndex.Table);
                Words(" RENAME INDEX ", new SqlName([d.Name!.Segments[^1]]));
                Words(" TO ", new SqlName([destination.Segments[^1]]));
            }
            else
            {
                Text("ALTER INDEX "); Existence(d.Existence); Name(IndexName(d.Name!, renameIndex.Table));
                Words(" RENAME TO ", new SqlName([destination.Segments[^1]]));
            }
            return;
        }
        if (Lite) Need(d.Object == DdlObject.Table && a is RenameObject or RenameColumn or AddColumn or DropColumn,
            "sqlite.alter.action");
        if (d.Object == DdlObject.Domain) Need(Pg, "alter.domain");
        if (d.Object == DdlObject.Type) Need(Pg, "alter.standalone-type");
        if (Mysql && d.Object is DdlObject.Database or DdlObject.Schema)
            Need(false, "alter.namespace.rename");
        if (Mysql && d.Object == DdlObject.Index)
            Need(false, "alter.index.missing-owner");
        if (Mysql && d.Object != DdlObject.Table && !(family == DatabaseFamily.MariaDb && d.Object == DdlObject.Sequence))
            Missing("mysql.alter.object");
        if (family == DatabaseFamily.MariaDb && d.Object == DdlObject.Sequence && a is RenameObject rename)
        {
            Need(d.Existence == DdlExistence.Default, "mariadb.sequence.conditional-rename");
            Words("ALTER TABLE ", d.Name!); Words(" RENAME TO ", new SqlName([rename.NewName.Segments[^1]]));
            return;
        }
        if (d.Existence != DdlExistence.Default)
        {
            Need(Pg || family == DatabaseFamily.MariaDb && d.Object is DdlObject.Table or DdlObject.Sequence, "alter.if-exists");
            Need(d.Object is DdlObject.Table or DdlObject.Index or DdlObject.MaterializedView or DdlObject.View
                or DdlObject.Sequence, "postgresql.alter.if-exists");
        }
        Text("ALTER "); Text(ObjectName(d.Object)); Text(" "); Existence(d.Existence); Name(d.Name!);
        if (a is DefineSequence seq) Sequence(seq, true);
        else if (a is AlterTableActions list)
        {
            Need(!Lite, "sqlite.alter.multiple-actions");
            Text(" "); Items(list.Actions, input => AlterAction(input, d.Object));
        }
        else { Text(" "); AlterAction(a, d.Object, d.DeclaredDomainBaseType); }
    }

    private void AlterAction(DdlAction a, DdlObject kind, SqlTypeDescriptor? domainBaseType = null)
    {
        if (a.IfColumnExists)
            Need(family == DatabaseFamily.MariaDb && a is RenameColumn or ChangeDefault or ChangeColumnType, "alter.column.if-exists");
        if (kind == DdlObject.Table && TableAlterAction(a)) return;
        switch (a)
        {
            case RenameObject r:
                // The pinned ALTER * implementations visit the destination under qualify(false).
                Words("RENAME TO ", new SqlName([r.NewName.Segments[^1]])); break;
            case RenameColumn r: Words(a.IfColumnExists ? "RENAME COLUMN IF EXISTS " : "RENAME COLUMN ", r.Column); Words(" TO ", r.NewName); break;
            case RenameConstraintIfExists: Need(false, "alter.rename-constraint.if-exists"); break;
            case RenameConstraint r: Need(Pg, "alter.rename-constraint"); Words("RENAME CONSTRAINT ", r.Constraint); Words(" TO ", r.NewName); break;
            case AddColumn c:
                Text("ADD COLUMN ");
                if (c.Existence == DdlExistence.IfNotExists) { Need(Pg || family == DatabaseFamily.MariaDb, "alter.add.if-not-exists"); Text("IF NOT EXISTS "); }
                Column(c.Column);
                if (c.Position is { } pos)
                {
                    Need(Mysql && pos.Kind != DdlPositionKind.Before, "alter.add.position");
                    if (pos.Kind == DdlPositionKind.First) Text(" FIRST");
                    else Words(" AFTER ", pos.RelativeTo!);
                }
                break;
            case DropColumn c:
                Text("DROP COLUMN ");
                if (c.Existence == DdlExistence.IfExists) { Need(Pg || family == DatabaseFamily.MariaDb, "alter.drop.if-exists"); Text("IF EXISTS "); }
                Name(c.Column); Dependency(c.Dependencies); break;
            case AddConstraint c:
                Text("ADD "); Constraint(c.Constraint, domainBaseType);
                if (c.Validation == DdlValidation.NoValidate) { Need(Pg, "alter.not-valid"); Text(" NOT VALID"); }
                break;
            case DropConstraint c:
                Need(Pg || Mysql && (c.Existence == DdlExistence.Default || family == DatabaseFamily.MariaDb), "alter.drop-constraint");
                Text("DROP CONSTRAINT "); Existence(c.Existence); Name(c.Constraint); Dependency(c.Dependencies); break;
            case ChangeDefault c:
                if (c.Column is not null) { Words(a.IfColumnExists ? "ALTER COLUMN IF EXISTS " : "ALTER COLUMN ", c.Column); Text(" "); }
                if (c.DefaultValue is null) Text("DROP DEFAULT");
                else { Text("SET DEFAULT "); Child(c.DefaultValue); }
                break;
            case ChangeNullability c:
                Need(Pg, "alter.nullability"); Words("ALTER COLUMN ", c.Column);
                Text(c.Nullability == SqlNullability.NonNull ? " SET NOT NULL" : " DROP NOT NULL"); break;
            case ChangeColumnType c when Mysql:
                Need(c.Using is null, "alter.column-type.using");
                Text(a.IfColumnExists ? "MODIFY COLUMN IF EXISTS " : "MODIFY COLUMN ");
                Column(new(c.Column, c.Type, null, DdlIdentity.Default, DdlGeneration.Default, null));
                break;
            case ChangeColumnType c:
                Need(Pg, "alter.column-type"); Words("ALTER COLUMN ", c.Column); Text(" TYPE "); TypeName(c.Type);
                if (c.Using is not null) { Text(" USING "); Child(c.Using); }
                break;
            case ChangeDomainNullability c:
                Text(c.Nullability == SqlNullability.NonNull ? "SET NOT NULL" : "DROP NOT NULL"); break;
            case ChangeEnumLabel e:
                Text("ADD VALUE "); Literal(e.Label);
                if (e.Before is not null) { Text(" BEFORE "); Literal(e.Before); }
                if (e.After is not null) { Text(" AFTER "); Literal(e.After); }
                break;
            case AddEnumExpression e: Text("ADD VALUE "); StructuralLabel(e.Label); break;
            case RenameEnumLabel e: Text("RENAME VALUE "); Literal(e.OldLabel); Text(" TO "); Literal(e.NewLabel); break;
            case RenameEnumExpression e: Text("RENAME VALUE "); StructuralLabel(e.OldLabel); Text(" TO "); StructuralLabel(e.NewLabel); break;
            case ChangeNamespace n: Words("SET SCHEMA ", n.NewNamespace); break;
            case RestartSequence s:
                Text("RESTART");
                if (s.WithValue is not null) SequenceValue("WITH", s.WithValue);
                break;
            case ChangeTableComment c when Mysql && kind == DdlObject.Table && c.Comment is not null:
                Text("COMMENT "); Literal(c.Comment); break;
            default: Missing("alter.typed-action"); break;
        }
    }

    private void Comment(DdlCommandNode d, CommentOn c)
    {
        if (Mysql && c.Target == DdlTargetKind.Table)
        {
            Words("ALTER TABLE ", d.Name!);
            Text(" COMMENT = ");
            Literal(c.Comment ?? "");
            return;
        }
        Need(Pg, "comment.on");
        Need(c.Target != DdlTargetKind.Constraint, "comment.constraint-owner");
        Need(c.Target != DdlTargetKind.Column || d.Name!.Segments.Length >= 2, "comment.column.qualified");
        string target = c.Target switch
        {
            DdlTargetKind.MaterializedView => "MATERIALIZED VIEW", DdlTargetKind.Table => "TABLE", DdlTargetKind.View => "VIEW",
            DdlTargetKind.Column => "COLUMN", DdlTargetKind.Domain => "DOMAIN", DdlTargetKind.Type => "TYPE",
            DdlTargetKind.Index => "INDEX", DdlTargetKind.Database => "DATABASE", DdlTargetKind.Schema => "SCHEMA",
            DdlTargetKind.Sequence => "SEQUENCE", DdlTargetKind.Function => "FUNCTION", DdlTargetKind.Procedure => "PROCEDURE",
            _ => throw new KordaOrmException("KORM-DIALECT-001", "comment.target", "The comment target grammar has no verified renderer.")
        };
        Text("COMMENT ON "); Text(target); Words(" ", d.Name!);
        if (c.Target is DdlTargetKind.Function or DdlTargetKind.Procedure && c.ParametersSpecified)
        {
            Text("(");
            if (c.RoutineParameters.IsEmpty) Items(c.ParameterTypes, TypeName);
            else Items(c.RoutineParameters, parameter =>
            {
                Text(parameter.Mode switch { DdlParameterMode.Input => "IN ", DdlParameterMode.Output => "OUT ",
                    DdlParameterMode.InputOutput => "INOUT ", _ => throw DdlOperations.Invalid("Unknown routine parameter mode.") });
                TypeName(parameter.Type);
            });
            Text(")");
        }
        Text(" IS "); if (c.Comment is null) Text("NULL"); else Literal(c.Comment);
    }

    private void Privilege(DdlCommandNode d, Privileges p)
    {
        Need(!Lite, "sqlite.privileges");
        bool grant = d.Verb == DdlVerb.Grant;
        if (p.PrincipalKind == DdlPrincipalKind.Public)
        {
            Need(family != DatabaseFamily.MySql, "mysql.privileges.public");
            Need(!Pg || !grant || !p.WithGrantOption, "postgresql.public.grant-option");
        }
        else
            Need(p.Principal!.Segments.Length == 1, "privileges.single-principal");
        // MySQL/MariaDB GRANT OPTION is attached to the whole table scope;
        // revoking it cannot preserve the grant option on the other privileges.
        Need(Pg || grant || !p.WithGrantOption, "privileges.scoped-grant-option-revocation");
        Text(grant ? "GRANT " : p.WithGrantOption ? "REVOKE GRANT OPTION FOR " : "REVOKE ");
        Items(p.PrivilegeList, v =>
        {
            if (v is DdlPrivilege.Execute or DdlPrivilege.Usage) Need(false, "privileges.table-kind");
            Text(v.ToString().ToUpperInvariant());
        });
        Words(" ON TABLE ", d.Name!);
        Text(grant ? " TO " : " FROM ");
        if (p.PrincipalKind == DdlPrincipalKind.Public) Text("PUBLIC"); else Name(p.Principal!);
        if (grant && p.WithGrantOption) Text(" WITH GRANT OPTION");
    }

    private void Control(ControlStatementNode c)
    {
        if (c.Operation is ControlStatementKind.Savepoint or ControlStatementKind.ReleaseSavepoint or
            ControlStatementKind.RollbackToSavepoint)
            Need(c.Name!.Segments.Length == 1, "savepoint.single-identifier");
        switch (c.Operation)
        {
            case ControlStatementKind.StartTransaction: Text(Lite ? "BEGIN TRANSACTION" : "START TRANSACTION"); break;
            case ControlStatementKind.Commit: Text("COMMIT"); break;
            case ControlStatementKind.Rollback: Text("ROLLBACK"); break;
            case ControlStatementKind.Savepoint: Words("SAVEPOINT ", c.Name!); break;
            case ControlStatementKind.ReleaseSavepoint: Words("RELEASE SAVEPOINT ", c.Name!); break;
            case ControlStatementKind.RollbackToSavepoint: Words("ROLLBACK TO SAVEPOINT ", c.Name!); break;
            case ControlStatementKind.SetCatalog or ControlStatementKind.SetSchema:
                Need(!Lite, "sqlite.set-schema");
                var schema = c.Operation == ControlStatementKind.SetCatalog ? new SqlName([c.Name!.Segments[^1]]) : c.Name!;
                Need(schema.Segments.Length == 1, "set-schema.single-identifier");
                Words(Pg ? "SET search_path = " : "USE ", schema); break;
            case ControlStatementKind.Set or ControlStatementKind.SetLocal:
                Need(!Lite && (Pg || c.Operation == ControlStatementKind.Set), "session.set");
                if (Pg) Need(c.Value is LiteralNode, "postgresql.set.parameter-grammar");
                Text(c.Operation == ControlStatementKind.SetLocal ? "SET LOCAL " : "SET ");
                Name(c.Name!); Text(" = "); parts.Add((null, c.Value)); break;
            default: Need(false, "null-statement.outside-block"); break;
        }
    }

}
