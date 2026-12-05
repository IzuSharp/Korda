using System.Collections.Immutable;
using System.Data;
using Dapper;
using Korda.Orm;
using Korda.Orm.Execution;
using Microsoft.Data.Sqlite;

[DbRow]
internal sealed record Address(string? Name);

[DbRow]
internal sealed record RequiredName(string Name);

[DbRow]
internal sealed record WithOptionalName([property: DbNested(ResultMemberKind.OptionalRow)] NestedRow<RequiredName> Child);

[DbRow]
internal sealed record Parent(long Id,
    [property: DbNested(ResultMemberKind.OptionalRow)] NestedRow<Address> Address,
    [property: DbNested(ResultMemberKind.Collection)] ImmutableArray<int> Numbers);

[DbRow]
internal sealed record Document(JsonText? Payload);

[DbRow]
internal sealed record DocumentGroup([property: DbNested(ResultMemberKind.Collection)] ImmutableArray<Document> Values);

[DbRow]
internal sealed record BatchOfParents([property: DbNested(ResultMemberKind.Collection)] ImmutableArray<Parent> Parents);

internal static class GeneratedReadChecks
{
    internal static void Run()
    {
        var parent = Table.Define(Sql.Name("parent"));
        var address = Table.Define(Sql.Name("address"), [new(["pk"], true, true)]);
        var items = Table.Define(Sql.Name("items"));
        var pk = address.Column("pk", SqlTypes.Int64);
        var parentId = parent.Column("id", SqlTypes.Int64);
        var name = address.Column("name", SqlTypes.NullableText);
        var itemParent = items.Column("parent_id", SqlTypes.Int64);
        var item = items.Column("n", SqlTypes.Int32, "cast.int32.checked");
        var opt = Nested.Optional(Sql.Project<Address>(name.As("Name")), pk);
        var collection = Nested.Collect(Sql.Select(item).From(items).Where(itemParent.Eq(parentId)).OrderBy(item.Asc()));
        var query = Sql.Select(Sql.Project<Parent>(collection.As("Numbers"), opt.As("Address"), parentId.As("Id")))
            .From(parent).LeftJoin(address).On(parentId.Eq(pk)).OrderBy(parentId.Asc());
        var profile = ExpansionFixtureProfiles.For(DatabaseFamily.Sqlite) with { Rules = new Rules() };
        var template = SqlRenderer.Render(query, profile);
        var batch = SqlRenderer.Render(Sql.Select(Sql.Project<BatchOfParents>(Nested.Collect(query).As("Parents"))), profile);
        var services = new MappingServices();
        var mapping = Mapping<Parent>.Get();
        var factory = mapping.Bind(template.Result, services);
        var documents = Table.Define(Sql.Name("documents"));
        var document = documents.Column("data", SqlTypes.Nullable(AdvancedTypeCatalog.Json));
        var order = documents.Column("seq", SqlTypes.Int32);
        var docs = Sql.Select(Sql.Project<Document>(document.As("Payload"))).From(documents).OrderBy(order.Asc());
        var group = SqlRenderer.Render(Sql.Select(Sql.Project<DocumentGroup>(Nested.Collect(docs).As("Values"))), profile);
        var documentFactory = Mapping<DocumentGroup>.Get().Bind(group.Result, services);
        List<Parent> rows;
        ImmutableArray<Parent> collected;
        ImmutableArray<Document> values;
        using (var connection = new SqliteConnection("Data Source=:memory:"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE parent(id INTEGER PRIMARY KEY);
                CREATE TABLE address(pk INTEGER PRIMARY KEY, name TEXT);
                CREATE TABLE items(parent_id INTEGER, n INTEGER);
                INSERT INTO parent VALUES(1),(2);
                INSERT INTO address VALUES(1,NULL);
                INSERT INTO items VALUES(1,456),(1,21),(1,456);
                CREATE TABLE documents(seq INTEGER, data TEXT);
                INSERT INTO documents VALUES(1,NULL),(2,'null'),(3,'"null"'),(4,'{}'),(5,'{"a":null}');
                """;
            command.ExecuteNonQuery();
            var queryCommand = DapperAotExtensions.Command(connection, template.Sql, CommandType.Text, -1, CommandFactory.Simple);
            rows = queryCommand.QueryBuffered(default, factory);
            if (!services.ReadOrdinals.SequenceEqual([0,1,2,3,0,1,3]))
                throw new Exception("Physical values must be read once in order, skipping an absent child.");
            var nameField = address.Column("name", SqlTypes.Text);
            var child = Nested.Optional(Sql.Project<RequiredName>(nameField.As("Name")), pk);
            var joined = Sql.Select(Sql.Project<WithOptionalName>(child.As("Child")))
                .From(parent).LeftJoin(address).On(parentId.Eq(pk));
            WithOptionalName ReadJoined(bool absent)
            {
                var ordered = joined.OrderBy(absent ? parentId.Desc() : parentId.Asc()).LimitLiteral(1);
                var rendered = SqlRenderer.Render(ordered, profile);
                var reader = Mapping<WithOptionalName>.Get().Bind(rendered.Result, services);
                var cmd = DapperAotExtensions.Command(connection, rendered.Sql, CommandType.Text, -1, CommandFactory.Simple);
                return cmd.QuerySingle(default, reader);
            }
            services.ReadOrdinals.Clear();
            if (ReadJoined(true).Child.HasValue || !services.ReadOrdinals.SequenceEqual([0]))
                throw new Exception("An absent child must skip its required NULL field.");
            services.ReadOrdinals.Clear();
            try
            {
                ReadJoined(false);
                throw new Exception("A present child must validate its required NULL field.");
            }
            catch (KordaOrmException error) when (error.Code == "KORM-MAP-003") { }
            if (!services.ReadOrdinals.SequenceEqual([0,1]))
                throw new Exception("A present child must read the discriminator and its required field.");
            var batchCommand = DapperAotExtensions.Command(connection, batch.Sql, CommandType.Text, -1, CommandFactory.Simple);
            var batchFactory = Mapping<BatchOfParents>.Get().Bind(batch.Result, services);
            collected = batchCommand.QuerySingle(default, batchFactory).Parents;
            var optionalCell = batch.Result.Members.Single().Nested!.JsonMembers.Single(cell => cell.Name == "Address");
            const string optionalPath = "result.Parents.Address";
            foreach (var malformed in new[] { "null", "[]", "[0,{}]", "[1,[null],null]", "[null,null]", "[2,null]" })
            {
                bool badPresence = malformed is "[null,null]" or "[2,null]";
                var expectedCode = badPresence ? "KORM-NESTED-002" : "KORM-NESTED-003";
                var expectedMessage = badPresence
                    ? $"Nested presence at '{optionalPath}' must be 0 or 1."
                    : $"Nested payload at '{optionalPath}' does not match shape '{optionalCell.Nested!.Id}'.";
                var sql = $"""
                    SELECT json_set(({batch.Sql}), '$[0][{optionalCell.CellIndex}]', json('{malformed}'))
                    AS "{batch.Result.Columns.Single().Alias}"
                    """;
                var corrupt = DapperAotExtensions.Command(connection, sql, CommandType.Text, -1, CommandFactory.Simple);
                try { corrupt.QuerySingle(default, batchFactory); }
                catch (KordaOrmException error) when (error.Code == expectedCode)
                {
                    if (error.ExpressionPath != optionalPath || error.Message != expectedMessage)
                        throw new Exception($"Malformed optional envelope {malformed} reported {error.Message}", error);
                    continue;
                }
                throw new Exception($"Accepted malformed optional envelope {malformed}.");
            }
            var groupCommand = DapperAotExtensions.Command(connection, group.Sql, CommandType.Text, -1, CommandFactory.Simple);
            values = groupCommand.QuerySingle(default, documentFactory).Values;

            var aliases = template.Result.Columns.Select(column => column.Alias).ToArray();
            void Invalid(string payload, string presence, string expected, string? path = null)
            {
                command.CommandText = $"SELECT {payload} AS {aliases[0]}, {presence} AS {aliases[1]}, NULL AS {aliases[2]}, 8 AS {aliases[3]}";
                var corrupt = DapperAotExtensions.Command(connection, command.CommandText, CommandType.Text, -1, CommandFactory.Simple);
                try { corrupt.QuerySingle(default, factory); }
                catch (KordaOrmException error) when (error.Code == expected)
                {
                    if (path != null && (error.ExpressionPath != path || !error.Message.Contains("cast.int32.checked", StringComparison.Ordinal)))
                        throw new Exception($"Expected checked conversion at {path}; got {error.Message}", error);
                    return;
                }
                throw new Exception("Expected " + expected);
            }
            Invalid("'[]'", "2", "KORM-NESTED-002");
            Invalid("'[]'", "NULL", "KORM-NESTED-002");
            Invalid("NULL", "0", "KORM-MAP-003");
            var element = template.Result.Members.Single(member => member.Name == "Numbers").Nested!.JsonMembers.Single();
            Invalid("'[[2147483648]]'", "0", "KORM-TYPE-005", "result.Numbers." + element.Name);
            Invalid("'[[1,2]]'", "0", "KORM-NESTED-003");
        }
        if (rows is not [{ Id: 1, Address.HasValue: true }, { Id: 2, Address.HasValue: false }] ||
            rows[0].Address.Value.Name != null || !rows[0].Numbers.SequenceEqual([21,456,456]) || !rows[1].Numbers.IsEmpty)
            throw new Exception("Joined presence, collection order or owned values differed after reader disposal.");
        if (collected is not [{ Id: 1, Address.HasValue: true }, { Id: 2, Address.HasValue: false }] ||
            collected[0].Address.Value.Name != null || !collected[0].Numbers.SequenceEqual(rows[0].Numbers) ||
            !collected[1].Numbers.IsEmpty)
            throw new Exception("Recursive optional or collection cells lost shape, order or presence.");
        if (!values.Select(d => d.Payload?.ToString()).SequenceEqual(new[] { null, "null", "\"null\"", "{}", "{\"a\":null}" }))
            throw new Exception("SQL NULL, JSON null, JSON string or property presence changed after disposal.");
        if (!services.BindIds.Contains("nested.payload.utf8"))
            throw new Exception("Collection was not read using its UTF-8 transport.");
    }
}
