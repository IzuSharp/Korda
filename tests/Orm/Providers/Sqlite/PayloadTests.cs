using System.Text.Json;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.Sqlite;
using Microsoft.Data.Sqlite;

internal static partial class Program
{
    private static void NestedPayload(SqliteConnection connection, SqliteServices services)
    {
        var table = Table.Define(new(["departments"]));
        var id = table.Column("id", SqlTypes.Int64);
        var pairs = Sql.Select(Sql.Project<Row<long, long>>(id.As("Left"), id.As("Right")))
            .From(table).OrderBy(id.Desc());
        var template = SqlRenderer.Render(Sql.Select(Nested.Collect(pairs, new(4096, 4, 8)).As("Rows")), services.Profile);
        var column = template.Result.Columns.Single();
        var member = new RowMember(0, column.Alias, typeof(ReadOnlyMemory<byte>), false);
        services.ValidateResult(column, member);
        var decode = services.BindReader<ReadOnlyMemory<byte>>(column.Type, column.ConversionId);
        using var cmd = connection.CreateCommand();
        cmd.CommandText = template.Sql;
        using (var rows = cmd.ExecuteReader())
        {
            Check(rows.Read());
            services.ValidateReaderColumn(rows, 0, column, member);
            using var doc = JsonDocument.Parse(decode(rows, 0));
            Check(doc.RootElement.EnumerateArray().SelectMany(pair => pair.EnumerateArray())
                .Select(value => value.GetInt64()).SequenceEqual([2L, 2L, 1L, 1L]));
        }
        cmd.CommandText = "SELECT x'5b5d', NULL";
        using var invalid = cmd.ExecuteReader();
        Check(invalid.Read());
        Throws("KORM-MAP-002", () => decode(invalid, 0));
        Throws("KORM-MAP-003", () => decode(invalid, 1));
    }
}
