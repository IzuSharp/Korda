using System.Runtime.CompilerServices;
using Korda.Orm.Execution;

if (RuntimeFeature.IsDynamicCodeSupported) throw new InvalidOperationException("Native AOT required.");
#if !DISABLED
var row = new Example.Archive.Rows.Archive(43);
var members = Mapping<Example.Archive.Rows.Archive>.Get().Members;
if (members.Length != 1 || members[0].ClrType != typeof(long) || members[0].Alias != "record-id" || row.Id != 43)
    throw new InvalidOperationException("Schema DTO construction, original SQL alias or row registration failed.");
#endif
Console.WriteLine("Native schema input passed.");
