using System.Collections.Immutable;
using System.Data;
using Korda.Orm.Execution;

namespace Korda.Orm.Testing;

internal sealed class OutputArguments(OutputValue<long> output, IOutputSlot? claim = null) : ExecutionArguments<BoundArguments>(
    new(new("output"), [], ParameterValues.Empty))
{
    public override ImmutableArray<IOutputSlot> OutputSlots => [claim ?? output];
    public override void Preflight(ProviderServices services, CommandType commandType) { }
    public override void Bind(in ParameterTarget target, ProviderServices services) { }
    public override void CaptureOutputs(in ParameterTarget target, ProviderServices services, PendingOutputValues pending)
        => pending.Stage(output, 31L);
    protected override Dapper.CommandFactory<BoundArguments> Factory(ProviderServices services) => services.Commands;
}
