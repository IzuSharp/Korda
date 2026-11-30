using System.Collections.Immutable;
using System.Data;

namespace Korda.Orm.Execution;

internal sealed class RawInvocation(RawParameters parameters) : ExecutionArguments<RawParameters>(parameters)
{
    public override ImmutableArray<IOutputSlot> OutputSlots { get; } =
        [.. parameters.Cells.Select(c => c.Output).OfType<IOutputSlot>()];

    protected override Dapper.CommandFactory<RawParameters> Factory(ProviderServices services) => new RawCommandFactory(services);

    public override void Preflight(ProviderServices services, CommandType commandType)
    {
        var rules = services.GetParameterNameRules(commandType);
        var names = new HashSet<string>(rules.Comparer);
        for (int i = 0; i < Values.Cells.Length; i++)
        {
            var cell = Values.Cells[i];
            if (cell.Position == 0 ? !rules.Named : !rules.Positional) throw RawParameters.PositionError();
            if (cell.Position == 0 && !names.Add(cell.Name)) throw RawParameters.NameError();
            cell.Validate(services, i, commandType);
        }
    }

    public override void Bind(in ParameterTarget target, ProviderServices services) => RawCommandFactory.Bind(target, services, Values);

    public override void CaptureOutputs(in ParameterTarget target, ProviderServices services, PendingOutputValues pending)
    {
        for (int i = 0; i < Values.Cells.Length; i++) Values.Cells[i].Stage(target, services, i, pending);
    }
}
