using Korda.Orm;

internal static class LogicalTypeCases
{
    private enum Stage { Draft, Ready }

    internal static void Verify()
    {
        var required = SqlTypes.Binary.Length(7);
        var nullable = required.AsNullableReference();
        var lifted = SqlTypes.Int16.AsNullable();
        Check(lifted.Descriptor == SqlTypes.NullableInt16.Descriptor && lifted.AsNotNull().Descriptor == SqlTypes.Int16.Descriptor);
        Check(nullable.Descriptor.Nullability == SqlNullability.Nullable && nullable.AsNotNullReference().Descriptor == required.Descriptor);
        var bytes = new byte[] { 3 };
        var bound = Sql.Value(bytes, nullable.AsNotNullReference());
        bytes[0] = 4;
        Check(bound.Captured.GetCaptured(bound.GetBoundParameter()).Value[0] == 3);
        Check(required.WithNullable(true, nullable).Descriptor == nullable.Descriptor
            && lifted.WithNullability(SqlNullability.NonNull, SqlTypes.Int16) == SqlTypes.Int16);
        Mismatch(() => required.WithNullable(false, SqlTypes.Binary));
        Mismatch(() => lifted.WithNullable(false, SqlTypes.Int64));
        var id = Sql.Name("s", "positive");
        var check = Sql.Check(Sql.Value(SqlTypes.Int32).Gt(0));
        var domain = Sql.Domain(id, SqlTypes.Int32).WithChecks(check);
        var domainType = domain.AsDomainDataType("domain-positive");
        Check(ReferenceEquals(domainType.GetDomain(), domain) && domainType.GetDomain()!.GetChecks().Length == 1);
        var external = Sql.PostgresType<int>(PostgresTypeFamily.Domain, id, "typed", v => v);
        Check(external.GetDomain()!.Name == id && external.GetDomain()!.BaseType == null);
        var enumType = Sql.PostgresType<Stage>(PostgresTypeFamily.Enum, Sql.Name("stage"), "stage-enum", v => v);
        Check(enumType.GetDomain() == null && enumType.AsEnumDataType() == enumType.Type && enumType.Type.GetSqlTypeCode() == 12);
        var record = Sql.RecordType(Sql.Literal(8), Sql.Literal("name"));
        Check(record.GetRow().Types.SequenceEqual([SqlTypes.Int32.Descriptor, SqlTypes.Text.Descriptor]));
        Check(Sql.RowField(Sql.Row(Sql.One())).Type.GetRecordType() == typeof(Row<int>) && SqlTypes.Int32.GetRecordType() is null);
        foreach (var family in Enum.GetValues<DatabaseFamily>())
        {
            var profile = new FixtureWriter(family).Profile;
            Check(SqlTypes.Boolean.GetSqlTypeCode() == 16 && SqlTypes.Int8.GetSqlTypeCode() == -6 && SqlTypes.UInt8.GetSqlTypeCode() == 1111
                && SqlTypes.DecimalInteger.GetSqlTypeCode(profile) == -5 && SqlTypes.Binary.GetSqlTypeCode(profile) == 2004
                && SqlTypes.TimestampTz.GetSqlTypeCode(profile) == 12 && SqlTypes.NullableInt32.GetSqlTypeCode(profile) == 4
                && Sql.ArrayType(SqlTypes.Text).Type.GetSqlTypeCode(profile) == 2003);
        }
    }

    private static void Mismatch(Action action)
    {
        try { action(); } catch (KordaOrmException error) when (error.Code == "KORM-TYPE-003") { return; }
        throw new InvalidOperationException("Expected an exact SQL descriptor check.");
    }

    private static void Check(bool value, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(value))] string? fact = null)
    {
        if (!value) throw new InvalidOperationException(fact);
    }
}
