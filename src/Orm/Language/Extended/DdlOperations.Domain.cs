using D = Korda.Orm.Ddl;

namespace Korda.Orm;

public static partial class Sql
{
    /// <summary>Refers to VALUE inside a CHECK on a domain with this exact base type.</summary>
    public static Field<T> Value<T>(SqlType<T> type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return new(type, SqlSemanticBuilder.DomainValue(type.Descriptor), ParameterValues.Empty);
    }

    /// <summary>Refers to the domain VALUE using the standard SQL type of the CLR carrier.</summary>
    public static Field<T> Value<T>() => Value(StandardSqlType<T>());

    internal static SqlType<T> StandardSqlType<T>() => BuiltInDomainTypes.Types.TryGetValue(typeof(T), out var type)
        ? (SqlType<T>)type
        : throw Diagnostics.Argument("KORM-TYPE-001", nameof(T), "Specify the SQL descriptor for this CLR carrier.");

    /// <summary>Alters an existing domain whose base type is declared by the caller.</summary>
    public static DdlBuilder<D.Alter, D.Domain> AlterDomain<T>(SqlName name, SqlType<T> baseType) =>
        DeclareDomainType(AlterDomain(name), baseType);

    /// <summary>Alters an existing domain of the declared base type when the domain exists.</summary>
    public static DdlBuilder<D.Alter, D.Domain> AlterDomainIfExists<T>(SqlName name, SqlType<T> baseType) =>
        DeclareDomainType(AlterDomainIfExists(name), baseType);

    private static DdlBuilder<D.Alter, D.Domain> DeclareDomainType<T>(DdlBuilder<D.Alter, D.Domain> domain, SqlType<T> baseType)
    {
        ArgumentNullException.ThrowIfNull(baseType);
        return new(domain.Node with { DeclaredDomainBaseType = baseType.Descriptor }, domain.Captured);
    }

    // Mirrors the base SQL type declarations; nullable reference annotations are erased
    // from typeof(T). Call the descriptor overload for nullable reference or faceted types.
    private static class BuiltInDomainTypes
    {
        internal static readonly IReadOnlyDictionary<Type, object> Types = new Dictionary<Type, object>
        {
            [typeof(short)] = SqlTypes.Int16,
            [typeof(short?)] = SqlTypes.NullableInt16,
            [typeof(int)] = SqlTypes.Int32,
            [typeof(int?)] = SqlTypes.NullableInt32,
            [typeof(long)] = SqlTypes.Int64,
            [typeof(long?)] = SqlTypes.NullableInt64,
            [typeof(ulong)] = SqlTypes.UInt64,
            [typeof(ulong?)] = SqlTypes.NullableUInt64,
            [typeof(bool)] = SqlTypes.Boolean,
            [typeof(bool?)] = SqlTypes.NullableBoolean,
            [typeof(float)] = SqlTypes.Float32,
            [typeof(float?)] = SqlTypes.NullableFloat32,
            [typeof(double)] = SqlTypes.Float64,
            [typeof(double?)] = SqlTypes.NullableFloat64,
            [typeof(decimal)] = SqlTypes.Decimal,
            [typeof(decimal?)] = SqlTypes.NullableDecimal,
            [typeof(string)] = SqlTypes.Text,
            [typeof(byte[])] = SqlTypes.Binary,
            [typeof(Guid)] = SqlTypes.Uuid,
            [typeof(Guid?)] = SqlTypes.NullableUuid,
            [typeof(DateOnly)] = SqlTypes.Date,
            [typeof(DateOnly?)] = SqlTypes.NullableDate,
            [typeof(TimeOnly)] = SqlTypes.Time,
            [typeof(TimeOnly?)] = SqlTypes.NullableTime,
            [typeof(SqlOffsetTime)] = SqlTypes.OffsetTime,
            [typeof(SqlOffsetTime?)] = SqlTypes.NullableOffsetTime,
            [typeof(DateTime)] = SqlTypes.Timestamp,
            [typeof(DateTime?)] = SqlTypes.NullableTimestamp,
            [typeof(DateTimeOffset)] = SqlTypes.TimestampTz,
            [typeof(DateTimeOffset?)] = SqlTypes.NullableTimestampTz,
        };
    }
}

internal static partial class SqlSemanticBuilder
{
    internal static DomainValueNode DomainValue(SqlTypeDescriptor type) => new(type);
}

public static partial class DdlOperations
{
    private static void ValidateDomainScope(DdlAction action, bool domain, SqlTypeDescriptor? declaredBase)
    {
        static void Outside(SqlNode? expression)
        {
            if (expression is null) return;
            if (expression is DomainValueNode)
                throw new KordaOrmException("KORM-SCOPE-001", "DDL", "VALUE requires a domain CHECK.");
            foreach (var child in QueryExpressions.Children(expression)) Outside(child);
        }

        static void Check(DdlConstraint constraint, SqlTypeDescriptor? type)
        {
            if (constraint.Check is null) return;
            QueryValidator.ValidateExpression(constraint.Check, [], [], "DDL.Domain.Check", domainBaseType: type);
            static bool Illegal(SqlNode n) => n is QueryNode || QueryExpressions.IsAggregate(n) ||
                QueryExpressions.IsWindow(n) || QueryExpressions.Children(n).Any(Illegal);
            if (Illegal(constraint.Check))
                throw Invalid("A domain CHECK requires a scalar predicate without a subquery, aggregate or window.");
        }

        static void Column(DdlColumn c) { Outside(c.Default); Outside(c.GeneratedExpression); }

        switch (action)
        {
            case DefineDomain d:
                Outside(d.Default);
                foreach (var constraint in d.Constraints) Check(constraint, d.BaseType);
                break;
            case AddConstraint a when domain: Check(a.Constraint, declaredBase); break;
            case AddConstraint a: Outside(a.Constraint.Check); break;
            case DefineTable t:
                // A query body receives its own full QueryValidator scope in ValidateAs.
                foreach (var element in t.Elements)
                    switch (element)
                    {
                        case TableColumnElement c: Column(c.Column); break;
                        case TableConstraintElement c: Outside(c.Constraint.Check); break;
                        case TableIndexElement i: ValidateDomainScope(i.Definition, false, null); break;
                    }
                break;
            case AlterTableActions list:
                foreach (var child in list.Actions) ValidateDomainScope(child, false, null);
                break;
            case DefineIndex i:
                foreach (var key in i.Keys) Outside(key.Expression);
                Outside(i.Predicate);
                break;
            case AddColumn a: Column(a.Column); break;
            case ChangeColumnDefinition c: Column(c.Column); break;
            case ChangeColumnType c: Outside(c.Using); break;
            case ChangeGeneratedExpression c: Outside(c.Generation); break;
            case ChangeDefault c: Outside(c.DefaultValue); break;
            case DefineComposite c:
                foreach (var attribute in c.Attributes) Column(attribute);
                break;
            case DefineSequence s:
                Outside(s.Start.Value); Outside(s.Increment.Value); Outside(s.Min.Value);
                Outside(s.Max.Value); Outside(s.Cache.Value); Outside(s.RestartWith);
                break;
            case RestartSequence s: Outside(s.WithValue); break;
            case DefineEnumExpressions e:
                foreach (var label in e.Labels) Outside(label);
                break;
            case AddEnumExpression e: Outside(e.Label); break;
            case RenameEnumExpression e: Outside(e.OldLabel); Outside(e.NewLabel); break;
        }
    }
}
