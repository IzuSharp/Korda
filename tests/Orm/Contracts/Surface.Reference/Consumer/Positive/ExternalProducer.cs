using Korda.Orm.Execution;
using Korda.Orm.Generated;

namespace PublicConsumer;

internal static class ExternalProducer
{
    internal static void Root()
    {
        RowRegistrar_cc870ae92eaa3e28e001b197b33c51d1b1fed1efedde92d4495eb770f86c3b0a.EnsureRegistered();
        RawParameterRegistrar_9ecfbf35b7db6023acc83a017944d0f8d39a93609aee1903d750607747beae08.EnsureRegistered();
    }

    internal static void Manual(CompiledMapping<Item> mapping)
    {
        Mapping<Item>.Register(mapping);
        CompiledMapping<Item> selected = Mapping<Item>.Get();
    }
}
