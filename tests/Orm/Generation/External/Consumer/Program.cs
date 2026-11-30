using System.Runtime.CompilerServices;
using Korda.Orm.Execution;
using ModelLibrary;

if (RuntimeFeature.IsDynamicCodeSupported) throw new Exception("Native AOT required.");
var mapping = Mapping<ExternalRow>.Get();
var fromAuto = Task.Run(AutomaticMapping.Get);
var fromHint = Task.Run(HintedMapping.Get);
if (!ReferenceEquals(mapping, await fromAuto) || !ReferenceEquals(mapping, await fromHint))
    throw new Exception("Equivalent producers replaced the winning immutable mapping.");
if (mapping.Members is not [{ Alias: "Id" }]) throw new Exception("Equivalent external mappings failed.");
Console.WriteLine("Equivalent mappings from two referenced libraries retained one usable registration.");
