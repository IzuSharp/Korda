using System.Data.Common;

namespace Korda.Orm.Execution;

/// <summary>A statically closed input writer resolved for a compiled command.</summary>
public sealed class PreparedParameterWriter<T>
{
    private readonly SqlType<T> type;
    private readonly IProviderWriteCodec<T> codec;

    internal PreparedParameterWriter(SqlType<T> type, IProviderWriteCodec<T> codec)
    {
        codec.ValidateType(type.Descriptor);
        this.type = type;
        this.codec = codec;
    }

    /// <summary>Checks a frozen value against its use-site constraint and closed provider codec.</summary>
    public void Validate(in CapturedParameter<T> value, ParameterOccurrence occurrence)
    {
        Check(value, occurrence);
        codec.ValidateValue(type, value.Value, occurrence);
    }

    /// <summary>Adds one physical parameter to an ordinary command.</summary>
    public void Add(DbCommand command, in CapturedParameter<T> value, ParameterOccurrence occurrence)
        => Add(ParameterTarget.For(command), value, occurrence);

    /// <summary>Adds one physical parameter without repeating capture.</summary>
    public void Add(in ParameterTarget target, in CapturedParameter<T> value, ParameterOccurrence occurrence)
    {
        Check(value, occurrence);
        target.Parameters.Add(codec.Create(target, type, value.Value, occurrence));
    }

    private void Check(in CapturedParameter<T> value, ParameterOccurrence occurrence)
    {
        ParameterCapture.Validate(value, occurrence);
        if (type.Descriptor != occurrence.Type) throw Diagnostics.Conflict();
    }
}
