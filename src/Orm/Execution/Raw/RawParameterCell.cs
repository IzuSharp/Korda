using System.Data;

namespace Korda.Orm.Execution;

internal abstract class RawParameterCell(string name, int position, IOutputSlot? output)
{
    internal string Name { get; } = name;
    internal int Position { get; } = position;
    internal IOutputSlot? Output { get; } = output;
    internal abstract void Validate(ProviderServices services, int index, CommandType commandType);
    internal abstract void Bind(in ParameterTarget target, ProviderServices services, int index);
    internal abstract void Stage(in ParameterTarget target, ProviderServices services, int index, PendingOutputValues pending);
}

internal sealed class RawParameterCell<T>(string name, int position, SqlType<T> type, CapturedParameter<T> input,
    ParameterDirection direction, OutputValue<T>? destination) : RawParameterCell(name, position, destination)
{
    private ParameterOccurrence Occurrence(int index) => new(new(index + 1), -1, index, Name, type.Descriptor);

    internal override void Validate(ProviderServices services, int index, CommandType commandType)
    {
        services.ValidateParameter(type.Descriptor);
        if (destination is not null)
        {
            if (commandType != CommandType.StoredProcedure) throw OrmSession.Incompatible();
            services.ValidateOutput(type, direction);
        }
        if (direction != ParameterDirection.Output)
            services.PrepareWriter(type).Validate(input, Occurrence(index));
    }

    internal override void Bind(in ParameterTarget target, ProviderServices services, int index)
    {
        var occurrence = Occurrence(index);
        if (destination is null) services.PrepareWriter(type).Add(target, input, occurrence);
        else target.Parameters.Add(services.Parameters.CreateOutput(target, type, direction, input.Value, occurrence));
    }

    internal override void Stage(in ParameterTarget target, ProviderServices services, int index, PendingOutputValues pending)
    {
        if (destination is not null) pending.Stage(destination, services.ReadOutput(target.Parameters[index], type));
    }
}
