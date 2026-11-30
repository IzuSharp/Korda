using System.Data;
using System.Data.Common;
using Korda.Orm.Execution;
using Npgsql;

namespace Korda.Orm.PostgreSql;

internal sealed class PostgreSqlParameterEncoder(ProviderCodecCatalog codecs) : ParameterEncoder
{
    public override DbParameter Create<T>(in ParameterTarget target, SqlType<T> type, T value, ParameterOccurrence occurrence)
    {
        if (target.Parameters is not NpgsqlParameterCollection) throw OrmSession.Incompatible();
        ParameterConstraintValidator.Validate(type, value, occurrence);
        var codec = codecs.GetWrite<T>(type.Descriptor.Id);
        codec.ValidateType(type.Descriptor);
        codec.ValidateValue(type, value, occurrence);
        return codec.Create(target, type, value, occurrence);
    }
    public override DbParameter CreateOutput<T>(in ParameterTarget target, SqlType<T> type,
        ParameterDirection direction, T input, ParameterOccurrence occurrence)
    {
        if (target.Parameters is not NpgsqlParameterCollection ||
            codecs.GetWrite<T>(type.Descriptor.Id) is not IProviderOutputCodec<T> codec) throw OrmSession.Incompatible();
        codec.ValidateDirection(type, direction);
        return codec.CreateOutput(target, type, direction, input, occurrence);
    }
}
