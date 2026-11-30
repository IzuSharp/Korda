using System.Data;
using System.Data.Common;
using Korda.Orm.Execution;
using Microsoft.Data.Sqlite;

namespace Korda.Orm.Sqlite;

internal sealed class SqliteParameterEncoder(ProviderCodecCatalog codecs) : ParameterEncoder
{
    public override DbParameter Create<T>(in ParameterTarget target, SqlType<T> type, T value, ParameterOccurrence occurrence)
    {
        if (target.Parameters is not SqliteParameterCollection) throw OrmSession.Incompatible();
        ParameterConstraintValidator.Validate(type, value, occurrence);
        var codec = codecs.GetWrite<T>(type.Descriptor.Id);
        codec.ValidateType(type.Descriptor);
        codec.ValidateValue(type, value, occurrence);
        return codec.Create(target, type, value, occurrence);
    }
    public override DbParameter CreateOutput<T>(in ParameterTarget target, SqlType<T> type,
        ParameterDirection direction, T input, ParameterOccurrence occurrence) => throw OrmSession.Incompatible();
}
