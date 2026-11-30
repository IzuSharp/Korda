using System.Text.Json;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.MySql;
using MySqlConnector;

internal static class NestedPayloads
{
    internal static async Task Run(MySqlConnection connection, MySqlServices services, Table table, Field<long> id)
    {
        var source = Sql.Select(Sql.Project<Row<long, long>>(id.As("Left"), id.As("Right"))).From(table).OrderBy(id.Desc());
        var bytes = await Read(4096);
        using var rows = JsonDocument.Parse(bytes);
        var values = rows.RootElement.EnumerateArray().SelectMany(row => row.EnumerateArray()).Select(cell => cell.GetInt64());
        if (!values.SequenceEqual([2L, 2L, 1L, 1L]))
            throw new InvalidOperationException("The wire payload changed the nested row order.");
        if (services.Profile.Family == DatabaseFamily.MariaDb)
        {
            if (!(await Read(bytes.Length)).Span.SequenceEqual(bytes.Span))
                throw new InvalidOperationException("The byte-exact MariaDB nested result was truncated.");
            using var limited = JsonDocument.Parse(await Read(bytes.Length - 1));
            if (limited.RootElement.GetProperty("$korda_error").GetString() != "nested-budget")
                throw new InvalidOperationException("MariaDB did not report the one-byte-short collection budget.");
        }

        async Task<ReadOnlyMemory<byte>> Read(int budget)
        {
            var query = Sql.Select(Nested.Collect(source, new(budget, 4, 8)).As("Items"));
            var template = SqlRenderer.Render(query, services.Profile);
            if (services.Profile.Family == DatabaseFamily.MySql &&
                !template.Sql.Contains("ROWS BETWEEN UNBOUNDED PRECEDING AND UNBOUNDED FOLLOWING", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("MySQL did not use its ordered JSON window.");
            await using var command = connection.CreateCommand();
            command.CommandText = template.Sql;
            await using var reader = await command.ExecuteReaderAsync();
            if (!await reader.ReadAsync()) throw new InvalidOperationException("Missing nested collection row.");
            var column = template.Result.Columns.Single();
            var member = new RowMember(0, column.Alias, typeof(ReadOnlyMemory<byte>), false);
            services.ValidateResult(column, member);
            services.ValidateReaderColumn(reader, 0, column, member);
            return services.BindReader<ReadOnlyMemory<byte>>(column.Type, column.ConversionId)(reader, 0);
        }
    }
}
