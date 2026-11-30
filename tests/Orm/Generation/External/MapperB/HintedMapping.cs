using Korda.Orm.Execution;
using ModelLibrary;

[assembly: DbCompileRow(typeof(ExternalRow))]

#if MISMATCHED_ROW_REGISTRAR
[assembly: CompiledRow(typeof(Korda.Orm.Row<int>), typeof(RowMappings<long>),
    "a5101b060cf8db7b7a97b8204b067d04e2b3f77479296af994036a0b5bc451a7")]
#endif

public static class HintedMapping
{
    public static CompiledMapping<ExternalRow> Get() => Mapping<ExternalRow>.Get();
}
