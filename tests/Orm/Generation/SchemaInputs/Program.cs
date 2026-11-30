using System.Runtime.CompilerServices;
#if !CORE_ONLY
using Korda.Orm.Execution;
#endif

if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("Native AOT required.");
#if !DISABLED
var row = new Example.Archive.Rows.Archive(43);
#if !CORE_ONLY
var members = Mapping<Example.Archive.Rows.Archive>.Get().Members;
if (members.Length != 1 || members[0].ClrType != typeof(long) || members[0].Alias != "record-id" || row.Id != 43)
    throw new InvalidOperationException("Schema DTO construction, original SQL alias or row registration failed.");
#else
if (row.Id != 43) throw new InvalidOperationException("Schema declaration lost its typed constructor.");
#endif
#endif
Console.WriteLine("Native schema input passed.");
