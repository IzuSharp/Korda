#if SNAPSHOTS
using System.Data;
using System.Data.Common;
using Korda.Orm;
using Korda.Orm.Execution;
using Microsoft.Data.Sqlite;
using SchemaFixture;

internal static class SnapshotChecks
{
    internal static void Verify(SqliteConnection connection)
    {
        var fields = Example.Archive.Tables.Archive;
        var copied = Sql.Param("copied", fields.Copied.Type);
        var lifted = Sql.Param("lifted", fields.Optional.Type);
        var absent = Sql.Param("absent", fields.Optional.Type);
        var input = new MutableCell([5, 7]);
        var values = ParameterValues.Empty.With(copied, input).With(lifted, (MutableCell?)input).With(absent, null);
        input.Codes[0] = 100;
        var projection = Sql.Project<Row<MutableCell, MutableCell?, MutableCell?, MutableCell>>(
            Sql.Value(copied).As("Copied"), Sql.Value(lifted).As("Lifted"),
            Sql.Value(absent).As("Absent"), Sql.Value(copied).As("Reused"));
        var query = Sql.Select(projection);
        var bound = SqlRenderer.RenderAndBind(query, RenderProfiles.Sqlite(), values);
        var template = bound.Template;
        var factory = new LayoutCommandFactory(new Encoder(), new MappingServices());
        using var command = factory.GetCommand(connection, template.Sql, CommandType.Text,
            new(template.Id, template.Parameters, bound.Values));
        using var reader = command.ExecuteReader();
        if (!reader.Read() || reader.GetInt32(0) != 5 || reader.GetInt32(1) != 5 || !reader.IsDBNull(2) ||
            reader.GetInt32(3) != 5 || reader.Read() || SnapshotTypes.Copies != 2)
            throw new Exception("Generated schema capture was lost, copied again, or invoked for a SQL NULL.");
        try { ParameterCapture.Capture(fields.NoSnapshot.Type, input); throw new Exception("Expected missing snapshot."); }
        catch (KordaOrmException error) when (error.Code == "KORM-BIND-005") { }
        try { ParameterCapture.Capture(fields.Failing.Type, input); throw new Exception("Expected throwing snapshot."); }
        catch (KordaOrmException error) when (error.Code == "KORM-BIND-005" && error.InnerException == SnapshotTypes.Failure) { }
        var members = Mapping<Example.Archive.Rows.Archive>.Get().Members;
        if (members.Length != 4 || members.Any(m => m.ConversionId != "fixture.mutable-cell"))
            throw new Exception("Generated schema rows lost their declared conversions.");
    }

    private sealed class Encoder : ParameterEncoder
    {
        public override DbParameter Create<T>(in ParameterTarget target, SqlType<T> type, T value, ParameterOccurrence occurrence)
        {
            var parameter = target.CreateParameter();
            parameter.ParameterName = occurrence.Name;
            parameter.Value = value switch { MutableCell cell => cell.Codes[0], null => DBNull.Value,
                _ => throw new InvalidOperationException("Unexpected custom schema carrier.") };
            return parameter;
        }

        public override DbParameter CreateOutput<T>(in ParameterTarget target, SqlType<T> type, ParameterDirection direction,
            T input, ParameterOccurrence occurrence) => throw new NotSupportedException();
    }
}
#endif
