using System.Runtime.CompilerServices;
using Korda.Orm.Execution;
using TestProducer;

[assembly: CompiledRow(typeof(Dto), typeof(RowRegistrar), Evidence.RowIdentity)]
[assembly: CompiledRow(typeof(Dto), typeof(RowRegistrar), Evidence.RowIdentity)]
[assembly: CompiledRawBindings(typeof(RawRegistrar), "raw-bindings-v1:" + Evidence.RawIdentity)]
#if CONFLICT
[assembly: CompiledRow(typeof(Dto), typeof(RowRegistrar), Evidence.RawIdentity)]
#elif INVALID_SIGNATURE
[assembly: CompiledRow(typeof(string), typeof(WrongRegistrar), Evidence.RowIdentity)]
#elif OPEN_ROW
[assembly: CompiledRow(typeof(List<>), typeof(RowRegistrar), Evidence.RowIdentity)]
#elif VOID_ROW
[assembly: CompiledRow(typeof(void), typeof(RowRegistrar), Evidence.RowIdentity)]
#elif REF_LIKE_ROW
[assembly: CompiledRow(typeof(Span<int>), typeof(RowRegistrar), Evidence.RowIdentity)]
#elif INVALID_HASH
[assembly: CompiledRawBindings(typeof(RawRegistrar), "invalid")]
#endif

namespace TestProducer;

public sealed record Dto(long Id);

internal static class Evidence
{
    internal const string RowIdentity = "f3f1698feda3345a24b0320d854a91cf3aaef8552b142eba066389dc43b5f7a6";
    internal const string RawIdentity = "79eced167e06b640fb9d5eeb135cfff541d6e90e6c77ad962fbbd24be55d4944";
}

public static class RowRegistrar
{
    static RowRegistrar() => RegistrationEvidence.Row++;
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void EnsureRegistered() { }
}

public static class RawRegistrar
{
    static RawRegistrar() => RegistrationEvidence.Raw++;
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void EnsureRegistered() { }
}

public static class WrongRegistrar
{
    public static void EnsureRegistered<T>() { }
}
