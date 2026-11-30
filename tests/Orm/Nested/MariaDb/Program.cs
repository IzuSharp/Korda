using System.Collections.Immutable;
using System.Data;
using System.Data.Common;
using System.Runtime.CompilerServices;
using System.Text;
using Dapper;
using Korda.Orm;
using Korda.Orm.Execution;
using MySqlConnector;

if (RuntimeFeature.IsDynamicCodeSupported) throw new Exception("Expected a Native AOT consumer.");
var endpoint = Environment.GetEnvironmentVariable("KORDA_TEST_MARIADB") ?? throw new Exception("Missing MariaDB test endpoint.");
using var connection = new MySqlConnection(new MySqlConnectionStringBuilder(endpoint) { Pooling = false }.ConnectionString);
connection.Open();
if (!connection.ServerVersion.StartsWith("11.8.", StringComparison.Ordinal) || !connection.ServerVersion.Contains("MariaDB"))
    throw new Exception("Expected MariaDB 11.8.");
using var setup = connection.CreateCommand();
setup.CommandText = "CREATE TEMPORARY TABLE witness(id INT PRIMARY KEY, label VARCHAR(80) CHARACTER SET utf8mb4)";
setup.ExecuteNonQuery();
var table = Table.Define(Sql.Name("witness"));
var id = table.Column("id", SqlTypes.Int32);
var label = table.Column("label", SqlTypes.Text);
var minimum = Sql.Param("minimum", SqlTypes.Int32);
var source = Sql.Select(Sql.Project<Cell>(id.As("Id"), label.As("Label"))).From(table)
    .Where(id.Gt(minimum)).OrderBy(id.Asc());
var profile = ExpansionFixtureProfiles.For(DatabaseFamily.MariaDb) with { Rules = new Rules() };
var services = new MappingServices();
var commands = new LayoutCommandFactory(new IntegerEncoder(), services);
Check([new(1,"alpha"), new(2,"1234567890123"), new(3,"猫")], 46);
Check([new(10,""), new(11,"\""), new(12,"\\"), new(13,"\n"), new(14,"\0"), new(15,"😀猫"), new(100,"null")], 88);

void Check(Cell[] expected, int size)
{
    setup.CommandText = "DELETE FROM witness";
    setup.ExecuteNonQuery();
    using var insert = connection.CreateCommand();
    insert.CommandText = "INSERT INTO witness VALUES(@id,@label)";
    insert.Parameters.Add("@id", MySqlDbType.Int32);
    insert.Parameters.Add("@label", MySqlDbType.VarChar);
    insert.Prepare();
    foreach (var cell in expected)
    {
        insert.Parameters[0].Value = cell.Id;
        insert.Parameters[1].Value = cell.Label;
        insert.ExecuteNonQuery();
    }

    void Read(int budget, int cap, int threshold, bool overflow)
    {
        setup.CommandText = "SET SESSION group_concat_max_len = " + cap;
        setup.ExecuteNonQuery();
        var query = Sql.Select(Sql.Project<Collection>(Nested.Collect(source, new(budget, 10, 8)).As("Items")));
        var bound = SqlRenderer.RenderAndBind(query, profile, ParameterValues.Empty.With(minimum, threshold));
        var template = bound.Template;
        if (template.Parameters is not [{ } parameter] || parameter.Slot != minimum.Id)
            throw new Exception("The collection lost its physical filter parameter.");
        var args = new BoundArguments(template.Id, template.Parameters, bound.Values);
        var command = DapperAotExtensions.Command(connection, template.Sql, CommandType.Text, -1, commands);
        var factory = Mapping<Collection>.Get().Bind(template.Result, services);
        if (overflow)
        {
            try { command.QuerySingle(args, factory); throw new Exception("Expected nested budget failure."); }
            catch (KordaOrmException error) when (error.Code == "KORM-NESTED-005") { }
        }
        else
        {
            using var raw = commands.GetCommand(connection, template.Sql, CommandType.Text, args);
            var payload = (string)raw.ExecuteScalar()!;
            if (Encoding.UTF8.GetByteCount(payload) != (threshold == 0 ? size : 2))
                throw new Exception("Unexpected MariaDB UTF-8 wire length: " + payload);
            var result = command.QuerySingle(args, factory);
            if (!(threshold == 0 ? expected.SequenceEqual(result.Items) : result.Items.IsEmpty))
                throw new Exception("Decoded cells changed at the exact byte limit.");
        }
        setup.CommandText = "SELECT @@session.group_concat_max_len";
        if (Convert.ToInt32(setup.ExecuteScalar()) != cap) throw new Exception("The query changed the session limit.");
    }
    Read(size, size, 0, false);
    Read(size, size - 1, 0, true);
    Read(size - 1, size, 0, true);
    Read(2, 4, int.MaxValue, false);
    Console.WriteLine($"MariaDB {connection.ServerVersion} passed the {size}/{size - 1}-byte boundary and empty input.");
}

[DbRow]
internal sealed record Cell(int Id, string Label);

[DbRow]
internal sealed record Collection([property: DbNested(ResultMemberKind.Collection)] ImmutableArray<Cell> Items);

internal sealed class IntegerEncoder : ParameterEncoder
{
    public override DbParameter Create<T>(in ParameterTarget target, SqlType<T> type, T value, ParameterOccurrence occurrence)
    {
        if (value is not int number || type.Descriptor.Id != SqlTypes.Int32.Descriptor.Id) throw new Exception("Unexpected fixture parameter.");
        return new MySqlParameter(occurrence.Name, MySqlDbType.Int32) { Value = number };
    }
    public override DbParameter CreateOutput<T>(in ParameterTarget target, SqlType<T> type,
        ParameterDirection direction, T input, ParameterOccurrence occurrence) => throw new NotSupportedException();
}
