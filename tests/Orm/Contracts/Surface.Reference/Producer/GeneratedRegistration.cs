using System.Runtime.CompilerServices;
using Korda.Orm.Execution;
using PublicConsumer;

[assembly: CompiledRow(typeof(PublicConsumer.Item), typeof(Korda.Orm.Generated.RowRegistrar_cc870ae92eaa3e28e001b197b33c51d1b1fed1efedde92d4495eb770f86c3b0a), "67992de905e508acae4d836441fa3e59ecf33be8d08b4fb8362369b04a5d06af")]
[assembly: CompiledRawBindings(typeof(Korda.Orm.Generated.RawParameterRegistrar_9ecfbf35b7db6023acc83a017944d0f8d39a93609aee1903d750607747beae08), "raw-bindings-v1:9ecfbf35b7db6023acc83a017944d0f8d39a93609aee1903d750607747beae08")]

namespace Korda.Orm.Generated;

// Fixed marker inputs for external API compilation. Generator fingerprint comparisons are separate tests.
public static class RowRegistrar_cc870ae92eaa3e28e001b197b33c51d1b1fed1efedde92d4495eb770f86c3b0a
{
    static RowRegistrar_cc870ae92eaa3e28e001b197b33c51d1b1fed1efedde92d4495eb770f86c3b0a() => Mapping<Item>.RegisterGenerated(new ItemMapping(), "67992de905e508acae4d836441fa3e59ecf33be8d08b4fb8362369b04a5d06af");

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void EnsureRegistered() { }
}

public static class RawParameterRegistrar_9ecfbf35b7db6023acc83a017944d0f8d39a93609aee1903d750607747beae08
{
    static RawParameterRegistrar_9ecfbf35b7db6023acc83a017944d0f8d39a93609aee1903d750607747beae08() => RawParameterBindings.RegisterGenerated(
        "f1dca1ca1f4a186406954c95c1ef828d6d7281f8b921b436387c05876bf22def", static () => new { Id = 0L },
        static args => RawParameters.Empty.With("Id", SqlTypes.Int64, args.Id));

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void EnsureRegistered() { }
}
