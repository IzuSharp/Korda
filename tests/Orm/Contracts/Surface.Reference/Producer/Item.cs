using Korda.Orm;
using Korda.Orm.Execution;

namespace PublicConsumer;

public sealed record Item(long Id);

internal sealed class ItemMapping : CompiledMapping<Item>
{
    internal ItemMapping() : base([new RowMember(0, nameof(Item.Id), typeof(long), false)]) { }

    public override Dapper.RowFactory<Item> Bind(ResultShape shape, ProviderServices services)
        => throw null!;

    public override Dapper.RowFactory<Item> BindRaw(ProviderServices services)
        => throw null!;
}
