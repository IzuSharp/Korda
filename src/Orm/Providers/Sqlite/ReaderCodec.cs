using System.Data.Common;
using System.Numerics;
using Korda.Orm.Execution;
using Microsoft.Data.Sqlite;

namespace Korda.Orm.Sqlite;

// Microsoft.Data.Sqlite 11.0.0, EF Core 9e685c7, SqliteDataRecord.GetFieldType:
// every non-null row reports its own storage class even when its declaration differs.
internal sealed class SqliteCodec<T>(string id, SqliteType storage, Func<DbDataReader, int, T> read,
    Func<T, object>? encode = null) : IProviderReadCodec<T>, IProviderWriteCodec<T>
{
    private readonly Type fieldType = storage switch
    {
        SqliteType.Integer => typeof(long), SqliteType.Real => typeof(double),
        SqliteType.Text => typeof(string), SqliteType.Blob => typeof(byte[]),
        _ => throw new ArgumentOutOfRangeException(nameof(storage))
    };

    public void ValidateType(SqlTypeDescriptor type)
    {
        if (type.Id.Value != id || type.ClrIdentity != ClrTypeIdentity.FromRuntime(typeof(T)))
            throw Diagnostics.Conflict();
        var facets = type.Facets;
        if (id == "interval-day-second" && facets.Precision is < 0 or > 6)
            throw new KordaOrmException("KORM-DIALECT-001", "Bind", "SQLite day-to-second intervals support fractional precision up to six.");
        if (facets.Domain is not null || facets.ElementType is not null ||
            facets.Length.HasValue && id is not ("text" or "binary") ||
            facets.Scale.HasValue && id != "decimal" ||
            facets.Precision.HasValue && id is not ("decimal" or "time" or "timestamp" or "timestamptz" or "interval-day-second") ||
            id is "time" or "timestamp" or "timestamptz" && facets.Precision is not (>= 0 and <= 6))
            throw Diagnostics.Conflict();
    }

    void IProviderReadCodec<T>.ValidateType(SqlTypeDescriptor type)
    {
        if (type.ClrIdentity != ClrTypeIdentity.FromRuntime(typeof(T))) throw ProviderCodecCatalog.MissingRead();
        ValidateType(type);
    }

    public void ValidateValue(SqlType<T> type, T value, ParameterOccurrence occurrence)
    {
        if (occurrence.Type != type.Descriptor) throw Diagnostics.Conflict();
        ParameterCapture.ValidateValue(type.Descriptor, value);
        if (value is BigInteger integer && (integer < long.MinValue || integer > long.MaxValue))
            throw new KordaOrmException("KORM-BIND-005", "Bind", "SQLite INTEGER requires a signed 64-bit value.");
        if (value is JsonText json)
        {
            // A default JsonText has no validated document. Check before session admission.
            try { _ = json.ToString(); }
            catch (KordaOrmException error)
            {
                throw new KordaOrmException("KORM-BIND-005", "Bind", "An initialized SQLite JSON value is required.", error);
            }
        }
    }

    public DbParameter Create(in ParameterTarget target, SqlType<T> type, T value, ParameterOccurrence occurrence)
    {
        if (target.Parameters is not SqliteParameterCollection || string.IsNullOrEmpty(occurrence.Name))
            throw OrmSession.Incompatible();
        ParameterConstraintValidator.Validate(type, value, occurrence);
        ValidateType(type.Descriptor);
        ValidateValue(type, value, occurrence);
        return new SqliteParameter(occurrence.Name, storage) { Value = value is null ? DBNull.Value : encode!(value) };
    }

    public void ValidateColumn(DbDataReader reader, int ordinal, ResultColumn expected, RowMember member)
        => ValidateStorage(reader, ordinal, expected.Alias);

    internal void ValidateStorage(DbDataReader reader, int ordinal, string alias)
    {
        if (reader is not SqliteDataReader || !reader.IsDBNull(ordinal) && reader.GetFieldType(ordinal) != fieldType)
            throw ProviderCodecCatalog.Mismatch(alias, ordinal);
    }

    public Func<DbDataReader, int, T> Bind(SqlTypeDescriptor sourceType) => (reader, ordinal) =>
    {
        if (reader is not SqliteDataReader) throw ProviderCodecCatalog.MissingRead();
        if (reader.IsDBNull(ordinal))
        {
            if (sourceType.Nullability == SqlNullability.NonNull || default(T) is not null)
                throw new KordaOrmException("KORM-MAP-003", "Read", "SQL NULL cannot populate the required column.");
            return default!;
        }
        if (reader.GetFieldType(ordinal) != fieldType)
            throw ProviderCodecCatalog.Mismatch(reader.GetName(ordinal), ordinal);
        try
        {
            var result = read(reader, ordinal);
            ParameterCapture.ValidateValue(sourceType, result);
            return result;
        }
        catch (Exception error) when (error is OverflowException or FormatException or ArgumentException or KordaOrmException)
        {
            string code = id == "interval-day-second" ? "KORM-MAP-002" : "KORM-TYPE-005";
            throw new KordaOrmException(code, "Read", $"Cannot convert SQLite {storage} to {id}.", error)
                { ColumnOrdinal = ordinal };
        }
    };
}
