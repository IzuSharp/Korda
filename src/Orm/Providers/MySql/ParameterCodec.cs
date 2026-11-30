using System.Data;
using System.Data.Common;
using Korda.Orm.Execution;

namespace Korda.Orm.MySql;

internal sealed class MySqlParameterEncoder(ProviderCodecCatalog codecs) : ParameterEncoder
{
    public override DbParameter Create<T>(in ParameterTarget target, SqlType<T> type, T value, ParameterOccurrence occurrence)
    {
        ParameterConstraintValidator.Validate(type, value, occurrence);
        return codecs.GetWrite<T>(type.Descriptor.Id).Create(target, type, value, occurrence);
    }

    public override DbParameter CreateOutput<T>(in ParameterTarget target, SqlType<T> type,
        ParameterDirection direction, T input, ParameterOccurrence occurrence)
        => Output(type).CreateOutput(target, type, direction, input, occurrence);

    internal IProviderOutputCodec<T> Output<T>(SqlType<T> type) =>
        codecs.GetWrite<T>(type.Descriptor.Id) as IProviderOutputCodec<T> ?? throw OrmSession.Incompatible();
}
