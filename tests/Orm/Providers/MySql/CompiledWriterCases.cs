using System.Data.Common;
using Korda.Orm;
using Korda.Orm.Execution;
using Korda.Orm.MySql;
using MySqlConnector;

internal static class CompiledWriterCases
{
    private static readonly SqlType<int> Input = SqlTypes.Define<int>(
        SqlTypes.Int32.Descriptor with { Id = new("fixture.compiled-int32") }, static value => value);

    private readonly record struct Args(CapturedParameter<int> Left, CapturedParameter<int> Right);

    private sealed class OffsetCodec(int offset) : IProviderWriteCodec<int>
    {
        public int Writes { get; private set; }

        public void ValidateType(SqlTypeDescriptor type)
        {
            if (type != Input.Descriptor) throw new InvalidOperationException("Unexpected input descriptor.");
        }

        public void ValidateValue(SqlType<int> type, int value, ParameterOccurrence occurrence)
            => ValidateType(type.Descriptor);

        public DbParameter Create(in ParameterTarget target, SqlType<int> type, int value, ParameterOccurrence occurrence)
        {
            var parameter = (MySqlParameter)target.CreateParameter();
            parameter.ParameterName = occurrence.Name;
            parameter.MySqlDbType = MySqlDbType.Int32;
            parameter.Value = checked(value + offset);
            Writes++;
            return parameter;
        }
    }

    private sealed class Factory(ProviderServices services, ParameterOccurrence first, ParameterOccurrence second)
        : CompiledArgumentFactory<Args>(services)
    {
        private readonly PreparedParameterWriter<int> writer = services.PrepareWriter(Input);

        public override void Validate(in Args args)
        {
            writer.Validate(args.Right, first);
            writer.Validate(args.Left, second);
        }

        protected override void Add(in ParameterTarget target, in Args args)
        {
            writer.Add(target, args.Right, first);
            writer.Add(target, args.Left, second);
        }
    }

    internal static async Task Run(MySqlConnection connection, MySqlServices defaults)
    {
        var basis = MySqlServices.DefaultCodecs(defaults.Profile.Family);
        var a = new OffsetCodec(1);
        var b = new OffsetCodec(2);
        MySqlServices Services(OffsetCodec codec) => new(defaults.Profile,
            new ProviderCodecCatalogBuilder(basis).AddWrite(Input.Descriptor.Id, codec).Build());
        var first = new ParameterOccurrence(Sql.Param("right", Input).Id, -1, 0, "p0", Input.Descriptor);
        var second = new ParameterOccurrence(Sql.Param("left", Input).Id, -1, 1, "p1", Input.Descriptor);
        var result = ResultShape.Flat([new(0, "value", SqlTypes.Text.Descriptor)]);
        var template = SqlTemplates.Declare<string>("SELECT CAST(@p0 * 100 + @p1 AS CHAR) AS value",
            defaults.Profile, [first, second], result);
        var query = new CompiledQuery<Args, string>(template, (in Args arguments) =>
        {
            ParameterCapture.Validate(arguments.Left, second);
            ParameterCapture.Validate(arguments.Right, first);
        }, provider => new Factory(provider, first, second));
        var args = new Args(ParameterCapture.Capture(Input, 3), ParameterCapture.Capture(Input, 7));
        var servicesA = Services(a);
        var servicesB = Services(b);

        await using var closed = connection.CloneWith(connection.ConnectionString);
        await closed.OpenAsync();
        await using var missing = OrmSession.Borrow(closed, defaults.Profile, defaults);
        await using var preflight = OrmSession.Borrow(closed, defaults.Profile, servicesA);
        await closed.CloseAsync();
        int transitions = 0;
        closed.StateChange += (_, _) => transitions++;
        ScalarTests.Reject("KORM-BIND-001", () => query.Single(preflight, default));
        ScalarTests.Reject("KORM-BIND-002", () => query.Single(preflight,
            args with { Left = ParameterCapture.Capture(SqlTypes.Int32, 3) }));
        ScalarTests.Reject("KORM-BIND-005", () => query.Single(missing, args));
        var wrongCarrier = SqlTypes.Define<string>(new(Input.Descriptor.Id, typeof(string),
            SqlNullability.NonNull, Input.Descriptor.Facets));
        ScalarTests.Reject("KORM-BIND-005", () => servicesA.PrepareWriter(wrongCarrier));
        if (transitions != 0 || a.Writes != 0 || b.Writes != 0)
            throw new InvalidOperationException("A rejected token or codec reached the transport.");

        await using var sessionA = OrmSession.Borrow(connection, defaults.Profile, servicesA);
        await using var sessionB = OrmSession.Borrow(connection, defaults.Profile, servicesB);
        foreach (var (session, expected, writesA, writesB) in new[] {
            (sessionA, "804", 2, 0), (sessionB, "905", 2, 2), (sessionA, "804", 4, 2) })
        {
            string actual = await query.SingleAsync(session, args);
            if (actual != expected || a.Writes != writesA || b.Writes != writesB)
                throw new InvalidOperationException($"Expected {expected} and writes ({writesA},{writesB}), got {actual} and ({a.Writes},{b.Writes}).");
        }
    }
}
